using UnityEngine;

// Chalet savoyard procédural.
//
// Explication
// -----------
// Les dimensions sont CELLES des formes de collision de la simulation
// (WorldLayout.AddChaletShapes, échelle 1) : murs 9,2 × 12,2 m (y −0,5 → 6,2),
// toit à deux pans de 11,3 m de large × 13,8 m de long, égout à 6,1 m,
// faîtage à 9,95 m, balcon en façade, cheminée. Le maillage est à l'échelle 1 ;
// l'instance reçoit l'échelle (s, sy, s) du bâtiment (comme les collisions).
// Repère local Unity : façade à balcon vers +z (c'est le −z de la simulation,
// cf. Conv : z Unity = −z simulation), faîtage selon z, cheminée en (2,2 ; −3).
//
// Construction (typique de Haute-Savoie) : rez en pierre ou crépi, étage en
// madriers (coins croisés), pignon en planches verticales, grand toit en
// lauzes ou tôle sur pannes apparentes et chevrons, balcon à balustres
// découpés, volets peints, cheminée à chapeau.
namespace ChMickair.Game.Buildings
{
    public static class ChaletModel
    {
        public const float W = 4.6f, D = 6.1f, G = 3.0f;
        public const float Eave = 5.65f, EaveY = 6.1f, RidgeY = 9.95f, RoofZ = 6.9f;
        const float RoofT = 0.22f;
        const float Slope = (RidgeY - EaveY) / Eave;
        static readonly float RoofTV = RoofT * Mathf.Sqrt(1f + Slope * Slope);   // épaisseur verticale du toit

        public static float RoofTop(float x) => RidgeY - Slope * Mathf.Abs(x);
        public static float Under(float x) => RoofTop(x) - RoofTV;

        public struct Style
        {
            public BMat Ground, Upper, Gable, Roof, Shutter, Chimney;
            public bool GableBalcony, Logs, StoneBand;
            public int SideWindows;   // fenêtres par étage sur les longs pans (2 ou 3)
            public Vector2 UvOffset;
        }

        /// <summary>Styles : Variant (0, 1, 2 = couleurs de la simulation) × sous-variante (0, 1). Variant 3 = abri / refuge.</summary>
        public static Style StyleFor(int variant, int sub)
        {
            var s = new Style { Gable = BMat.WoodV, Chimney = BMat.Plaster, SideWindows = 3, UvOffset = new Vector2(variant * 1.37f + sub * 0.61f, sub * 0.83f) };
            switch (variant * 2 + sub)
            {
                case 0: s.Ground = BMat.Stone; s.Upper = BMat.WoodH; s.Roof = BMat.RoofSlate; s.Shutter = BMat.ShutterGreen; s.GableBalcony = true; s.Logs = true; break;
                case 1: s.Ground = BMat.Stone; s.Upper = BMat.WoodH2; s.Roof = BMat.RoofMetal; s.Shutter = BMat.ShutterNatural; s.Logs = true; s.SideWindows = 2; break;
                case 2: s.Ground = BMat.Plaster; s.Upper = BMat.WoodH; s.Roof = BMat.RoofSlate; s.Shutter = BMat.ShutterRed; s.GableBalcony = true; s.Logs = true; s.StoneBand = true; break;
                case 3: s.Ground = BMat.Plaster; s.Upper = BMat.Plaster; s.Roof = BMat.RoofMetal; s.Shutter = BMat.ShutterGreen; s.StoneBand = true; s.Gable = BMat.WoodH2; break;
                case 4: s.Ground = BMat.Stone; s.Upper = BMat.Plaster; s.Roof = BMat.RoofSlate; s.Shutter = BMat.ShutterRed; s.Gable = BMat.WoodH2; s.GableBalcony = true; s.Chimney = BMat.Stone; break;
                case 5: s.Ground = BMat.Stone; s.Upper = BMat.WoodV; s.Roof = BMat.RoofSlate; s.Shutter = BMat.ShutterNatural; s.SideWindows = 2; s.Chimney = BMat.Stone; break;
                default: s.Ground = BMat.Stone; s.Upper = BMat.WoodH2; s.Roof = BMat.RoofRed; s.Shutter = BMat.ShutterGreen; s.Logs = true; s.SideWindows = 2; s.Chimney = BMat.Stone; break;
            }
            return s;
        }

