using ChMickair.Game.Glider;
using UnityEngine;

// Télésiège (v33, lot V33-REFUGE) : pylône à tube (et non treillis du téléphérique), avec une traverse et deux poulies
// sur lesquelles roule le câble. Repère comme CableCarModel.Pylon : pied au sol (origine), sommet à h, ligne du
// câble selon z, traverse selon x. Les câbles et les sièges sont posés par WorldLayout et HikeFlyCableCabins.
namespace ChMickair.Game.Buildings
{
    public static class ChairliftModel
    {
        /// <summary>Pylône de télésiège : massif de béton, tube conique (rayon 0,42 m au pied, 0,26 m en tête), traverse,
        /// balanciers à poulies. `bw`/`tw` ne servent qu'à la collision (WorldLayout) ; le tube a sa propre taille.</summary>
        public static BMesh Pylon(float h, float bw, float tw, int lod)
        {
            var b = new BMesh();
            const float gap = 3f;   // écart des deux câbles (CableCar.LineGap)
            // Massif de béton au pied.
            b.BoxMinMax(new Vector3(-1.1f, -1.2f, -1.1f), new Vector3(1.1f, 0.3f, 1.1f), BMat.Concrete);
            // Tube conique (acier galvanisé).
            b.Frustum(new Vector3(0f, -0.2f, 0f), new Vector3(0f, h, 0f), 0.42f, 0.26f, lod <= 1 ? 8 : 12, BMat.MetalGrey, caps: true);
            // Échelle de service (une arête, côté -x) pour la lisibilité.
            if (lod == 0) b.Beam(new Vector3(-0.5f, 0.2f, 0.2f), new Vector3(-0.3f, h - 0.6f, 0.2f), 0.06f, 0.06f, BMat.Steel);
            // Traverse, et deux poulies sur lesquelles repose le câble (il passe à CableY au-dessus de la tête du pylône : WorldLayout pose le sommet 0,6 m sous la ligne).
            const float CableY = 0.6f, wheelR = 0.30f;
            float yw = h + CableY - 0.05f - wheelR;   // axe des poulies : le câble (rayon 5 cm) est posé dessus
            b.Beam(new Vector3(-gap * 0.5f + 0.14f, h - 0.14f, 0f), new Vector3(gap * 0.5f - 0.14f, h - 0.14f, 0f), 0.28f, 0.28f, BMat.Steel);
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * gap * 0.5f;
                // Poulie : disque dans le plan (y, z), axe selon x.
                b.Cylinder(new Vector3(x - 0.07f, yw, 0f), new Vector3(x + 0.07f, yw, 0f), wheelR, 12, BMat.Dark);
                b.Cylinder(new Vector3(x - s * 0.30f, yw, 0f), new Vector3(x + s * 0.10f, yw, 0f), 0.06f, 8, BMat.Steel);
                // Bras court, côté pylône, qui porte l'axe de la poulie (les suspentes passent à l'extérieur).
                b.Beam(new Vector3(x - s * 0.24f, h - 0.14f, 0f), new Vector3(x - s * 0.24f, yw + 0.08f, 0f), 0.10f, 0.10f, BMat.Steel);
            }
            return b;
        }

        // ------------------------------------------------------------------
        // v33 (lot V33-SIEGE) : le siège, ajouré et fin (et non plus un panneau plein de 2,7 m).
        // Repère du siège = racine de la cabine (HikeFlyCableCabins) : plancher de référence de la simulation à y = 0,63,
        // +z vers l'avant (sens de marche), x en travers. Places de 0,6 m, centrées sur x = 0.
        // ------------------------------------------------------------------

        /// <summary>Largeur d'une place (m).</summary>
        public const float PlaceWidth = 0.6f;
        /// <summary>Dessus de l'assise (m au-dessus de la racine) : plancher de référence + 0,47 m ; à quai, l'assise est
        /// à 0,47 m au-dessus du quai (hauteur réelle d'embarquement), les pieds d'un passager assis frôlent le quai.</summary>
        public const float SeatTopY = 1.10f;
        /// <summary>Bassin d'un passager assis, en z (m) : 12 cm devant le dossier (le dos s'y appuie).</summary>
        public const float HipZ = -0.12f;
        /// <summary>Haut de la suspente (pince du câble), m au-dessus de la racine : au-dessus des têtes (≈ 2,05 m).</summary>
        public const float HangerTopY = 2.55f;
        /// <summary>Axe du garde-corps (charnière en haut des flancs du dossier).</summary>
        public static readonly Vector3 BarPivot = new Vector3(0f, 1.84f, -0.41f);
        /// <summary>Garde-corps relevé (siège vide, quai) et baissé (en ligne), en degrés autour de x.</summary>
        public const float BarUpDeg = -95f, BarDownDeg = 0f;

