using System.Collections.Generic;
using ChMickair.Sim;
using UnityEngine;

// Corps FBX du pilote (décision client du 2026-12-14) : le squelette importé (Assets/Art/Pilot/Resources/PilotBodies) est piloté par la
// pose de PilotRig, sans Animator. Retargeting « exact » de la proposition (apercu-pilote.html, v17) :
//   - le bassin, la colonne et la tête sont posés en orientation (le bassin aussi en position : sa hanche est le point de pose) ;
//   - les membres sont conduits en ORIENTATION seulement (arc le plus court entre la direction de repos de l'os et la direction
//     articulation → articulation visée) ; les positions des os enfants en découlent (origines d'os = articulations réelles) ;
//   - la pose (épaule, coude, poignet, hanche, genou, cheville) est celle de PilotRig, calculée avec les LONGUEURS NATURELLES du rig
//     (IK à ces longueurs : les os ne s'étirent pas ; seul un étirement uniforme des jambes cale la hauteur de hanche) ;
//   - les épaules et les hanches de la pose sont les articulations réelles du rig (soudures exactes).
// Le maillage est scindé une fois par sexe en deux : corps (sans mains : les gants du jeu les remplacent) et tête (masquée en FPV).
// Rien n'est alloué par image.
namespace ChMickair.Game.Glider
{
    public sealed class PilotBodyFbx
    {
        // ------------------------------------------------------------------
        // Données partagées par sexe (chargées une fois)
        // ------------------------------------------------------------------

        sealed class Shared
        {
            public GameObject Prefab;
            public bool Woman;
            public Material Mat;
            public Mesh Body, Head;
            /// <summary>Corps avec les mains du modèle (personnages de la vallée : pas de gants).</summary>
            public Mesh BodyHands;
            /// <summary>Corps de la vue 1re personne : bras et jambes seuls (le buste vu de près est une pièce lisse de PilotRig).</summary>
            public Mesh BodyFp;
            public Texture2D Tex;
            // Repos, dans l'espace du corps (échelle 1, monde d'une instance posée à l'origine) : position et orientation des os.
            public readonly Vector3[] P = new Vector3[PilotBodyRig.BoneCount];
            public readonly Quaternion[] R = new Quaternion[PilotBodyRig.BoneCount];
            public readonly Vector3[] Dir = new Vector3[PilotBodyRig.BoneCount];   // vers l'os enfant (membres)
            public Vector3 Anchor;                                                  // milieu des hanches
            public float LenUpper, LenFore, LenThigh, LenShin;
            public float GroundY, AnkleRest;
            public float HeadBottomY, HeadTopY, HeadFrontZ, HeadHalfW;
            public PilotBodyFit Fit;
            // Atlas d'origine (RGBA, bas → haut), carte de zones et luminance moyenne par zone : recoloration par tenue (PilotAtlas).
            public int TexSize;
            public byte[] Pixels, Zones;
            public float[] AvgLum;
            // Surface du buste au repos, repère du buste (origine au milieu des hanches, échelle du jeu) : bacs de TorsoBin m de y = TorsoY0.
            public float[] TFront, TBack, THalf;
            public float TopY;
            // Bas de jambe du modèle (chaussures retirées) : distance du dernier sommet du tibia à la cheville le long du tibia, et rayon du tibia à cet endroit (échelle 1).
            public float ShinGap, ShinR;
            public float NeckY, NeckZ, NeckR;
            // Tête sous un casque, une casquette ou un bonnet : cheveux ramenés sous la coque (PilotHeadCover), un maillage par couvre-chef, créé à la demande.
            public Matrix4x4 MeshToWorld;
            public Vector3 EyeRel;   // œil du modèle dans le repère de l'os de la tête (m, à l'échelle du jeu)
            public readonly Dictionary<HeadCoverKind, Mesh> Covered = new Dictionary<HeadCoverKind, Mesh>();
        }

        /// <summary>Femme : hauteur (au-dessus des hanches, m) où le chemisier du modèle devient jupe.</summary>
        const float WomanHemY = 0.07f;
        const float TorsoBin = 0.02f, TorsoY0 = -0.12f;
        const int TorsoBins = 45;   // jusqu'à y = 0,76 m

        static readonly Shared[] Loaded = new Shared[2];
        static readonly bool[] Failed = new bool[2];
        /// <summary>Vrai : les rigs créés après utilisent le corps FBX quand il est disponible (repli procédural sinon).</summary>
        public static bool Enabled = true;
        /// <summary>Peau mise à jour même hors champ : nécessaire aux captures de l'éditeur (hors boucle de jeu, une peau non visible n'est pas recalculée).</summary>
        public static bool AlwaysSkin;
        /// <summary>Banc : coupe la conduite des os (PoseUpper, PoseLimbs) pour isoler son coût.</summary>
        public static bool BenchSkipDrive;

        /// <summary>Le corps FBX de ce sexe est-il disponible (assets présents et chargés) ?</summary>
        public static bool Available(PilotSex sex) => Enabled && Load(sex) != null;

        /// <summary>Maillages et mesures du corps (tests, bancs) : triangles du corps, de la tête.</summary>
        public static bool Stats(PilotSex sex, out int bodyTris, out int headTris, out int verts)
        {
            var s = Load(sex);
            bodyTris = headTris = verts = 0;
            if (s == null) return false;
            bodyTris = s.Body.triangles.Length / 3; headTris = s.Head.triangles.Length / 3; verts = s.Body.vertexCount;
            return true;
        }

        static void Kill(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
        }

