using System;
using System.Numerics;

// Parachute de secours (v19) : état et loi de descente, isolés de la physique de la voile principale.
//
// Règles de jeu (cahier de la v19, recommandation 16) :
//   - un article de la boutique (sellette, 1,6 kg, 120 pièces) ; sans lui, rien ne s'ouvre ;
//   - en vol, ouvert à la commande « Lancer le secours » (maintenir R 1 s, ou manette) : la voile principale ne vole plus ;
//   - après une phase d'ouverture de OpenPhaseS (≈ 3 s, pic de OpenPeakMs au gonflage), la descente se stabilise à
//     DescentMs (≈ 5,2 m/s) ; la phase d'ouverture fait perdre ≈ 15 m ; la dérive suit le vent (relaxation DriftTauS) ;
//   - le posé sous secours se fait sans crash grave si la vitesse verticale est sous SafeTouchdownMs (6 m/s) ;
//   - le secours est alors à remballer au sol (menu « Au sol ») avant de pouvoir repartir.
// Ouverture refusée sous MinDeployHeightM (30 m) : il faut la perte de hauteur d'ouverture plus une marge.
//
// La simulation de la voile principale (Paraglider.Step) n'est pas appelée tant que le secours est ouvert : Paraglider
// fait avancer le pilote avec cette loi (Paraglider.StepRescue), puis remet la voile étalée au sol au posé.
namespace ChMickair.Sim
{
    public sealed class RescueChute
    {
        /// <summary>Masse du secours portée (kg) : celle de l'article « rescue_std ».</summary>
        public const float MassKg = 1.6f;
        /// <summary>Vitesse de descente stabilisée sous secours (m/s, vers le bas).</summary>
        public const float DescentMs = 5.2f;
        /// <summary>Durée de la phase d'ouverture (s) : la voile se gonfle, la descente passe par un pic puis se stabilise.</summary>
        public const float OpenPhaseS = 3.0f;
        /// <summary>Pic de descente pendant l'ouverture (m/s) : le choc du gonflage, vers le milieu de la phase.</summary>
        public const float OpenPeakMs = 7.0f;
        /// <summary>Constante de temps de la dérive : la vitesse horizontale rejoint celle du vent en ~3 s.</summary>
        public const float DriftTauS = 3.0f;
        /// <summary>Hauteur minimale d'ouverture (m, au-dessus du sol du pilote) : la phase d'ouverture fait perdre
        /// environ 15 m (§ 18 de physique-reference.md), il faut donc 30 m pour se stabiliser avant le posé.</summary>
        public const float MinDeployHeightM = 30f;
        /// <summary>Hauteur du repère pilote au-dessus du sol au posé (m) : même repère que le posé de la voile principale.</summary>
        public const float TouchdownHeightM = 0.95f;
        /// <summary>Au posé, à partir de cette vitesse verticale (m/s), c'est un crash sous secours (pas un posé).</summary>
        public const float SafeTouchdownMs = 6f;

        // --- Refonte du secours (retours de vol 10/12, § 3) : lancer, apparition, voile principale qui se dégonfle ---
        /// <summary>Lancer (s) : la poignée est tirée, le sac part ; la coupole n'est pas encore visible. Retour visuel et sonore
        /// immédiat au lancement, avant le gonflage.</summary>
        public const float ThrowS = 0.8f;
        /// <summary>Durée (s) pendant laquelle la voile principale se dégonfle puis se détache : elle perd sa forme, retombe
        /// derrière le pilote et n'est plus dessinée au-delà.</summary>
        public const float MainDeflateS = 2.5f;
        /// <summary>Durée (s) pendant laquelle le pilote se redresse sous le secours (de son assiette à l'ouverture à la verticale).</summary>
        public const float UprightS = 1.5f;
        /// <summary>Hauteur (m) du centre du bord de la coupole au-dessus du repère pilote, une fois gonflée (longueur des suspentes).</summary>
        public const float DomeLiftM = 4.6f;
        /// <summary>Hauteur de la coupole à l'apparition (m) : le sac vient de s'ouvrir juste au-dessus des épaules.</summary>
        public const float DomeLiftStartM = 1.2f;
        /// <summary>Oscillation du pilote sous le secours : période (s), amortissement (s) et amplitude de base (rad).</summary>
        public const float SwayPeriodS = 2.8f;
        public const float SwayTauS = 4f;
        public const float SwayBaseRad = 0.10f;
        /// <summary>Contrôle directionnel limité : taux de virage maximal (rad/s) et avancée (m/s) sous secours.</summary>
        public const float MaxYawRateRadS = 0.35f;
        public const float SteerGlideMs = 0.8f;

