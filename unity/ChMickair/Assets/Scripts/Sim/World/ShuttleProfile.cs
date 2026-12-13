using System;
using System.Collections.Generic;
using System.Numerics;

// Profil de vitesse d'un trajet de minibus (v23) : pur (aucun objet Unity), calculé une fois au départ sur le tracé.
// Le minibus roule comme un véhicule : il démarre et freine progressivement (rampe de 1,8 m/s²), tourne en
// ralentissant (accélération latérale limitée), ralentit dans les fortes montées et descentes, et s'arrête en douceur
// au bout du tracé. La vitesse visée à chaque point est la plus haute compatible avec ces limites (passe avant
// accélérant, passe arrière freinant) : le véhicule peut la suivre sans jamais dépasser une rampe.
namespace ChMickair.Sim
{
    public sealed class ShuttleProfile
    {
        /// <summary>Vitesse de croisière (m/s) : 14 m/s = 50 km/h, en ligne droite et sur le plat.</summary>
        public const float Cruise = 14f;
        /// <summary>Accélération et freinage progressifs (m/s²).</summary>
        public const float Accel = 1.8f, Brake = 1.8f;
        /// <summary>Accélération latérale admise en virage (m/s²) : v² / R ≤ MaxLateral.</summary>
        public const float MaxLateral = 2f;
        /// <summary>Plus petite vitesse imposée par un virage (m/s) : un demi-tour au bout d'un tronçon court ne fait pas
        /// ramper le minibus. Le rayon est mesuré sur au moins <see cref="MinRadiusLegM"/> m de tronçon.</summary>
        public const float MinTurnSpeed = 2.5f, MinRadiusLegM = 4f;
        /// <summary>Vitesse minimale de suivi (m/s) : le minibus avance toujours jusqu'au bout du tracé (la fin du profil,
        /// presque nulle, ne doit pas s'arrêter à quelques centimètres de l'arrêt).</summary>
        public const float CreepMs = 0.3f;
        /// <summary>Pas maximal (m) entre deux points du profil : la vitesse est interpolée entre ces points, donc un long tronçon
        /// (départ, croisière, arrêt) est échantillonné. Les points du tracé restent des points du profil (virages).</summary>
        public const float SampleM = 1f;
        /// <summary>Tronçons plus courts que cette longueur (m) : sans direction, ils ne donnent ni pente ni virage.</summary>
        const float DegenerateM = 0.05f;

        readonly float[] _s;   // distance cumulée (m) de chaque point du tracé
        readonly float[] _v;   // vitesse visée (m/s) à chaque point
        readonly float[] _t;   // temps cumulé (s) à chaque point

        ShuttleProfile(float[] s, float[] v, float[] t)
        {
            _s = s;
            _v = v;
            _t = t;
        }

        /// <summary>Longueur du tracé (m).</summary>
        public float Length => _s[_s.Length - 1];
        /// <summary>Durée du trajet à vitesse réelle (s), du premier au dernier point.</summary>
        public float Duration => _t[_t.Length - 1];

        /// <summary>Calcule le profil d'un tracé (x, z) : points successifs, départ et arrivée à l'arrêt.
        /// `heightAt` donne le relief (pentes). Tous les points sont gardés : la longueur du profil est celle du tracé
        /// réellement parcouru (le véhicule avance le long des mêmes points).</summary>
        public static ShuttleProfile Build(IList<Vector2> pts, Func<float, float, float> heightAt, float cruise = Cruise)
        {
            if (pts.Count < 2) return new ShuttleProfile(new float[1], new float[1], new float[1]);
            var p = new List<Vector2>();
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                p.Add(pts[i]);
                int parts = (int)MathF.Ceiling(Vector2.Distance(pts[i], pts[i + 1]) / SampleM);
                for (int j = 1; j < parts; j++) p.Add(Vector2.Lerp(pts[i], pts[i + 1], j / (float)parts));
            }
            p.Add(pts[pts.Count - 1]);
            int n = p.Count;

            var d = new float[n - 1];
            for (int i = 0; i < n - 1; i++) d[i] = Vector2.Distance(p[i], p[i + 1]);