        static Shared Load(PilotSex sex)
        {
            int si = (int)sex;
            if (Loaded[si] != null && Loaded[si].Prefab != null && Loaded[si].Body != null) return Loaded[si];
            if (Failed[si]) return null;
            var prefab = Resources.Load<GameObject>(PilotBodyRig.ResourcePath(sex));
            var tex = Resources.Load<Texture2D>(PilotBodyRig.TexturePath(sex));
            if (prefab == null || tex == null)
            {
                Failed[si] = true;
                Debug.LogWarning("[Ch'Mickair] Corps FBX introuvable (" + PilotBodyRig.ResourcePath(sex) + ") : pilote procédural.");
                return null;
            }
            var go = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            try
            {
                var smr = go.GetComponentInChildren<SkinnedMeshRenderer>();
                if (smr == null || smr.sharedMesh == null || !smr.sharedMesh.isReadable) throw new System.Exception("maillage absent ou illisible");
                var s = new Shared { Prefab = prefab, Woman = sex == PilotSex.Woman };
                var map = new Dictionary<string, Transform>();
                foreach (var t in go.GetComponentsInChildren<Transform>(true)) map[t.name] = t;
                for (int b = 0; b < PilotBodyRig.BoneCount; b++)
                {
                    string n = PilotBodyRig.BoneName(sex, (PilotBone)b);
                    if (!map.TryGetValue(n, out var tr)) throw new System.Exception("os introuvable : " + n);
                    s.P[b] = tr.position;
                    s.R[b] = tr.rotation;
                }
                for (int side = 0; side < 2; side++)
                    for (int j = 0; j < 2; j++)
                    {
                        int a = (int)PilotBodyRig.Arm(side, j), c = (int)PilotBodyRig.Arm(side, j + 1);
                        s.Dir[a] = (s.P[c] - s.P[a]).normalized;
                        a = (int)PilotBodyRig.Leg(side, j); c = (int)PilotBodyRig.Leg(side, j + 1);
                        s.Dir[a] = (s.P[c] - s.P[a]).normalized;
                    }
                s.Anchor = (s.P[(int)PilotBone.ThighL] + s.P[(int)PilotBone.ThighR]) * 0.5f;
                s.LenUpper = Avg((s.P[(int)PilotBone.ForearmL] - s.P[(int)PilotBone.UpperArmL]).magnitude, (s.P[(int)PilotBone.ForearmR] - s.P[(int)PilotBone.UpperArmR]).magnitude);
                s.LenFore = Avg((s.P[(int)PilotBone.HandL] - s.P[(int)PilotBone.ForearmL]).magnitude, (s.P[(int)PilotBone.HandR] - s.P[(int)PilotBone.ForearmR]).magnitude);
                s.LenThigh = Avg((s.P[(int)PilotBone.ShinL] - s.P[(int)PilotBone.ThighL]).magnitude, (s.P[(int)PilotBone.ShinR] - s.P[(int)PilotBone.ThighR]).magnitude);
                s.LenShin = Avg((s.P[(int)PilotBone.FootL] - s.P[(int)PilotBone.ShinL]).magnitude, (s.P[(int)PilotBone.FootR] - s.P[(int)PilotBone.ShinR]).magnitude);
                SplitMesh(smr, s);
                // Sol et tête : mesures sur les sommets au repos (espace monde d'une instance posée à l'origine).
                var src = smr.sharedMesh;
                var verts = src.vertices;
                var bw = src.boneWeights;
                var m = smr.transform.localToWorldMatrix;
                float minY = float.MaxValue, hb = float.MaxValue, ht = float.MinValue, hf = float.MinValue, hw = 0f;
                for (int i = 0; i < verts.Length; i++)
                {
                    var p = m.MultiplyPoint3x4(verts[i]);
                    minY = Mathf.Min(minY, p.y);
                    if (PilotBodyRig.IsHeadBone(smr.bones[bw[i].boneIndex0].name))
                    {
                        hb = Mathf.Min(hb, p.y); ht = Mathf.Max(ht, p.y); hf = Mathf.Max(hf, p.z); hw = Mathf.Max(hw, Mathf.Abs(p.x));
                    }
                }
                s.GroundY = minY;
                s.AnkleRest = Avg(s.P[(int)PilotBone.FootL].y, s.P[(int)PilotBone.FootR].y) - minY;
                s.HeadBottomY = hb; s.HeadTopY = ht; s.HeadFrontZ = hf; s.HeadHalfW = hw;
                s.MeshToWorld = m;
                s.Fit = PilotBodyRig.Fit(sex, s.LenThigh + s.LenShin, PilotBodyRig.BootAnkle / PilotBodyRig.BodyScale(sex));   // bottes du jeu (9 cm) à la place des chaussures du modèle
                s.EyeRel = new Vector3(0f, (hb + 0.5f * (ht - hb)) - s.P[(int)PilotBone.Head].y, (hf - 0.04f) - s.P[(int)PilotBone.Head].z) * s.Fit.Scale;
                s.Mat = GliderMaterials.Textured("PilotFbx" + sex, tex, 0.12f, true);   // double face : de l'intérieur (cou ouvert en vue 1re personne), le vêtement ne s'efface pas
                s.Tex = tex;
                BuildZones(smr, s, tex, m, hf, hb, ht);
                MeasureTorso(smr, s, m, sex);
                MeasureShin(smr, s, m, sex);
                Debug.Log("[Ch'Mickair] Corps FBX " + sex + " : os " + PilotBodyRig.BoneCount + ", cuisse " + s.LenThigh.ToString("F3") + " tibia " + s.LenShin.ToString("F3")
                          + " bras " + s.LenUpper.ToString("F3") + " avant-bras " + s.LenFore.ToString("F3") + " cheville " + s.AnkleRest.ToString("F3")
                          + " échelle " + s.Fit.Scale.ToString("F3") + " étirement jambes " + s.Fit.LegStretch.ToString("F3")
                          + " manchon " + s.ShinGap.ToString("F3") + "/" + s.ShinR.ToString("F3") + " buste haut " + s.TopY.ToString("F3")
                          + " tête y " + hb.ToString("F3") + ".." + ht.ToString("F3") + " avant z " + hf.ToString("F3") + " demi-largeur " + hw.ToString("F3"));
                Loaded[si] = s;
                return s;
            }
            catch (System.Exception e)
            {
                Failed[si] = true;
                Debug.LogWarning("[Ch'Mickair] Corps FBX inutilisable (" + e.Message + ") : pilote procédural.");
                return null;
            }
            finally { Kill(go); }
        }

        static float Avg(float a, float b) => (a + b) * 0.5f;

        // ------------------------------------------------------------------
        // Tenue : zones de l'atlas, surface du buste
        // ------------------------------------------------------------------

        static void BuildZones(SkinnedMeshRenderer smr, Shared s, Texture2D tex, Matrix4x4 m, float headFront, float headBottom, float headTop)
        {
            if (tex.width != tex.height || tex.width < 16) return;
            Color32[] px;
            try { px = tex.GetPixels32(); }
            catch (System.Exception) { return; }   // texture non lisible : pas de recoloration (atlas d'origine)
            int size = tex.width;
            s.TexSize = size;
            s.Pixels = new byte[size * size * 4];
            for (int i = 0; i < px.Length; i++) { s.Pixels[i * 4] = px[i].r; s.Pixels[i * 4 + 1] = px[i].g; s.Pixels[i * 4 + 2] = px[i].b; s.Pixels[i * 4 + 3] = 255; }
            var src = smr.sharedMesh;
            var tri = src.triangles; var uv = src.uv; var verts = src.vertices; var bw = src.boneWeights; var bones = smr.bones;
            float rear = float.MaxValue;
            for (int i = 0; i < verts.Length; i++)
                if (PilotBodyRig.IsHeadBone(bones[bw[i].boneIndex0].name)) rear = Mathf.Min(rear, m.MultiplyPoint3x4(verts[i]).z);
            float zc = 0.5f * (headFront + rear);
            var zones = new byte[size * size];
            // Mains (personnages de la vallée) : peau, posées d'abord ; toute autre zone sur un texel partagé l'emporte.
            for (int i = 0; i < tri.Length; i += 3)
            {
                int a = tri[i], b = tri[i + 1], c = tri[i + 2];
                if (!PilotBodyRig.IsHandBone(bones[bw[a].boneIndex0].name) && !PilotBodyRig.IsHandBone(bones[bw[b].boneIndex0].name) && !PilotBodyRig.IsHandBone(bones[bw[c].boneIndex0].name)) continue;
                PilotAtlas.Rasterize(zones, size, uv[a].x, uv[a].y, uv[b].x, uv[b].y, uv[c].x, uv[c].y, PilotZone.Skin);
            }
            // Ordre : le haut, le bas, puis la peau et les cheveux (la peau passe en dernier sur un texel partagé).
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < tri.Length; i += 3)
                {
                    int a = tri[i], b = tri[i + 1], c = tri[i + 2];
                    string na = bones[bw[a].boneIndex0].name, nb = bones[bw[b].boneIndex0].name, nc = bones[bw[c].boneIndex0].name;
                    if (PilotBodyRig.IsHandBone(na) || PilotBodyRig.IsHandBone(nb) || PilotBodyRig.IsHandBone(nc)) continue;
                    if ((PilotAtlas.IsFootBone(na) || PilotAtlas.IsFootBone(nb) || PilotAtlas.IsFootBone(nc)) && BelowAnkle(s, src, m, a, b, c)) continue;
                    // vote par sommet : 0 haut, 1 jambes, 2 bassin, 3 tête, 4 cou, 5 bras
                    int[] votes = new int[7];
                    int first = -1;
                    foreach (var n in new[] { na, nb, nc })
                    {
                        var zb = PilotAtlas.IsFootBone(n) ? PilotZone.Legs : PilotAtlas.ZoneOfBone(n);
                        int cat = PilotBodyRig.IsHeadBone(n) ? 3 : PilotBodyRig.IsNeckBone(n) ? 4 : PilotAtlas.IsPelvis(n) ? 2
                                  : zb == PilotZone.Legs ? 1 : zb == PilotZone.Sleeve ? 5 : zb == PilotZone.Forearm ? 6 : 0;
                        votes[cat]++;
                        if (first < 0) first = cat;
                    }
                    int best = first;
                    for (int cat = 0; cat < 7; cat++) if (votes[cat] > votes[best]) best = cat;
                    var ua = uv[a]; var ub = uv[b]; var uc = uv[c];
                    PilotZone z;
                    if (best == 0) z = PilotZone.Top;
                    else if (best == 1) z = LegBand(s, m, verts, a, b, c);
                    else if (best == 5 || best == 6) z = ArmBand(s, m, verts, a, b, c);
                    else if (best == 2)
                    {
                        int tx = Mathf.Clamp((int)((ua.x + ub.x + uc.x) / 3f * size), 0, size - 1), ty = Mathf.Clamp((int)((ua.y + ub.y + uc.y) / 3f * size), 0, size - 1);
                        int o = (ty * size + tx) * 4;
                        z = PilotAtlas.PelvisZone(s.Woman, s.Pixels[o], s.Pixels[o + 1], s.Pixels[o + 2]);
                        
                    }
                    else
                    {
                        var cen = (m.MultiplyPoint3x4(verts[a]) + m.MultiplyPoint3x4(verts[b]) + m.MultiplyPoint3x4(verts[c])) / 3f;
                        bool hair = best == 3 && (cen.y > headBottom + 0.80f * (headTop - headBottom) || cen.z < zc - 0.01f);
                        z = hair ? PilotZone.Hair : PilotZone.Skin;
                    }
                    if (s.Woman && (z == PilotZone.Top || z == PilotZone.Bottom || z == PilotZone.Legs) && best != 1)
                    {
                        // Chemisier / jupe : coupe horizontale (le classement par couleur ou par os donnait un ourlet en dents de scie).
                        float cy = (m.MultiplyPoint3x4(verts[a]).y + m.MultiplyPoint3x4(verts[b]).y + m.MultiplyPoint3x4(verts[c]).y) / 3f;
                        z = (cy - s.Anchor.y) * s.Fit.Scale > WomanHemY ? PilotZone.Top : PilotZone.Legs;   // jupe peinte à plat comme les jambes (son atlas est noir)
                    }
                    bool late = z == PilotZone.Skin || z == PilotZone.Hair;
                    if ((pass == 1) != late) continue;
                    PilotAtlas.Rasterize(zones, size, ua.x, ua.y, ub.x, ub.y, uc.x, uc.y, z);
                }
            PilotAtlas.Dilate(zones, size, 2);
            s.Zones = zones;
            s.AvgLum = PilotAtlas.AverageLum(s.Pixels, zones, size);
        }


