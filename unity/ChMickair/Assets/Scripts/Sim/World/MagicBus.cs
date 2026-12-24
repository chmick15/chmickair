using System;
using System.Collections.Generic;
using System.Numerics;

// Le bus magique (v30) : code secret « bus_magique » (Réglages). Un seul bus : le retaper fait disparaître l'ancien et
// en fait apparaître un neuf près du joueur. Le joueur monte dedans (K), le conduit (avant, arrière, gauche, droite) et
// descend à l'arrêt (K). Pur : aucun objet Unity ; le jeu lui fournit le relief, la route et la collision du marcheur.
//
// Conduite (voiture simple, repère de la simulation : cap 0 = nord (−z), π/2 = est (+x), comme Walker) :
//   - accélération (5 m/s² à plein gaz, qui faiblit en s'approchant de la vitesse permise : 80 km/h atteints en ~8 s),
//     freinage (8 m/s²), roue libre (0,6 m/s²) ; marche arrière lente (3 m/s au plus) ;
//   - vitesse de croisière 22 m/s (80 km/h) sur chemin ou route, 60 % de cela hors chemin (≈ 48 km/h) ; chaque pente
//     réduit la vitesse comme pour la navette (ShuttleProfile.SlopeFactor) ;
//   - turbo (Maj au clavier, A à la manette : `turbo`) : +50 % de vitesse permise (≈ 120 km/h sur route), monté en 1,5 s,
//     relâché en 0,6 s ; il ne s'applique qu'avec les gaz ;
//   - pente : elle freine ou fait rouler (0,5 g dans le sens de la marche) ; à l'arrêt, sur une pente douce, le bus tient ;
//   - virage : bicyclette (dh/dt = v·κ), courbure limitée par l'accélération latérale (6 m/s²) : à allure de route le
//     virage est large, il faut ralentir pour tourner serré ;
//   - obstacle : le bus s'arrête contre lui (collision du marcheur, Walker.Collide) ; il faut reculer pour repartir.
// Le bus n'est pas un obstacle pour le marcheur, et sa collision est celle du corps du marcheur (approximation).
// Montée et descente : K, à moins de MountReachM. On ne descend qu'à l'arrêt (StopSpeedMs). Pas de décollage dedans.
namespace ChMickair.Sim
{
    /// <summary>Ce que fait K auprès du bus magique (MagicBusRules.Decide).</summary>
    public enum MagicBusAction
    {
        /// <summary>K n'a rien à faire ici : le vélo (ou rien) le reçoit.</summary>
        None,
        /// <summary>Monter dans le bus (à portée, à pied).</summary>
        Board,
        /// <summary>Descendre du bus (arrêté).</summary>
        Leave,
        /// <summary>Au volant, en mouvement : on ne descend pas.</summary>
        Stopping,
        /// <summary>Le bus existe, mais trop loin pour monter.</summary>
        Far,
    }

    /// <summary>Le bus magique : sa position, son cap, sa vitesse, et si le joueur est au volant.</summary>
    public sealed class MagicBus
    {
        /// <summary>Vitesse de croisière sur route ou chemin (m/s) : 80 km/h (50 km/h avant la recette du 23/12/2026 : trop lent).</summary>
        public const float Cruise = 22.2f;
        /// <summary>Part de la vitesse de croisière hors chemin (herbe, sous-bois) : 0,6 × 80 km/h ≈ 48 km/h.</summary>
        public const float OffRoadFactor = 0.6f;
        /// <summary>Turbo : surplus de vitesse permise (+50 %, soit ≈ 120 km/h sur route), montée et retombée (s).</summary>
        public const float TurboFactor = 0.5f, TurboRiseS = 1.5f, TurboFallS = 0.6f;
        /// <summary>Accélération à plein gaz (m/s²), freinage à fond (m/s²), roue libre (m/s²).</summary>
        public const float MaxAccel = 5f, MaxBrake = 8f, Coast = 0.6f;
        /// <summary>Marche arrière : vitesse maximale (m/s) et accélération relative à la marche avant.</summary>
        public const float ReverseMs = 3f, ReverseAccelFactor = 0.6f;
        /// <summary>Accélération de la pente (m/s² par pente de 1, soit 0,5 g) ; tenue à l'arrêt sous HoldGravity (m/s²).</summary>
        public const float Gravity = 4.9f, HoldGravity = 1.5f;
        /// <summary>Accélération latérale admise en virage (m/s²) et courbure maximale (1/m).</summary>
        public const float MaxLateral = 6f, MaxCurvature = 0.2f;
        /// <summary>Distance (m) entre le joueur et le bus pour y monter (K).</summary>
        public const float MountReachM = 5f;
        /// <summary>Distance (m) entre le bus et le joueur quand le bus apparaît à côté de lui (code secret).</summary>
        public const float SpotDistM = 3.5f;
        /// <summary>Vitesse (m/s) sous laquelle on peut descendre (le bus est arrêté).</summary>
        public const float StopSpeedMs = 0.5f;
        /// <summary>Part d'un pas acceptée par la collision ; moins = contre un obstacle (le bus s'arrête).</summary>
        public const float HitShare = 0.4f;
        /// <summary>Pas (m) sous lequel un recul n'est pas compté comme un contact (arrondi des coordonnées float).</summary>
        public const float HitMinStepM = 0.002f;
        /// <summary>Zone morte des commandes (gâchette, stick).</summary>
        const float DeadZone = 0.05f;

