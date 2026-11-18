using UnityEngine;

// Pièces communes aux bâtiments : fenêtres à volets, portes, garde-corps à
// balustres découpés (typiques des chalets savoyards).
// Toutes les pièces sont posées sur la face extérieure d'un mur : `c` est un
// point du plan du mur, `n` sa normale sortante (repère du maillage).
// LOD : 0 = tout le détail, 1 = sans petits bois ni barres de volet,
// 2 = vitre et volets réduits à des plaques.
namespace ChMickair.Game.Buildings
{
    public static class BuildingParts
    {
        static Vector3 RightOf(Vector3 n) => Vector3.Cross(n, Vector3.up).normalized;

        /// <summary>Fenêtre de largeur w, hauteur h, centrée en c (plan du mur). shutter : matériau des volets
        /// (null = sans volets). frame : encadrement.</summary>
        public static void Window(BMesh b, Vector3 c, Vector3 n, float w, float h, BMat? shutter, BMat frame, int lod, bool sill = true)
        {
            var r = RightOf(n);
            var up = Vector3.up;
            float fw = 0.09f;                 // largeur de l'encadrement
            // Vitre (très légèrement en avant du mur).
            var g = c + n * 0.012f;
            b.Quad(g - r * w * 0.5f - up * h * 0.5f, g + r * w * 0.5f - up * h * 0.5f,
                   g + r * w * 0.5f + up * h * 0.5f, g - r * w * 0.5f + up * h * 0.5f, n, BMat.Glass);
            if (lod <= 1)
            {
                float d = 0.07f;
                var o = c + n * d * 0.5f;
                var q = Quaternion.LookRotation(n, up);
                b.Box(o + up * (h * 0.5f + fw * 0.5f), new Vector3(w * 0.5f + fw, fw * 0.5f, d * 0.5f), frame, q);
                b.Box(o - up * (h * 0.5f + fw * 0.5f), new Vector3(w * 0.5f + fw, fw * 0.5f, d * 0.5f), frame, q);
                b.Box(o + r * (w * 0.5f + fw * 0.5f), new Vector3(fw * 0.5f, h * 0.5f, d * 0.5f), frame, q);
                b.Box(o - r * (w * 0.5f + fw * 0.5f), new Vector3(fw * 0.5f, h * 0.5f, d * 0.5f), frame, q);
                if (lod == 0)
                {
                    // Petits bois : un montant central et une traverse aux 2/3.
                    var m = c + n * 0.03f;
                    b.Box(m, new Vector3(0.025f, h * 0.5f, 0.02f), frame, q);
                    b.Box(m + up * (h * 0.17f), new Vector3(w * 0.5f, 0.022f, 0.02f), frame, q);
                }
                if (sill)
                    b.Box(c + n * 0.08f - up * (h * 0.5f + fw + 0.03f), new Vector3(w * 0.5f + fw + 0.05f, 0.03f, 0.08f), BMat.Beam, q);
            }
            if (shutter.HasValue)
            {
                float lw = w * 0.5f + 0.04f, lh = h + 0.08f, t = 0.035f;
                var q = Quaternion.LookRotation(n, up);
                foreach (float s in new[] { -1f, 1f })
                {
                    var sc = c + r * s * (w * 0.5f + fw + lw * 0.5f + 0.02f) + n * (t * 0.5f + 0.015f);
                    if (lod <= 1)
                        b.Box(sc, new Vector3(lw * 0.5f, lh * 0.5f, t * 0.5f), shutter.Value, q);
                    else
                    {
                        var f = sc + n * t * 0.5f;
                        b.Quad(f - r * lw * 0.5f - up * lh * 0.5f, f + r * lw * 0.5f - up * lh * 0.5f,
                               f + r * lw * 0.5f + up * lh * 0.5f, f - r * lw * 0.5f + up * lh * 0.5f, n, shutter.Value);
                    }
                    if (lod == 0)
                        foreach (float y in new[] { -0.32f, 0.32f })
                            b.Box(sc + n * (t * 0.5f + 0.01f) + up * (lh * y), new Vector3(lw * 0.5f - 0.02f, 0.035f, 0.01f), shutter.Value, q);
                }
            }
        }