        /// <summary>Bas du tibia au repos (après le retrait des chaussures du modèle) : le pantalon s'arrête au-dessus de la botte ; un manchon de jambe du jeu comble l'écart
        /// (distance du dernier sommet du tibia à la cheville le long du tibia, et rayon du tibia à cet endroit, échelle 1).</summary>
        static void MeasureShin(SkinnedMeshRenderer smr, Shared s, Matrix4x4 m, PilotSex sex)
        {
            var src = smr.sharedMesh;
            var verts = src.vertices; var bw = src.boneWeights; var bones = smr.bones;
            var used = new HashSet<int>(s.Body.triangles);
            float gapSum = 0f, rSum = 0f; int cnt = 0;
            for (int side = 0; side < 2; side++)
            {
                string shinName = PilotBodyRig.BoneName(sex, PilotBodyRig.Leg(side, 1));
                var dir = s.Dir[(int)PilotBodyRig.Leg(side, 1)];
                var ank = s.P[(int)PilotBodyRig.Leg(side, 2)];
                float gap = float.MaxValue;
                foreach (int v in used)
                {
                    if (bones[bw[v].boneIndex0].name != shinName) continue;
                    gap = Mathf.Min(gap, Vector3.Dot(ank - m.MultiplyPoint3x4(verts[v]), dir));
                }
                if (gap == float.MaxValue) continue;
                float r = 0f; int n = 0;
                foreach (int v in used)
                {
                    if (bones[bw[v].boneIndex0].name != shinName) continue;
                    var w = m.MultiplyPoint3x4(verts[v]);
                    float t = Vector3.Dot(ank - w, dir);
                    if (t > gap + 0.05f) continue;
                    r += (w - (ank - dir * t)).magnitude; n++;
                }
                if (n == 0) continue;
                gapSum += gap; rSum += r / n; cnt++;
            }
            s.ShinGap = cnt > 0 ? Mathf.Max(0f, gapSum / cnt) : 0.02f;
            s.ShinR = cnt > 0 ? rSum / cnt : 0.04f;
        }

        /// <summary>Surface du buste au repos (repère du buste du jeu) : devant, derrière, demi-largeur par tranche de 2 cm, et haut des épaules.</summary>
        static void MeasureTorso(SkinnedMeshRenderer smr, Shared s, Matrix4x4 m, PilotSex sex)
        {
            var src = smr.sharedMesh;
            var verts = src.vertices; var bw = src.boneWeights; var bones = smr.bones;
            float k = s.Fit.Scale, raise = PilotBodyRig.ChestRaise(sex);
            s.TFront = new float[TorsoBins]; s.TBack = new float[TorsoBins]; s.THalf = new float[TorsoBins];
            for (int i = 0; i < TorsoBins; i++) { s.TFront[i] = float.NaN; s.TBack[i] = float.NaN; s.THalf[i] = float.NaN; }
            float top = float.MinValue;
            for (int i = 0; i < verts.Length; i++)
            {
                string n = bones[bw[i].boneIndex0].name.ToLowerInvariant();
                bool torso = n.StartsWith("spine") || n.StartsWith("chest") || PilotAtlas.IsPelvis(n);
                bool shoulder = n.StartsWith("shoulder");
                if (!torso && !shoulder) continue;
                var p = m.MultiplyPoint3x4(verts[i]);
                float y = (p.y - s.Anchor.y) * k, x = (p.x - s.Anchor.x) * k, z = (p.z - s.Anchor.z) * k;
                // Le thorax est rehaussé (la peau s'étire) : les sommets pesés sur le thorax, les épaules ou plus haut montent de ChestRaise.
                float w = 0f;
                var b = bw[i];
                w += Rises(bones[b.boneIndex0].name) ? b.weight0 : 0f; w += Rises(bones[b.boneIndex1].name) ? b.weight1 : 0f;
                w += Rises(bones[b.boneIndex2].name) ? b.weight2 : 0f; w += Rises(bones[b.boneIndex3].name) ? b.weight3 : 0f;
                y += raise * w;
                float ax = Mathf.Abs(x);
                if (ax >= 0.08f && ax <= 0.16f) top = Mathf.Max(top, y);
                if (!torso) continue;
                int bin = Mathf.RoundToInt((y - TorsoY0) / TorsoBin);
                if (bin < 0 || bin >= TorsoBins) continue;
                s.TFront[bin] = float.IsNaN(s.TFront[bin]) ? z : Mathf.Max(s.TFront[bin], z);
                s.TBack[bin] = float.IsNaN(s.TBack[bin]) ? -z : Mathf.Max(s.TBack[bin], -z);
                s.THalf[bin] = float.IsNaN(s.THalf[bin]) ? ax : Mathf.Max(s.THalf[bin], ax);
            }
            s.TopY = top;
            // Cou : bas du cou (y), centre (z) et rayon, repère du buste : le col (pull, veste haute) s'y pose.
            float ny = float.MaxValue, nzSum = 0f; int nn = 0;
            var neckPts = new List<Vector3>();
            for (int i = 0; i < verts.Length; i++)
            {
                if (!PilotBodyRig.IsNeckBone(bones[bw[i].boneIndex0].name)) continue;
                var p = m.MultiplyPoint3x4(verts[i]);
                var q = new Vector3((p.x - s.Anchor.x) * k, (p.y - s.Anchor.y) * k + raise, (p.z - s.Anchor.z) * k);
                neckPts.Add(q); ny = Mathf.Min(ny, q.y);
            }
            float rSum = 0f; nzSum = 0f;
            foreach (var q in neckPts) if (q.y < ny + 0.03f) { nzSum += q.z; nn++; }
            if (nn > 0)
            {
                float zc = nzSum / nn;
                foreach (var q in neckPts) if (q.y < ny + 0.03f) rSum += new Vector2(q.x, q.z - zc).magnitude;
                s.NeckY = ny; s.NeckZ = zc; s.NeckR = rSum / nn;
            }
            else { s.NeckY = top; s.NeckZ = 0f; s.NeckR = 0.055f; }
            Fill(s.TFront); Fill(s.TBack); Fill(s.THalf);
        }

        static bool Rises(string n)
        {
            n = n.ToLowerInvariant();
            return n.StartsWith("chest") || n.StartsWith("shoulder") || n.StartsWith("upper_arm") || n.StartsWith("forearm") || n.StartsWith("neck") || n.StartsWith("head") || n.StartsWith("hand");
        }

        /// <summary>Comble les tranches vides (voisin le plus proche) puis lisse sur trois tranches.</summary>
        static void Fill(float[] a)
        {
            int n = a.Length;
            var tmp = new float[n];
            for (int i = 0; i < n; i++)
            {
                if (!float.IsNaN(a[i])) { tmp[i] = a[i]; continue; }
                float v = 0f; bool ok = false;
                for (int d = 1; d < n && !ok; d++)
                {
                    if (i - d >= 0 && !float.IsNaN(a[i - d])) { v = a[i - d]; ok = true; }
                    else if (i + d < n && !float.IsNaN(a[i + d])) { v = a[i + d]; ok = true; }
                }
                tmp[i] = v;
            }
            for (int i = 0; i < n; i++)
                a[i] = (tmp[Mathf.Max(0, i - 1)] + tmp[i] * 2f + tmp[Mathf.Min(n - 1, i + 1)]) * 0.25f;
        }

        // ------------------------------------------------------------------
        // Cache des tenues : une texture cuite par combinaison de couleurs (jamais par image)
        // ------------------------------------------------------------------

        static readonly Dictionary<string, Material> Looks = new Dictionary<string, Material>();
        static readonly List<string> LookOrder = new List<string>();
        const int MaxLooks = 40;
        /// <summary>Textures cuites (tests, bancs) : nombre de cuissons depuis le début et de combinaisons gardées.</summary>
        public static int LookBakes { get; private set; }
        public static int LookCount => Looks.Count;

