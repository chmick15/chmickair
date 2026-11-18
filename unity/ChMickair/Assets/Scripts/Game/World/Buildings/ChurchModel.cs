using UnityEngine;

// Église à clocher (procédurale).
//
// Explication
// -----------
// Cotes = formes de collision de la simulation (WorldLayout.BuildChurch) : nef de
// 9 × 8 × 20 m (murs à 8 m), clocher de 5 × 20 × 5 m, flèche à 8 pans de rayon 3 m
// en pied, sommet à 29 m. Le repère est celui des bâtiments : l'origine est au
// pied de la nef (y = 0), le clocher est en +z (c'est le −z de la simulation,
// cf. Conv) et la porte en −z.
namespace ChMickair.Game.Buildings
{
    public static class ChurchModel
    {
        public const float NaveHalfX = 4.5f, NaveHalfZ = 10f, WallTop = 8f;
        public const float TowerHalfX = 2.5f, TowerZ = 11f, TowerTop = 20f, SpireTop = 29f;

        public static BMesh Build(int lod)
        {
            var b = new BMesh();

            // Soubassement de pierre (enterré) et nef en crépi.
            b.BoxMinMax(new Vector3(-4.75f, -2.5f, -10.25f), new Vector3(4.75f, 0.9f, 10.25f), BMat.Stone, skipBottom: true);
            b.BoxMinMax(new Vector3(-NaveHalfX, 0.9f, -NaveHalfZ), new Vector3(NaveHalfX, WallTop, NaveHalfZ), BMat.Plaster, skipBottom: true);
            // Bandeau de pierre au niveau des fenêtres.
            b.BoxMinMax(new Vector3(-NaveHalfX - 0.05f, 0.9f, -NaveHalfZ - 0.05f), new Vector3(NaveHalfX + 0.05f, 1.6f, NaveHalfZ + 0.05f), BMat.Stone, skipBottom: true);

            // Toit à deux pans (débord de 0,4 m), sur pannes apparentes en bois.
            const float ridgeY = 12.6f, eaveX = 4.9f, eaveY = 8.2f, roofZ = 10.4f;
            foreach (float s in new[] { -1f, 1f })
            {
                var n = new Vector3(s * (ridgeY - eaveY), eaveX, 0f).normalized;
                var p0 = new Vector3(0f, ridgeY, -roofZ);
                var p1 = new Vector3(s * eaveX, eaveY, -roofZ);
                var p2 = new Vector3(s * eaveX, eaveY, roofZ);
                var p3 = new Vector3(0f, ridgeY, roofZ);
                b.Poly(new[] { p0, p1, p2, p3 }, n, BMat.RoofSlate, new Vector3(0f, 0f, 1f));
                // Dessous du débord : planche de rive.
                b.Beam(new Vector3(s * eaveX, eaveY - 0.12f, -roofZ), new Vector3(s * eaveX, eaveY - 0.12f, roofZ), 0.12f, 0.24f, BMat.Beam);
            }
            // Faîtière.
            b.Box(new Vector3(0f, ridgeY + 0.08f, 0f), new Vector3(0.14f, 0.08f, roofZ + 0.02f), BMat.RoofSlate);
            // Pignon de la porte (triangle plein, sous la toiture).
            b.Poly(new[] { new Vector3(-NaveHalfX, WallTop, -NaveHalfZ), new Vector3(NaveHalfX, WallTop, -NaveHalfZ), new Vector3(0f, ridgeY - 0.1f, -NaveHalfZ) },
                   new Vector3(0f, 0f, -1f), BMat.Plaster);

            // Fenêtres à meneaux sur les longs pans.
            foreach (float s in new[] { -1f, 1f })
                foreach (float z in new[] { -6.5f, -2.2f, 2.2f, 6.5f })
                    BuildingParts.Window(b, new Vector3(s * NaveHalfX, 4.9f, z), new Vector3(s, 0f, 0f), 0.85f, 2.5f, null, BMat.Frame, lod, sill: true);
            // Oculus (rosace) au pignon, au-dessus de la porte.
            b.Cylinder(new Vector3(0f, 10.4f, -NaveHalfZ - 0.02f), new Vector3(0f, 10.4f, -NaveHalfZ - 0.12f), 1.05f, 16, BMat.Frame);
            b.Cylinder(new Vector3(0f, 10.4f, -NaveHalfZ - 0.12f), new Vector3(0f, 10.4f, -NaveHalfZ - 0.16f), 0.9f, 16, BMat.Glass);

            // Porte à deux vantaux.
            BuildingParts.Door(b, new Vector3(0f, 0.9f, -NaveHalfZ), Vector3.back, 2.4f, 3.6f, BMat.WoodV, BMat.Beam, lod);

            // ---------------------------------------------------------- clocher (sur la façade +z)
            b.BoxMinMax(new Vector3(-TowerHalfX, -2.5f, TowerZ - 2.5f), new Vector3(TowerHalfX, 4.0f, TowerZ + 2.5f), BMat.Stone, skipBottom: true);
            b.BoxMinMax(new Vector3(-TowerHalfX, 4.0f, TowerZ - 2.5f), new Vector3(TowerHalfX, TowerTop, TowerZ + 2.5f), BMat.Plaster, skipBottom: true);
            // Baies de beffroi (sombres, en retrait), sur les quatre faces.
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * (TowerHalfX + 0.01f);
                b.Quad(new Vector3(x, 15.8f, TowerZ - 0.55f), new Vector3(x, 15.8f, TowerZ + 0.55f),
                       new Vector3(x, 18.4f, TowerZ + 0.55f), new Vector3(x, 18.4f, TowerZ - 0.55f), new Vector3(s, 0f, 0f), BMat.Dark);
                float z = TowerZ + s * 2.5f + s * 0.01f;
                b.Quad(new Vector3(-0.55f, 15.8f, z), new Vector3(0.55f, 15.8f, z),
                       new Vector3(0.55f, 18.4f, z), new Vector3(-0.55f, 18.4f, z), new Vector3(0f, 0f, s), BMat.Dark);
                // Cadran d'horloge sur les faces latérales.
                b.Cylinder(new Vector3(x, 12.4f, TowerZ), new Vector3(x + s * 0.12f, 12.4f, TowerZ), 0.8f, 16, BMat.White);
            }
            // Corniche en bois et chaperon.
            b.BoxMinMax(new Vector3(-TowerHalfX - 0.35f, 19.5f, TowerZ - 2.85f), new Vector3(TowerHalfX + 0.35f, 20.2f, TowerZ + 2.85f), BMat.Beam);
            // Flèche à 8 pans, en tôle (rayon 3 m au pied, comme la collision).
            b.Revolve(new[] { new Vector2(3.0f, 0f), new Vector2(0f, SpireTop - TowerTop) }, 8,
                      new Vector3(0f, TowerTop, TowerZ), BMat.Tin, smooth: false, phase: Mathf.PI / 8f, capBottom: true);
            // Croix de faîte.
            b.Box(new Vector3(0f, SpireTop + 0.55f, TowerZ), new Vector3(0.06f, 0.6f, 0.06f), BMat.Steel);
            b.Box(new Vector3(0f, SpireTop + 0.85f, TowerZ), new Vector3(0.4f, 0.06f, 0.06f), BMat.Steel);
            return b;
        }
    }
}