        public static BMesh Build(Style st, int lod)
        {
            var b = new BMesh { UvOffset = st.UvOffset };
            var up = Vector3.up;
            const float o = 0.05f;                 // l'étage déborde un peu du rez
            float wallTop = Under(W + o);

            // ---------------------------------------------------------- rez (soubassement) et étage
            b.BoxMinMax(new Vector3(-W, -2.5f, -D), new Vector3(W, G, D), st.Ground, skipBottom: true);
            if (st.StoneBand && lod <= 1)
                b.BoxMinMax(new Vector3(-W - 0.03f, -2.5f, -D - 0.03f), new Vector3(W + 0.03f, 0.45f, D + 0.03f), BMat.Stone, skipBottom: true);
            b.BoxMinMax(new Vector3(-W - o, G, -D - o), new Vector3(W + o, wallTop, D + o), st.Upper, skipBottom: true);
            if (lod <= 1)   // sablière : poutre entre rez et étage
                b.BoxMinMax(new Vector3(-W - o - 0.04f, G - 0.08f, -D - o - 0.04f), new Vector3(W + o + 0.04f, G + 0.14f, D + o + 0.04f), BMat.Beam, skipBottom: true);
            // Pignons (triangles sous le toit), en planches verticales.
            var tri = new[] { new Vector2(-W - o, wallTop), new Vector2(W + o, wallTop), new Vector2(0f, Under(0f)) };
            b.Extrude(tri, new Vector3(0, 0, -D - o), Vector3.right, up, Vector3.forward, 2f * (D + o), st.Gable);

            // ---------------------------------------------------------- toit
            foreach (float s in new[] { -1f, 1f })
            {
                var c = new Vector3[8];
                Vector3 Pt(float x, float z, bool top) => new Vector3(x, RoofTop(x) - (top ? 0f : RoofTV), z);
                c[0] = Pt(0, -RoofZ, false); c[1] = Pt(s * Eave, -RoofZ, false); c[2] = Pt(s * Eave, RoofZ, false); c[3] = Pt(0, RoofZ, false);
                c[4] = Pt(0, -RoofZ, true); c[5] = Pt(s * Eave, -RoofZ, true); c[6] = Pt(s * Eave, RoofZ, true); c[7] = Pt(0, RoofZ, true);
                b.Hexa(c, st.Roof, BMat.WoodV, BMat.Beam);
            }
            // Faîtière.
            b.Box(new Vector3(0, RidgeY + 0.02f, 0), new Vector3(0.16f, 0.07f, RoofZ + 0.02f), st.Roof == BMat.RoofSlate ? BMat.RoofMetal : st.Roof);
            if (lod <= 1)
            {
                // Planches de rive le long des pignons.
                foreach (float z in new[] { -RoofZ - 0.03f, RoofZ + 0.03f })
                    foreach (float s in new[] { -1f, 1f })
                        b.Beam(new Vector3(s * (Eave + 0.02f), EaveY - RoofTV - 0.06f, z), new Vector3(0, RidgeY - RoofTV - 0.06f, z), 0.06f, 0.34f, BMat.Beam, up);
                // Pannes apparentes (faîtière, intermédiaires, sablières) sous le débord des pignons.
                foreach (float x in new[] { 0f, -2.4f, 2.4f, -W, W })
                {
                    float y = Under(x) - 0.14f;
                    b.Box(new Vector3(x, y, 0), new Vector3(0.11f, 0.14f, RoofZ - 0.06f), BMat.Beam, null, Vector3.forward);
                }
            }
            if (lod == 0)
            {
                // Chevrons sous les débords latéraux.
                for (float z = -RoofZ + 0.3f; z <= RoofZ - 0.2f; z += 0.62f)
                    foreach (float s in new[] { -1f, 1f })
                    {
                        float x0 = s * (W + o), x1 = s * (Eave - 0.04f);
                        b.Beam(new Vector3(x0, Under(x0) - 0.07f, z), new Vector3(x1, Under(x1) - 0.07f, z), 0.09f, 0.13f, BMat.Beam);
                    }
                // Aisseliers (jambes de force) sous les pannes intermédiaires, aux deux pignons.
                foreach (float side in new[] { -1f, 1f })
                    foreach (float x in new[] { -2.4f, 2.4f })
                    {
                        float y = Under(x) - 0.28f;
                        b.Beam(new Vector3(x, y - 1.1f, side * (D + o)), new Vector3(x, y, side * (RoofZ - 0.25f)), 0.12f, 0.12f, BMat.Beam);
                    }
                // Barre à neige (rondin) sur les toits en lauzes.
                if (st.Roof == BMat.RoofSlate)
                    foreach (float s in new[] { -1f, 1f })
                    {
                        float x = s * 4.3f;
                        float y = RoofTop(x) + 0.1f;
                        b.Cylinder(new Vector3(x, y, -RoofZ + 0.25f), new Vector3(x, y, RoofZ - 0.25f), 0.07f, 6, BMat.Beam);
                    }
            }

            // ---------------------------------------------------------- madriers croisés aux angles
            if (st.Logs && lod == 0)
            {
                for (float y = G + 0.2f; y < wallTop - 0.12f; y += 0.24f)
                    foreach (float sx in new[] { -1f, 1f })
                        foreach (float sz in new[] { -1f, 1f })
                        {
                            b.Box(new Vector3(sx * (W + o + 0.09f), y, sz * (D + o - 0.08f)), new Vector3(0.09f, 0.1f, 0.075f), BMat.Beam, null, Vector3.right);
                            b.Box(new Vector3(sx * (W + o - 0.08f), y, sz * (D + o + 0.09f)), new Vector3(0.075f, 0.1f, 0.09f), BMat.Beam, null, Vector3.forward);
                        }
            }

            // ---------------------------------------------------------- ouvertures
            var frame = BMat.Frame;
            BMat? sh = st.Shutter;
            var front = Vector3.forward;
            float zf = D, zfu = D + o;
            // Façade (+z) : porte et fenêtre au rez, porte-fenêtre et 2 fenêtres à l'étage.
            BuildingParts.Door(b, new Vector3(1.7f, 0.35f, zf), front, 1.0f, 2.05f, BMat.WoodV, BMat.Beam, lod);
            BuildingParts.Window(b, new Vector3(-1.7f, 1.55f, zf), front, 0.9f, 1.0f, sh, frame, lod);
            BuildingParts.Door(b, new Vector3(0f, 3.3f, zfu), front, 0.9f, 2.0f, BMat.WoodH, frame, lod, true);
            BuildingParts.Window(b, new Vector3(-2.6f, 4.55f, zfu), front, 0.85f, 1.05f, sh, frame, lod);
            BuildingParts.Window(b, new Vector3(2.6f, 4.55f, zfu), front, 0.85f, 1.05f, sh, frame, lod);
            if (st.GableBalcony)
                BuildingParts.Door(b, new Vector3(0f, 6.65f, zfu), front, 0.85f, 1.8f, BMat.WoodH, frame, lod, true);
            else
            {
                BuildingParts.Window(b, new Vector3(0f, 7.45f, zfu), front, 0.7f, 0.85f, sh, frame, lod);
            }
            // Arrière (−z).
            var back = Vector3.back;
            BuildingParts.Window(b, new Vector3(1.4f, 1.6f, -zf), back, 0.8f, 0.9f, sh, frame, lod);
            BuildingParts.Window(b, new Vector3(-2.2f, 4.55f, -zfu), back, 0.85f, 1.05f, sh, frame, lod);
            BuildingParts.Window(b, new Vector3(2.2f, 4.55f, -zfu), back, 0.85f, 1.05f, sh, frame, lod);
            BuildingParts.Window(b, new Vector3(0f, 7.3f, -zfu), back, 0.6f, 0.7f, null, frame, lod);
            // Longs pans (±x).
            float[] zs = st.SideWindows == 3 ? new[] { -3.4f, 0f, 3.4f } : new[] { -2.6f, 2.6f };
            foreach (float sx in new[] { -1f, 1f })
            {
                var n = new Vector3(sx, 0, 0);
                foreach (float z in zs)
                {
                    BuildingParts.Window(b, new Vector3(sx * W, 1.6f, z), n, 0.85f, 1.0f, sh, frame, lod);
                    BuildingParts.Window(b, new Vector3(sx * (W + o), 4.5f, z * 1.05f), n, 0.85f, 1.05f, sh, frame, lod);
                }
            }

            // ---------------------------------------------------------- balcons
            Balcony(b, -4.2f, 4.2f, zfu, 7.35f, 3.3f, 1.0f, lod, true);
            if (st.GableBalcony) Balcony(b, -1.75f, 1.75f, zfu, 6.85f, 6.6f, 0.9f, lod, false);

            // ---------------------------------------------------------- cheminée
            float cy0 = RoofTop(2.2f + 0.4f) - 0.4f;
            b.BoxMinMax(new Vector3(1.8f, cy0, -3.4f), new Vector3(2.6f, 10.5f, -2.6f), st.Chimney, skipBottom: true);
            b.BoxMinMax(new Vector3(1.72f, 10.5f, -3.48f), new Vector3(2.68f, 10.58f, -2.52f), BMat.Concrete, skipBottom: false);
            if (lod <= 1)
            {
                foreach (float x in new[] { 1.78f, 2.62f })
                    foreach (float z in new[] { -3.42f, -2.58f })
                        b.BoxMinMax(new Vector3(x - 0.04f, 10.58f, z - 0.04f), new Vector3(x + 0.04f, 10.72f, z + 0.04f), BMat.Stone);
            }
            // Chapeau à deux pans.
            var capTri = new[] { new Vector2(-0.6f, 0f), new Vector2(0.6f, 0f), new Vector2(0f, 0.13f) };
            b.Extrude(capTri, new Vector3(2.2f, 10.72f, -3.55f), Vector3.right, up, Vector3.forward, 1.1f, st.Roof == BMat.RoofSlate ? BMat.RoofSlate : BMat.RoofMetal);
            return b;
        }