        static Material LookMaterial(Shared s, PilotSex sex, in PilotAtlasLook look)
        {
            string key = sex + "|" + look.Key();
            if (Looks.TryGetValue(key, out var mat) && mat != null) return mat;
            var dst = new byte[s.Pixels.Length];
            PilotAtlas.Bake(s.Pixels, dst, s.Zones, s.TexSize, s.AvgLum, look);
            var tex = new Texture2D(s.TexSize, s.TexSize, TextureFormat.RGBA32, true, false) { name = "PilotAtlas_" + key, anisoLevel = 4, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixelData(dst, 0);
            tex.Apply(true, true);
            mat = new Material(s.Mat) { name = "PilotFbx_" + key };
            mat.SetTexture("_BaseMap", tex);
            LookBakes++;
            Looks[key] = mat;
            LookOrder.Add(key);
            if (LookOrder.Count > MaxLooks) Evict();
            return mat;
        }

        /// <summary>Retire les plus anciennes combinaisons (celles que plus aucune peau n'utilise).</summary>
        static void Evict()
        {
            var used = new HashSet<Material>();
            foreach (var r in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)) used.Add(r.sharedMaterial);
            for (int i = 0; i < LookOrder.Count && LookOrder.Count > MaxLooks * 3 / 4; )
            {
                string k = LookOrder[i];
                if (Looks.TryGetValue(k, out var m) && m != null && used.Contains(m)) { i++; continue; }
                if (m != null) { var t = m.GetTexture("_BaseMap"); Kill(m); Kill(t); }
                Looks.Remove(k);
                LookOrder.RemoveAt(i);
            }
        }

        /// <summary>Vide le cache des tenues (changement de scène, banc).</summary>
        public static void ClearLooks()
        {
            foreach (var kv in Looks) if (kv.Value != null) { var t = kv.Value.GetTexture("_BaseMap"); Kill(kv.Value); Kill(t); }
            Looks.Clear(); LookOrder.Clear();
        }

        // ------------------------------------------------------------------
        // Cheveux sous un casque / une casquette / un bonnet
        // ------------------------------------------------------------------

