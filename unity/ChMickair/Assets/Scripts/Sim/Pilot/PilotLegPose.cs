using System;

// Jambes du pilote assis en vol (repère de la sellette, à partir du bassin : x = côté, y = haut, z = avant), PUR et testable.
// Proposition v10-v14 : jambes pendantes vivantes, chevilles légèrement croisées au repos, croisement de la jambe intérieure
// en virage appuyé. Les formules sont ancrées sur le pied extérieur pour garantir le passage AU-DESSUS de l'autre botte
// (audit de la proposition : 6 480 cas, 0 collision ; ré-audité ici par les tests, capsules coniques).
namespace ChMickair.Sim
{
    public static class PilotLegPose
    {
        static float Ramp(float a, float b, float x)
        {
            float t = Math.Min(1f, Math.Max(0f, (x - a) / (b - a)));
            return t * t * (3f - 2f * t);
        }

        static float RestCross(float dissym, float sb) => (1f - Ramp(0.05f, 0.25f, Math.Abs(dissym))) * (1f - Ramp(0.2f, 0.5f, sb));

        /// <summary>Cible de la cheville (repère sellette, depuis le bassin). dissym = frein droit − frein gauche (−1..1) ; ws = roulis
        /// (−1..1) ; sb = accélérateur (0..1) ; poseTime = horloge des micro-mouvements (s) ; relax = 1 en vol libre, 0 dans un carénage
        /// (cocon, sellette de course) : position d'origine, ni balancement ni croisement. <paramref name="crois"/> = poids de
        /// croisement (le pied pend davantage).</summary>
        public static void Ankle(int side, float ws, float sb, float dissym, float poseTime, float relax,
                                 out float x, out float y, out float z, out float crois)
        {
            Rest(side, ws, sb, dissym, poseTime, relax, out x, out y, out z);
            crois = 0f;
            if (relax <= 0f) return;
            float wR = RestCross(dissym, sb) * relax;
            if (wR > 0f) crois = 0.3f * wR;
            // Virage appuyé : la jambe intérieure croise par-dessus l'autre ; cible ancrée sur le pied extérieur réel.
            float wC = Ramp(0.10f, 0.55f, Math.Abs(dissym)) * (1f - Ramp(0.3f, 0.7f, sb)) * relax;
            if (wC > 0f && -Math.Sign(dissym) * side > 0)
            {
                Rest(-side, ws, sb, dissym, poseTime, relax, out float ox, out float oy, out float oz);
                float incline = Math.Sign(dissym) * (0.02f + 0.03f * Math.Abs(dissym)) * (1f - 0.55f * Math.Abs(ws));
                x += (ox + side * 0.18f + incline - x) * wC;
                y += (oy + 0.28f - y) * wC;
                z += (oz + 0.30f - z) * wC;
                crois = wC;
            }
        }

        static void Rest(int side, float ws, float sb, float dissym, float poseTime, float relax, out float x, out float y, out float z)
        {
            x = Lerp(side * 0.12f + ws * 0.10f, side * 0.088f + ws * 0.06f, sb);
            y = Lerp(-0.45f, -0.27f, sb);
            z = Lerp(0.46f, 0.83f, sb);
            if (relax <= 0f) return;
            // Jambes pendantes vivantes : balancement lent désynchronisé gauche/droite.
            z += relax * 0.03f * (float)Math.Sin(poseTime * 1.25f + side * 1.7f);
            y += relax * 0.012f * (float)Math.Sin(poseTime * 1.7f + side * 2.3f);
            // Détente en vol droit : chevilles légèrement croisées, l'une posée au-dessus de l'autre (écart 0,15 à 0,234 m).
            float wR = RestCross(dissym, sb) * relax;
            if (wR > 0f)
            {
                x += (side * (0.075f + 0.042f * Math.Abs(ws)) - x) * wR;
                z += (side > 0 ? 0.09f : -0.025f) * wR;
                y += (side > 0 ? 0.028f : 0f) * wR;
            }
        }

        static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }
}
