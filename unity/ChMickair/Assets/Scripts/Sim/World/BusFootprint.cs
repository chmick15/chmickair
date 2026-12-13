using System;
using System.Numerics;

// Empreinte de la caisse du bus magique (v33) : le marcheur est un point pour le décor, la caisse non. Pur (aucun objet
// Unity) : testé dans sim-tests-world (MagicBusFootprintTests), utilisé par HikeFlyGame.
namespace ChMickair.Sim
{
    public static class BusFootprint
    {
        /// <summary>Collision de la caisse (v33) : le marcheur est un point, le bus non. On balaie aussi les quatre coins de la
        /// caisse (avant, arrière, de part et d'autre) et le bus avance jusqu'au premier qui touche un obstacle.</summary>
        public static Vector2 Move(Walker w, Vector2 from, Vector2 to, Vector2 fwd)
        {
            var d = to - from;
            float len2 = d.LengthSquared();
            if (len2 < 1e-10f) return w.Collide(from, to);
            // Pas minuscule (moins de 2 cm) : un balayage si court ne décide rien ; la caisse avance si l'arrivée est libre.
            if (len2 < 4e-4f && !Overlaps(w, to, fwd)) return to;
            var right = new Vector2(-fwd.Y, fwd.X);   // droite du cap (même convention que MagicBus.Drive)
            float best = 1f;
            foreach (var (al, ac) in Samples)
            {
                var o = fwd * al + right * ac;
                var reached = w.Collide(from + o, to + o) - o;
                float frac = Math.Clamp(Vector2.Dot(reached - from, d) / len2, 0f, 1f);
                best = Math.Min(best, frac);
            }
            return from + d * best;
        }

        /// <summary>v33 : un bus posé en `p` au cap `heading` tient sans toucher le décor (arbres, abri, bancs) : la place est
        /// libre pour toute la caisse, pas seulement pour le centre.</summary>
        /// <summary>Points de la caisse testés contre le décor (avant, milieu, arrière ; gauche, centre, droite), en m : (avant, côté).
        /// Demi-longueur 2,3 m, demi-largeur 0,85 m ; le centre seul ne voit pas un obstacle droit devant la caisse.</summary>
        public static readonly (float along, float across)[] Samples =
        {
            (2.3f, -0.85f), (2.3f, 0f), (2.3f, 0.85f),
            (0.8f, -0.85f), (0.8f, 0f), (0.8f, 0.85f),
            (-0.8f, -0.85f), (-0.8f, 0f), (-0.8f, 0.85f),
            (-2.3f, -0.85f), (-2.3f, 0f), (-2.3f, 0.85f),
        };

        public static bool Fits(Walker w, Vector2 p, float heading)
        {
            var fwd = new Vector2(MathF.Sin(heading), -MathF.Cos(heading));
            // Dégagement de 30 cm autour de la caisse (et à 0,8 m devant et derrière) : le bus peut partir sans toucher.
            const float margin = 0.3f;
            return w.CanStandAt(p) && !Overlaps(w, p, fwd, margin)
                && !Overlaps(w, p - fwd * 0.8f, fwd, margin)
                && !Overlaps(w, p + fwd * 0.3f, fwd) && !Overlaps(w, p + fwd * 1f, fwd);   // devant : le premier pas est libre
        }

        /// <summary>Vrai si la caisse (centre et quatre coins, au cap `fwd`) chevauche un obstacle.</summary>
        public static bool Overlaps(Walker w, Vector2 c, Vector2 fwd, float margin = 0f)
        {
            var right = new Vector2(-fwd.Y, fwd.X);
            foreach (var (al, ac) in Samples)
            {
                var p = c + fwd * (al + Math.Sign(al) * margin) + right * (ac + Math.Sign(ac) * margin);
                if ((w.Collide(p, p) - p).LengthSquared() > 1e-8f) return true;
            }
            return false;
        }
    }
}