        /// <summary>Tête du modèle dont les sommets (cheveux, tempes) qui dépassent au-dessus du bord de la coque du couvre-chef sont ramenés dessous (PilotHeadCover). Ce qui est sous le bord de la
        /// coque (visage, nuque, queue de cheval) ne bouge pas ; le visage, plus petit que la coque, n'est pas touché. Un maillage par couvre-chef et par sexe, partagé et créé à la première demande.</summary>
        static Mesh CoveredHead(Shared s, HeadCoverKind kind)
        {
            var shell = PilotHeadCover.Shell(kind);
            if (shell == null) return s.Head;
            if (s.Covered.TryGetValue(kind, out var cached) && cached != null) return cached;
            var src = s.Head;
            var verts = src.vertices; var uv = src.uv; var tri = src.triangles;
            var used = new HashSet<int>(tri);
            var m = s.MeshToWorld; var inv = m.inverse;
            float k = s.Fit.Scale;
            var head = s.P[(int)PilotBone.Head];
            var attach = s.EyeRel - ProcEye;
            int moved = 0;
            foreach (int i in used)
            {
                var q = (m.MultiplyPoint3x4(verts[i]) - head) * k - attach;   // repère de la tête du jeu (m)
                float x = q.x, y = q.y, z = q.z;
                if (!shell.Tuck(ref x, ref y, ref z, PilotHeadCover.Shrink)) continue;
                verts[i] = inv.MultiplyPoint3x4((new Vector3(x, y, z) + attach) / k + head);
                moved++;
            }
            var mesh = new Mesh { name = src.name + "_" + kind, indexFormat = UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.vertices = verts; mesh.normals = src.normals; mesh.uv = uv; mesh.boneWeights = src.boneWeights; mesh.bindposes = src.bindposes;
            mesh.SetTriangles(tri, 0);
            mesh.bounds = src.bounds;
            mesh.UploadMeshData(false);
            s.Covered[kind] = mesh;
            Debug.Log("[Ch'Mickair] Cheveux sous " + kind + " (" + (s.Woman ? "femme" : "homme") + ") : " + moved + " sommets ramenés sous la coque");
            return mesh;
        }

        /// <summary>Met la tête du modèle sous ce couvre-chef : les cheveux qui dépassent au-dessus de la coque sont ramenés dessous.</summary>
        public void SetHeadCover(HeadCoverKind kind)
        {
            if (kind == _cover && HeadRenderer.sharedMesh != null) return;
            _cover = kind;
            HeadRenderer.sharedMesh = CoveredHead(_s, kind);
        }
        HeadCoverKind _cover = HeadCoverKind.None;

        /// <summary>La tenue (haut, bas, peau, cheveux) est-elle recolorable ? (atlas lisible ; sinon l'atlas d'origine est gardé.)</summary>
        public static bool Recolorable(PilotSex sex) { var s = Load(sex); return s != null && s.Pixels != null; }


        /// <summary>Scinde le maillage : sans les triangles de la main (gants du jeu) ni du pied (chaussures du jeu), puis tête et cou (≥ 1 sommet sur ces os) et corps.</summary>
        static void SplitMesh(SkinnedMeshRenderer smr, Shared s)
        {
            var src = smr.sharedMesh;
            var m = smr.transform.localToWorldMatrix;
            var tri = src.triangles;
            var bw = src.boneWeights;
            var bones = smr.bones;
            var sv = src.vertices;
            float capMinY = float.MaxValue;
            for (int i = 0; i < sv.Length; i++)
                if (PilotBodyRig.IsNeckBone(bones[bw[i].boneIndex0].name)) capMinY = Mathf.Min(capMinY, m.MultiplyPoint3x4(sv[i]).y);
            var body = new List<int>(tri.Length);
            var head = new List<int>(tri.Length / 4);
            var hands = new List<int>();
            for (int i = 0; i < tri.Length; i += 3)
            {
                int a = tri[i], b = tri[i + 1], c = tri[i + 2];
                string na = bones[bw[a].boneIndex0].name, nb = bones[bw[b].boneIndex0].name, nc = bones[bw[c].boneIndex0].name;
                if (PilotBodyRig.IsHandBone(na) || PilotBodyRig.IsHandBone(nb) || PilotBodyRig.IsHandBone(nc)) { hands.Add(a); hands.Add(b); hands.Add(c); continue; }
                // Chaussures du modèle (baskets, talons hauts) retirées : les chaussures de randonnée du jeu les remplacent.
                if ((PilotAtlas.IsFootBone(na) || PilotAtlas.IsFootBone(nb) || PilotAtlas.IsFootBone(nc)) && BelowAnkle(s, src, m, a, b, c)) continue;
                // Tête : triangles touchant la tête ou le cou (la calotte de peau du haut du cou en fait partie : masquée en vue 1re personne).
                int h = (HeadOrNeck(na) ? 1 : 0) + (HeadOrNeck(nb) ? 1 : 0) + (HeadOrNeck(nc) ? 1 : 0);
                if (h == 0 && capMinY < float.MaxValue)
                {
                    // Calotte de peau au bas du cou (bouchon du col, visible de l'intérieur en vue 1re personne) : triangles centrés, au niveau du bas du cou, dans le maillage de la tête (masqué en FPV).
                    var va = m.MultiplyPoint3x4(sv[a]); var vb = m.MultiplyPoint3x4(sv[b]); var vc = m.MultiplyPoint3x4(sv[c]);
                    float lo = Mathf.Min(va.y, Mathf.Min(vb.y, vc.y));
                    float ax = Mathf.Abs((va.x + vb.x + vc.x) / 3f);
                    if (lo >= capMinY - 0.03f && ax < 0.10f) h = 1;
                }
                var dst = h >= 1 ? head : body;
                dst.Add(a); dst.Add(b); dst.Add(c);
            }
            var slim = SlimArms(smr, s, m);
            s.Body = Derive(src, body, src.name + "_corps", slim);
            s.Head = Derive(src, head, src.name + "_tete", slim);
            var limbs = new List<int>(body.Count);
            for (int i = 0; i < body.Count; i += 3)
            {
                bool trunk = false;
                for (int e = 0; e < 3; e++) trunk |= IsTrunk(bones[bw[body[i + e]].boneIndex0].name);
                // Bout de la manche du modèle : il traversait le gant détaillé ; la manche de PilotRig le recouvre jusque-là.
                var cen = (m.MultiplyPoint3x4(sv[body[i]]) + m.MultiplyPoint3x4(sv[body[i + 1]]) + m.MultiplyPoint3x4(sv[body[i + 2]])) / 3f;
                for (int side = 0; side < 2 && !trunk; side++)
                {
                    var el = s.P[(int)PilotBodyRig.Arm(side, 1)]; var wr = s.P[(int)PilotBodyRig.Arm(side, 2)];
                    var ax = wr - el; float al = Vector3.Dot(cen - wr, ax.normalized);
                    if (al > -0.065f && (cen - wr).magnitude < 0.16f) trunk = true;
                }
                if (!trunk) { limbs.Add(body[i]); limbs.Add(body[i + 1]); limbs.Add(body[i + 2]); }
            }
            s.BodyFp = Derive(src, limbs, src.name + "_membres", slim);
            SmoothNormals(s.BodyFp);
            hands.AddRange(body);
            s.BodyHands = Derive(src, hands, src.name + "_corps_mains", slim);
        }


        /// <summary>Bras et épaules plus minces (au repos, dans le maillage : aucun cisaillement au skinning) : les bras du modèle sont plus épais que les capsules sur lesquelles
        /// l'IK règle le dégagement des élévateurs ; chaque sommet est ramené vers l'axe de son os, de ArmSlim (haut du bras, deltoïde) et ForearmSlim (avant-bras).</summary>
        public const float ArmSlim = 0.84f, ForearmSlim = 0.88f, DeltoidSlim = 0.80f;

        static Vector3[] SlimArms(SkinnedMeshRenderer smr, Shared s, Matrix4x4 m)
        {
            var src = smr.sharedMesh;
            var verts = src.vertices; var bw = src.boneWeights; var bones = smr.bones;
            var inv = m.inverse;
            var map = new Dictionary<string, int>();
            for (int b = 0; b < PilotBodyRig.BoneCount; b++) map[PilotBodyRig.BoneName(s.Woman ? PilotSex.Woman : PilotSex.Man, (PilotBone)b)] = b;
            for (int i = 0; i < verts.Length; i++)
            {
                float wUp = 0f, wFore = 0f; int side = 0;
                var bwi = bw[i];
                for (int k = 0; k < 4; k++)
                {
                    float w = k == 0 ? bwi.weight0 : k == 1 ? bwi.weight1 : k == 2 ? bwi.weight2 : bwi.weight3;
                    int bi = k == 0 ? bwi.boneIndex0 : k == 1 ? bwi.boneIndex1 : k == 2 ? bwi.boneIndex2 : bwi.boneIndex3;
                    if (w <= 0f || !map.TryGetValue(bones[bi].name, out int role)) continue;
                    var pb = (PilotBone)role;
                    if (pb == PilotBone.UpperArmL || pb == PilotBone.UpperArmR) { wUp += w; side = PilotBodyRig.SideOf(pb) < 0 ? 0 : 1; }
                    else if (pb == PilotBone.ForearmL || pb == PilotBone.ForearmR) { wFore += w; side = PilotBodyRig.SideOf(pb) < 0 ? 0 : 1; }
                }
                if (wUp <= 0f && wFore <= 0f) continue;
                var p = m.MultiplyPoint3x4(verts[i]);
                // axe : épaule → coude pour le haut du bras, coude → poignet pour l'avant-bras
                var a0 = s.P[(int)PilotBodyRig.Arm(side, 0)]; var a1 = s.P[(int)PilotBodyRig.Arm(side, 1)]; var a2 = s.P[(int)PilotBodyRig.Arm(side, 2)];
                float f = 1f - wUp * (1f - ArmSlim) - wFore * (1f - ForearmSlim);
                var axis = wUp >= wFore ? (a1 - a0).normalized : (a2 - a1).normalized;
                var org = wUp >= wFore ? a0 : a1;
                if (wUp > wFore)
                {
                    // Deltoïde : le dessus de l'épaule (premier tiers du bras) est aminci davantage : c'est là que la peau touche l'élévateur en virage.
                    float tt = Vector3.Dot(p - a0, axis) / Mathf.Max(1e-3f, (a1 - a0).magnitude);
                    f *= Mathf.Lerp(DeltoidSlim, 1f, Mathf.Clamp01(tt / 0.35f));
                }
                var rel = p - org;
                var along = axis * Vector3.Dot(rel, axis);
                verts[i] = inv.MultiplyPoint3x4(org + along + (rel - along) * f);
            }
            return verts;
        }

        /// <summary>Triangle de chaussure à retirer : son centre est à moins de 2 cm au-dessus de la cheville (ou en dessous). Ce qui monte plus haut (col de la chaussure,
        /// sangle) reste et prend la couleur du pantalon : la jambe descend jusque dans la botte du jeu, sans espace.</summary>
        static bool BelowAnkle(Shared s, Mesh src, Matrix4x4 m, int a, int b, int c)
        {
            var v = src.vertices;
            var cen = (m.MultiplyPoint3x4(v[a]) + m.MultiplyPoint3x4(v[b]) + m.MultiplyPoint3x4(v[c])) / 3f;
            int side = cen.x < 0f ? 0 : 1;
            var ank = s.P[(int)PilotBodyRig.Leg(side, 2)];
            var dir = s.Dir[(int)PilotBodyRig.Leg(side, 1)];
            return Vector3.Dot(cen - ank, dir) > -0.02f;
        }

        /// <summary>Bande de jambe d'un triangle : haut de cuisse, bas de cuisse, haut de tibia, bas de tibia (le short et le pantacourt laissent nues les bandes basses).
        /// Les triangles de chaussure gardés (col) sont dans la bande basse du tibia.</summary>
        static PilotZone LegBand(Shared s, Matrix4x4 m, Vector3[] verts, int a, int b, int c)
        {
            var cen = (m.MultiplyPoint3x4(verts[a]) + m.MultiplyPoint3x4(verts[b]) + m.MultiplyPoint3x4(verts[c])) / 3f;
            int side = cen.x < 0f ? 0 : 1;
            var knee = s.P[(int)PilotBodyRig.Leg(side, 1)];
            var hip = s.P[(int)PilotBodyRig.Leg(side, 0)];
            var ank = s.P[(int)PilotBodyRig.Leg(side, 2)];
            if (cen.y > knee.y)   // cuisse (la jambe est verticale au repos)
            {
                float t = Mathf.Clamp01((hip.y - cen.y) / Mathf.Max(1e-3f, hip.y - knee.y));
                return t < 0.55f ? PilotZone.Legs : PilotZone.ThighLow;
            }
            float u = Mathf.Clamp01((knee.y - cen.y) / Mathf.Max(1e-3f, knee.y - ank.y));
            return u < 0.5f ? PilotZone.ShinHi : PilotZone.ShinLo;
        }

        /// <summary>Haut du bras ou avant-bras : coupe nette au plan du coude (le classement par os donnait des dents de scie au coude).</summary>
        static PilotZone ArmBand(Shared s, Matrix4x4 m, Vector3[] verts, int a, int b, int c)
        {
            var cen = (m.MultiplyPoint3x4(verts[a]) + m.MultiplyPoint3x4(verts[b]) + m.MultiplyPoint3x4(verts[c])) / 3f;
            int side = cen.x < 0f ? 0 : 1;
            var elbow = s.P[(int)PilotBodyRig.Arm(side, 1)];
            var dir = s.Dir[(int)PilotBodyRig.Arm(side, 0)];   // épaule → coude
            return Vector3.Dot(cen - elbow, dir) < 0f ? PilotZone.Sleeve : PilotZone.Forearm;
        }

        /// <summary>Os du tronc (colonne, thorax, clavicules) : son maillage est remplacé en vue 1re personne.</summary>
        static bool IsTrunk(string n) { n = n.ToLowerInvariant(); return n.StartsWith("spine") || n.StartsWith("chest") || n.StartsWith("shoulder"); }

        /// <summary>Normales lissées entre sommets confondus (coutures d'atlas, arêtes dures du modèle), et tangentes pour le relief : vu de près, plus de facettes.</summary>
        static void SmoothNormals(Mesh mesh)
        {
            var v = mesh.vertices; var tri = mesh.triangles;
            var sum = new Dictionary<Vector3Int, Vector3>();
            float size = Mathf.Max(1e-6f, mesh.bounds.size.magnitude);
            Vector3Int Key(Vector3 p) => Vector3Int.RoundToInt(p / size * 20000f);
            for (int i = 0; i < tri.Length; i += 3)
            {
                var a = v[tri[i]]; var b = v[tri[i + 1]]; var c = v[tri[i + 2]];
                var n = Vector3.Cross(b - a, c - a);   // pondérée par la surface
                for (int e = 0; e < 3; e++) { var k = Key(v[tri[i + e]]); sum.TryGetValue(k, out var s); sum[k] = s + n; }
            }
            var o = mesh.normals;
            foreach (int i in new HashSet<int>(tri)) if (sum.TryGetValue(Key(v[i]), out var s) && s.sqrMagnitude > 1e-20f) o[i] = s.normalized;
            mesh.normals = o;
            mesh.RecalculateTangents();
        }

        bool _fpBody;
        /// <summary>Vue 1re personne : seuls les bras et les jambes du modèle sont dessinés (PilotRig montre son buste lisse).</summary>
        public void SetFirstPerson(bool on)
        {
            if (on == _fpBody) return;
            _fpBody = on;
            BodyRenderer.sharedMesh = on ? _s.BodyFp : _s.Body;
            if (on) ApplyFpMaterial();
            else
            {
                BodyRenderer.sharedMaterial = _look != null ? _look : _s.Mat;
                Kill(_fpMat); _fpMat = null;
            }
        }

        Material _fpMat;
        /// <summary>Vue pilote : la tenue du modèle, avec le relief d'un tissu porté (plis des manches et du pantalon).</summary>
        void ApplyFpMaterial()
        {
            Kill(_fpMat);
            _fpMat = new Material(_look != null ? _look : _s.Mat) { name = "PilotFbx_VuePilote" };
            _fpMat.SetTexture("_BumpMap", GliderMaterials.BodyFoldsNormal());
            _fpMat.SetFloat("_BumpScale", 0.6f);
            _fpMat.SetFloat("_Smoothness", 0.2f);
            _fpMat.EnableKeyword("_NORMALMAP");
            BodyRenderer.sharedMaterial = _fpMat;
        }

        static bool HeadOrNeck(string n) => PilotBodyRig.IsHeadBone(n) || PilotBodyRig.IsNeckBone(n);

        static Mesh Derive(Mesh src, List<int> tris, string name, Vector3[] slim = null)
        {
            var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt16 };
            m.vertices = slim != null ? slim : src.vertices;
            m.normals = src.normals;
            m.uv = src.uv;
            m.boneWeights = src.boneWeights;
            m.bindposes = src.bindposes;
            m.SetTriangles(tris, 0);
            m.bounds = src.bounds;
            m.UploadMeshData(false);
            return m;
        }

