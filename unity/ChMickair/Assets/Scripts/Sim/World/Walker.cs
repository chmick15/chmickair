using System;
using System.Collections.Generic;
using System.Numerics;

// Le randonneur (simulation pure, pas fixe, déterministe).
//
// Vitesse : fonction de randonnée de Tobler (1993), tirée de mesures réelles :
//     v (km/h) = 6 · exp(−3,5 · |S + 0,05|)      S = pente dans le sens de la marche
// → 5,0 km/h sur le plat, maximum 6 km/h en légère descente (−3°),
//   ~1,8 km/h dans une pente de 30 % (≈ 17°) (≈ 530 m/h de dénivelé : un bon marcheur).
// Hors sentier, Tobler propose ×0,6 ; on garde ×0,75 (terrain alpin herbeux).
//
// Fatigue (optionnelle) : une réserve d'énergie 0..1 qui se vide surtout en
// montée (≈ 1 800 m de D+ avec un sac de 8 kg), plus vite en courant ou avec
// un sac lourd. Elle se recharge à l'arrêt (~8 min), en marche lente sans monter,
// et en vol calme (v29 : règles dans EnergyRules). Sous 30 %, on ralentit, en montée
// plus encore ; sous 15 %, on ne court plus. Le vol (Paraglider) lit la même réserve.
//
// Obstacles (maisons, arbres, pylônes… : voir WorldLayout / ObstacleField) :
// le corps est représenté par deux sphères de 0,3 m de rayon (genoux à 0,75 m,
// poitrine à 1,35 m : on enjambe ce qui fait moins de ~0,45 m). Chaque pas est
// un BALAYAGE (SweepSphere) du point de départ au point d'arrivée : même en
// navette ou en trajet accéléré ×16 (plusieurs mètres par tick), on ne peut
// pas traverser un mur. Au contact, on « glisse » : on retire de ce qui reste
// à parcourir la composante qui rentre dans l'obstacle (comme un personnage de
// jeu vidéo qui longe un mur), jusqu'à 3 fois par pas.
namespace ChMickair.Sim
{
    /// <summary>Raison pour laquelle le marcheur n'avance pas.</summary>
    public enum WalkBlock { None, Steep, Water, Border, Snow, Obstacle, Drop }

    public sealed class Walker
    {
        /// <summary>Pente (1.0 = 45°) au-delà de laquelle on ne peut plus monter.</summary>
        public const float MaxClimbGradient = 1f;
        public const float OffTrailFactorDefault = 0.75f;
        public const float RunFactor = 1.8f;
        public const float BorderMargin = 60f;
        /// <summary>Ancienne tolérance d'arrivée sur un point de passage (Godot, 4 m : on coupait
        /// les virages). Le suivi est désormais exact (voir PlanLegs) ; conservé pour l'affichage.</summary>
        public const float ArriveDist = 4f;
        /// <summary>Distance (m) en dessous de laquelle un point de passage est atteint.</summary>
        public const float RouteEps = 0.05f;
        /// <summary>Au-dessus, le sol est enneigé et glacé : impossible sans crampons (Jalon 4).</summary>
        public const float SnowLine = 2700f;
        /// <summary>Rayon du corps pour les collisions (m).</summary>
        public const float BodyRadius = 0.3f;
        /// <summary>Hauteurs (au-dessus du sol) des deux sphères du corps.</summary>
        public const float BodyLow = 0.75f, BodyHigh = 1.35f;
        /// <summary>Petit jeu laissé entre le corps et l'obstacle (m).</summary>
        public const float Skin = 0.01f;
        /// <summary>Marche tolérée d'un pas à l'autre au bord d'un quai (m, en plus de la pente).</summary>
        public const float DeckSlack = 0.05f;
        /// <summary>Vide maximal (m) sous le pas suivant : plus bas que cela, on ne marche pas (falaise, bord de corniche).</summary>
        public const float MaxDrop = 2f;
        /// <summary>Plus petit pas effectué sur un itinéraire (m) ; le chemin plus court est cumulé d'un tick à l'autre (v27, précision float).</summary>
        public const float MinStepM = 0.005f;

        /// <summary>Clé de texte du message de blocage (TOAST_…), "" si aucun.</summary>
        public static string BlockToastKey(WalkBlock b)
        {
            switch (b)
            {
                case WalkBlock.Steep: return "TOAST_TOO_STEEP";
                case WalkBlock.Water: return "TOAST_WATER";
                case WalkBlock.Border: return "TOAST_BORDER";
                case WalkBlock.Snow: return "TOAST_SNOW";
                case WalkBlock.Obstacle: return "TOAST_OBSTACLE";
                case WalkBlock.Drop: return "TOAST_DROP";
                default: return "";
            }
        }

        public readonly RegionData Region;
        public readonly TrailNetwork Trails;
        /// <summary>Décor solide (WorldLayout.Obstacles) ; par défaut : monde vide.</summary>
        public IObstacles Obstacles = NoObstacles.Instance;
        /// <summary>Quais des gares (CableCar.DeckLevel) : hauteur du plancher au point xz, −∞ hors quai ; null : aucun.
        /// On monte sur un quai par sa rampe (pente), jamais d'un bond sur le bord.</summary>
        public Func<Vector2, float> DeckLevel;

