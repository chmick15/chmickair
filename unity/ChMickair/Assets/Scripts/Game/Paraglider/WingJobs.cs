using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

// Calcul de la voile en Burst (sans allocation, sans objet managé) :
//   - WingPointsJob : position cible de chaque sommet et de chaque point d'attache (géométrie de WingMeshBuilder) ;
//   - DisplaceJob   : sommet = cible + déplacement interpolé du tissu souple (SoftCanopy).
// Les formules reprennent celles de WingMeshBuilder (profil, freins, fermetures, oreilles, étalage).
namespace ChMickair.Game.Glider
{
    /// <summary>Un sommet ou un point d'attache à calculer : colonne J, ligne de corde Row, extrados ou intrados,
    /// creux des caissons (Bump, BumpPow, SPos = 1 si la colonne est entre deux nervures).</summary>
    public struct PointItem
    {
        public int J, Row, Upper, SPos;
        public float Bump, BumpPow;
    }

    /// <summary>Constantes de la géométrie pour une image (voir WingMeshBuilder.UpdateShape).</summary>
    public struct WingConsts
    {
        public float ArcRadius, Thickness, YLowerRef, ArcCenterX, ArcCenterY, ArcCenterZ;
        public float CellW, EarsHinge, ArcHalfAngle, FoldHinge, FoldHy, YMax, FlatSpan;
        public float GroundY, LaidDistance, Stow, Time, TentM;
        public int LaidOut;
    }

    [BurstCompile(DisableSafetyChecks = true, FloatMode = FloatMode.Default)]
    public struct WingPointsJob : IJob
    {
        [ReadOnly] public NativeArray<PointItem> Items;
        [ReadOnly] public NativeArray<float> ColEta, ColChord, ColSinA, ColCosA, ColBrake, ColFold, ColEars;
        [ReadOnly] public NativeArray<float> RowX, RowYc, RowYt, RowThick, RowSm86, RowBrake2, RowFoldSm, RowOpenW;
        [ReadOnly] public NativeArray<int> RowFoldOn;
        public WingConsts C;
        [WriteOnly] public NativeArray<float3> Out;

        public void Execute()
        {
            for (int i = 0; i < Items.Length; i++) Out[i] = Point(Items[i]);
        }

        float3 Point(PointItem it)
        {
            int j = it.J, r = it.Row;
            bool upper = it.Upper != 0;
            float c = ColChord[j];
            float eta = ColEta[j];
            bool laid = C.LaidOut != 0;
            float fold = laid ? 0f : ColFold[j];
            float x = RowX[r];
            float yt = RowYt[r] * (1f - 0.8f * fold);
            float y = RowYc[r] * (1f - 0.6f * fold) + (upper ? yt : -yt);
            float bump = it.Bump;
            float yM = y * c + (upper ? 1f : -0.6f) * bump * 0.12f * C.CellW * RowThick[r] * (1f - fold);
            float uM = x * c - 0.018f * bump * RowSm86[r];
            // Freins : le bord de fuite s'abaisse (cambrure parabolique après la charnière).
            if (RowBrake2[r] > 0f) yM -= ColBrake[j] * 0.24f * c * RowBrake2[r];
            // Ouvertures : l'intrados avant est creusé vers la ligne moyenne.
            if (!upper && it.SPos != 0 && RowOpenW[r] >= 0f)
            {
                float w = it.BumpPow * RowOpenW[r];
                yM = math.lerp(yM, RowYc[r] * c + RowYt[r] * c * 0.2f, 0.9f * w);
                uM += 0.05f * c * w;
            }
            // Fermeture : l'avant du profil pivote autour d'une charnière à l'intrados et passe dessous.
            if (fold > 0.001f && RowFoldOn[r] != 0)
            {
                // Pli moins brusque (1,9 rad au lieu de 2,5) : l'avant se creuse sous la voile au lieu de se replier d'un bloc.
                float th = fold * 1.9f * RowFoldSm[r];
                float hu = C.FoldHinge * c, hy = C.FoldHy * c;
                float du = uM - hu, dy = yM - hy;
                float cs = math.cos(th), sn = math.sin(th);
                uM = hu + du * cs - dy * sn;
                yM = hy + du * sn + dy * cs;
                // Tissu froissé : plusieurs fréquences décalées (pas de motif régulier), plus marqué quand la voile est fermée.
                float wr = 0.5f * math.sin(eta * 61f + x * 23f) + 0.32f * math.sin(eta * 137f - x * 47f + 1.3f)
                         + 0.45f * math.sin(eta * 29f + x * 11f + 2.1f) + 0.2f * math.sin(eta * 211f + x * 79f);
                yM += fold * (0.010f + 0.012f * fold) * wr * c;
                uM += fold * 0.006f * math.sin(eta * 77f - x * 31f) * c;
            }
            if (laid) return LaidOutPoint(eta, uM, yM, c);

            float rad = C.ArcRadius - 0.5f * C.Thickness * c - C.YLowerRef * c + yM;
            float zLE = C.ArcCenterZ + c * 0.5f;
            var p = new float3(C.ArcCenterX + rad * ColSinA[j], C.ArcCenterY + rad * ColCosA[j], zLE - uM);
            // Oreilles : le bout replié se rabat SOUS la voile et vers l'arrière, à 1,5-2 m de la partie gonflée
            // (les A extérieures sont tirées, les suspentes détendues). Chaque colonne repliée est translatée vers
            // un rabat rectiligne issu de la charnière, de même longueur d'arc (pas d'étirement du tissu).
            float ears = ColEars[j];
            if (ears > 0f)
            {
                float side = eta < 0f ? -1f : 1f;
                float ah = side * C.EarsHinge * C.ArcHalfAngle;
                float rh = C.ArcRadius - 0.5f * C.Thickness * c;
                float hx = C.ArcCenterX + rh * math.sin(ah), hy = C.ArcCenterY + rh * math.cos(ah);
                float len = rh * math.max(0f, math.abs(C.ArcHalfAngle * eta) - math.abs(ah));   // longueur d'arc depuis la charnière
                float span = rh * C.ArcHalfAngle * (1f - C.EarsHinge);                          // longueur d'arc du repli complet
                float f = math.saturate(len / math.max(span, 1e-3f));
                // Rabat : sort un peu vers l'extérieur, descend d'un peu plus de la moitié de sa longueur, part vers l'arrière.
                float tx = side * 0.05f, ty = -0.6f, tz = -0.8f;
                // Battement léger des bouts (amplitude croissante vers le bout, seulement quand la voile est repliée).
                float fl = f * f * (0.035f * math.sin(C.Time * 5.3f + eta * 9f) + 0.02f * math.sin(C.Time * 8.1f - eta * 13f));
                float zc = C.ArcCenterZ + c * 0.5f;
                float cx = C.ArcCenterX + rh * math.sin(C.ArcHalfAngle * eta), cy = C.ArcCenterY + rh * math.cos(C.ArcHalfAngle * eta);
                float3 target = new float3(hx + tx * len, hy + ty * len + fl, zc + tz * len);
                float3 centre = new float3(cx, cy, zc);
                p += ears * (target - centre);
            }
            return p;
        }

