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

        /// <summary>Crash sous secours : posé à au moins SafeTouchdownMs.</summary>
        public bool HardLanding => Used && LandingVz >= SafeTouchdownMs;

        /// <summary>Peut-on ouvrir le secours maintenant ? Porté, rangé, en vol (hors sol), assez haut.</summary>
        public bool CanDeploy(bool flying, float heightAboveGroundM)
            => Equipped && State == Phase.Stowed && flying && heightAboveGroundM >= MinDeployHeightM;

        /// <summary>Peut-on remballer le secours ? Seulement après un posé sous secours.</summary>
        public bool CanRepack => State == Phase.Landed;

        /// <summary>Ouvre le secours avec la descente et la dérive du moment.</summary>
        public void Deploy(float vz0, Vector2 drift0)
        {
            State = Phase.Open;
            OpenedS = 0f;
            _vz0 = Math.Max(0f, vz0);
            Vz = _vz0;
            Drift = drift0;
        }

        /// <summary>Un pas de la loi de descente : profil d'ouverture puis descente stabilisée, dérive relaxée vers le vent.</summary>
        public void Advance(float dt, Vector2 wind)
        {
            if (!(dt > 0f)) return;
            OpenedS += dt;
            Vz = DescentAt(_vz0, OpenedS);
            float k = 1f - MathF.Exp(-dt / DriftTauS);
            Drift += (wind - Drift) * k;
        }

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