        // --- Réglages (selon le mode de jeu) ---
        /// <summary>1 = réaliste ; 3, 8 = accéléré.</summary>
        public float SpeedMult = 1f;
        public bool FatigueEnabled = true;
        /// <summary>Sac de Hike &amp; Fly typique : voile légère + sellette.</summary>
        public float PackKg = 8f;
        /// <summary>Vitesse de marche du sac léger hike &amp; fly (accessoire, v28) : 1 sans lui. Ne touche pas le vélo.</summary>
        public float PackSpeedMult = 1f;
        // --- Matériel (Jalon 4) ---
        /// <summary>Crampons.</summary>
        public bool AllowSnow;
        /// <summary>Chaussures : meilleur hors sentier.</summary>
        public float OffTrailFactor = OffTrailFactorDefault;
        /// <summary>Bâtons : montée moins fatigante (quand on s'en sert).</summary>
        public float ClimbDrainMult = 1f;
        public bool HasPoles;
        /// <summary>Vélo (v22, easter egg) : on roule sur le vélo (vitesse de Bicycle). Faux à pied.</summary>
        public bool Riding;
        /// <summary>Vrai au dernier pas si le vélo est poussé à la main (pente au-delà de 25 %).</summary>
        public bool Pushing { get; private set; }
        /// <summary>Navette : quand > 0, on suit l'itinéraire en véhicule, à au plus cette vitesse de croisière (m/s),
        /// sans fatigue ni obstacles de marche. La vitesse réelle suit le profil du tracé (<see cref="ShuttleProfile"/>).</summary>
        public float VehicleSpeed;
        /// <summary>Facteur de temps du véhicule (v23) : le temps de la simulation du minibus passe N fois plus vite
        /// (réglage explicite du joueur, R : ×1, ×4, ×16). La vitesse affichée reste la vitesse réelle. 1 à pied.</summary>
        public float VehicleTimeScale => VehicleSpeed > 0f ? TravelMult : 1f;
        /// <summary>Accélération du trajet quand on suit un itinéraire (R : ×1, ×4, ×16).
        /// La fatigue compte toujours : c'est le temps qui passe plus vite. En véhicule, c'est le facteur de temps du minibus.</summary>
        public float TravelMult = 1f;
        /// <summary>Vitesse réelle du véhicule (m/s), lissée par la rampe d'accélération et de freinage.</summary>
        float _vehicleV;
        /// <summary>Profil de vitesse du trajet en cours (véhicule ou itinéraire), null sans itinéraire.</summary>
        ShuttleProfile _profile;
        /// <summary>Distance parcourue sur l'itinéraire depuis son départ (m) : repère du profil de vitesse.</summary>
        float _routeTravel;
        // --- Matériel en cours d'utilisation (pour l'affichage et les messages) ---
        public bool UsingPoles;
        public bool UsingCrampons;

        // --- Entrées (posées par le contrôleur avant chaque tick) ---
        /// <summary>Direction voulue dans le plan (x, z), longueur ≤ 1.</summary>
        public Vector2 InputDir = Vector2.Zero;
        public bool InputRun;

        // --- État ---
        public Vector3 Position = Vector3.Zero;
        /// <summary>Cap (rad) : 0 = nord (−z), π/2 = est (+x).</summary>
        public float Heading;
        /// <summary>Vitesse horizontale actuelle (m/s).</summary>
        public float Speed;
        // Énergie et statistiques en double (comme le float 64 bits de GDScript) : on y
        // cumule des millions de petits incréments.
        public double Energy = 1.0;
        /// <summary>Variation lissée de l'énergie (unités par seconde, v29) : sert à la tendance de la barre (baisse, remonte).</summary>
        public double EnergyRatePerS { get; private set; }
        /// <summary>Tendance affichée (EnergyRules.TrendOf).</summary>
        public EnergyTrend Trend => EnergyRules.TrendOf(EnergyRatePerS);
        /// <summary>Secondes de vol calme (commandes au neutre) : la récupération en vol ne commence qu'après un délai.</summary>
        double _calmS;
        /// <summary>Chemin cumulé mais pas encore parcouru (m, v27) : voir Step.</summary>
        float _carry;
        public bool OnTrail;
        public WalkBlock Blocked = WalkBlock.None;
        /// <summary>Dernier obstacle touché pendant le pas (Id vide si aucun).</summary>
        public Contact LastContact;
        /// <summary>Itinéraire suivi automatiquement (vide = marche libre).</summary>
        public List<Vector3> Route = new List<Vector3>();
        public int RouteIndex;
        public string RouteTargetId = "";

        // --- Statistiques ---
        public double DistanceM;
        public double AscentM;
        public double DescentM;
        public double MovingTimeS;
        /// <summary>Nombre de téléportations (Teleport) depuis le début : un trajet à pied repart du point d'arrivée (v25).</summary>
        public int Teleports;

        /// <summary>Arrivée au bout de l'itinéraire (id de la cible).</summary>
        public event Action<string> Arrived;

        public Walker(RegionData region, TrailNetwork trails)
        {
            Region = region;
            Trails = trails;
        }

        /// <summary>Hauteur de la surface où l'on marche au point xz : relief, ou quai si on est dessus.</summary>
        public float Ground(Vector2 xz)
        {
            float h = Region.Hf.HeightAt(xz.X, xz.Y);
            if (DeckLevel != null) h = MathF.Max(h, DeckLevel(xz));
            return h;
        }

        /// <summary>Pose le marcheur en `pos` (reprise de marche après un posé, un rangement, un respawn).
        /// Si ce point est dans un obstacle (immeuble, arbre, clôture…), on le sort vers le point libre le plus proche :
        /// sinon le corps ne peut plus avancer (chaque pas balaie un contact au départ).</summary>
        public void Teleport(Vector2 pos, float faceHeading = 0f)
        {
            Teleports++;   // v25 : le journal des trajets (TripLog) voit ainsi chaque téléportation
            pos = FreeSpot(pos);
            Position = new Vector3(pos.X, Ground(pos), pos.Y);
            Heading = faceHeading;
            Speed = 0f;
            _carry = 0f;
            // v20 : une téléportation n'est jamais un trajet en véhicule : le véhicule s'arrête avec l'itinéraire.
            VehicleSpeed = 0f;
            _vehicleV = 0f;
            StopRoute();
        }