        /// <summary>Voile étalée au sol (sol plat à GroundY : le relief est porté par le tissu). Pendant le rangement
        /// (Stow) le croissant se rassemble, se replie en accordéon, forme un paquet, puis rentre dans le sac.</summary>
        float3 LaidOutPoint(float eta, float uM, float yM, float c)
        {
            float f = math.clamp(C.Stow, 0f, 1f);
            float s1 = Smooth(0f, 0.35f, f);     // rassemblement en envergure
            float s2 = Smooth(0f, 0.7f, f);      // arc étalé → accordéon posé à plat
            float s4 = Smooth(0.85f, 1f, f);     // entrée dans le sac
            float rho0 = C.LaidDistance;
            float etaE = eta * (1f - 0.7f * s1);
            float beta = etaE * C.FlatSpan * 0.5f / (rho0 + c * 0.5f);
            float rho = rho0 + uM;
            float yMax = C.YMax * c;
            float wr = 0.012f * math.sin(eta * 37f + uM * 5f) + 0.008f * math.sin(eta * 91f - uM * 11f);
            float ax = math.sin(beta) * rho, az = -math.cos(beta) * rho;
            float h = C.GroundY + 0.025f + (yMax - yM) * 0.10f + math.abs(wr);
            // v25 : voile remise (TentM > 0) : les bords restent au sol, le centre monte en tente (vue seulement).
            float tent = C.TentM * (1f - eta * eta) * (1f - s2);
            h += tent;
            var arc = new float3(ax, h, az);
            if (f <= 0f) return arc;

            // Accordéon à plat : plis couchés, bord d'attaque vers le pilote, posé à 2,3 m devant lui.
            float roll = 1f - 0.35f * Smooth(0.6f, 0.9f, f);
            float t = (uM / c) * 4f;
            float ph = t - math.floor(t);
            float tri = 1f - math.abs(2f * ph - 1f);
            float px = eta * 1.6f * roll, pz = -2.3f + (0.5f - uM / c) * 0.9f;
            var pile = new float3(px, C.GroundY + 0.03f + 0.035f * tri + 0.15f * yM, pz);
            // Sac : dans le dos du pilote (repère pilote, hanches).
            var bag = new float3(eta * 0.04f, -0.12f + yM * 0.3f, -0.32f + (uM / c - 0.5f) * 0.08f);
            var p = math.lerp(arc, pile, s2);
            return math.lerp(p, bag, s4);
        }

        static float Smooth(float a, float b, float x)
        {
            float t = math.clamp((x - a) / (b - a), 0f, 1f);
            return t * t * (3f - 2f * t);
        }
    }

    /// <summary>Cible de chaque nœud du tissu = position cible du sommet correspondant.</summary>
    [BurstCompile(DisableSafetyChecks = true)]
    public struct GatherJob : IJob
    {
        [ReadOnly] public NativeArray<float3> Src;
        [ReadOnly] public NativeArray<int> Map;
        [WriteOnly] public NativeArray<float3> Dst;

        public void Execute()
        {
            for (int i = 0; i < Map.Length; i++) Dst[i] = Src[Map[i]];
        }
    }

    /// <summary>Sommet = cible + déplacement interpolé (quatre points du tissu, poids Ws). Mag : déplacement des attaches.</summary>
    [BurstCompile(DisableSafetyChecks = true, FloatMode = FloatMode.Default)]
    public struct DisplaceJob : IJob
    {
        [ReadOnly] public NativeArray<float3> Base;
        [ReadOnly] public NativeArray<float3> Off;
        [ReadOnly] public NativeArray<int> Idx;
        [ReadOnly] public NativeArray<float> W;
        public int Total;
        [WriteOnly] public NativeArray<float3> Out;
        [WriteOnly] public NativeArray<float> Mag;

        public void Execute()
        {
            for (int i = 0; i < Base.Length; i++)
            {
                int q = i * 4;
                float3 o = Off[Idx[q]] * W[q] + Off[Idx[q + 1]] * W[q + 1] + Off[Idx[q + 2]] * W[q + 2] + Off[Idx[q + 3]] * W[q + 3];
                Out[i] = Base[i] + o;
                if (i >= Total) Mag[i - Total] = math.length(o);
            }
        }
    }
}