            // Vitesse maximale de chaque point : croisière, puis pente (dans le sens de la marche) et virage.
            var cap = new float[n];
            var slope = new float[n - 1];
            for (int i = 0; i < n - 1; i++)
            {
                float h0 = heightAt(p[i].X, p[i].Y), h1 = heightAt(p[i + 1].X, p[i + 1].Y);
                slope[i] = d[i] >= 1f ? (h1 - h0) / d[i] : 0f;
            }
            for (int i = 0; i < n; i++)
            {
                float c = cruise;
                if (i > 0) c = MathF.Min(c, cruise * SlopeFactor(slope[i - 1]));
                if (i < n - 1) c = MathF.Min(c, cruise * SlopeFactor(slope[i]));
                if (i > 0 && i < n - 1 && d[i - 1] > DegenerateM && d[i] > DegenerateM)
                {
                    // Rayon du virage au point i : angle entre les deux tronçons, sur leur longueur moyenne.
                    var a = Vector2.Normalize(p[i] - p[i - 1]);
                    var b = Vector2.Normalize(p[i + 1] - p[i]);
                    float turn = MathF.Acos(Math.Clamp(Vector2.Dot(a, b), -1f, 1f));
                    if (turn > 1e-3f)
                    {
                        float radius = MathF.Max(0.5f * (d[i - 1] + d[i]), MinRadiusLegM) / turn;
                        c = MathF.Min(c, MathF.Max(MinTurnSpeed, MathF.Sqrt(MaxLateral * radius)));
                    }
                }
                cap[i] = c;
            }
            cap[0] = 0f;            // départ de l'arrêt
            cap[n - 1] = 0f;        // arrivée à l'arrêt

            // Passe avant : on ne peut pas aller plus vite que la rampe d'accélération depuis le départ.
            var v = (float[])cap.Clone();
            for (int i = 0; i < n - 1; i++) v[i + 1] = MathF.Min(v[i + 1], MathF.Sqrt(v[i] * v[i] + 2f * Accel * d[i]));
            // Passe arrière : il faut freiner assez tôt pour s'arrêter au bout (ou pour passer le virage suivant).
            for (int i = n - 2; i >= 0; i--) v[i] = MathF.Min(v[i], MathF.Sqrt(v[i + 1] * v[i + 1] + 2f * Brake * d[i]));

            var s = new float[n];
            var t = new float[n];
            for (int i = 0; i < n - 1; i++)
            {
                s[i + 1] = s[i] + d[i];
                t[i + 1] = t[i] + 2f * d[i] / MathF.Max(v[i] + v[i + 1], 1e-3f);   // accélération constante sur le tronçon
            }
            return new ShuttleProfile(s, v, t);
        }

        /// <summary>Facteur de vitesse selon la pente dans le sens de la marche (1 sur le plat, 0,4 au minimum) :
        /// montée (1,6 × la pente), descente raide (0,8 × la pente).</summary>
        public static float SlopeFactor(float slope)
            => Math.Clamp(1f - 1.6f * MathF.Max(0f, slope) - 0.8f * MathF.Max(0f, -slope), 0.4f, 1f);

        /// <summary>Vitesse visée (m/s) à `s` mètres du départ du tracé (interpolée entre les points ; zéro au-delà).</summary>
        public float SpeedAt(float s)
        {
            if (s <= 0f) return _v[0];
            if (s >= Length) return _v[_v.Length - 1];
            int i = Segment(s);
            float f = (s - _s[i]) / MathF.Max(_s[i + 1] - _s[i], 1e-6f);
            return _v[i] + (_v[i + 1] - _v[i]) * f;
        }

        /// <summary>Distance (m) parcourue au bout de `t` secondes de trajet (inverse de la durée, interpolée entre les points).</summary>
        public float DistanceAt(float t)
        {
            if (_t.Length < 2 || t >= Duration) return Length;
            if (t <= 0f) return 0f;
            int lo = 0, hi = _t.Length - 2;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (_t[mid] <= t) lo = mid;
                else hi = mid - 1;
            }
            float dt = _t[lo + 1] - _t[lo];
            float f = dt > 1e-6f ? (t - _t[lo]) / dt : 0f;
            return _s[lo] + (_s[lo + 1] - _s[lo]) * f;
        }

        /// <summary>Temps (s) restant pour aller de `s` jusqu'au bout du tracé, à vitesse réelle.</summary>
        public float TimeRemaining(float s)
        {
            if (s >= Length) return 0f;
            if (s <= 0f) return Duration;
            int i = Segment(s);
            float u = s - _s[i];
            float vs = SpeedAt(s);
            float partial = u / MathF.Max(0.5f * (_v[i] + vs), 1e-3f);
            return MathF.Max(0f, Duration - _t[i] - partial);
        }

        /// <summary>Indice du tronçon contenant `s` (0 ≤ s &lt; Length).</summary>
        int Segment(float s)
        {
            int lo = 0, hi = _s.Length - 2;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (_s[mid] <= s) lo = mid;
                else hi = mid - 1;
            }
            return lo;
        }
    }
}