        /// <summary>Point libre pour le corps le plus proche de `p` : `p` s'il n'est pas dans un obstacle, sinon le premier
        /// point hors obstacle trouvé en rayons croissants (pas de 0,5 m, 16 directions, jusqu'à 40 m). `p` si rien n'est trouvé.</summary>
        public Vector2 FreeSpot(Vector2 p)
        {
            if (Obstacles is NoObstacles || !BodyOverlapsAt(p)) return p;
            for (float r = 0.5f; r <= 40f; r += 0.5f)
                for (int k = 0; k < 16; k++)
                {
                    float a = k * (MathF.PI / 8f);
                    var q = p + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r;
                    if (!BodyOverlapsAt(q)) return q;
                }
            return p;
        }

        bool BodyOverlapsAt(Vector2 p) => OverlapBody(p, out _);

        public void FollowRoute(List<Vector3> path, string targetId)
        {
            Route = path ?? new List<Vector3>();
            RouteIndex = 0;
            RouteTargetId = targetId;
            _vehicleV = 0f;       // le véhicule part de l'arrêt
            _routeTravel = 0f;
            _carry = 0f;
            _idleS = 0.0;
            _watchDist = DistanceM;
            _profile = BuildProfile(Route);
        }

        /// <summary>Profil de vitesse du tracé, à partir de la position actuelle (v23).</summary>
        ShuttleProfile BuildProfile(List<Vector3> path)
        {
            if (path.Count == 0) return null;
            var pts = new List<Vector2> { SimMath.XZ(Position) };
            foreach (var q in path) pts.Add(new Vector2(q.X, q.Z));
            return ShuttleProfile.Build(pts, (x, z) => Region.Hf.HeightAt(x, z));
        }

        public void StopRoute()
        {
            Route = new List<Vector3>();
            RouteIndex = 0;
            RouteTargetId = "";
        }

        public bool IsFollowing => Route.Count > 0;

        /// <summary>Temps de jeu (s) restant du trajet en véhicule (navette), à la vitesse affichée du temps accéléré ; 0 hors trajet (v29).</summary>
        public float VehicleRemainingS => VehicleSpeed > 0f && _profile != null && IsFollowing
            ? _profile.TimeRemaining(_routeTravel) / MathF.Max(VehicleTimeScale, 1e-3f) : 0f;

        /// <summary>Pente de la surface d'un quai (fonction DeckLevel + relief) : plate sur le quai, rampe sur la rampe.</summary>
        Vector2 DeckGradient(Vector2 xz)
        {
            const float e = 0.5f;
            float gx = (Ground(new Vector2(xz.X + e, xz.Y)) - Ground(new Vector2(xz.X - e, xz.Y))) / (2f * e);
            float gz = (Ground(new Vector2(xz.X, xz.Y + e)) - Ground(new Vector2(xz.X, xz.Y - e))) / (2f * e);
            return new Vector2(gx, gz);
        }

        /// <summary>Limite du terrain : hors de la carte, dans l'eau, ou en neige sans crampons. None si le point est praticable.</summary>
        WalkBlock TerrainBlock(Vector2 p)
        {
            if (!Region.Hf.Contains(p.X, p.Y, BorderMargin)) return WalkBlock.Border;
            float h = Region.Hf.HeightAt(p.X, p.Y);
            if (h < Region.LakeLevel + 0.3f) return WalkBlock.Water;
            if (!AllowSnow && h > SnowLine && h > Position.Y) return WalkBlock.Snow;
            return WalkBlock.None;
        }

        /// <summary>Peut-on se tenir en `p` (le corps, ou le vélo qu'on pose) : terrain praticable (ni eau, ni bord de carte, ni neige
        /// sans crampons) et sans obstacle. Sert à faire apparaître le vélo à côté du randonneur (v24).</summary>
        public bool CanStandAt(Vector2 p) => TerrainBlock(p) == WalkBlock.None && !BodyOverlapsAt(p);

        /// <summary>Longueur (m) sondée devant le marcheur pour juger un pas : assez grande pour que la pente soit celle
        /// du terrain, même quand le pas lui-même est minuscule (pente forte : la vitesse de Tobler tend vers 0).</summary>
        const float StepProbeM = 0.3f;

        /// <summary>Pourquoi un pas de `from` vers `to`, dans la direction unitaire `unit`, n'est pas permis : Drop (le sol
        /// est à plus de 2 m sous le marcheur, 0,3 m devant ou à l'arrivée), Steep (le relief monte ou descend à plus de 45°,
        /// mesuré sur 0,3 m dans ce sens et sur le pas lui-même), None sinon.</summary>
        WalkBlock StepBlock(Vector2 from, Vector2 unit, Vector2 to)
        {
            var ahead = from + unit * StepProbeM;
            if (Position.Y - Ground(ahead) > MaxDrop || Position.Y - Ground(to) > MaxDrop) return WalkBlock.Drop;
            if (MathF.Abs(Region.Hf.HeightAt(ahead.X, ahead.Y) - Region.Hf.HeightAt(from.X, from.Y)) > MaxClimbGradient * StepProbeM)
                return WalkBlock.Steep;
            float d = Vector2.Distance(from, to);
            if (d > 1e-5f && MathF.Abs(Region.Hf.HeightAt(to.X, to.Y) - Region.Hf.HeightAt(from.X, from.Y)) > MaxClimbGradient * d)
                return WalkBlock.Steep;
            return WalkBlock.None;
        }

