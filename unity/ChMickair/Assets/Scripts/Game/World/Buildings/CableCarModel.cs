using System.Collections.Generic;
using UnityEngine;

// Téléphérique : gares, pylônes en treillis et câbles (procéduraux).
//
// Explication
// -----------
// Mêmes cotes que les formes de collision (WorldLayout.BuildCableCar) et que la
// version Godot (cable_car_view.gd). Repère des gares et des pylônes : l'origine
// est au sol, la ligne part vers −z (c'est le +z de la simulation ; cf. Conv) et
// le bâtiment est en +z. Les pylônes ont un plan de symétrie : leur orientation
// ne change que la traverse, qui est perpendiculaire à la ligne (axe x).
// Les câbles sont exprimés en repère Unity (points déjà convertis).
namespace ChMickair.Game.Buildings
{
    public static class CableCarModel
    {
        /// <summary>Gare (quai, bâtiment, auvent, roue motrice horizontale). lod 2 : sans détails.
        /// `arrival` : gare d'arrivée (sortie) — pas de grand panneau d'entrée (VillageBuilder pose « SORTIE » à sa place),
        /// et les flèches au sol pointent hors de la gare, vers la rampe de sortie.</summary>
        public static BMesh Station(int lod, bool arrival = false, bool chair = false)
        {
            var b = new BMesh();
            // Quai en béton : dalle de 0,5 m au-dessus du sol (praticable par la rampe, pas une collision).
            b.BoxMinMax(new Vector3(-8f, -2.5f, -10f), new Vector3(8f, 0.5f, 8f), BMat.Concrete, skipBottom: true);
            // Rampe côté câble (z −13 → −10, 4 m de large) : on monte sur le quai à pied (CableCar.StationDeck).
            b.Extrude(new[] { new Vector2(-13f, -2.5f), new Vector2(-13f, 0f), new Vector2(-10f, 0.5f), new Vector2(-10f, -2.5f) },
                      new Vector3(-2f, 0f, 0f), Vector3.forward, Vector3.up, Vector3.right, 4f, BMat.Concrete);
            // Bâtiment d'accueil : murs crépis, vitrage côté quai, porte en bois, toit.
            b.BoxMinMax(new Vector3(-8f, 0f, 3f), new Vector3(8f, 7f, 9f), BMat.Plaster, skipBottom: true);
            b.BoxMinMax(new Vector3(-7f, 3.4f, 2.9f), new Vector3(7f, 5.8f, 3.05f), BMat.Glass);
            if (lod <= 1)
                b.BoxMinMax(new Vector3(-5.1f, 0f, 2.9f), new Vector3(-2.9f, 3.0f, 3.02f), BMat.WoodV);
            b.BoxMinMax(new Vector3(-8.5f, 7f, 2.3f), new Vector3(8.5f, 7.5f, 9.7f), BMat.RoofMetal);
            // Poteaux du quai (acier) jusqu'à l'auvent.
            foreach (float x in new[] { -6.5f, 6.5f })
                foreach (float z in new[] { 2.5f, -8f })
                    b.BoxMinMax(new Vector3(x - 0.25f, 0f, z - 0.25f), new Vector3(x + 0.25f, 10.5f, z + 0.25f), BMat.Steel);
            // Auvent (rouge), légèrement incliné dans la réalité ; boîte de la collision ici.
            b.BoxMinMax(new Vector3(-7.5f, 10.35f, -9.3f), new Vector3(7.5f, 10.85f, 3.7f), BMat.RoofRed);
            b.BoxMinMax(new Vector3(-7.7f, 9.65f, -9.45f), new Vector3(7.7f, 10.55f, -9.15f), BMat.RoofRed);
            // Roue motrice horizontale : les deux câbles en font le tour (rayon 1,7 m, à 8 m).
            b.Cylinder(new Vector3(0f, 7.825f, -3f), new Vector3(0f, 8.175f, -3f), 1.7f, 20, BMat.Dark);
            b.Cylinder(new Vector3(0f, 7.7f, -3f), new Vector3(0f, 8.3f, -3f), 0.25f, 10, BMat.Steel);
            // Pilier de la roue.
            b.BoxMinMax(new Vector3(-0.3f, 0f, -3.3f), new Vector3(0.3f, 8f, -2.7f), BMat.Steel);
            // Grand panneau « TÉLÉPHÉRIQUE » sur la façade côté quai (lisible depuis le quai) : panneau à texte
            // (VillageMaterials.MakeTextTexture, bordure jaune), lecture de gauche à droite pour un visiteur qui regarde la gare.
            // Gare d'arrivée : le panneau « SORTIE » (enseigne, VillageBuilder) le remplace à la même place.
            // Télésiège (v33) : pas de panneau du téléphérique (VillageBuilder pose l'enseigne « TÉLÉSIÈGE » ou « SORTIE »).
            if (!arrival && !chair)
                b.PolyUV(new[] { new Vector3(-6.5f, 7.7f, 3.12f), new Vector3(6.5f, 7.7f, 3.12f), new Vector3(6.5f, 9.4f, 3.12f), new Vector3(-6.5f, 9.4f, 3.12f) },
                         new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) }, Vector3.back, BMat.SignCable);
            // Zone d'embarquement (SAS) : anneau jaune de 5,6 à 6,0 m autour du point d'embarquement (rayon BoardRadius).
            const int seg = 32;
            for (int k = 0; k < seg; k++)
            {
                float a0 = 2f * Mathf.PI * k / seg, a1 = 2f * Mathf.PI * (k + 1) / seg;
                Vector3 P(float r, float a) => new Vector3(r * Mathf.Sin(a), 0.515f, r * Mathf.Cos(a));
                b.Quad(P(5.6f, a0), P(6.0f, a0), P(6.0f, a1), P(5.6f, a1), Vector3.up, BMat.Yellow);
            }
            // Flèches au sol, à l'extérieur de la rampe (au niveau du sol plat de la gare, StationFlatten) : vers le quai
            // (entrée), ou à l'opposé de la gare pour la sortie d'arrivée.
            foreach (float z in new[] { -17.5f, -21f })
            {
                if (!arrival)
                {
                    b.Quad(new Vector3(-0.35f, 0.03f, z - 1.6f), new Vector3(0.35f, 0.03f, z - 1.6f), new Vector3(0.35f, 0.03f, z), new Vector3(-0.35f, 0.03f, z), Vector3.up, BMat.Yellow);
                    b.Poly(new[] { new Vector3(-1.2f, 0.03f, z), new Vector3(1.2f, 0.03f, z), new Vector3(0f, 0.03f, z + 1.6f) }, Vector3.up, BMat.Yellow);
                }
                else
                {
                    b.Quad(new Vector3(-0.35f, 0.03f, z), new Vector3(0.35f, 0.03f, z), new Vector3(0.35f, 0.03f, z + 1.6f), new Vector3(-0.35f, 0.03f, z + 1.6f), Vector3.up, BMat.Yellow);
                    b.Poly(new[] { new Vector3(-1.2f, 0.03f, z), new Vector3(1.2f, 0.03f, z), new Vector3(0f, 0.03f, z - 1.6f) }, Vector3.up, BMat.Yellow);
                }
            }
            return b;
        }

        /// <summary>Pylône en treillis : pied au sol (origine), sommet à h, demi-largeurs bw (pied) et tw (tête).
        /// La traverse et les galets sont posés sur la tête, à h + 0,05 et h + 0,38 (câbles à h + 0,6).</summary>
        public static BMesh Pylon(float h, float bw, float tw, int lod)
        {
            var b = new BMesh();
            var corners = new[] { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(1f, 1f), new Vector2(-1f, 1f) };
            Vector3 At(Vector2 c, float y)
            {
                float w = Mathf.Lerp(bw, tw, Mathf.Clamp01(y / h));
                return new Vector3(c.x * w, y, c.y * w);
            }
            // Semelles en béton.
            foreach (var c in corners)
                b.BoxMinMax(new Vector3(c.x * bw - 0.6f, -1.6f, c.y * bw - 0.6f), new Vector3(c.x * bw + 0.6f, 0.4f, c.y * bw + 0.6f), BMat.Concrete);
            // Montants (qui s'affinent).
            foreach (var c in corners)
                b.Beam(At(c, -1f), At(c, h), 0.32f, 0.32f, BMat.MetalGrey);
            // Entretoises et croisillons à chaque étage.
            int levels = Mathf.Max((int)(h / 4.5f), 1);
            for (int l = 0; l <= levels; l++)
            {
                float y0 = h * l / levels;
                if (lod <= 1)
                    for (int f = 0; f < 4; f++)
                        b.Beam(At(corners[f], y0), At(corners[(f + 1) % 4], y0), 0.16f, 0.16f, BMat.MetalGrey);
                if (l < levels && lod == 0)
                {
                    float y1 = h * (l + 1) / levels;
                    for (int f = 0; f < 4; f++)
                    {
                        var a = corners[f];
                        var c2 = corners[(f + 1) % 4];
                        bool even = l % 2 == 0;
                        b.Beam(At(even ? a : c2, y0), At(even ? c2 : a, y1), 0.12f, 0.12f, BMat.MetalGrey);
                    }
                }
            }
            // Traverse perpendiculaire à la ligne, supports et galets des deux câbles.
            const float gap = 3f;
            b.BoxMinMax(new Vector3(-gap * 0.5f - 1.3f, h - 0.2f, -0.3f), new Vector3(gap * 0.5f + 1.3f, h + 0.3f, 0.3f), BMat.MetalGrey);
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * gap * 0.5f;
                b.BoxMinMax(new Vector3(x - 0.175f, h + 0.15f, -1.6f), new Vector3(x + 0.175f, h + 0.45f, 1.6f), BMat.Dark);
                foreach (float z in new[] { -1.1f, -0.35f, 0.35f, 1.1f })
                    b.Cylinder(new Vector3(x, h + 0.38f, z - 0.09f), new Vector3(x, h + 0.38f, z + 0.09f), 0.22f, 8, BMat.Dark);
            }
            return b;
        }

        /// <summary>Deux câbles (montée, descente) en repère Unity : une polyligne par ligne.</summary>
        public static BMesh Cables(IList<IList<Vector3>> lines)
        {
            var b = new BMesh();
            foreach (var pts in lines) b.Tube(pts, 0.05f, 6, BMat.Steel);
            return b;
        }
    }
}