        // ------------------------------------------------------------------
        // Instance
        // ------------------------------------------------------------------

        readonly Shared _s;
        readonly Transform _rig;
        readonly Transform[] _b = new Transform[PilotBodyRig.BoneCount];
        readonly float _k, _stretch, _arm;
        /// <summary>Longueurs des segments (rig, m) : l'IK de la pose les utilise (les os ne s'étirent pas).</summary>
        public float UpperArm { get; }
        public float Forearm { get; }
        public float Thigh { get; }
        public float Shin { get; }
        /// <summary>Os de la cheville au-dessus de la semelle (m).</summary>
        public float AnkleHeight { get; }
        /// <summary>Renderers de la tête (masqués en vue 1re personne).</summary>
        public SkinnedMeshRenderer HeadRenderer { get; private set; }
        public SkinnedMeshRenderer BodyRenderer { get; private set; }
        public PilotSex Sex { get; }
        readonly float _headScale;
        readonly Vector3 _eyeRel;       // œil dans le repère de l'os de la tête (m, avec échelles)
        /// <summary>Œil du modèle dans le repère de la tête procédurale (casque, lunettes) : le casque s'ajuste sur le visage du modèle.</summary>
        public static readonly Vector3 ProcEye = new Vector3(0f, 0.022f, 0.075f);

        public static PilotBodyFbx Create(Transform rig, PilotSex sex, float armScale, int layer, List<GameObject> owned)
        {
            var s = Enabled ? Load(sex) : null;
            if (s == null) return null;
            return new PilotBodyFbx(rig, sex, s, armScale, layer, owned);
        }

        PilotBodyFbx(Transform rig, PilotSex sex, Shared s, float armScale, int layer, List<GameObject> owned)
        {
            _s = s; _rig = rig; Sex = sex;
            armScale *= PilotBodyRig.ArmFit(sex);
            _k = s.Fit.Scale; _stretch = s.Fit.LegStretch; _arm = armScale;
            UpperArm = s.LenUpper * _k * armScale;
            Forearm = s.LenFore * _k * armScale;
            Thigh = s.LenThigh * _k * _stretch;
            Shin = s.LenShin * _k * _stretch;
            AnkleHeight = s.Fit.AnkleHeight;
            var frame = new GameObject("CorpsFbx");
            frame.layer = layer;
            frame.transform.SetParent(rig, false);
            frame.transform.localScale = Vector3.one * _k;
            owned.Add(frame);
            var inst = Object.Instantiate(s.Prefab, frame.transform);
            inst.name = "Rig_" + PilotBodyRig.AssetName(sex);
            var map = new Dictionary<string, Transform>();
            foreach (var t in inst.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = layer;
                map[t.name] = t;
            }
            for (int b = 0; b < PilotBodyRig.BoneCount; b++) _b[b] = map[PilotBodyRig.BoneName(sex, (PilotBone)b)];
            // Échelles d'os : bras (morphologie), jambes (calage de la hauteur), pieds et mains sans l'étirement des segments.
            for (int side = 0; side < 2; side++)
            {
                _b[(int)PilotBodyRig.Arm(side, 0)].localScale = Vector3.one * armScale;
                _b[(int)PilotBodyRig.Arm(side, 2)].localScale = Vector3.one / armScale;
                _b[(int)PilotBodyRig.Leg(side, 0)].localScale = Vector3.one * _stretch;
                _b[(int)PilotBodyRig.Leg(side, 2)].localScale = Vector3.one / _stretch;
            }
            // Épaules écartées au gabarit du jeu (dégagement des élévateurs) ; les os enfants (bras) suivent, les longueurs ne changent pas.
            float spread = PilotBodyRig.ShoulderSpread(sex);
            _b[(int)PilotBone.ShoulderL].position += rig.TransformDirection(new Vector3(-spread, 0f, 0f));
            _b[(int)PilotBone.ShoulderR].position += rig.TransformDirection(new Vector3(spread, 0f, 0f));
            // Thorax rehaussé (la peau entre le bassin et le thorax s'étire) : les épaules retrouvent leur hauteur par rapport aux élévateurs.
            _b[(int)PilotBone.Chest].position += rig.TransformDirection(new Vector3(0f, PilotBodyRig.ChestRaise(sex), 0f));
            _shRest[0] = _b[(int)PilotBone.ShoulderL].localPosition; _shRest[1] = _b[(int)PilotBone.ShoulderR].localPosition;
            var smr = inst.GetComponentInChildren<SkinnedMeshRenderer>();
            Setup(smr, s.Body, s.Mat);
            var hgo = new GameObject("Tete");
            hgo.layer = layer;
            hgo.transform.SetParent(smr.transform.parent, false);
            hgo.transform.localPosition = smr.transform.localPosition;
            hgo.transform.localRotation = smr.transform.localRotation;
            hgo.transform.localScale = smr.transform.localScale;
            var hsmr = hgo.AddComponent<SkinnedMeshRenderer>();
            hsmr.bones = smr.bones;
            hsmr.rootBone = smr.rootBone;
            Setup(hsmr, s.Head, s.Mat);
            BodyRenderer = smr;
            HeadRenderer = hsmr;
            // Tête : échelle de la tête (largeur du crâne du modèle ≈ crâne du jeu, pour que le casque l'épouse) ; œil = repère de la tête du jeu.
            float eyeY = s.HeadBottomY + 0.5f * (s.HeadTopY - s.HeadBottomY);
            float eyeZ = s.HeadFrontZ - 0.04f;
            _headScale = 1f;
            _eyeRel = new Vector3(0f, eyeY - s.P[(int)PilotBone.Head].y, eyeZ - s.P[(int)PilotBone.Head].z) * (_k * _headScale);
            _b[(int)PilotBone.Head].localScale = Vector3.one * _headScale;
        }


        Material _look;
        /// <summary>Habille le corps : haut (veste), bas (pantalon), peau et cheveux ; texture cuite une fois par combinaison (cache). Sans effet si l'atlas n'est pas lisible.</summary>
        public void SetLook(in PilotAtlasLook look)
        {
            if (_s.Pixels == null) return;
            var mat = LookMaterial(_s, Sex, look);
            if (mat == _look) return;
            _look = mat;
            if (!_fpBody) BodyRenderer.sharedMaterial = mat; else ApplyFpMaterial();
            HeadRenderer.sharedMaterial = mat;
        }

        /// <summary>Surface du buste à la hauteur y (repère du buste : origine aux hanches) : devant, derrière, demi-largeur (m). Les sangles de la sellette s'y posent.</summary>
        public void TorsoAt(float y, out float front, out float back, out float half)
        {
            float f = Mathf.Clamp((y - TorsoY0) / TorsoBin, 0f, TorsoBins - 1.001f);
            int i = (int)f; float t = f - i;
            front = Mathf.Lerp(_s.TFront[i], _s.TFront[i + 1], t);
            back = Mathf.Lerp(_s.TBack[i], _s.TBack[i + 1], t);
            half = Mathf.Lerp(_s.THalf[i], _s.THalf[i + 1], t);
        }

