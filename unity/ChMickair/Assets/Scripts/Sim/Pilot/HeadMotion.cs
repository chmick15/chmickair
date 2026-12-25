using System;
using System.Numerics;

// Sensations de la vue pilote (lot 2, 24/12/2026), PURES : la tête est une masse au bout d'un ressort amorti (le cou). Elle ne reçoit que ce que vit vraiment le
// pilote dans la simulation : ses changements de vitesse (virage, turbulence, choc du posé), les G, le virage et les rafales. Rien d'aléatoire, rien d'écrit dans la simulation.
//   - tassement sous les G et petit retard de la tête (ressort) ;
//   - menton qui descend un peu en virage serré ;
//   - regard qui anticipe le virage, quand le joueur ne tourne pas déjà la tête ;
//   - frémissement en air agité, proportionnel aux variations réelles du vent.
// « Intensité » 0 = image fixe (« Réduire les effets »).
namespace ChMickair.Sim
{
    public sealed class HeadMotion
    {
        /// <summary>Fréquence propre du cou (Hz) et amortissement : la tête revient en une demi-seconde environ, presque sans rebond.</summary>
        public const float NeckHz = 1.9f, NeckDamping = 0.62f;
        /// <summary>Part des changements de vitesse du corps que la tête ne suit pas tout de suite.</summary>
        public const float Follow = 0.5f;
        /// <summary>Bornes : déplacement de la tête (m), menton (°), regard dans le virage (°), frémissement (°).</summary>
        public const float MaxOffsetM = 0.055f, MaxNodDeg = 4.5f, MaxLeadDeg = 12f, MaxTrembleDeg = 0.35f;
        /// <summary>Au-delà (m/s en une image), ce n'est pas un choc mais une remise en place (téléportation, nouvelle manche).</summary>
        public const float TeleportMs = 9f;
        /// <summary>Choc le plus fort transmis à la tête en une image (m/s).</summary>
        public const float MaxShockMs = 2.2f;

        /// <summary>Déplacement de la tête (m) : x droite, y haut, z avant, repère de la vue sans le regard libre.</summary>
        public Vector3 Offset { get; private set; }
        /// <summary>Rotations de la tête (°) : tangage (+ = vers le bas), lacet (+ = vers la droite), roulis (+ = penché à gauche, sens d'Unity).</summary>
        public float PitchDeg { get; private set; }
        public float YawDeg { get; private set; }
        public float RollDeg { get; private set; }

        Vector3 _vel;
        float _nod, _lead, _gust;
        double _time;

        public void Reset()
        {
            Offset = _vel = Vector3.Zero;
            PitchDeg = YawDeg = RollDeg = 0f;
            _nod = _lead = _gust = 0f;
        }

        /// <param name="dt">Durée de l'image (s).</param>
        /// <param name="dv">Changement de vitesse du pilote depuis la dernière image (m/s), repère de la vue (x droite, y haut, z avant).</param>
        /// <param name="gLoad">Facteur de charge (1 = vol droit).</param>
        /// <param name="turnRateDeg">Vitesse de virage (°/s, + = à droite).</param>
        /// <param name="gustMs2">Variation du vent au pilote (m/s par seconde).</param>
        /// <param name="lookFree">1 : le joueur regarde devant lui ; 0 : il tourne déjà la tête (pas d'anticipation).</param>
        /// <param name="intensity">Réglage du joueur, 0 à 1.</param>
        public void Step(float dt, Vector3 dv, float gLoad, float turnRateDeg, float gustMs2, float lookFree, float intensity)
        {
            if (!(dt > 0f)) return;
            if (intensity <= 0f) { Reset(); return; }
            dt = Math.Min(dt, 0.1f);
            if (!(dv.Length() < TeleportMs)) dv = Vector3.Zero;   // remise en place : pas de choc, la tête finit son mouvement
            float hit = dv.Length();
            if (hit > MaxShockMs) dv *= MaxShockMs / hit;
            _time += dt;

            // Le corps change de vitesse, la tête reste un instant en arrière.
            _vel -= dv * Follow;
            int n = Math.Max(1, (int)Math.Ceiling(dt * 240f));
            float h = dt / n, w = 2f * MathF.PI * NeckHz;
            var p = Offset / intensity;
            for (int i = 0; i < n; i++)
            {
                _vel += (-w * w * p - 2f * NeckDamping * w * _vel) * h;
                p += _vel * h;
            }
            float len = p.Length();
            if (len > MaxOffsetM) { p *= MaxOffsetM / len; _vel *= 0.6f; }

            _nod += (Math.Clamp((gLoad - 1f) * 1.4f, -1.5f, MaxNodDeg) - _nod) * Ease(dt, 0.25f);
            _lead += (Math.Clamp(turnRateDeg * 0.25f, -MaxLeadDeg, MaxLeadDeg) * Math.Clamp(lookFree, 0f, 1f) - _lead) * Ease(dt, 0.55f);
            _gust += (Math.Clamp((gustMs2 - 0.8f) / 6f, 0f, 1f) - _gust) * Ease(dt, 0.18f);
            float tr = _gust * MaxTrembleDeg;
            float s1 = (float)Math.Sin(_time * 2.0 * Math.PI * 5.3), s2 = (float)Math.Sin(_time * 2.0 * Math.PI * 7.9 + 1.3), s3 = (float)Math.Sin(_time * 2.0 * Math.PI * 4.1 + 0.4);

            Offset = p * intensity;
            PitchDeg = (_nod + p.Z * 35f + tr * (0.6f * s1 + 0.4f * s2)) * intensity;
            YawDeg = (_lead + tr * 0.5f * s3) * intensity;
            RollDeg = (p.X * -30f + tr * 0.5f * s2) * intensity;
        }

        static float Ease(float dt, float tau) => 1f - MathF.Exp(-dt / tau);
    }
}