        /// <summary>Un bus magique existe dans le monde (posé ou au volant).</summary>
        public bool Exists { get; private set; }
        /// <summary>Le joueur est au volant.</summary>
        public bool Driven { get; private set; }
        /// <summary>Position (x, z) de la simulation.</summary>
        public Vector2 Pos { get; private set; }
        /// <summary>Cap (rad), comme Walker.Heading.</summary>
        public float Heading { get; private set; }
        /// <summary>Vitesse signée le long du cap (m/s) ; négative en marche arrière.</summary>
        public float SignedSpeed { get; private set; }
        /// <summary>Vitesse (m/s), sans signe.</summary>
        public float Speed => Math.Abs(SignedSpeed);
        /// <summary>Part du turbo engagée, de 0 (aucun) à 1 (plein turbo). Monte en TurboRiseS, retombe en TurboFallS.</summary>
        public float Boost { get; private set; }
        /// <summary>Vrai si le dernier pas s'est arrêté contre un obstacle.</summary>
        public bool Hit { get; private set; }

        /// <summary>Vecteur avant unitaire (x, z), même convention que Walker (sin cap, −cos cap).</summary>
        public Vector2 Dir => new Vector2(MathF.Sin(Heading), -MathF.Cos(Heading));

        /// <summary>Pose le bus en `p` (il existe, vide). Le poser ailleurs le déplace : il n'y en a qu'un.</summary>
        public void Summon(Vector2 p, float heading)
        {
            Exists = true;
            Driven = false;
            Pos = p;
            Heading = heading;
            SignedSpeed = 0f;
            Hit = false;
            Boost = 0f;
        }

        /// <summary>Le bus disparaît (le code secret en fait apparaître un neuf).</summary>
        public void Remove()
        {
            Exists = false;
            Driven = false;
            SignedSpeed = 0f;
            Hit = false;
        }

        /// <summary>Le joueur monte au volant. Faux si le bus n'existe pas ou que le joueur y est déjà.</summary>
        public bool Board()
        {
            if (!Exists || Driven) return false;
            Driven = true;
            SignedSpeed = 0f;
            return true;
        }

        /// <summary>Le joueur descend, le bus est arrêté et reste ici. Faux s'il roule encore (ou n'est pas au volant).</summary>
        public bool Leave()
        {
            if (!Driven || Speed > StopSpeedMs) return false;
            Driven = false;
            return true;
        }

        /// <summary>Descente forcée (téléportation, retrait) : le bus reste à sa position, arrêté.</summary>
        public void Stop()
        {
            Driven = false;
            SignedSpeed = 0f;
            Boost = 0f;
        }

        /// <summary>Le joueur est assez près pour monter (distance au centre du bus au plus MountReachM).</summary>
        public bool InReach(Vector2 p) => Exists && Vector2.Distance(p, Pos) <= MountReachM;

        /// <summary>Point d'apparition d'un bus neuf : à SpotDistM d'un côté du joueur (droite, gauche, derrière, devant),
        /// le premier point où `canStand` est vrai ; à défaut, à droite.</summary>
        public static Vector2 SummonSpot(Vector2 p, float heading, Func<Vector2, bool> canStand)
        {
            var side = new Vector2(MathF.Cos(heading), MathF.Sin(heading));
            var forward = new Vector2(MathF.Sin(heading), -MathF.Cos(heading));
            foreach (var d in new[] { side, -side, -forward, forward })
            {
                var q = p + d * SpotDistM;
                if (canStand == null || canStand(q)) return q;
            }
            return p + side * SpotDistM;
        }

