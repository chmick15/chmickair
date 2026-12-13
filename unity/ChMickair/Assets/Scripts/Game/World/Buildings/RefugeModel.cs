using UnityEngine;

// Refuge du Cumulus (v33, lot V33-REFUGE) : gîte de montagne procédural. Soubassement de pierre qui descend jusqu'au sol
// (origine = point le plus bas de l'emprise, WorldLayout.BuildRefuge), étage en bois, toit d'ardoise à deux pans, cheminée
// de pierre, fenêtres à encadrement de bois et volets, terrasse en bois sous un auvent, tables et bancs, enseigne en bois,
// drapeau rouge. Emprise : 14 × 11 m ; façade (terrasse, porte, enseigne) en +z.
namespace ChMickair.Game.Buildings
{
    public static class RefugeModel
    {
        /// <summary>Hauteur de la planche de l'enseigne (centre), et sa demi-largeur (m) : texte posé par VillageBuilder.</summary>
        public const float SignY = 6.6f, SignHalfW = 3.4f;

        public static BMesh Build(int lod)
        {
            var b = new BMesh();
            // Soubassement de pierre : depuis sous le sol (sur pente, le côté aval reste posé) jusqu'à 4,5 m.
            b.BoxMinMax(new Vector3(-7f, -3f, -5.5f), new Vector3(7f, 4.5f, 5.5f), BMat.Stone, skipBottom: true);
            // Étage en bois (bardage), trois rangs de planches visibles.
            b.BoxMinMax(new Vector3(-6.6f, 4.5f, -5.1f), new Vector3(6.6f, 7.2f, 5.1f), BMat.WoodH, skipBottom: true);
            if (lod <= 1)
                foreach (float y in new[] { 5.2f, 6.0f, 6.8f })
                    b.BoxMinMax(new Vector3(-6.62f, y - 0.05f, -5.12f), new Vector3(6.62f, y + 0.05f, 5.12f), BMat.Beam);
            // Cheminée de pierre, côté droit, jusqu'au-dessus du faîte, avec chapeau.
            b.BoxMinMax(new Vector3(3.4f, 6.5f, -2.2f), new Vector3(4.4f, 12.2f, -1.0f), BMat.Stone);
            b.BoxMinMax(new Vector3(3.2f, 12.1f, -2.4f), new Vector3(4.6f, 12.4f, -0.8f), BMat.Stone);
            // Toit d'ardoise à deux pans (faîte à 10,4 m, avancée de 0,6 m), pignons en bois.
            float eaveX = 7.6f, eaveY = 7.1f, ridgeY = 10.4f, zMax = 6.2f;
            b.Quad(new Vector3(-eaveX, eaveY, -zMax), new Vector3(0f, ridgeY, -zMax), new Vector3(0f, ridgeY, zMax), new Vector3(-eaveX, eaveY, zMax),
                   new Vector3(-0.6f, 0.8f, 0f).normalized, BMat.RoofSlate);
            b.Quad(new Vector3(eaveX, eaveY, -zMax), new Vector3(eaveX, eaveY, zMax), new Vector3(0f, ridgeY, zMax), new Vector3(0f, ridgeY, -zMax),
                   new Vector3(0.6f, 0.8f, 0f).normalized, BMat.RoofSlate);
            b.Poly(new[] { new Vector3(-6.6f, 7.2f, 5.1f), new Vector3(6.6f, 7.2f, 5.1f), new Vector3(0f, ridgeY, 5.1f) }, Vector3.forward, BMat.WoodH);
            b.Poly(new[] { new Vector3(-6.6f, 7.2f, -5.1f), new Vector3(0f, ridgeY, -5.1f), new Vector3(6.6f, 7.2f, -5.1f) }, Vector3.back, BMat.WoodH);
            // Auvent de la terrasse (ardoise) sur deux bras de bois.
            b.BoxMinMax(new Vector3(-7.6f, 4.3f, 5.2f), new Vector3(7.6f, 4.6f, 9f), BMat.RoofSlate);
            foreach (float x in new[] { -7.2f, 7.2f })
                b.Beam(new Vector3(x, 4.3f, 8.8f), new Vector3(x, 0.9f, 8.8f), 0.18f, 0.18f, BMat.Beam);
            // Fenêtres vitrées à encadrement de bois, volets verts de part et d'autre, porte en bois avec son linteau.
            foreach (float x0 in new[] { -4.1f, 4.1f })
            {
                b.BoxMinMax(new Vector3(x0 - 1.1f, 1.5f, 5.42f), new Vector3(x0 + 1.1f, 3.3f, 5.5f), BMat.Glass);
                b.BoxMinMax(new Vector3(x0 - 1.25f, 1.35f, 5.4f), new Vector3(x0 + 1.25f, 1.5f, 5.6f), BMat.WoodV);
                b.BoxMinMax(new Vector3(x0 - 1.25f, 3.3f, 5.4f), new Vector3(x0 + 1.25f, 3.45f, 5.6f), BMat.WoodV);
                b.BoxMinMax(new Vector3(x0 - 1.25f, 1.5f, 5.4f), new Vector3(x0 - 1.1f, 3.3f, 5.6f), BMat.WoodV);
                b.BoxMinMax(new Vector3(x0 + 1.1f, 1.5f, 5.4f), new Vector3(x0 + 1.25f, 3.3f, 5.6f), BMat.WoodV);
                b.BoxMinMax(new Vector3(x0 - 1.8f, 1.4f, 5.45f), new Vector3(x0 - 1.3f, 3.4f, 5.55f), BMat.ShutterGreen);
                b.BoxMinMax(new Vector3(x0 + 1.3f, 1.4f, 5.45f), new Vector3(x0 + 1.8f, 3.4f, 5.55f), BMat.ShutterGreen);
            }
            b.BoxMinMax(new Vector3(-1f, 0f, 5.45f), new Vector3(1f, 2.6f, 5.6f), BMat.WoodV);
            b.BoxMinMax(new Vector3(-1.2f, 2.6f, 5.4f), new Vector3(1.2f, 2.8f, 5.6f), BMat.WoodH2);
            // Planche de l'enseigne : bois, sous le faîte de la façade (le lettrage est posé par VillageBuilder).
            b.BoxMinMax(new Vector3(-SignHalfW, SignY - 0.45f, 5.1f), new Vector3(SignHalfW, SignY + 0.45f, 5.3f), BMat.WoodH2);
            // Terrasse : plancher de bois sur pilotis, garde-corps, tables et bancs.
            b.BoxMinMax(new Vector3(-7f, 0.9f, 5.5f), new Vector3(7f, 1.1f, 8.5f), BMat.WoodH2, skipBottom: true);
            foreach (float x in new[] { -6.6f, 6.6f })
                b.Beam(new Vector3(x, -1f, 8.3f), new Vector3(x, 1f, 8.3f), 0.25f, 0.25f, BMat.Beam);
            b.Beam(new Vector3(-7f, 1.9f, 8.4f), new Vector3(7f, 1.9f, 8.4f), 0.08f, 0.08f, BMat.Beam);
            if (lod <= 1)
                foreach (float x in new[] { -6.9f, -3.3f, 0.3f, 3.9f, 6.9f })
                    b.Beam(new Vector3(x, 1.1f, 8.4f), new Vector3(x, 1.9f, 8.4f), 0.07f, 0.07f, BMat.Beam);
            // Deux tables rondes simplifiées (plateau, pied) et leurs bancs.
            foreach (float x in new[] { -3.2f, 2.8f })
            {
                b.BoxMinMax(new Vector3(x - 0.6f, 1.55f, 6.4f), new Vector3(x + 0.6f, 1.63f, 7.2f), BMat.WoodH2);
                b.Beam(new Vector3(x, 1.1f, 6.8f), new Vector3(x, 1.55f, 6.8f), 0.08f, 0.08f, BMat.Beam);
                b.BoxMinMax(new Vector3(x - 1.4f, 1.0f, 5.95f), new Vector3(x + 1.4f, 1.2f, 6.25f), BMat.WoodH2);
                b.BoxMinMax(new Vector3(x - 1.4f, 1.0f, 7.45f), new Vector3(x + 1.4f, 1.2f, 7.75f), BMat.WoodH2);
            }
            // Mât et drapeau rouge (sur le toit, côté gauche de la cheminée).
            b.Cylinder(new Vector3(-4.5f, ridgeY, 0f), new Vector3(-4.5f, 13.5f, 0f), 0.06f, 6, BMat.Steel);
            b.Poly(new[] { new Vector3(-4.5f, 13.5f, 0f), new Vector3(-3.2f, 13.2f, 0f), new Vector3(-4.5f, 12.8f, 0f) }, Vector3.forward, BMat.Red);
            return b;
        }
    }
}