        /// <summary>Balcon en façade (+z) : plancher, consoles, garde-corps sur 3 côtés.</summary>
        static void Balcony(BMesh b, float x0, float x1, float z0, float z1, float floorY, float railH, int lod, bool consoles)
        {
            var up = Vector3.up;
            b.BoxMinMax(new Vector3(x0, floorY - 0.15f, z0), new Vector3(x1, floorY, z1), BMat.WoodH, Vector3.right);
            if (consoles && lod <= 1)
                for (float x = x0 + 0.3f; x <= x1 - 0.2f; x += (x1 - x0 - 0.6f) / 3f)
                    b.Beam(new Vector3(x, floorY - 0.75f, z0), new Vector3(x, floorY - 0.15f, z1 - 0.1f), 0.12f, 0.14f, BMat.Beam);
            float zr = z1 - 0.06f;
            BuildingParts.Railing(b, new Vector3(x0 + 0.06f, floorY, zr), new Vector3(x1 - 0.06f, floorY, zr), Vector3.forward, railH, lod);
            BuildingParts.Railing(b, new Vector3(x0 + 0.06f, floorY, z0 + 0.05f), new Vector3(x0 + 0.06f, floorY, zr - 0.06f), Vector3.left, railH, lod);
            BuildingParts.Railing(b, new Vector3(x1 - 0.06f, floorY, zr - 0.06f), new Vector3(x1 - 0.06f, floorY, z0 + 0.05f), Vector3.right, railH, lod);
            if (lod <= 1)
                foreach (float x in new[] { x0 + 0.06f, x1 - 0.06f })
                    b.BoxMinMax(new Vector3(x - 0.07f, floorY, zr - 0.07f), new Vector3(x + 0.07f, floorY + railH + 0.04f, zr + 0.07f), BMat.Beam, up);
        }
    }
}