        /// <summary>Un pas de conduite (dt en secondes de simulation). `throttle` : +1 gaz, −1 frein ou marche arrière ;
        /// `steer` : +1 à droite, −1 à gauche. `onRoad` : sur un chemin ou une route. `height` : relief (x, z) ;
        /// `move` : déplacement du marcheur (de, vers) avec collisions, renvoie le point atteint.
        /// Sans effet si le bus n'existe pas ou que le joueur n'est pas au volant.</summary>
        public void Drive(float dt, float throttle, float steer, bool onRoad, Func<float, float, float> height,
                          Func<Vector2, Vector2, Vector2> move, bool turbo = false)
        {
            if (!Exists || !Driven || dt <= 0f) return;
            throttle = Math.Clamp(throttle, -1f, 1f);
            steer = Math.Clamp(steer, -1f, 1f);
            var d = Dir;
            float grade = Grade(Pos, d, height);   // pente dans le sens avant (positive en montée)

            // Turbo : monte progressivement tant que les gaz et le turbo sont tenus, retombe sinon.
            bool boosting = turbo && throttle > DeadZone;
            float boostGoal = boosting ? 1f : 0f;
            float rate = boostGoal > Boost ? dt / TurboRiseS : dt / TurboFallS;
            Boost = Math.Abs(boostGoal - Boost) <= rate ? boostGoal : Boost + Math.Sign(boostGoal - Boost) * rate;

            // Vitesses limites : avant (croisière × turbo × pente, réduite hors chemin), arrière (lente).
            float fwd = (onRoad ? Cruise : Cruise * OffRoadFactor) * (1f + TurboFactor * Boost) * ShuttleProfile.SlopeFactor(grade);
            float rev = ReverseMs * ShuttleProfile.SlopeFactor(-grade);
            float v = SignedSpeed;

            // Accélération motrice ou freinage. Les gaz faiblissent en s'approchant de la vitesse permise (et s'annulent
            // au-delà : le bus retombe alors doucement, freiné par la roue libre).
            float a;
            if (throttle > DeadZone)
            {
                if (v < -0.05f) a = MaxBrake * throttle;                          // freine la marche arrière
                else
                {
                    float r = Math.Max(v, 0f) / fwd;
                    a = Math.Max(MaxAccel * throttle * (1f - r * r), -MaxBrake);  // gaz : s'approche de la vitesse maximale
                }
            }
            else if (throttle < -DeadZone)
            {
                if (v > 0.05f) a = -MaxBrake * -throttle;                         // freine la marche avant
                else a = -MaxAccel * ReverseAccelFactor * -throttle * Math.Max(0f, 1f + v / rev);   // marche arrière
            }
            else a = -Math.Sign(v) * Math.Min(Coast, Math.Abs(v) / dt);          // roue libre : freinage faible

            // La pente agit sur la vitesse ; à l'arrêt, sans gaz, sur une pente douce, le bus tient en place.
            float slopeA = Gravity * grade;
            bool idle = Math.Abs(throttle) <= DeadZone && Math.Abs(v) < 0.1f;
            if (idle && Math.Abs(slopeA) < HoldGravity) v = 0f;
            else v += (a - slopeA) * dt;

            // Plafonds : une descente peut dépasser la vitesse permise, elle revient alors doucement ; la marche arrière est bornée.
            if (v > fwd) v = Math.Min(v, Math.Max(fwd, v - MaxBrake * dt));
            if (v < -rev) v = -rev;

            // Direction : bicyclette, courbure limitée par l'accélération latérale (plus on va vite, moins on tourne serré).
            float kappa = steer * MaxCurvature;
            float kmax = MaxLateral / Math.Max(v * v, 1f);
            kappa = Math.Clamp(kappa, -kmax, kmax);
            float dh = v * kappa * dt;

            // Déplacement le long du cap moyen du pas, avec collisions.
            float hMid = Heading + 0.5f * dh;
            var dm = new Vector2(MathF.Sin(hMid), -MathF.Cos(hMid));
            float budget = v * dt;
            var from = Pos;
            var target = from + dm * budget;
            var next = move != null ? move(from, target) : target;
            float wanted = Math.Abs(budget);
            float moved = Vector2.Distance(from, next);

            Pos = next;
            Heading = MathF.Atan2(MathF.Sin(Heading + dh), MathF.Cos(Heading + dh));
            // Un pas de moins de 2 mm n'est pas un contact : à 4,5 km du centre, les coordonnées float ont un pas d'environ 0,5 mm
            // et un pas plus court est arrondi à zéro (sans cela, le bus ne prenait jamais de vitesse sur une pente).
            Hit = wanted > HitMinStepM && moved < HitShare * wanted;
            SignedSpeed = Hit ? 0f : v;
        }