        /// <summary>Porte de largeur w, hauteur h, bas au milieu en c (plan du mur). glazed : porte-fenêtre.</summary>
        public static void Door(BMesh b, Vector3 c, Vector3 n, float w, float h, BMat leaf, BMat frame, int lod, bool glazed = false)
        {
            var r = RightOf(n);
            var up = Vector3.up;
            var q = Quaternion.LookRotation(n, up);
            float fw = 0.1f;
            var mid = c + up * h * 0.5f;
            if (glazed)
            {
                b.Box(mid - up * h * 0.32f + n * 0.02f, new Vector3(w * 0.5f, h * 0.18f, 0.02f), leaf, q);
                var g = mid + up * h * 0.18f + n * 0.012f;
                float gh = h * 0.62f;
                b.Quad(g - r * w * 0.5f - up * gh * 0.5f, g + r * w * 0.5f - up * gh * 0.5f,
                       g + r * w * 0.5f + up * gh * 0.5f, g - r * w * 0.5f + up * gh * 0.5f, n, BMat.Glass);
                if (lod == 0) b.Box(g + n * 0.02f, new Vector3(0.03f, gh * 0.5f, 0.02f), frame, q);
            }
            else
            {
                // Vantail en planches verticales, légèrement en retrait de l'encadrement.
                b.Box(mid + n * 0.02f, new Vector3(w * 0.5f, h * 0.5f, 0.02f), leaf, q, Vector3.up);
                if (lod == 0)
                    b.Box(c + up * 1.0f + n * 0.05f + r * (w * 0.35f), new Vector3(0.02f, 0.06f, 0.02f), BMat.Dark, q);
            }
            if (lod <= 1)
            {
                float d = 0.08f;
                var o = c + n * d * 0.5f;
                b.Box(o + up * (h + fw * 0.5f), new Vector3(w * 0.5f + fw, fw * 0.5f, d * 0.5f), frame, q);
                b.Box(o + r * (w * 0.5f + fw * 0.5f) + up * h * 0.5f, new Vector3(fw * 0.5f, h * 0.5f, d * 0.5f), frame, q);
                b.Box(o - r * (w * 0.5f + fw * 0.5f) + up * h * 0.5f, new Vector3(fw * 0.5f, h * 0.5f, d * 0.5f), frame, q);
            }
        }

        /// <summary>Garde-corps de a à b (bas des balustres), hauteur h, normale extérieure n :
        /// balustres découpés (LOD 0) ou panneau de planches (LOD 1+), main courante.</summary>
        public static void Railing(BMesh b, Vector3 a, Vector3 bEnd, Vector3 n, float h, int lod, BMat wood = BMat.Beam)
        {
            var along = bEnd - a;
            float len = along.magnitude;
            var r = along / len;
            var up = Vector3.up;
            if (lod == 0)
            {
                // Balustre : planche de 15 cm à la taille fine, découpée (contour convexe à 6 côtés).
                var outline = new[]
                {
                    new Vector2(-0.045f, 0f), new Vector2(0.045f, 0f), new Vector2(0.075f, h * 0.5f),
                    new Vector2(0.045f, h - 0.1f), new Vector2(-0.045f, h - 0.1f), new Vector2(-0.075f, h * 0.5f),
                };
                const float pitch = 0.175f;
                int count = Mathf.Max(1, Mathf.FloorToInt((len - 0.1f) / pitch));
                float start = (len - (count - 1) * pitch) * 0.5f;
                for (int i = 0; i < count; i++)
                    b.Extrude(outline, a + r * (start + i * pitch) - n * 0.015f + up * 0.06f, r, up, n, 0.03f, wood, up);
                b.Beam(a + up * 0.03f, bEnd + up * 0.03f, 0.08f, 0.06f, wood);
            }
            else
            {
                b.Box((a + bEnd) * 0.5f + up * (h * 0.5f), new Vector3(len * 0.5f, h * 0.5f - 0.05f, 0.02f), BMat.WoodV,
                      Quaternion.LookRotation(n, up), up);
            }
            // Main courante.
            b.Beam(a + up * (h - 0.04f), bEnd + up * (h - 0.04f), 0.12f, 0.09f, wood);
        }
    }
}