        /// <summary>Étapes de l'ouverture : sac lancé (coupole pas encore visible), gonflage, descente stabilisée.</summary>
        public enum Stage { None, Throw, Inflating, Stable }

        public enum Phase { Stowed, Open, Landed }

        /// <summary>Secours porté dans la sellette (posé par l'hôte selon l'inventaire, GearLoadout.HasRescue).</summary>
        public bool Equipped;
        /// <summary>Rangé (prêt), ouvert (en descente), ou posé et à remballer.</summary>
        public Phase State { get; private set; } = Phase.Stowed;
        public bool Open => State == Phase.Open;
        /// <summary>Posé sous secours : le secours est à remballer avant de repartir.</summary>
        public bool Used => State == Phase.Landed;
        /// <summary>Temps depuis l'ouverture (s).</summary>
        public float OpenedS { get; private set; }
        /// <summary>Descente verticale courante (m/s, positive vers le bas).</summary>
        public float Vz { get; private set; }
        float _vz0;
        /// <summary>Dérive horizontale courante (m/s, x et z du monde).</summary>
        public Vector2 Drift { get; private set; }
        /// <summary>Vitesse verticale au posé (m/s, positive vers le bas).</summary>
        public float LandingVz { get; private set; }
        /// <summary>Cap sous secours (rad, 0 = nord, sens horaire) : celui du pilote à l'ouverture, puis les virages limités.</summary>
        public float HeadingRad { get; private set; }
        /// <summary>Taux de virage courant (rad/s), de la commande de direction (−1..1).</summary>
        public float YawRateRad { get; private set; }
        /// <summary>Amplitude initiale de l'oscillation (rad) : fixée à l'ouverture selon l'inclinaison du pilote.</summary>
        public float SwayAmpRad { get; private set; }

        /// <summary>Étape de l'ouverture selon le temps écoulé.</summary>
        public Stage OpenStage => State != Phase.Open ? Stage.None : OpenedS < ThrowS ? Stage.Throw : OpenedS < OpenPhaseS ? Stage.Inflating : Stage.Stable;
        /// <summary>Gonflage de la coupole (0 : sac, 1 : gonflée) : visible après le lancer.</summary>
        public float DomeInflation => State == Phase.Open ? DomeInflationAt(OpenedS) : State == Phase.Landed ? 1f : 0f;
        /// <summary>Dégonflage de la voile principale (0 : en vol, 1 : tombée et plus dessinée).</summary>
        public float MainDeflation => State == Phase.Open ? MainDeflationAt(OpenedS) : State == Phase.Landed ? 1f : 0f;
        /// <summary>Redressement du pilote sous le secours (0 : assiette d'ouverture, 1 : vertical).</summary>
        public float Upright => State == Phase.Open ? Smooth(OpenedS / UprightS) : 1f;
        /// <summary>Hauteur de la coupole au-dessus du pilote (m) à cet instant : elle monte de l'apparition aux suspentes tendues.</summary>
        public float DomeLiftNowM => DomeLiftStartM + (DomeLiftM - DomeLiftStartM) * DomeInflation;
        /// <summary>Oscillation courante (rad) : s'amortit après l'ouverture.</summary>
        public float SwayRad => SwayAt(SwayAmpRad, OpenedS);

        /// <summary>Crash sous secours : posé à au moins SafeTouchdownMs.</summary>
        public bool HardLanding => Used && LandingVz >= SafeTouchdownMs;

        /// <summary>Peut-on ouvrir le secours maintenant ? Porté, rangé, en vol (hors sol), assez haut.</summary>
        public bool CanDeploy(bool flying, float heightAboveGroundM)
            => Equipped && State == Phase.Stowed && flying && heightAboveGroundM >= MinDeployHeightM;

        /// <summary>Peut-on remballer le secours ? Seulement après un posé sous secours.</summary>
        public bool CanRepack => State == Phase.Landed;