        /// <summary>Contournement d'un obstacle de face, sur un sentier (v26). Quand le pas droit est bloqué, on essaie le
        /// pas tangent à la surface touchée (le côté le plus proche de la direction voulue d'abord, puis l'autre), de la même
        /// longueur. Un tel pas est pris seulement s'il est libre (même test de collision que le pas normal, sans recouvrir
        /// un obstacle, ni eau, ni falaise) : jamais de traversée. Le résultat ne dépend pas du pas de temps : chaque pas est
        /// balayé comme les autres, et la décision porte sur la position atteinte.</summary>
        bool TryDetour(Vector2 from, Vector2 dir, float len, out Vector2 to)
        {
            to = from;
            if (len <= 1e-5f) return false;
            var n = SimMath.SafeNormalize(new Vector2(LastContact.Normal.X, LastContact.Normal.Z));
            if (n == Vector2.Zero) return false;
            var t1 = new Vector2(-n.Y, n.X);
            var first = Vector2.Dot(t1, dir) >= 0f ? t1 : -t1;
            var savedBlock = Blocked;
            var savedContact = LastContact;
            for (int k = 0; k < 2; k++)
            {
                var t = k == 0 ? first : -first;
                var target = from + t * len;
                var reached = Collide(from, target);
                Blocked = savedBlock;
                LastContact = savedContact;
                bool free = (reached - target).LengthSquared() < 1e-8f;
                if (free && !OverlapBody(target, out _) && TerrainBlock(target) == WalkBlock.None
                    && StepBlock(from, t, target) == WalkBlock.None)
                {
                    to = target;
                    return true;
                }
            }
            return false;
        }

        /// <summary>Glissement le long du bord : tourne la direction voulue de 15° en 15° (jusqu'à 90°, à gauche puis à droite)
        /// et prend le premier pas permis (même longueur, obstacles pris en compte). Faux si aucun ne l'est : on reste sur place.</summary>
        bool Slide(Vector2 from, Vector2 dir, float dist, out Vector2 to)
        {
            for (int k = 1; k <= 6; k++)
                for (int side = -1; side <= 1; side += 2)
                {
                    float a = side * k * (MathF.PI / 12f);
                    var want = new Vector2(dir.X * MathF.Cos(a) - dir.Y * MathF.Sin(a), dir.X * MathF.Sin(a) + dir.Y * MathF.Cos(a));
                    var reached = Collide(from, from + want * dist);
                    if (Vector2.Distance(from, reached) >= 0.5f * dist && TerrainBlock(reached) == WalkBlock.None
                        && StepBlock(from, want, reached) == WalkBlock.None)
                    {
                        to = reached;
                        return true;
                    }
                }
            to = from;
            return false;
        }

        /// <summary>Recherche de cap (v27, suivi d'itinéraire seulement) : parmi les caps voisins de `dir` (15° en 15°, jusqu'à
        /// ±180° : 24 caps), le plus proche dont le pas de longueur `len` est libre (obstacles, terrain, falaise comme pour un
        /// pas normal) et qui fait avancer d'au moins la moitié. Le blocage de la collision d'origine est rendu tel quel : c'est l'appelant
        /// qui l'efface si un cap passe. Faux si aucun cap ne passe.</summary>
        bool Detour(Vector2 from, Vector2 dir, float len, out Vector2 to)
        {
            to = from;
            if (len <= 1e-5f || Obstacles is NoObstacles) return false;
            var savedBlock = Blocked;
            var savedContact = LastContact;
            bool found = false;
            // Mémoire du côté (v27) : pendant DetourMemoryS après un contournement, on tente d'abord le même côté.
            int first = _detourLeftS > 0.0 ? _detourSide : -1;
            for (int k = 1; k <= 12 && !found; k++)
                for (int j = 0; j < 2 && !found; j++)
                {
                    int side = j == 0 ? first : -first;
                    float a = side * k * (MathF.PI / 12f);
                    var want = new Vector2(dir.X * MathF.Cos(a) - dir.Y * MathF.Sin(a), dir.X * MathF.Sin(a) + dir.Y * MathF.Cos(a));
                    var reached = Collide(from, from + want * len);
                    Blocked = savedBlock;
                    LastContact = savedContact;
                    // Du chemin fait, et pas en arrière : un glissement sur le tronc ne compte pas comme un contournement.
                    if (Vector2.Distance(from, reached) >= 0.5f * len && TerrainBlock(reached) == WalkBlock.None
                        && StepBlock(from, want, reached) == WalkBlock.None)
                    {
                        to = reached;
                        found = true;
                        _detourSide = side;
                        _detourLeftS = DetourMemoryS;
                    }
                }
            return found;
        }

        /// <summary>Durée (s) pendant laquelle un contournement garde son côté (v27).</summary>
        public const double DetourMemoryS = 1.5;
        /// <summary>Côté du dernier contournement (±1) et temps restant pendant lequel il est gardé (s, v27).</summary>
        int _detourSide = -1;
        double _detourLeftS;

        /// <summary>Garde-fou du suivi (v27) : durée sans progression (s) au-delà de laquelle le trajet s'arrête et dit pourquoi.</summary>
        public const double IdleStopS = 5.0;
        /// <summary>Distance parcourue au dernier contrôle du garde-fou, et temps sans progression (s).</summary>
        double _watchDist, _idleS;

        public void Step(float dt)
        {
            double e0 = Energy;
            StepBody(dt);
            TrackEnergy(dt, e0);
        }

        /// <summary>Tendance lissée de l'énergie (EnergyRatePerS) : un saut (gourde, barre) se lit comme une remontée.</summary>
        void TrackEnergy(float dt, double e0)
        {
            if (dt <= 0f) return;
            double rate = Math.Max(-0.5, Math.Min(0.5, (Energy - e0) / dt));
            EnergyRatePerS += (rate - EnergyRatePerS) * EnergyRules.TrendAlpha(dt);
        }

