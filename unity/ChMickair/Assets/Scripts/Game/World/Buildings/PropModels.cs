using UnityEngine;

// Petits objets de la vallée (procéduraux) : manche à air, croix de sommet,
// arrêt de navette (abri + panneau jaune), poteau indicateur jaune, balise
// rouge et blanche, fontaine de hameau.
//
// Explication
// -----------
// Chaque objet a son origine au sol, à l'endroit « Pos » de la simulation, et
// les cotes des formes de collision (WorldLayout) : le mât, le piquet, le pilier
// du panneau ou la vasque sont EXACTEMENT ces volumes. Les volets et les abris
// (sans collision dans la simulation) sont décoratifs, placés hors des sentiers.
// Repère : z du maillage = −z simulation (cf. Conv), donc « vers le sentier »
// = +z pour l'arrêt de navette.
namespace ChMickair.Game.Buildings
{
    public static class PropModels
    {
        /// <summary>Mât du manche à air : 6 m (collision : cylindre r = 0,07 m), anneau au sommet.
        /// La manche est un objet à part (WindsockSleeve) : elle s'oriente et se gonfle avec le vent (WindsockView).</summary>
        public static BMesh WindsockMast()
        {
            var b = new BMesh();
            b.Cylinder(new Vector3(0f, -0.2f, 0f), new Vector3(0f, 6f, 0f), 0.07f, 8, BMat.Steel);
            b.Cylinder(new Vector3(0f, 6.02f, 0f), new Vector3(0f, 6.1f, 0f), 0.11f, 8, BMat.Dark);
            return b;
        }

        /// <summary>Manche à air : cône tronqué (0,22 m à l'attache, 0,42 m à l'ouverture), 4 bandes alternées.
        /// Origine à l'attache, en haut du mât ; l'ouverture est dirigée vers +x (cap « sous le vent » à 0).</summary>
        public static BMesh WindsockSleeve()
        {
            var b = new BMesh();
            var a = Vector3.zero;
            var end = new Vector3(2.6f, -0.45f, 0f);
            const int bands = 4;
            for (int k = 0; k < bands; k++)
            {
                float t0 = k / (float)bands, t1 = (k + 1) / (float)bands;
                float r0 = Mathf.Lerp(0.22f, 0.42f, t0), r1 = Mathf.Lerp(0.22f, 0.42f, t1);
                b.Frustum(Vector3.Lerp(a, end, t0), Vector3.Lerp(a, end, t1), r0, r1, 8,
                          k % 2 == 0 ? BMat.Red : BMat.White, caps: false);
            }
            return b;
        }

        /// <summary>Croix de sommet en acier : deux montants (collision : y de −0,5 à 4 m) et une traverse à 3 m.</summary>
        public static BMesh SummitCross()
        {
            var b = new BMesh();
            b.BoxMinMax(new Vector3(-0.5f, -0.6f, -0.5f), new Vector3(0.5f, 0f, 0.5f), BMat.Concrete);
            b.BoxMinMax(new Vector3(-0.125f, -0.5f, -0.125f), new Vector3(0.125f, 4f, 0.125f), BMat.Steel);
            b.BoxMinMax(new Vector3(-1f, 2.875f, -0.125f), new Vector3(1f, 3.125f, 0.125f), BMat.Steel);
            b.BoxMinMax(new Vector3(-0.2f, 2.2f, -0.2f), new Vector3(0.2f, 2.9f, 0.2f), BMat.Steel);
            return b;
        }