        /// <summary>Ouvre le secours avec la descente et la dérive du moment.</summary>
        public void Deploy(float vz0, Vector2 drift0, float headingRad = 0f, float tiltRad = 0f)
        {
            State = Phase.Open;
            OpenedS = 0f;
            HeadingRad = headingRad;
            YawRateRad = 0f;
            SwayAmpRad = SwayBaseRad + Math.Min(0.35f, Math.Abs(tiltRad)) * 0.5f;
            _vz0 = Math.Max(0f, vz0);
            Vz = _vz0;
            Drift = drift0;
        }

        /// <summary>Un pas de la loi de descente : profil d'ouverture puis descente stabilisée, dérive relaxée vers le vent.</summary>
        public void Advance(float dt, Vector2 wind, float steer = 0f)
        {
            if (!(dt > 0f)) return;
            OpenedS += dt;
            Vz = DescentAt(_vz0, OpenedS);
            // Direction limitée : virage lent, et une petite avancée dans le cap une fois la coupole gonflée.
            YawRateRad = Math.Max(-1f, Math.Min(1f, steer)) * MaxYawRateRadS * DomeInflation;
            HeadingRad += YawRateRad * dt;
            var fwd = new Vector2(MathF.Sin(HeadingRad), -MathF.Cos(HeadingRad));
            float k = 1f - MathF.Exp(-dt / DriftTauS);
            Drift += (wind + fwd * (SteerGlideMs * DomeInflation) - Drift) * k;
        }

        /// <summary>Remise à zéro quel que soit l'état (départ, téléportation, « Recommencer » pendant l'ouverture) : le secours
        /// est de nouveau rangé. Avant, un secours resté ouvert ou posé survivait à la remise à zéro et bloquait la voile.</summary>
        public void Reset()
        {
            State = Phase.Stowed;
            OpenedS = 0f;
            Vz = 0f;
            Drift = Vector2.Zero;
            LandingVz = 0f;
            YawRateRad = 0f;
        }

        /// <summary>Gonflage de la coupole à t (s) après l'ouverture : 0 pendant le lancer, puis progression douce jusqu'à 1 en
        /// fin de phase d'ouverture. Pure, testée.</summary>
        public static float DomeInflationAt(float t)
            => t <= ThrowS ? 0f : Smooth((t - ThrowS) / (OpenPhaseS - ThrowS));

        /// <summary>Dégonflage de la voile principale à t (s) : 0 à l'ouverture, 1 après MainDeflateS. Pure, testée.</summary>
        public static float MainDeflationAt(float t) => Smooth(t / MainDeflateS);

        /// <summary>Oscillation (rad) à t (s) : amplitude amp0, période SwayPeriodS, amortie (constante SwayTauS). Pure, testée.</summary>
        public static float SwayAt(float amp0, float t)
            => amp0 * MathF.Exp(-Math.Max(0f, t) / SwayTauS) * MathF.Cos(2f * MathF.PI * Math.Max(0f, t) / SwayPeriodS);

        /// <summary>Posé sous secours à la vitesse verticale donnée (m/s, positive vers le bas).</summary>
        public void Land(float vz)
        {
            State = Phase.Landed;
            LandingVz = Math.Max(0f, vz);
            Vz = 0f;
            Drift = Vector2.Zero;
        }

        /// <summary>Remballé au sol : le secours est prêt à être ouvert à nouveau.</summary>
        public void Repack()
        {
            if (State != Phase.Landed) return;
            State = Phase.Stowed;
            LandingVz = 0f;
        }

        /// <summary>Descente sous secours à l'instant t (s) après l'ouverture, depuis la descente v0 (m/s, vers le bas).
        /// Phase d'ouverture (OpenPhaseS) : de v0 au pic OpenPeakMs à mi-phase (gonflage), puis du pic à DescentMs (la
        /// voile prend sa forme), progression en « smoothstep » pour éviter une cassure. Au-delà, DescentMs. Pure, testée.</summary>
        public static float DescentAt(float v0, float t)
        {
            if (!(t > 0f)) return v0;
            if (t >= OpenPhaseS) return DescentMs;
            float u = t / OpenPhaseS;
            if (u < 0.5f) return v0 + (OpenPeakMs - v0) * Smooth(u * 2f);
            return OpenPeakMs + (DescentMs - OpenPeakMs) * Smooth((u - 0.5f) * 2f);
        }

        static float Smooth(float x)
        {
            if (x <= 0f) return 0f;
            if (x >= 1f) return 1f;
            return x * x * (3f - 2f * x);
        }
    }
}