        /// <summary>Un pas de marche (le corps de Step ; l'énergie est suivie autour, voir Step).</summary>
        void StepBody(float dt)
        {
            var here0 = SimMath.XZ(Position);
            var dir = InputDir;
            // Toute entrée manuelle reprend la main sur le suivi automatique.
            if (dir.Length() > 0.2f && IsFollowing) StopRoute();
            if (IsFollowing) dir = RouteDirection();
            float amount = MathF.Min(dir.Length(), 1f);
            Blocked = WalkBlock.None;
            LastContact = default;
            Pushing = false;
            // Garde-fou du suivi (v27) : hors véhicule, sans progression depuis IdleStopS secondes, le trajet s'arrête
            // et le blocage est signalé (« trop raide » sur une pente, « impossible de passer » sinon) : plus de figé en silence.
            if (_detourLeftS > 0.0) _detourLeftS -= dt;
            if (DistanceM > _watchDist) { _watchDist = DistanceM; _idleS = 0.0; }
            else if (IsFollowing && VehicleSpeed <= 0f) _idleS += dt;
            if (IsFollowing && VehicleSpeed <= 0f && _idleS >= IdleStopS)
            {
                // Raison : terrain interdit au prochain point du tracé (neige, eau, bord), sinon pente ou obstacle.
                var ahead = RouteIndex < Route.Count ? SimMath.XZ(Route[RouteIndex]) : SimMath.XZ(Position);
                var why = TerrainBlock(ahead);
                if (why == WalkBlock.None)
                    why = Region.Hf.Gradient(Position.X, Position.Z).Length() > MaxClimbGradient ? WalkBlock.Steep : WalkBlock.Obstacle;
                Blocked = why;
                StopRoute();
                _idleS = 0.0;
                _watchDist = DistanceM;
                Speed = 0f;
                return;
            }
            // Sur un quai (téléphérique), on marche sur un revêtement plat et praticable : comme sur un sentier.
            bool onDeck = DeckLevel != null && float.IsFinite(DeckLevel(here0));
            // Le vélo ne monte pas sur un quai ni dans une navette : on descend (v22).
            if (onDeck || VehicleSpeed > 0f) Riding = false;
            OnTrail = onDeck || Trails.IsOnTrail(Position.X, Position.Z);
            if (amount < 0.05f)
            {
                Speed = 0f;
                Recover(dt);
                return;
            }
            dir /= dir.Length();

            // Pente de la surface où l'on marche : celle du quai (plat) sur un quai, celle du relief ailleurs.
            var grad = onDeck ? DeckGradient(here0) : Region.Hf.Gradient(Position.X, Position.Z);
            float s = Vector2.Dot(grad, dir);   // pente dans le sens de la marche
            if (VehicleSpeed > 0f)
            {
                Drive(dir, dt);
                return;
            }
            // Bâtons sortis dans les montées franches ; crampons chaussés près de la neige.
            // Vélo (v22) : on roule, sauf au-delà de 25 % où on le pousse à la main (vitesse de la marche). Maj (v24) : pédaler fort.
            Pushing = Riding && Bicycle.MustPush(s);
            UsingPoles = !Riding && HasPoles && s > 0.12f;
            UsingCrampons = AllowSnow && Position.Y > SnowLine - 40f;
            float v = Riding && !Pushing ? Bicycle.RidingSpeed(s, OnTrail, InputRun) : ToblerSpeed(s) * (OnTrail ? 1f : OffTrailFactor);
            // Course (v29) : impossible sous RunMin d'énergie ; on marche alors.
            if (InputRun && !Riding && EnergyRules.CanRun(Energy)) v *= RunFactor;
            if (!Riding) v *= PackSpeedMult;
            v *= WalkFactorAt(s) * SpeedMult * amount;
            if (IsFollowing) v *= TravelMult;

            // v27 : précision. Les coordonnées sont en float : vers 3 000 à 6 000 m du centre, un pas de moins de
            // ~0,1 mm s'arrondit à zéro (pente ≈ 1,3 : 0,003 m/s). Le marcheur restait alors figé sur un sentier raide.
            // En suivi d'itinéraire, on cumule donc le chemin non encore fait et on n'avance qu'à partir de MinStepM
            // (la marche libre garde son pas, comme avant).
            if (dt > 0f && IsFollowing)
            {
                float stepM = v * dt + _carry;
                if (stepM < MinStepM)
                {
                    _carry = stepM;
                    Heading = MathF.Atan2(dir.X, -dir.Y);
                    Speed = v;
                    return;
                }
                _carry = 0f;
                v = stepM / dt;
            }

            var here = SimMath.XZ(Position);
            // En suivi d'itinéraire, on avance EXACTEMENT le long de la polyligne (aucun
            // virage coupé, à toutes les vitesses) : le décor, tenu à l'écart des
            // sentiers, ne peut donc pas gêner. Sinon, tout droit.
            Vector2 next;
            if (IsFollowing) next = PlanLegs(here, v * dt);
            else next = here + dir * v * dt;
            var terrain = TerrainBlock(next);
            if (terrain != WalkBlock.None)
            {
                Blocked = terrain;
                v = 0f;
                next = here;
            }

            float dist = v * dt;
            float planned = dist;   // pas voulu, avant tout contact
            if (dist > 0f && IsFollowing)
            {
                next = MoveLegs(here, out dist);
                v = dist / dt;
            }
            else if (dist > 0f && !(Obstacles is NoObstacles))
            {
                float wanted = dist;   // pas voulu, avant le contact
                var reached = Collide(here, next);
                if (reached != next)
                {
                    next = reached;
                    dist = Vector2.Distance(here, next);
                    v = dist / dt;
                }
                // Obstacle de face sur un sentier (retour client « Impossible de passer ») : on contourne par la tangente.
                // Hors sentier, ou si la tangente échoue : recherche de cap (Detour, ci-dessous).
                if (Blocked == WalkBlock.Obstacle && OnTrail && TryDetour(here, dir, wanted, out var around))
                {
                    next = around;
                    dist = Vector2.Distance(here, next);
                    v = dist / dt;
                    Blocked = WalkBlock.None;
                }
            }
            // v27 : suivi d'itinéraire bloqué sans progression, sur ou hors sentier : on cherche un cap voisin libre (24 caps
            // bornés, le plus proche de la direction voulue). Le blocage n'est signalé que si aucun cap ne passe.
            // Coincé : obstacle bloquant, ou contact qui ne fait pas avancer vers le cap (glissement en place contre un tronc).
            bool snag = Blocked == WalkBlock.Obstacle || (LastContact.Id != null && Vector2.Dot(next - here, dir) < 0.5f * planned);
            // Le contournement de fortune est réservé au suivi d'itinéraire (hors sentier comme sur sentier) : en marche libre,
            // le joueur règle sa direction, et l'obstacle de face reste signalé (WalkerDeflectTests).
            if (snag && planned > 0f && IsFollowing && Detour(here, dir, planned, out var bypass))
            {
                next = bypass;
                dist = Vector2.Distance(here, next);
                v = dist / dt;
                Blocked = WalkBlock.None;
            }
            // Bord d'un quai : on ne monte pas d'un bond, seulement par la rampe (pente ≤ 1, comme ailleurs).
            if (DeckLevel != null)
            {
                float deck = DeckLevel(next);
                float dist2 = Vector2.Distance(here, next);
                if (deck > Region.Hf.HeightAt(next.X, next.Y) && deck - Position.Y > DeckSlack + MaxClimbGradient * dist2)
                {
                    Blocked = WalkBlock.Steep;
                    next = here;
                    v = 0f;
                    dist = 0f;
                }
            }
            // Falaise et vide : on ne marche pas dans une pente de plus de 45° (montée comme descente, dans le sens du pas)
            // ni vers un vide de plus de 2 m. Le pas est alors dévié le long du bord (Slide), ou annulé.
            // Le suivi d'itinéraire sur sentier (aménagé, navette, téléphérique) n'est pas concerné ; hors sentier, il l'est (v20) :
            // le premier tronçon hors sentier respecte le même blocage qu'une marche libre.
            if ((!IsFollowing || !OnTrail) && dist > 0f)
            {
                var why = StepBlock(here, dir, next);
                if (why != WalkBlock.None)
                {
                    // Le glissement va à l'allure de plat (la pente de la direction retenue n'est pas connue d'avance).
                    float nominal = ToblerSpeed(0f) * (OnTrail ? 1f : OffTrailFactor) * FatigueFactor() * SpeedMult * amount * dt;
                    if (Slide(here, dir, MathF.Max(dist, nominal), out var slid))
                    {
                        next = slid;
                        dist = Vector2.Distance(here, next);
                        v = dist / dt;
                    }
                    else
                    {
                        next = here;
                        dist = 0f;
                        v = 0f;
                        // Itinéraire hors sentier coupé par une falaise ou un vide : il s'arrête là, sans rester bloqué (v20).
                        if (IsFollowing) StopRoute();
                    }
                    Blocked = why;   // après Slide : le contrôle des obstacles n'écrase pas la raison
                }
            }
            float newY = Ground(next);
            float dh = newY - Position.Y;
            Position = new Vector3(next.X, newY, next.Y);
            Heading = MathF.Atan2(dir.X, -dir.Y);
            Speed = v;
            if (dist > 0f)
            {
                DistanceM += dist;
                MovingTimeS += dt;
                if (dh > 0f) AscentM += dh;
                else DescentM -= dh;
                Drain(dist, dh);
                // Marche lente sans monter : on récupère un peu (v29).
                if (FatigueEnabled && !InputRun && dh <= 0f && dist / dt < EnergyRules.SlowWalkMs)
                    Energy = Math.Min(Energy + EnergyRules.SlowWalkRate * dt, 1.0);
            }
        }