        /// <summary>Arrêt de navette : poteau (collision cylindre), panneau jaune « NAVETTE » face à la sente,
        /// abri en bois derrière le poteau (hors sentier). Le poteau est à l'origine, « l'arrière » est −z.</summary>
        public static BMesh BusStop()
        {
            var b = new BMesh();
            // Poteau d'acier qui porte le panneau par-dessus (la collision, cylindre jusqu'à 2,6 m, reste celle de la simulation).
            b.Cylinder(new Vector3(0f, -0.2f, 0f), new Vector3(0f, 2.2f, 0f), 0.05f, 8, BMat.Steel);
            b.BoxMinMax(new Vector3(-0.08f, 2.12f, -0.08f), new Vector3(0.08f, 2.22f, 0.08f), BMat.Steel);
            // Panneau : collision = 0,9 m de large (z), 0,6 m de haut (y 2,2–2,8), 5 cm d'épaisseur (x).
            const float ht = 0.025f;
            b.BoxMinMax(new Vector3(-ht, 2.2f, -0.45f), new Vector3(ht, 2.8f, 0.45f), BMat.Yellow);
            // Faces avec le texte : +x (lecture vers +z) et −x (lecture vers −z).
            var pts = new[] { new Vector3(ht + 0.001f, 2.2f, -0.45f), new Vector3(ht + 0.001f, 2.2f, 0.45f),
                              new Vector3(ht + 0.001f, 2.8f, 0.45f), new Vector3(ht + 0.001f, 2.8f, -0.45f) };
            b.PolyUV(pts, new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) },
                     Vector3.right, BMat.Sign);
            var pts2 = new[] { new Vector3(-ht - 0.001f, 2.2f, 0.45f), new Vector3(-ht - 0.001f, 2.2f, -0.45f),
                               new Vector3(-ht - 0.001f, 2.8f, -0.45f), new Vector3(-ht - 0.001f, 2.8f, 0.45f) };
            b.PolyUV(pts2, new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) },
                     Vector3.left, BMat.Sign);

            // Abri : deux poteaux, toit léger et banc, côté opposé à la sente (z négatif).
            b.Beam(new Vector3(-1.0f, 0f, -0.6f), new Vector3(-1.0f, 2.4f, -0.6f), 0.1f, 0.1f, BMat.Beam);
            b.Beam(new Vector3(1.0f, 0f, -0.6f), new Vector3(1.0f, 2.4f, -0.6f), 0.1f, 0.1f, BMat.Beam);
            b.Beam(new Vector3(-1.0f, 0f, -2.0f), new Vector3(-1.0f, 2.4f, -2.0f), 0.1f, 0.1f, BMat.Beam);
            b.Beam(new Vector3(1.0f, 0f, -2.0f), new Vector3(1.0f, 2.4f, -2.0f), 0.1f, 0.1f, BMat.Beam);
            b.BoxMinMax(new Vector3(-1.2f, 2.4f, -2.2f), new Vector3(1.2f, 2.55f, -0.6f), BMat.RoofMetal);
            b.BoxMinMax(new Vector3(-0.9f, 0.42f, -1.9f), new Vector3(0.9f, 0.5f, -1.5f), BMat.WoodH);
            b.BoxMinMax(new Vector3(-0.9f, 0f, -1.85f), new Vector3(-0.8f, 0.42f, -1.55f), BMat.Beam);
            b.BoxMinMax(new Vector3(0.8f, 0f, -1.85f), new Vector3(0.9f, 0.42f, -1.55f), BMat.Beam);
            return b;
        }

        /// <summary>Parking de départ (v33) : dalle de gravier, coins donnés en repère local (y compris le relief) ; sans collision.</summary>
        public static BMesh ParkingSlab(Vector3[] c)
        {
            var b = new BMesh();
            b.Quad(c[0], c[1], c[2], c[3], Vector3.up, BMat.Stone);
            return b;
        }

        /// <summary>Poteau indicateur (collision : cylindre r = 0,07 m jusqu'à 2,8 m) et deux flèches jaunes.</summary>
        public static BMesh Signpost()
        {
            var b = new BMesh();
            b.Cylinder(new Vector3(0f, -0.2f, 0f), new Vector3(0f, 2.8f, 0f), 0.07f, 8, BMat.Beam);
            var arrow = new[]
            {
                new Vector2(-0.42f, -0.09f), new Vector2(0.2f, -0.09f), new Vector2(0.42f, 0f), new Vector2(0.2f, 0.09f), new Vector2(-0.42f, 0.09f),
            };
            // Flèche vers +x à 2,45 m ; flèche vers −x à 2,05 m.
            b.Extrude(arrow, new Vector3(0f, 2.45f, -0.02f), Vector3.right, Vector3.up, Vector3.forward, 0.04f, BMat.Yellow);
            b.Extrude(arrow, new Vector3(0f, 2.05f, -0.02f), Vector3.left, Vector3.up, Vector3.forward, 0.04f, BMat.Yellow);
            return b;
        }

        /// <summary>Balise (piquet 1,4 m, rouge et blanc ; collision : 10 cm de côté, de −0,2 à 1,2 m).</summary>
        public static BMesh Waymark()
        {
            var b = new BMesh();
            b.BoxMinMax(new Vector3(-0.05f, -0.2f, -0.05f), new Vector3(0.05f, 0.15f, 0.05f), BMat.Beam);
            b.BoxMinMax(new Vector3(-0.05f, 0.15f, -0.05f), new Vector3(0.05f, 0.5f, 0.05f), BMat.Red);
            b.BoxMinMax(new Vector3(-0.05f, 0.5f, -0.05f), new Vector3(0.05f, 0.85f, 0.05f), BMat.White);
            b.BoxMinMax(new Vector3(-0.05f, 0.85f, -0.05f), new Vector3(0.05f, 1.2f, 0.05f), BMat.Red);
            return b;
        }

        /// <summary>Place de hameau (v26) : disque de pavés autour de la fontaine, enterré de 15 cm (le sol n'est pas plat).</summary>
        public static BMesh Plaza()
        {
            var b = new BMesh();
            b.Cylinder(new Vector3(0f, -0.15f, 0f), new Vector3(0f, 0.02f, 0f), 4.5f, 28, BMat.Stone);
            return b;
        }

        /// <summary>Banc de bois (v26) : assise, dossier (+z, côté extérieur) et quatre pieds en métal. Sans collision :
        /// il est plus bas que le corps.</summary>
        public static BMesh Bench()
        {
            var b = new BMesh();
            b.BoxMinMax(new Vector3(-0.8f, 0.40f, -0.25f), new Vector3(0.8f, 0.46f, 0.25f), BMat.WoodH);
            b.BoxMinMax(new Vector3(-0.8f, 0.46f, 0.20f), new Vector3(0.8f, 0.95f, 0.26f), BMat.WoodV);
            foreach (float x in new[] { -0.7f, 0.7f })
                foreach (float z in new[] { -0.18f, 0.18f })
                    b.BoxMinMax(new Vector3(x - 0.04f, 0f, z - 0.04f), new Vector3(x + 0.04f, 0.40f, z + 0.04f), BMat.MetalGrey);
            return b;
        }

        /// <summary>Fontaine de hameau : vasque de pierre (collision : tronc de cône r 1,1 → 1,0 m, de −0,15 à 0,55 m),
        /// eau, colonne centrale.</summary>
        public static BMesh Fountain()
        {
            var b = new BMesh();
            b.Revolve(new[] { new Vector2(1.1f, -0.3f), new Vector2(1.12f, 0.05f), new Vector2(1.06f, 0.42f), new Vector2(1.0f, 0.55f) },
                      20, Vector3.zero, BMat.Stone, smooth: true, capBottom: true);
            // Lèvre (face vers le haut) et paroi intérieure (face vers l'axe).
            b.Revolve(new[] { new Vector2(1.0f, 0.55f), new Vector2(0.9f, 0.55f) }, 20, Vector3.zero, BMat.Stone, smooth: false);
            b.Revolve(new[] { new Vector2(0.95f, 0.5f), new Vector2(0.95f, 0.1f) }, 20, Vector3.zero, BMat.Stone, smooth: false);
            // Fond, eau (à 0,4 m), colonne centrale et vasque du jet.
            b.Cylinder(new Vector3(0f, 0.08f, 0f), new Vector3(0f, 0.1f, 0f), 0.95f, 20, BMat.Stone);
            b.Cylinder(new Vector3(0f, 0.36f, 0f), new Vector3(0f, 0.4f, 0f), 0.93f, 20, BMat.Water);
            b.Cylinder(new Vector3(0f, 0.1f, 0f), new Vector3(0f, 0.8f, 0f), 0.1f, 8, BMat.Stone);
            b.Cylinder(new Vector3(0f, 0.8f, 0f), new Vector3(0f, 0.86f, 0f), 0.2f, 8, BMat.Stone);
            return b;
        }
    }
}