        /// <summary>z de la surface du buste (devant si front, derrière sinon) à la hauteur y et au décalage latéral x : section en ellipse.</summary>
        public float TorsoZ(float y, float x, bool front)
        {
            TorsoAt(y, out float fr, out float bk, out float half);
            float c = 0.5f * (fr - bk), d = 0.5f * (fr + bk);
            float q = Mathf.Clamp01(1f - (x * x) / Mathf.Max(1e-4f, half * half));
            float e = Mathf.Sqrt(q);
            return front ? c + d * e : c - d * e;
        }


        /// <summary>Manchon de bas de jambe (pantalon) : longueur depuis la cheville (m) et rayon (m), à l'échelle du jeu ; comble l'écart entre le tibia du modèle et la botte.</summary>
        public float CuffLength => _s.ShinGap * _k * _stretch + 0.05f;
        public float CuffRadius => _s.ShinR * _k * _stretch;

        /// <summary>Haut des épaules (y, repère du buste) à 8-16 cm de l'axe : là où passent les bretelles.</summary>
        public float ShoulderTopY => _s.TopY;
        /// <summary>Bas du cou : y, z et rayon (repère du buste).</summary>
        public void NeckAt(out float y, out float z, out float r) { y = _s.NeckY; z = _s.NeckZ; r = _s.NeckR; }
        /// <summary>Surface du buste mesurée (sinon : sections procédurales).</summary>
        public bool HasTorso => _s.TFront != null;

        void Setup(SkinnedMeshRenderer r, Mesh m, Material mat)
        {
            r.sharedMesh = m;
            r.sharedMaterial = mat;
            r.quality = SkinQuality.Bone4;
            r.updateWhenOffscreen = AlwaysSkin;
            r.skinnedMotionVectors = false;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            r.receiveShadows = true;
            float sc = r.rootBone != null ? Mathf.Max(1e-4f, r.rootBone.lossyScale.x) : 1f;
            r.localBounds = new Bounds(Vector3.zero, Vector3.one * (2.6f / sc));
        }

        // ------------------------------------------------------------------
        // Personnages de la vallée (NpcFigures) : même corps que le joueur, mains nues, visage remodelé
        // ------------------------------------------------------------------