        /// <summary>Énergie du vol (v29) : appelée à chaque pas de vol, à la place de la marche. Vol actif (commandes
        /// tenues) : l'énergie baisse selon l'activité ; vol calme (commandes au neutre depuis CalmAfterS) : elle remonte.
        /// `running` : course au décollage (la voile se gonfle en courant). Sans fatigue : rien.</summary>
        public void FlightEnergyStep(float dt, float activity, bool running)
        {
            if (!FatigueEnabled || dt <= 0f) return;
            double e0 = Energy;
            if (running) Energy -= EnergyRules.LaunchRunDrainRate * dt;
            if (!running && activity < EnergyRules.CalmActivity)
            {
                _calmS += dt;
                if (_calmS >= EnergyRules.CalmAfterS) Energy += EnergyRules.FlightCalmRate * dt;
            }
            else
            {
                _calmS = 0.0;
                Energy -= EnergyRules.FlightActiveDrain * Math.Max(activity, 0f) * dt;
            }
            Energy = EnergyRules.Clamp01(Energy);
            TrackEnergy(dt, e0);
        }

        /// <summary>Arrivée immédiate (Entrée) : on saute au bout de l'itinéraire en comptant
        /// distance, dénivelé, fatigue et durée comme si on l'avait parcouru.
        /// S'arrête avant la neige sans crampons. Renvoie la durée simulée (s).</summary>
        public double SkipRoute()
        {
            if (Route.Count == 0) return 0.0;
            double t = 0.0;
            bool vehicle = VehicleSpeed > 0f;
            // Véhicule : la durée est celle du profil de vitesse restant (départ, virages, arrêt), à vitesse réelle.
            if (vehicle && _profile != null) t = _profile.TimeRemaining(_routeTravel);
            var p = Position;
            for (int i = RouteIndex; i < Route.Count; i++)
            {
                var q = Route[i];
                q.Y = Region.Hf.HeightAt(q.X, q.Z);
                if (!vehicle && !AllowSnow && q.Y > SnowLine && q.Y > p.Y)
                {
                    Position = p;
                    StopRoute();
                    Blocked = WalkBlock.Snow;
                    Speed = 0f;
                    return t;
                }
                float d = new Vector2(q.X - p.X, q.Z - p.Z).Length();
                float dh = q.Y - p.Y;
                if (d > 0.01f) Heading = MathF.Atan2(q.X - p.X, -(q.Z - p.Z));
                if (!vehicle)
                {
                    float slope = dh / MathF.Max(d, 0.01f);
                    float v = (Riding && !Bicycle.MustPush(slope) ? Bicycle.RidingSpeed(slope, true) : ToblerSpeed(slope)) * SpeedMult * FatigueFactor();
                    t += d / MathF.Max(v, 0.1f);
                    DistanceM += d;
                    MovingTimeS += d / MathF.Max(v, 0.1f);
                    if (dh > 0f) AscentM += dh;
                    else DescentM -= dh;
                    Drain(d, dh);
                }
                p = q;
            }
            Position = p;
            Speed = 0f;
            string id = RouteTargetId;
            _vehicleV = 0f;
            StopRoute();
            Arrived?.Invoke(id);
            return t;
        }