        const float Tube = 0.028f, Thin = 0.018f;
        const int TubeSeg = 6;

        static float HalfWidth(int seats) => seats * PlaceWidth * 0.5f;

        /// <summary>Centre (x) de la place j (0 … seats−1).</summary>
        public static float PlaceX(int seats, int j) => (j - (seats - 1) * 0.5f) * PlaceWidth;

        static void T(MeshKit k, Vector3 a, Vector3 b, float r = Tube) => k.Cylinder(a, b, r, r, TubeSeg, false);

        /// <summary>Coussins : une assise et un dossier fins (5 et 4 cm) par place, 8 cm d'écart entre les places (la
        /// suspente passe entre deux places). Dossier incliné de 10° vers l'arrière.</summary>
        public static Mesh Cushions(int seats)
        {
            var k = new MeshKit();
            var back = Quaternion.Euler(-10f, 0f, 0f);
            for (int j = 0; j < seats; j++)
            {
                float x = PlaceX(seats, j);
                k.Box(new Vector3(x, SeatTopY - 0.025f, -0.06f), new Vector3(0.26f, 0.025f, 0.22f), Quaternion.identity);
                k.Box(new Vector3(x, SeatTopY + 0.37f, -0.345f), new Vector3(0.26f, 0.27f, 0.02f), back);
            }
            var m = k.ToMesh();
            m.name = "Coussins";
            return m;
        }

        /// <summary>Cadre tubulaire : suspente centrale (de la pince, au-dessus des têtes, jusque derrière le dossier, entre
        /// deux places), traverses sous l'assise (avant, arrière), traverse haute du dossier, flancs (assise + dossier) aux
        /// deux bouts et entre les places, et pince sur le câble.</summary>
        public static Mesh Frame(int seats)
        {
            var k = new MeshKit();
            float w = HalfWidth(seats) + 0.02f;
            float yU = SeatTopY - 0.065f;             // sous l'assise
            const float zF = 0.17f, zB = -0.30f;      // avant / arrière de l'assise
            var topL = new Vector3(-w, BarPivot.y, BarPivot.z);
            var topR = new Vector3(w, BarPivot.y, BarPivot.z);
            // Traverses.
            T(k, new Vector3(-w, yU, zF), new Vector3(w, yU, zF));
            T(k, new Vector3(-w, yU, zB), new Vector3(w, yU, zB));
            T(k, topL, topR);
            T(k, new Vector3(-w, SeatTopY + 0.12f, -0.32f), new Vector3(w, SeatTopY + 0.12f, -0.32f), Thin);   // lombaire
            // Flancs : aux deux bouts, et sous chaque séparation de places (longerons de l'assise).
            for (int j = 0; j <= seats; j++)
            {
                float x = j == 0 ? -w : j == seats ? w : PlaceX(seats, j) - PlaceWidth * 0.5f;
                bool end = j == 0 || j == seats;
                T(k, new Vector3(x, yU, zF + 0.02f), new Vector3(x, yU, zB), end ? Tube : Thin);
                if (end)
                {
                    T(k, new Vector3(x, yU, zB), new Vector3(x, BarPivot.y, BarPivot.z));
                    // Accoudoir : du dossier à l'avant de l'assise.
                    T(k, new Vector3(x, SeatTopY + 0.24f, -0.36f), new Vector3(x, SeatTopY + 0.20f, zF), Thin);
                    T(k, new Vector3(x, SeatTopY + 0.20f, zF), new Vector3(x, yU, zF + 0.02f), Thin);
                }
            }
            // Suspente : verticale derrière le dossier (entre deux places), coude au-dessus du dossier, puis montée en
            // biais jusqu'à l'aplomb du câble, au-dessus des têtes.
            var h0 = new Vector3(0f, yU, zB);
            var h1 = new Vector3(0f, BarPivot.y + 0.05f, BarPivot.z - 0.04f);
            var h2 = new Vector3(0f, HangerTopY - 0.18f, -0.05f);
            var h3 = new Vector3(0f, HangerTopY, 0f);
            const float rH = 0.038f;
            k.Cylinder(h0, h1, rH, rH, 8, false);
            k.Cylinder(h1, h2, rH, rH, 8, false);
            k.Cylinder(h2, h3, rH, rH, 8, false);
            k.Box(h1, new Vector3(0.05f, 0.05f, 0.05f), Quaternion.identity);   // nœud du coude
            // Pince sur le câble (sous le câble : la tige monte de là, HikeFlyCableCabins).
            k.Box(h3 + new Vector3(0f, 0.06f, 0f), new Vector3(0.07f, 0.07f, 0.16f), Quaternion.identity);
            var m = k.ToMesh();
            m.name = "Cadre";
            return m;
        }