        /// <summary>Annule le dernier pas (le jeu l'a refusé : la caisse, en tournant, toucherait un obstacle). Le bus revient à
        /// `pos` et `heading`, arrêté contre l'obstacle.</summary>
        public void Revert(Vector2 pos, float heading)
        {
            Pos = pos;
            Heading = heading;
            SignedSpeed = 0f;
            Hit = true;
        }

        /// <summary>Pente (dh/ds) du relief dans la direction unitaire `d` au point `p`, mesurée sur ±1 m.</summary>
        static float Grade(Vector2 p, Vector2 d, Func<float, float, float> height)
        {
            const float e = 1f;
            var a = p + d * e;
            var b = p - d * e;
            return (height(a.X, a.Y) - height(b.X, b.Y)) / (2f * e);
        }
    }

    /// <summary>Règles de K auprès du bus magique (pures). Le jeu y ajoute le vélo et les messages.</summary>
    public static class MagicBusRules
    {
        /// <summary>Ce que fait K : au volant, le bus arrêté (Leave) ou en mouvement (Stopping) ; sinon, monter (Board) si le
        /// bus est à portée et que le joueur n'a pas le vélo (`riding`) ; trop loin (Far) ; ou rien (None).</summary>
        public static MagicBusAction Decide(bool exists, bool driven, bool inReach, bool stopped, bool riding)
        {
            if (driven) return stopped ? MagicBusAction.Leave : MagicBusAction.Stopping;
            if (!exists) return MagicBusAction.None;
            if (!inReach) return MagicBusAction.Far;
            return riding ? MagicBusAction.None : MagicBusAction.Board;
        }

        /// <summary>Un décollage en parapente est refusé au volant (« Descends du bus pour décoller »).</summary>
        public static bool BlocksTakeoff(bool driven) => driven;
    }

    /// <summary>Sauvegarde du bus magique : sa position et son cap, dans les drapeaux de l'inventaire (clé « magic_bus »).
    /// Au volant, il est enregistré à l'arrêt à sa position. Pas de drapeau : pas de bus.</summary>
    public static class MagicBusRecord
    {
        /// <summary>Clé du drapeau dans Inventory.Flags.</summary>
        public const string FlagKey = "magic_bus";

        /// <summary>Écrit le bus (ou retire le drapeau s'il n'existe pas).</summary>
        public static void Write(Dictionary<string, object> flags, MagicBus bus, string region)
        {
            if (!bus.Exists)
            {
                flags.Remove(FlagKey);
                return;
            }
            flags[FlagKey] = new Dictionary<string, object>
            {
                { "x", (double)bus.Pos.X }, { "z", (double)bus.Pos.Y },
                { "h", (double)bus.Heading }, { "region", region ?? "" },
            };
        }

        /// <summary>Remet le bus à sa place (arrêté, vide). Faux, et le bus reste absent, si rien n'est enregistré, si le
        /// drapeau est illisible, ou s'il a été posé dans une autre région.</summary>
        public static bool Read(Dictionary<string, object> flags, string region, MagicBus bus)
        {
            if (!flags.TryGetValue(FlagKey, out var o) || !(o is Dictionary<string, object> d)) return false;
            if (!(d.TryGetValue("x", out var x) && x is double dx) || !(d.TryGetValue("z", out var z) && z is double dz)) return false;
            double dh = d.TryGetValue("h", out var h) && h is double hv ? hv : 0.0;
            if (!(d.TryGetValue("region", out var r) && r is string rs) || rs != (region ?? "")) return false;
            if (double.IsNaN(dx) || double.IsInfinity(dx) || double.IsNaN(dz) || double.IsInfinity(dz) || double.IsNaN(dh) || double.IsInfinity(dh)) return false;
            bus.Summon(new Vector2((float)dx, (float)dz), (float)dh);
            return true;
        }
    }
}