        /// <summary>Passe au corps d'un personnage : mains du modèle (pas de gants) et tête remodelée par <paramref name="shape"/> (repère de la tête du jeu, m : œil en
        /// ProcEye ; reçoit la position et rend la position voulue). Le cou ne bouge pas (la tête est pesée par l'os). Maillage de tête propre au personnage.</summary>
        public Mesh UseNpc(System.Func<Vector3, Vector3> shape)
        {
            BodyRenderer.sharedMesh = _s.BodyHands;
            var src = _s.Head;
            var verts = src.vertices; var bw = src.boneWeights; var bones = HeadRenderer.bones;
            var back = _s.MeshToWorld.inverse;
            foreach (int i in new HashSet<int>(src.triangles))
            {
                float w = HeadWeight(bw[i], bones);
                if (w <= 0f) continue;
                var q = ToHead(verts[i]);
                var p = q + (shape(q) - q) * w;
                verts[i] = back.MultiplyPoint3x4((p + HeadAttach) / _k + _s.P[(int)PilotBone.Head]);
            }
            var mesh = new Mesh { name = src.name + "_pnj", indexFormat = UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.vertices = verts; mesh.normals = src.normals; mesh.uv = src.uv; mesh.boneWeights = bw; mesh.bindposes = src.bindposes;
            mesh.SetTriangles(src.triangles, 0);
            mesh.bounds = src.bounds;
            HeadRenderer.sharedMesh = mesh;
            return mesh;
        }

        /// <summary>Peintre d'un personnage, appelé pour chaque texel : tête ou corps, position au repos (tête : repère de la tête du jeu ; corps : repère du buste, m),
        /// normale vers l'avant (z), zone de l'atlas, couleur d'origine et couleur recolorée ; rend la couleur finale.</summary>
        public delegate Color NpcPainter(bool head, Vector3 q, float nz, PilotZone zone, Color orig, Color baked);

        const int NpcTex = 512;

        /// <summary>Peinture d'un personnage : le calcul (Run) ne touche à aucun objet Unity, il peut tourner sur un autre fil ; Apply pose la texture (fil principal).</summary>
        public sealed class NpcPaintJob
        {
            internal System.Action Work;
            internal Color32[] Pixels;
            internal PilotBodyFbx Body;
            public void Run() => Work();
            public void Apply()
            {
                var tex = new Texture2D(NpcTex, NpcTex, TextureFormat.RGBA32, true, false) { name = "PilotAtlas_pnj", anisoLevel = 4, wrapMode = TextureWrapMode.Clamp };
                tex.SetPixels32(Pixels);
                tex.Apply(true, true);
                var mat = new Material(Body._s.Mat) { name = "PilotFbx_pnj" };
                mat.SetTexture("_BaseMap", tex);
                Body.BodyRenderer.sharedMaterial = mat;
                Body.HeadRenderer.sharedMaterial = mat;
                Pixels = null;
            }
        }

        /// <summary>Épaule et coude du modèle au repos (repère du buste, m), côté droit : pour couper les manches à la peinture.</summary>
        public void RestArm(out Vector3 shoulder, out Vector3 elbow)
        {
            shoulder = (_s.P[(int)PilotBone.UpperArmR] - _s.Anchor) * _k;
            elbow = (_s.P[(int)PilotBone.ForearmR] - _s.Anchor) * _k;
        }

        /// <summary>Texture propre à un personnage : la recoloration des tenues, puis le peintre (barbe, sourcils, motifs), en 512².</summary>
        public NpcPaintJob PaintNpc(PilotAtlasLook look, NpcPainter paint)
        {
            var s = _s;
            if (s.Pixels == null) return null;
            int n = s.TexSize; const int N = NpcTex;
            float r = (float)n / N;
            // Sommets au repos (fil principal) : tête dans le repère de la tête, corps dans celui du buste.
            var verts = s.Body.vertices; var nrm = s.Body.normals; var uv = s.Body.uv;
            var ph = new Vector3[verts.Length]; var pb = new Vector3[verts.Length]; var nz = new float[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                ph[i] = ToHead(verts[i]);
                pb[i] = (s.MeshToWorld.MultiplyPoint3x4(verts[i]) - s.Anchor) * _k;
                nz[i] = s.MeshToWorld.MultiplyVector(nrm[i]).normalized.z;
            }
            int[] triBody = s.BodyHands.triangles, triHead = s.Head.triangles;
            var dst = new Color32[N * N];
            byte[] src = s.Pixels, zones = s.Zones;
            var avg = s.AvgLum;

            Color At(byte[] a, float x, float y)
            {
                if (x < 0f) x = 0f; else if (x > n - 1.001f) x = n - 1.001f;
                if (y < 0f) y = 0f; else if (y > n - 1.001f) y = n - 1.001f;
                int xi = (int)x, yi = (int)y; float u = x - xi, v = y - yi;
                int o = (yi * n + xi) * 4, o2 = o + n * 4;
                float w00 = (1f - u) * (1f - v) / 255f, w10 = u * (1f - v) / 255f, w01 = (1f - u) * v / 255f, w11 = u * v / 255f;
                return new Color(a[o] * w00 + a[o + 4] * w10 + a[o2] * w01 + a[o2 + 4] * w11,
                                 a[o + 1] * w00 + a[o + 5] * w10 + a[o2 + 1] * w01 + a[o2 + 5] * w11,
                                 a[o + 2] * w00 + a[o + 6] * w10 + a[o2 + 2] * w01 + a[o2 + 6] * w11, 1f);
            }

            void Fill(byte[] bk, int[] tri, Vector3[] pos, bool head)
            {
                for (int i = 0; i < tri.Length; i += 3)
                {
                    int a = tri[i], b = tri[i + 1], c = tri[i + 2];
                    Vector2 A = uv[a] * N, B = uv[b] * N, C = uv[c] * N;
                    float area = (B.x - A.x) * (C.y - A.y) - (C.x - A.x) * (B.y - A.y);
                    if (Mathf.Abs(area) < 1e-4f) continue;
                    int x0 = Mathf.Max(0, (int)Mathf.Min(A.x, Mathf.Min(B.x, C.x)) - 2), x1 = Mathf.Min(N - 1, (int)Mathf.Max(A.x, Mathf.Max(B.x, C.x)) + 2);
                    int y0 = Mathf.Max(0, (int)Mathf.Min(A.y, Mathf.Min(B.y, C.y)) - 2), y1 = Mathf.Min(N - 1, (int)Mathf.Max(A.y, Mathf.Max(B.y, C.y)) + 2);
                    // Tolérance d'un pixel et demi autour du triangle (coutures d'atlas).
                    float inv = 1f / area, sz = Mathf.Abs(area);
                    float ta = 1.5f * (C - B).magnitude / sz, tb = 1.5f * (A - C).magnitude / sz, tc = 1.5f * (B - A).magnitude / sz;
                    for (int y = y0; y <= y1; y++)
                        for (int x = x0; x <= x1; x++)
                        {
                            float px = x + 0.5f, py = y + 0.5f;
                            float wa = ((B.x - px) * (C.y - py) - (C.x - px) * (B.y - py)) * inv;
                            float wb = ((C.x - px) * (A.y - py) - (A.x - px) * (C.y - py)) * inv;
                            float wc = 1f - wa - wb;
                            if (wa < -ta || wb < -tb || wc < -tc) continue;
                            float fx = px * r - 0.5f, fy = py * r - 0.5f;
                            int z = ((int)(py * r)) * n + (int)(px * r);
                            dst[y * N + x] = paint(head, pos[a] * wa + pos[b] * wb + pos[c] * wc, nz[a] * wa + nz[b] * wb + nz[c] * wc, (PilotZone)zones[z], At(src, fx, fy), At(bk, fx, fy));
                        }
                }
            }

            return new NpcPaintJob
            {
                Body = this, Pixels = dst,
                Work = () =>
                {
                    var bk = new byte[src.Length];
                    PilotAtlas.Bake(src, bk, zones, n, avg, look);
                    for (int y = 0; y < N; y++)
                        for (int x = 0; x < N; x++)
                        {
                            int o = ((int)(y * r) * n + (int)(x * r)) * 4;
                            dst[y * N + x] = new Color32(bk[o], bk[o + 1], bk[o + 2], 255);
                        }
                    Fill(bk, triBody, pb, false);
                    Fill(bk, triHead, ph, true);
                },
            };
        }

        static float HeadWeight(BoneWeight b, Transform[] bones)
        {
            float w = 0f;
            if (b.weight0 > 0f && PilotBodyRig.IsHeadBone(bones[b.boneIndex0].name)) w += b.weight0;
            if (b.weight1 > 0f && PilotBodyRig.IsHeadBone(bones[b.boneIndex1].name)) w += b.weight1;
            if (b.weight2 > 0f && PilotBodyRig.IsHeadBone(bones[b.boneIndex2].name)) w += b.weight2;
            if (b.weight3 > 0f && PilotBodyRig.IsHeadBone(bones[b.boneIndex3].name)) w += b.weight3;
            return w;
        }

        Vector3 ToHead(Vector3 v) => (_s.MeshToWorld.MultiplyPoint3x4(v) - _s.P[(int)PilotBone.Head]) * _k - HeadAttach;

        // ------------------------------------------------------------------
        // Pose
        // ------------------------------------------------------------------

        Vector3 W(Vector3 p) => _rig.TransformPoint(p);
        Quaternion WQ(Quaternion q) => _rig.rotation * q;
        Vector3 L(Vector3 world) => _rig.InverseTransformPoint(world);

        /// <summary>Position d'une articulation du rig (repère du pilote) : épaule et hanche réelles du modèle.</summary>
        public Vector3 Joint(PilotBone b) => L(_b[(int)b].position);
        public Vector3 HeadBone => L(_b[(int)PilotBone.Head].position);

        /// <summary>Pose le bassin (la hanche à hipC), la colonne (qH au bassin, qTorso au thorax) et la tête (qHead) ; les épaules, les
        /// hanches, le cou en découlent (os enfants à leur place de repos). Appelé avant la résolution des bras et des jambes.</summary>
        public void PoseUpper(Vector3 hipC, Quaternion qH, Quaternion qTorso, Quaternion qHead, float weightShift = 0f, Vector3 shoulderShift = default)
        {
            if (BenchSkipDrive) return;
            var s = _s;
            var pelvis = _b[(int)PilotBone.Pelvis];
            pelvis.position = W(hipC + qH * ((s.P[(int)PilotBone.Pelvis] - s.Anchor) * _k));
            pelvis.rotation = WQ(qH * s.R[(int)PilotBone.Pelvis]);
            var qS = Quaternion.Slerp(qH, qTorso, 0.5f);
            _b[(int)PilotBone.Spine].rotation = WQ(qS * s.R[(int)PilotBone.Spine]);
            _b[(int)PilotBone.Chest].rotation = WQ(qTorso * s.R[(int)PilotBone.Chest]);
            _b[(int)PilotBone.Neck].rotation = WQ(Quaternion.Slerp(qTorso, qHead, 0.5f) * s.R[(int)PilotBone.Neck]);
            _b[(int)PilotBone.Head].rotation = WQ(qHead * s.R[(int)PilotBone.Head]);
            // Virage appuyé : l'épaule du côté de l'appui rentre vers le buste (jusqu'à 8 cm dès 60 % de roulis) : elle ne vient plus dans l'élévateur (dégagement ≥ 2 cm à fond de frein).
            var chest = _b[(int)PilotBone.Chest];
            for (int i = 0; i < 2; i++)
            {
                float inward = Mathf.Clamp01((i == 0 ? -weightShift : weightShift) / 0.6f) * ShoulderTuck;
                var bone = _b[(int)(i == 0 ? PilotBone.ShoulderL : PilotBone.ShoulderR)];
                var dirW = _rig.TransformDirection(new Vector3(i == 0 ? inward : -inward, 0f, 0f) + shoulderShift);
                bone.localPosition = _shRest[i] + chest.InverseTransformVector(dirW);
            }
        }

        /// <summary>Rentrée de l'épaule intérieure à fond de roulis (m).</summary>
        public const float ShoulderTuck = 0.08f;
        readonly Vector3[] _shRest = new Vector3[2];


        /// <summary>Décalage de la tête procédurale (casque, lunettes) par rapport à l'os de la tête, dans le repère de la tête : l'œil du
        /// modèle tombe sur l'œil de la tête du jeu.</summary>
        public Vector3 HeadAttach => _eyeRel - ProcEye;
        /// <summary>Œil du modèle par rapport à l'os de la tête (repère de la tête, m).</summary>
        public Vector3 EyeFromHeadBone => _eyeRel;

        /// <summary>Conduit les membres par les articulations posées sur les relais de PilotRig (épaule, coude, poignet ; hanche, genou, cheville).</summary>
        public void PoseLimbs(Transform[] upper, Transform[] fore, Transform[] hand, Transform[] thigh, Transform[] shin, Transform[] foot)
        {
            if (BenchSkipDrive) return;
            var s = _s;
            for (int i = 0; i < 2; i++)
            {
                Aim(PilotBodyRig.Arm(i, 0), (fore[i].localPosition - upper[i].localPosition));
                Aim(PilotBodyRig.Arm(i, 1), (hand[i].localPosition - fore[i].localPosition));
                Aim(PilotBodyRig.Leg(i, 0), (shin[i].localPosition - thigh[i].localPosition));
                Aim(PilotBodyRig.Leg(i, 1), (foot[i].localPosition - shin[i].localPosition));
                _b[(int)PilotBodyRig.Leg(i, 2)].rotation = WQ(foot[i].localRotation * s.R[(int)PilotBodyRig.Leg(i, 2)]);
            }
        }

        /// <summary>Conduit les membres d'un personnage par ses articulations (repère du pilote) : bras et jambes [côté, articulation 0..2], et l'orientation des pieds.</summary>
        public void PoseLimbs(Vector3[,] arm, Vector3[,] leg, Quaternion[] foot)
        {
            for (int i = 0; i < 2; i++)
            {
                Aim(PilotBodyRig.Arm(i, 0), arm[i, 1] - arm[i, 0]);
                Aim(PilotBodyRig.Arm(i, 1), arm[i, 2] - arm[i, 1]);
                Aim(PilotBodyRig.Leg(i, 0), leg[i, 1] - leg[i, 0]);
                Aim(PilotBodyRig.Leg(i, 1), leg[i, 2] - leg[i, 1]);
                _b[(int)PilotBodyRig.Leg(i, 2)].rotation = WQ(foot[i] * _s.R[(int)PilotBodyRig.Leg(i, 2)]);
            }
        }

        void Aim(PilotBone bone, Vector3 dir)
        {
            if (dir.sqrMagnitude < 1e-10f) return;
            int b = (int)bone;
            _b[b].rotation = WQ(Quaternion.FromToRotation(_s.Dir[b], dir.normalized) * _s.R[b]);
        }
    }
}