        /// Déplacement en véhicule (navette) : vitesse réelle suivant le profil du tracé, rampes d'accélération et de freinage.
        void Drive(Vector2 dir, float dt)
        {
            var here = SimMath.XZ(Position);
            float sdt = dt * VehicleTimeScale;   // temps simulé du véhicule (accéléré seulement par le réglage du joueur)
            float target = VehicleSpeed;
            if (IsFollowing && _profile != null)
            {
                // Consigne lue un peu plus loin (0,5 m) : au départ de l'arrêt, le profil vaut 0 en s = 0 et le véhicule ne
                // démarrerait jamais ; près de l'arrivée, on lit au point courant pour ne pas s'arrêter avant le bout.
                float look = _routeTravel + 0.5f < _profile.Length ? _routeTravel + 0.5f : _routeTravel;
                target = MathF.Max(MathF.Min(target, _profile.SpeedAt(look)), ShuttleProfile.CreepMs);
            }
            // Suspension limitée : sur un relief trop accidenté, le minibus ralentit (ses roues restent sur le sol).
            target *= MinibusBody.RoughnessFactor(Region.Hf, here, dir);
            // La vitesse ne saute jamais : elle change au plus de Accel (ou Brake) × temps simulé.
            _vehicleV = Math.Clamp(target, _vehicleV - ShuttleProfile.Brake * sdt, _vehicleV + ShuttleProfile.Accel * sdt);
            float budget = _vehicleV * sdt;
            Vector2 next;
            if (IsFollowing)
            {
                PlanLegs(here, budget);
                next = MoveLegs(here, out _);
            }
            else next = Collide(here, here + dir * budget);
            float moved = Vector2.Distance(here, next);
            // Obstacle sur le tracé : le véhicule s'arrête contre lui (sa vitesse suit ce qu'il a réellement parcouru).
            if (sdt > 0f && Blocked == WalkBlock.Obstacle) _vehicleV = moved / sdt;   // contre un obstacle : le véhicule est arrêté
            _routeTravel += moved;
            Position = new Vector3(next.X, Ground(next), next.Y);
            Heading = MathF.Atan2(dir.X, -dir.Y);
            Speed = _vehicleV;   // vitesse réelle affichée (km/h) ; le temps est accéléré à part (VehicleTimeScale)
            OnTrail = true;
        }

        /// <summary>Déplacement de `from` vers `to` (plan x, z) en tenant compte des obstacles :
        /// balayage, arrêt au contact, glissement le long de la surface. Renvoie le point atteint.
        /// Sans obstacle sur le chemin, renvoie exactement `to`.</summary>
        public Vector2 Collide(Vector2 from, Vector2 to)
        {
            if (Obstacles is NoObstacles) return to;
            var pos = from;
            var rem = to - from;
            float wanted = rem.Length();
            bool hit = false;
            for (int iter = 0; iter < 3 && rem.LengthSquared() > 1e-10f; iter++)
            {
                if (!SweepBody(pos, pos + rem, out float t, out var c))
                {
                    if (iter == 0) return to;
                    pos += rem;
                    rem = Vector2.Zero;
                    break;
                }
                hit = true;
                LastContact = c;
                float len = rem.Length();
                float tSafe = MathF.Max(t - Skin / len, 0f);
                pos += rem * tSafe;
                rem *= 1f - tSafe;
                // Glissement : on retire la composante qui s'enfonce dans l'obstacle.
                var n = SimMath.SafeNormalize(new Vector2(c.Normal.X, c.Normal.Z));
                if (n == Vector2.Zero) { rem = Vector2.Zero; break; }   // contact par-dessus / dessous
                float into = Vector2.Dot(rem, n);
                if (into < 0f) rem -= into * n;
            }
            // Sécurité : si l'on chevauche quand même (obstacle qui « pousse », arrondis),
            // on se dégage le long de la normale.
            for (int k = 0; k < 2; k++)
            {
                if (!OverlapBody(pos, out var c)) break;
                var n = SimMath.SafeNormalize(new Vector2(c.Normal.X, c.Normal.Z));
                if (n == Vector2.Zero) break;
                pos += n * (c.Depth + Skin);
                LastContact = c;
                hit = true;
            }
            if (!Region.Hf.Contains(pos.X, pos.Y, BorderMargin) || Region.Hf.HeightAt(pos.X, pos.Y) < Region.LakeLevel + 0.3f)
                pos = from;
            if (hit && Vector2.Distance(from, pos) < 0.3f * wanted) Blocked = WalkBlock.Obstacle;
            return pos;
        }