        /// <summary>Garde-corps rabattable avec repose-pieds, dans le repère de sa charnière (BarPivot), position baissée :
        /// bras le long des flancs, barre devant le buste (au-dessus des cuisses ou d'un sac posé dessus), deux tubes qui
        /// descendent entre les jambes des passagers jusqu'au repose-pieds (deux barres sous la plante des pieds).</summary>
        public static Mesh Bar(int seats)
        {
            var k = new MeshKit();
            float w = HalfWidth(seats) + 0.05f;
            var p = BarPivot;
            Vector3 L(float x, float y, float z) => new Vector3(x, y, z) - p;
            const float yBar = SeatTopY + 0.47f, zBar = 0.56f;
            const float yFoot = SeatTopY - 0.45f;
            // Bras et barre.
            T(k, L(-w, p.y, p.z), L(-w, yBar, zBar));
            T(k, L(w, p.y, p.z), L(w, yBar, zBar));
            T(k, L(-w, yBar, zBar), L(w, yBar, zBar));
            // Tubes de repose-pieds : entre les places (aucun devant un passager).
            for (int j = 1; j < seats; j += (seats >= 4 ? 2 : 1))
            {
                float x = PlaceX(seats, j) - PlaceWidth * 0.5f;
                T(k, L(x, yBar, zBar), L(x, yFoot, zBar), Thin);
                T(k, L(x, yFoot, zBar), L(x, yFoot, 0.44f), Thin);
            }
            float wf = HalfWidth(seats) - 0.04f;
            T(k, L(-wf, yFoot, 0.44f), L(wf, yFoot, 0.44f), Thin);
            T(k, L(-wf, yFoot + 0.02f, zBar), L(wf, yFoot + 0.02f, zBar), Thin);
            var m = k.ToMesh();
            m.name = "GardeCorps";
            return m;
        }

        /// <summary>Siège vu de loin (LOD 1) : assise et dossier en deux plaques fines, suspente et garde-corps en trois
        /// poutres (60 triangles).</summary>
        public static Mesh Far(int seats)
        {
            var k = new MeshKit();
            float w = HalfWidth(seats);
            k.Box(new Vector3(0f, SeatTopY - 0.03f, -0.06f), new Vector3(w, 0.03f, 0.23f), Quaternion.identity);
            k.Box(new Vector3(0f, SeatTopY + 0.37f, -0.35f), new Vector3(w, 0.27f, 0.025f), Quaternion.Euler(-10f, 0f, 0f));
            k.Box(new Vector3(0f, (SeatTopY + HangerTopY) * 0.5f, -0.25f), new Vector3(0.03f, (HangerTopY - SeatTopY) * 0.5f, 0.03f), Quaternion.identity);
            k.Box(new Vector3(0f, BarPivot.y, BarPivot.z), new Vector3(w + 0.03f, 0.02f, 0.02f), Quaternion.identity);
            k.Box(new Vector3(0f, HangerTopY, -0.12f), new Vector3(0.03f, 0.03f, 0.15f), Quaternion.identity);
            var m = k.ToMesh();
            m.name = "SiegeLoin";
            return m;
        }
    }
}
