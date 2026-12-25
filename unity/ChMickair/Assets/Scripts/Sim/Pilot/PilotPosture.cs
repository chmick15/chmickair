using System;

// Chantier 10 (FPV, corps adapté à la sellette) : choix PUR de la posture du corps du pilote et réglages de la caméra
// 1re personne qui en découlent. Aucune dépendance à Unity ; lecture seule de la simulation (PilotPhaseNow, Acro, AcroDetect).
//   Debout    : au sol (prêt, marche, course, gonflage, relevé) ; jamais en l'air.
//   Assis     : dans la sellette, en vol normal (y compris secours, arbre).
//   Approche  : redressé, jambes sorties, juste avant le posé (Paraglider.ApproachPosture) : seule posture « debout » en l'air.
//   Dorsal    : figures acro (looping, SAT, infinity...) quand le dos du pilote passe vers le haut / la voile passe sous ou à côté.
//   Couché    : après une chute (Down), le relevé (Recovering) repasse par Debout.
namespace ChMickair.Sim
{
    public enum BodyPosture { Standing, Seated, Approach, Supine, Lying }

    public static class PilotPosture
    {
        /// <summary>Composante verticale du haut du pilote (−1 = tête en bas, 1 = tête en haut) sous laquelle le corps est « sur le dos »
        /// pendant une figure (le dos regarde plutôt le haut que le côté).</summary>
        public const float SupineUpDot = 0.25f;
        /// <summary>Tête en bas franche : dorsal même si aucune figure n'est détectée (culbute non reconnue).</summary>
        public const float InvertedUpDot = -0.35f;

        /// <summary>Posture selon la machine à états du pilote (chantier 7) et l'acro (chantier 9).</summary>
        /// <param name="approach">Paraglider.ApproachPosture : approche finale, pilote redressé jambes sorties.</param>
        /// <param name="acroActive">pg.Acro.Active ou pg.AcroDetect.TumbleActive.</param>
        /// <param name="pilotUpDot">Dot(haut du pilote, verticale monde).</param>
        public static BodyPosture Choose(Paraglider.PilotPhase phase, bool approach, bool acroActive, float pilotUpDot)
        {
            switch (phase)
            {
                case Paraglider.PilotPhase.Down: return BodyPosture.Lying;
                case Paraglider.PilotPhase.Recovering: return BodyPosture.Standing;
                case Paraglider.PilotPhase.Ready: return BodyPosture.Standing;
                default:   // Airborne
                    if ((acroActive && pilotUpDot < SupineUpDot) || pilotUpDot < InvertedUpDot) return BodyPosture.Supine;
                    return approach ? BodyPosture.Approach : BodyPosture.Seated;
            }
        }

        /// <summary>Lecture directe de la simulation (lecture seule).</summary>
        public static BodyPosture Of(Paraglider pg, float pilotUpDot)
        {
            bool acro = (pg.Acro != null && pg.Acro.Active) || (pg.AcroDetect != null && pg.AcroDetect.TumbleActive);
            return Choose(pg.PilotPhaseNow, pg.ApproachPosture, acro, pilotUpDot);
        }

        /// <summary>Réglages de la caméra 1re personne par posture.</summary>
        public struct EyeRig
        {
            public float OffsetX, OffsetY, OffsetZ;   // recul / hauteur par rapport à l'œil (m, repère de la tête)
            public float TiltDownDeg;                 // inclinaison vers le bas (°, négatif = vers le haut)
        }

        /// <summary>Assis (24/12/2026, vue pilote réaliste) : la caméra est aux yeux du modèle, à 14 cm en retrait seulement (avant : 26 cm derrière et 14 cm au-dessus : on regardait
        /// par-dessus un corps sans tête). Poings, avant-bras, vario et élévateurs dans le cadre (banc FpvCaptures).</summary>
        public static readonly EyeRig SeatedRig = new EyeRig { OffsetX = 0f, OffsetY = 0f, OffsetZ = -0.14f, TiltDownDeg = 18f };
        /// <summary>Champ de vision horizontal par défaut de la vue pilote (°).</summary>
        public const float DefaultFovDeg = 100f;
        /// <summary>Approche, redressé : un peu plus en retrait, regard vers le terrain ; mains et élévateurs dans le cadre.</summary>
        public static readonly EyeRig ApproachRig = new EyeRig { OffsetX = 0f, OffsetY = 0.02f, OffsetZ = -0.02f, TiltDownDeg = 15f };
        /// <summary>Debout / relevé : même cadrage que l'approche (le regard est piloté ailleurs au sol).</summary>
        public static readonly EyeRig StandingRig = ApproachRig;
        /// <summary>Dorsal (figures) : la tête cherche la voile : cadre relevé, un peu moins de recul.</summary>
        public static readonly EyeRig SupineRig = new EyeRig { OffsetX = 0f, OffsetY = 0f, OffsetZ = -0.11f, TiltDownDeg = 8f };

        public static EyeRig RigFor(BodyPosture p) => p == BodyPosture.Supine ? SupineRig : p == BodyPosture.Approach ? ApproachRig : p == BodyPosture.Seated ? SeatedRig : StandingRig;

        /// <summary>Rapprochement borné de « cur » vers « target » : au plus « ratePerS » par seconde (lissage anti mal de mer :
        /// le cadrage ne saute jamais lors d'un changement de posture).</summary>
        public static float Approach(float cur, float target, float ratePerS, float dt)
        {
            float step = Math.Max(0f, ratePerS) * Math.Max(0f, dt);
            float d = target - cur;
            if (Math.Abs(d) <= step) return target;
            return cur + Math.Sign(d) * step;
        }

        /// <summary>Part de regard vers les mains quand les freins sont tirés (°, au plus) : la tête suit un peu les poings qui
        /// descendent, sans quoi un frein à 30 % sortait du cadre.</summary>
        public const float BrakeLookMaxDeg = 10f;
        public static float BrakeLookDeg(float brakeLeft01, float brakeRight01)
            => BrakeLookMaxDeg * Math.Clamp(Math.Max(brakeLeft01, brakeRight01), 0f, 1f);   // la main qui freine le plus reste dans le cadre

        /// <summary>Réflexe de la tête : quand la sellette pique ou cabre de « pitchDeg » (° sur l'horizon, + = vers le haut), le regard en rattrape une bonne part, et
        /// l'horizon reste à sa place. Au-delà de 20°, le réflexe s'efface en douceur ; à 80° (figures) il est nul : l'image tourne avec le corps.</summary>
        public const float HeadPitchHold = 0.7f;
        public static float HeadPitchDeg(float pitchDeg)
        {
            float a = Math.Abs(pitchDeg);
            float u = Math.Clamp((a - 20f) / 60f, 0f, 1f);
            float k = 1f - u * u * (3f - 2f * u);   // fondu sans cassure
            return pitchDeg * HeadPitchHold * k;   // à ajouter vers le bas (°)
        }

        /// <summary>Hauteur (m) de la main sous sa position « bras hauts » pour une fraction de frein 0..1 (course totale = travelCm).</summary>
        public static float HandDropM(float brake01, float travelCm) => Math.Clamp(brake01, 0f, 1f) * Math.Max(0f, travelCm) * 0.01f;

        /// <summary>Distance minimale (m) entre l'œil et la capsule du buste/cocon : l'œil doit rester au-dessus du cocon d'au moins ce seuil.</summary>
        public const float MinEyeAboveCocoonM = 0.15f;
    }
}