        Vector3 BodyPoint(Vector2 xz, float h) => new Vector3(xz.X, Ground(xz) + h, xz.Y);

        bool SweepBody(Vector2 a, Vector2 b, out float t, out Contact c)
        {
            bool lo = Obstacles.SweepSphere(BodyPoint(a, BodyLow), BodyPoint(b, BodyLow), BodyRadius, out float t1, out var c1);
            bool hi = Obstacles.SweepSphere(BodyPoint(a, BodyHigh), BodyPoint(b, BodyHigh), BodyRadius, out float t2, out var c2);
            if (lo && (!hi || t1 <= t2)) { t = t1; c = c1; return true; }
            if (hi) { t = t2; c = c2; return true; }
            t = 1f;
            c = default;
            return false;
        }

        bool OverlapBody(Vector2 p, out Contact c)
        {
            bool lo = Obstacles.Overlap(BodyPoint(p, BodyLow), BodyRadius, out var c1);
            bool hi = Obstacles.Overlap(BodyPoint(p, BodyHigh), BodyRadius, out var c2);
            if (lo && (!hi || c1.Depth >= c2.Depth)) { c = c1; return true; }
            c = c2;
            return hi;
        }

        /// <summary>Vitesse de Tobler (m/s) pour une pente S (dh/dx, sans unité).</summary>
        public static float ToblerSpeed(float s) => 6f * MathF.Exp(-3.5f * MathF.Abs(s + 0.05f)) / 3.6f;

        public float FatigueFactor()
        {
            if (!FatigueEnabled) return 1f;
            return EnergyRules.WalkFactor(Energy, 0f);
        }

        /// <summary>Facteur de fatigue sur la vitesse, pour une pente s (v29 : en montée, la fatigue pèse davantage).</summary>
        float WalkFactorAt(float s)
        {
            if (!FatigueEnabled) return 1f;
            return EnergyRules.WalkFactor(Energy, s);
        }

        void Drain(double dist, double dh)
        {
            if (!FatigueEnabled) return;
            double pack = 1.0 + (PackKg - 8.0) / 25.0;
            // Course à pied (2,2×), ou pédalage fort à vélo (v24, même coût ; poussé à la main, comme la marche : pas de surcoût).
            bool running = InputRun && EnergyRules.CanRun(Energy);
            double run = !running ? 1.0 : !Riding ? 2.2 : Pushing ? 1.0 : Bicycle.PedalDrainMult;
            double cost = dist / 50000.0;
            if (dh > 0.0) cost += dh / 1800.0 * pack * (UsingPoles ? ClimbDrainMult : 1.0);
            else cost += -dh / 8000.0;
            if (Riding && !Pushing) cost *= Bicycle.RideDrainFactor;
            Energy = Math.Max(Energy - cost * run, 0.0);
        }

        void Recover(float dt) => Energy = Math.Min(Energy + dt * EnergyRules.RestRate, 1.0);

        Vector2 RouteDirection()
        {
            var p = SimMath.XZ(Position);
            while (RouteIndex < Route.Count)
            {
                var t = SimMath.XZ(Route[RouteIndex]);
                if (Vector2.Distance(p, t) > RouteEps) return SimMath.SafeNormalize(t - p);
                RouteIndex++;
            }
            string id = RouteTargetId;
            StopRoute();
            Arrived?.Invoke(id);
            return Vector2.Zero;
        }

        // Points de passage du pas en cours (position atteinte, index du prochain point visé).
        readonly List<(Vector2 P, int Next)> _legs = new List<(Vector2, int)>();

        /// Découpe la distance `budget` le long de l'itinéraire, à partir de `here` :
        /// on va de point en point tant qu'il reste de la distance. Renvoie le point final.
        Vector2 PlanLegs(Vector2 here, float budget)
        {
            _legs.Clear();
            var pos = here;
            int idx = RouteIndex;
            while (budget > 0f && idx < Route.Count)
            {
                var t = SimMath.XZ(Route[idx]);
                float d = Vector2.Distance(pos, t);
                if (d <= budget)
                {
                    budget -= d;
                    pos = t;
                    // Dernier point : on s'y arrête, l'arrivée est signalée au pas suivant.
                    if (idx < Route.Count - 1) idx++;
                    _legs.Add((pos, idx));
                    if (d < 1e-6f && idx == Route.Count - 1) break;
                }
                else
                {
                    pos += (t - pos) * (budget / d);
                    budget = 0f;
                    _legs.Add((pos, idx));
                }
            }
            if (_legs.Count == 0) _legs.Add((here, RouteIndex));
            return pos;
        }

        /// Parcourt les points de passage préparés par PlanLegs, avec collisions.
        /// S'arrête au premier obstacle (après glissement). Renvoie le point atteint.
        Vector2 MoveLegs(Vector2 here, out float dist)
        {
            var pos = here;
            dist = 0f;
            foreach (var (p, next) in _legs)
            {
                var got = Obstacles is NoObstacles ? p : Collide(pos, p);
                dist += Vector2.Distance(pos, got);
                pos = got;
                if (got != p) break;
                RouteIndex = next;
            }
            return pos;
        }

        /// <summary>Empreinte de l'état (tests de déterminisme) : FNV-1a 64 bits sur les bits
        /// des flottants (stable d'une exécution à l'autre, contrairement à HashCode).</summary>
        public ulong StateHash()
        {
            ulong h = 14695981039346656037UL;
            foreach (double f in new double[] { Position.X, Position.Y, Position.Z, Heading, Energy, DistanceM })
            {
                ulong bits = (ulong)BitConverter.DoubleToInt64Bits(f);
                for (int k = 0; k < 8; k++)
                {
                    h ^= (bits >> (8 * k)) & 0xFF;
                    h *= 1099511628211UL;
                }
            }
            return h;
        }
    }
}
