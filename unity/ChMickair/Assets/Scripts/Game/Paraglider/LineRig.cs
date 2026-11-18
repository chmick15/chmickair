using System;
using System.Collections.Generic;
using UnityEngine;

// Suspentage et élévateurs.
//   - Suspentes A (bleu), B (jaune), C (rouge), freins (gris) en cascades réalistes :
//     hautes (≈ 1,3 m sous la voile, regroupées par 2), intermédiaires (regroupées par 2),
//     basses jusqu'au maillon de leur élévateur. Freins : 2 étages puis la drisse unique
//     qui passe dans la poulie de l'élévateur C et descend à la poignée.
//   - Voile souple : les attaches suivent le tissu ; une suspente dont l'attache est couchée
//     (WingAttach.Slack) prend la forme d'une chaînette ; tendue, elle reste droite.
//   - Côté (étalage, pilote agenouillé) : les suspentes passent d'un côté à l'autre en fondu (swapK),
//     et non par un saut d'une image.
//   - Rendu : rubans orientés caméra, élargis dans l'espace écran (shader ChMickair/Line),
//     anticrénelés (couverture de pixel) : propres en vue 1re personne comme de loin.
//   - Élévateurs : sangles noires A/B/C, étiquette rouge sur les A, maillons, poulie de frein,
//     poulies et drisse d'accélérateur (raccourcissement réel A −15 cm, B −10 cm).
// Repère : celui du parent (repère pilote Unity).
namespace ChMickair.Game.Glider
{
    public sealed class LineRig : MonoBehaviour
    {
        public Color ColorA = new Color(0.10f, 0.32f, 0.95f);
        public Color ColorB = new Color(0.98f, 0.80f, 0.08f);
        public Color ColorC = new Color(0.90f, 0.12f, 0.10f);
        public Color ColorBrake = new Color(0.72f, 0.72f, 0.74f);
        public Color ColorTop = new Color(0.80f, 0.81f, 0.83f);     // étage haut : gris clair (fil de nylon)
        public Color ColorSpeed = new Color(0.12f, 0.12f, 0.13f);
        public float UpperDiameter = 0.0011f, MiddleDiameter = 0.0015f, MainDiameter = 0.0022f;
        /// <summary>Flèche des suspentes détendues (voile étalée au sol), en part de leur longueur : courbe de chaînette.</summary>
        public float SagLaidOut = 0.03f;
        /// <summary>Flèche supplémentaire d'une suspente couchée par le tissu (part de sa longueur, à Slack = 1).</summary>
        public float SagSlack = 0.10f;

        Mesh _lineMesh, _riserMesh;
        Material _lineMat;
        MeshKit _risers;
        readonly List<Vector3> _lv = new List<Vector3>();
        readonly List<Vector3> _lo = new List<Vector3>();
        readonly List<Vector4> _ld = new List<Vector4>();
        readonly List<Color> _lc = new List<Color>();
        readonly List<int> _li = new List<int>();
        readonly List<Vector3> _tmp2 = new List<Vector3>();
        readonly List<float> _tmp2s = new List<float>();
        // Couleurs linéaires de l'image en cours : étage haut, moyen, principal (A, B, C), freins, drisse, sangle.
        readonly Color[] _cUp = new Color[3], _cMid = new Color[3], _cMain = new Color[3];
        Color _cBrakeL, _cSpeedL, _cCockpitL;
        // Attaches groupées par côté (0 gauche, 1 droite) et par rangée (A, B, C, freins), avec leur tension relâchée.
        readonly List<Vector3>[,] _gp = new List<Vector3>[2, 4];
        readonly List<float>[,] _gs = new List<float>[2, 4];
        float _sag;
        bool _laid;
        Func<float, float, float> _ground;
        /// <summary>Rendu (v14) : plus grand rapport distance attache–maillon / longueur au repos des suspentes dessinées
        /// (ce qui est dessiné part du point réel du tissu, qui est tenu par le solveur à ≤ 1). 0 hors vol.</summary>
        public float LastStretchRaw, LastDrawnRatio;
        /// <summary>Contrainte des suspentes donnée au tissu (repère de la voile, par attache) : maillon et longueur au repos.
        /// Calculée avant le tissu de l'image (ComputeLinks), à partir des élévateurs de l'image précédente.</summary>
        public Vector3[] LinkAnchor = new Vector3[0];
        public float[] LinkRest = new float[0];
        Vector3 _prevDirL, _prevDirR;
        bool _hasDirs;

        /// <summary>Libère les maillages et le matériau créés ici (v20) : ils ne suivent pas la destruction de la voile.</summary>
        void OnDestroy() => ReleaseMeshes();

        /// <summary>Libère les maillages et le matériau de la suspentage (v20). Appelé à la destruction et par le banc éditeur.</summary>
        public void ReleaseMeshes()
        {
            Kill(_lineMesh);
            Kill(_riserMesh);
            Kill(_lineMat);
            _lineMesh = _riserMesh = null;
            _lineMat = null;
        }

        /// <summary>Détruit un objet Unity créé ici (v20 : maillages et matériaux propres ne restent pas en mémoire).</summary>
        static void Kill(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(o);
            else UnityEngine.Object.DestroyImmediate(o);
        }

        public void Build()
        {
            var lines = new GameObject("Suspentes");
            lines.transform.SetParent(transform, false);
            _lineMesh = new Mesh { name = "Lines", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            _lineMesh.MarkDynamic();
            lines.AddComponent<MeshFilter>().sharedMesh = _lineMesh;
            var lr = lines.AddComponent<MeshRenderer>();
            var sh = Shader.Find("ChMickair/Line");
            _lineMat = new Material(sh != null ? sh : GliderMaterials.LitShader()) { name = "Lines" };
            lr.sharedMaterial = _lineMat;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;

            var ris = new GameObject("Elevateurs");
            ris.transform.SetParent(transform, false);
            _riserMesh = new Mesh { name = "Risers", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            _riserMesh.MarkDynamic();
            ris.AddComponent<MeshFilter>().sharedMesh = _riserMesh;
            ris.AddComponent<MeshRenderer>().sharedMaterials = new[]
            {
                GliderMaterials.Lit("Webbing", new Color(0.04f, 0.04f, 0.045f), 0.25f, 0f, 2, 8f, 0.8f),
                GliderMaterials.Lit("RiserTag", new Color(0.72f, 0.10f, 0.08f), 0.35f, 0f, 2, 8f, 0.5f),
                GliderMaterials.Lit("Metal", new Color(0.75f, 0.76f, 0.78f), 0.75f, 0.9f),
                GliderMaterials.Lit("Plastic", new Color(0.06f, 0.06f, 0.07f), 0.55f),
                GliderMaterials.Lit("Stitch", new Color(0.62f, 0.60f, 0.52f), 0.2f),
                GliderMaterials.Lit("TagYellow", new Color(0.95f, 0.78f, 0.10f), 0.35f, 0f, 2, 8f, 0.5f),
                GliderMaterials.Lit("TagBlue", new Color(0.12f, 0.30f, 0.85f), 0.35f, 0f, 2, 8f, 0.5f),
            };
            _risers = new MeshKit(7);
            for (int s = 0; s < 2; s++)
                for (int r = 0; r < 4; r++)
                {
                    _gp[s, r] = new List<Vector3>();
                    _gs[s, r] = new List<float>();
                }
        }

        /// <summary>Côté d'une attache pour le suspentage. Voile étalée et pilote agenouillé face à elle (swap) :
        /// le côté vu par le pilote est l'inverse du côté de la voile (sa gauche est à sa droite) ; l'élévateur
        /// gauche va donc à la moitié gauche vue, sans croisement devant lui.</summary>
        public static int SideOf(in WingAttach a, bool swap) => swap ? -a.Side : a.Side;

        /// <summary>Direction mousqueton → voile pour chaque côté (barycentre des attaches A/B/C).</summary>
        public static void RiserDirections(WingMeshBuilder wing, Transform wingT, Vector3 carabL, Vector3 carabR, bool swap, out Vector3 dirL, out Vector3 dirR)
        {
            Vector3 sl = Vector3.zero, sr = Vector3.zero;
            int nl = 0, nr = 0;
            var att = wing.Attachments;
            var wp = wingT.localPosition;
            var wrot = wingT.localRotation;
            for (int i = 0; i < att.Count; i++)
            {
                var a = att[i];
                if (a.Row == LineRow.Brake) continue;
                var p = wp + wrot * a.Local;
                if (SideOf(a, swap) < 0) { sl += p; nl++; } else { sr += p; nr++; }
            }
            dirL = nl > 0 ? (sl / nl - carabL).normalized : Vector3.up;
            dirR = nr > 0 ? (sr / nr - carabR).normalized : Vector3.up;
        }

        /// <summary>Met à jour le suspentage. Voile étalée au sol (laidOut) : suspentes détendues (chaînette), jamais sous le
        /// sol (groundAt : hauteur du sol dans le repère du pilote, au point x, z). Gonflée : suspentes tendues, droites.
        /// swapK (0..1) : part du côté échangé (étalage, pilote agenouillé) ; le passage se fait en fondu.</summary>
        public void UpdateRig(PilotRig pilot, WingMeshBuilder wing, Transform wingT, float speedbar, Vector3 dirL, Vector3 dirR, bool laidOut,
                              Func<float, float, float> groundAt = null, float swapK = 0f, WingShape.Pose? rest = null)
        {
            _lv.Clear(); _lo.Clear(); _ld.Clear(); _lc.Clear(); _li.Clear();
            _risers.Clear();
            _sag = laidOut ? SagLaidOut : 0f;
            _laid = laidOut;
            _ground = groundAt;
            var fwd = pilot.HarnessRotation * Vector3.forward;
            Color[] rowColor = { ColorA, ColorB, ColorC };
            // Couleurs linéaires calculées une fois par image (Color.linear coûte cher à chaque segment).
            for (int r = 0; r < 3; r++)
            {
                _cUp[r] = Color.Lerp(ColorTop, rowColor[r], 0.1f).linear;
                _cMid[r] = Color.Lerp(ColorTop, rowColor[r], 0.55f).linear;
                _cMain[r] = rowColor[r].linear;
            }
            _cBrakeL = ColorBrake.linear;
            _cSpeedL = ColorSpeed.linear;
            _cCockpitL = new Color(0.05f, 0.05f, 0.055f).linear;
            GroupAttachments(wing, wingT, pilot, dirL, dirR, fwd, speedbar, rest);
            _prevDirL = dirL;
            _prevDirR = dirR;
            _hasDirs = true;
            swapK = Mathf.Clamp01(swapK);

            for (int si = 0; si < 2; si++)
            {
                int side = si == 0 ? -1 : 1;
                var carab = side < 0 ? pilot.CarabinerLeft : pilot.CarabinerRight;
                var dir = side < 0 ? dirL : dirR;
                var fa = RiserGeometry.ForeAft(dir, fwd);
                var lat = Vector3.Cross(dir, fa).normalized;

                // --- Élévateurs ---
                for (int row = 0; row < 3; row++)
                {
                    var bot = RiserGeometry.Bottom(carab, dir, fwd, row);
                    var top = RiserGeometry.Maillon(carab, dir, fwd, row, speedbar);
                    _risers.Sub = 0;
                    _risers.Strap(new[] { bot, Vector3.Lerp(bot, top, 0.5f), top - dir * 0.012f }, new[] { fa, fa, fa }, 0.022f, 0.0032f);
                    StitchStrap(bot, top - dir * 0.012f, fa, lat);
                    _risers.Sub = 2;
                    _risers.Torus(top, Quaternion.LookRotation(lat, dir), 0.0075f, 0.0024f, 16, 6, 2.0f);
                    // étiquettes de couleur des élévateurs (A rouge, B jaune, C bleu)
                    var len = (top - bot).magnitude;
                    _risers.Sub = row == 0 ? 1 : row == 1 ? 5 : 6;
                    float t0 = row == 0 ? 0.55f : 0.42f;
                    _risers.Strap(new[] { bot + dir * (len * t0), Vector3.Lerp(bot, top, t0 + 0.12f) }, new[] { fa, fa }, 0.026f, 0.0055f);
                }
                // boucle basse au mousqueton
                _risers.Sub = 0;
                _risers.Strap(new[] { carab + dir * 0.045f + fa * 0.012f, carab - dir * 0.008f, carab + dir * 0.045f - fa * 0.012f }, new[] { lat, lat, lat }, 0.024f, 0.004f);
                // poulie de frein + aimant sur C
                var pulley = RiserGeometry.BrakePulley(carab, dir, fwd);
                _risers.Sub = 2;
                _risers.Cylinder(pulley - lat * 0.006f, pulley + lat * 0.006f, 0.011f, 0.011f, 12);
                _risers.Sub = 3;
                var magnet = carab + dir * 0.30f - fa * (RiserGeometry.Spacing + 0.012f);
                _risers.Cylinder(magnet - fa * 0.004f, magnet + fa * 0.004f, 0.015f, 0.015f, 14);
                // poulies d'accélérateur sur A
                var sp = RiserGeometry.SpeedPulley(carab, dir, fwd, speedbar);
                _risers.Sub = 2;
                _risers.Cylinder(sp - lat * 0.005f, sp + lat * 0.005f, 0.009f, 0.009f, 10);
                var sp2 = sp + dir * 0.12f;
                _risers.Cylinder(sp2 - lat * 0.005f, sp2 + lat * 0.005f, 0.008f, 0.008f, 10);

                // --- Suspentes A, B, C en cascade (côté de la voile en fondu entre les deux côtés échangés) ---
                for (int row = 0; row < 3; row++)
                {
                    var maillon = RiserGeometry.Maillon(carab, dir, fwd, row, speedbar) + dir * 0.006f;
                    if (1f - swapK > 0.001f) Cascade(_gp[si, row], _gs[si, row], maillon, row, 1f - swapK);
                    if (swapK > 0.001f) Cascade(_gp[1 - si, row], _gs[1 - si, row], maillon, row, swapK);
                }
                // --- Freins ---
                var grip = side < 0 ? pilot.GripLeft : pilot.GripRight;
                var brakeTop = pulley + dir * 0.01f;
                if (1f - swapK > 0.001f) BrakeCascade(_gp[si, 3], _gs[si, 3], brakeTop, 1f - swapK);
                if (swapK > 0.001f) BrakeCascade(_gp[1 - si, 3], _gs[1 - si, 3], brakeTop, swapK);
                Link(brakeTop, grip, _cBrakeL, MainDiameter * 1.2f, _sag, 1f);

                // --- Drisse d'accélérateur : barreau → poulie de sellette → poulies de l'élévateur A ---
                var barEnd = side < 0 ? pilot.BarEndLeft : pilot.BarEndRight;
                var hp = side < 0 ? pilot.SpeedPulleyLeft : pilot.SpeedPulleyRight;
                Segment(barEnd, hp, _cSpeedL, 0.0025f);
                // Vers le A : tendue et visible seulement à l'accélérateur (au repos, la drisse s'arrête à la poulie de sellette).
                if (speedbar > 0.01f)
                {
                    Segment(hp, sp, _cSpeedL, 0.0025f);
                    Segment(sp, sp2, _cSpeedL, 0.0025f);
                }
                // sangle du cockpit vers le mousqueton
                Segment(side < 0 ? pilot.CockpitLeft : pilot.CockpitRight, carab - dir * 0.01f, _cCockpitL, 0.012f);
            }

            _lineMesh.Clear();
            _lineMesh.SetVertices(_lv);
            _lineMesh.SetUVs(0, _ld);
            _lineMesh.SetUVs(1, _lo);
            _lineMesh.SetColors(_lc);
            _lineMesh.SetTriangles(_li, 0, false);
            _lineMesh.RecalculateBounds();
            _risers.ToMesh(_riserMesh);
        }

        /// <summary>Calcule la contrainte des suspentes de l'image (appelé AVANT le tissu) : pour chaque attache, le maillon
        /// (repère de la voile) et la longueur au repos, mesurés sur la géométrie RIGIDE de la pose de repos (même accélérateur).
        /// Les élévateurs sont ceux de l'image précédente (un pas de retard). Hors vol (`rest` nul) : pas de contrainte.</summary>
        public void ComputeLinks(PilotRig pilot, WingMeshBuilder wing, Transform wingT, float speedbar, WingShape.Pose? rest)
        {
            int n = wing.Attachments.Count;
            if (LinkAnchor.Length != n) { LinkAnchor = new Vector3[n]; LinkRest = new float[n]; }
            Array.Clear(LinkRest, 0, n);
            if (!rest.HasValue || !wing.RigidReady || !_hasDirs) return;
            var att = wing.Attachments;
            var r0 = rest.Value;
            var wp = wingT.localPosition;
            var wrot = wingT.localRotation;
            var fwd = pilot.HarnessRotation * Vector3.forward;
            var carabs = new[] { pilot.CarabinerLeft, pilot.CarabinerRight };
            var dirs = new[] { _prevDirL, _prevDirR };
            // Direction de repos mousqueton → attaches rigides, par côté (moyenne des rangées).
            var restDir = new[] { _prevDirL, _prevDirR };
            var sum = new Vector3[2];
            var cnt = new int[2];
            for (int i = 0; i < n; i++)
            {
                if (att[i].Row == LineRow.Brake) continue;
                int s = att[i].Side < 0 ? 0 : 1;
                sum[s] += r0.Rotation * wing.AttachRigid(i) + r0.Position;
                cnt[s]++;
            }
            for (int s = 0; s < 2; s++)
                if (cnt[s] > 0) restDir[s] = (sum[s] / cnt[s] - carabs[s]).normalized;
            for (int i = 0; i < n; i++)
            {
                var a = att[i];
                if (a.Row == LineRow.Brake) continue;
                int s = a.Side < 0 ? 0 : 1;
                int r = (int)a.Row;
                var pRest = r0.Rotation * wing.AttachRigid(i) + r0.Position;
                var mRest = RiserGeometry.Maillon(carabs[s], restDir[s], fwd, r, speedbar) + restDir[s] * 0.006f;
                float len = Vector3.Distance(pRest, mRest);
                if (len <= 1e-4f) continue;
                var m = RiserGeometry.Maillon(carabs[s], dirs[s], fwd, r, speedbar) + dirs[s] * 0.006f;
                LinkAnchor[i] = Quaternion.Inverse(wrot) * (m - wp);
                LinkRest[i] = len;
            }
        }

        /// <summary>Range les attaches par côté et par rangée, en repère pilote (une seule passe par image). Chaque suspente
        /// part du point RÉEL du tissu (attache simulée) : aucune correction de rendu. Le tissu tient l'attache à ≤ sa longueur
        /// au repos (SoftCanopy, contrainte des suspentes) ; ce rapport est mesuré ici et contrôlé par le banc.</summary>
        void GroupAttachments(WingMeshBuilder wing, Transform wingT, PilotRig pilot, Vector3 dirL, Vector3 dirR, Vector3 fwd,
                              float speedbar, WingShape.Pose? rest)
        {
            for (int s = 0; s < 2; s++)
                for (int r = 0; r < 4; r++)
                {
                    _gp[s, r].Clear();
                    _gs[s, r].Clear();
                }
            var att = wing.Attachments;
            var wp = wingT.localPosition;
            var wrot = wingT.localRotation;
            var dirs = new[] { dirL, dirR };
            var carabs = new[] { pilot.CarabinerLeft, pilot.CarabinerRight };
            float drawn = 0f;
            for (int i = 0; i < att.Count; i++)
            {
                var a = att[i];
                int s = a.Side < 0 ? 0 : 1;
                int r = (int)a.Row;
                var p = wp + wrot * a.Local;
                if (rest.HasValue && a.Row != LineRow.Brake && i < LinkRest.Length && LinkRest[i] > 0f)
                {
                    var m = RiserGeometry.Maillon(carabs[s], dirs[s], fwd, r, speedbar) + dirs[s] * 0.006f;
                    drawn = Mathf.Max(drawn, Vector3.Distance(p, m) / LinkRest[i]);
                }
                _gp[s, r].Add(p);
                _gs[s, r].Add(a.Slack);
            }
            LastStretchRaw = drawn;
            LastDrawnRatio = drawn;
        }

        /// <summary>Flèche d'une suspente : voile au sol, plus la tension relâchée par le tissu.</summary>
        float SagFor(float slack) => _sag + SagSlack * slack;

        /// <summary>Attaches (du centre vers le bout) → étage haut (par 2) → étage moyen (par 2) → maillon.</summary>
        void Cascade(List<Vector3> attach, List<float> slack, Vector3 maillon, int row, float alpha)
        {
            int cnt = attach.Count;
            if (cnt == 0) return;
            float f1 = _laid ? 0.12f : 0.18f, f2 = _laid ? 0.25f : 0.40f;
            var cUp = _cUp[row];
            var cMid = _cMid[row];
            var cMain = _cMain[row];
            _tmp2.Clear();
            _tmp2s.Clear();
            for (int i = 0; i < cnt; i += 2)
            {
                int n = Mathf.Min(2, cnt - i);
                var g = Vector3.zero;
                float sg = 0f;
                for (int j = 0; j < n; j++) { g += attach[i + j]; sg += slack[i + j]; }
                g /= n;
                sg /= n;
                var node = Vector3.Lerp(g, maillon, f1);
                for (int j = 0; j < n; j++) Link(attach[i + j], node, cUp, UpperDiameter, SagFor(slack[i + j]), alpha);
                _tmp2.Add(node);
                _tmp2s.Add(sg);
            }
            for (int i = 0; i < _tmp2.Count; i += 2)
            {
                int n = Mathf.Min(2, _tmp2.Count - i);
                var g = Vector3.zero;
                float sg = 0f;
                for (int j = 0; j < n; j++) { g += _tmp2[i + j]; sg += _tmp2s[i + j]; }
                g /= n;
                sg /= n;
                var node = Vector3.Lerp(g, maillon, f2);
                for (int j = 0; j < n; j++) Link(_tmp2[i + j], node, cMid, MiddleDiameter, SagFor(_tmp2s[i + j]), alpha);
                Link(node, maillon, cMain, MainDiameter, SagFor(sg), alpha);
            }
        }

        void BrakeCascade(List<Vector3> attach, List<float> slack, Vector3 top, float alpha)
        {
            int cnt = attach.Count;
            if (cnt == 0) return;
            float f1 = _laid ? 0.12f : 0.20f;
            _tmp2.Clear();
            _tmp2s.Clear();
            for (int i = 0; i < cnt; i += 2)
            {
                int n = Mathf.Min(2, cnt - i);
                var g = Vector3.zero;
                float sg = 0f;
                for (int j = 0; j < n; j++) { g += attach[i + j]; sg += slack[i + j]; }
                g /= n;
                sg /= n;
                var node = Vector3.Lerp(g, top, f1);
                for (int j = 0; j < n; j++) Link(attach[i + j], node, _cBrakeL, UpperDiameter, SagFor(slack[i + j]), alpha);
                _tmp2.Add(node);
                _tmp2s.Add(sg);
            }
            var c = Vector3.zero;
            float sc = 0f;
            for (int i = 0; i < _tmp2.Count; i++) { c += _tmp2[i]; sc += _tmp2s[i]; }
            c /= _tmp2.Count;
            sc /= _tmp2.Count;
            var main = Vector3.Lerp(c, top, _laid ? 0.3f : 0.45f);
            for (int i = 0; i < _tmp2.Count; i++) Link(_tmp2[i], main, _cBrakeL, MiddleDiameter, SagFor(_tmp2s[i]), alpha);
            Link(main, top, _cBrakeL, MainDiameter, SagFor(sc), alpha);
        }

        /// <summary>Coutures : deux rangées de points de fil clair sur la face avant de la sangle.</summary>
        void StitchStrap(Vector3 a, Vector3 b, Vector3 normal, Vector3 lat)
        {
            var dir = (b - a).normalized;
            _risers.Sub = 4;
            for (float t = 0.05f; t < 0.95f; t += 0.028f)
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                var c = Vector3.Lerp(a, b, t) + normal * 0.0034f + lat * (sgn * 0.0075f);
                var u = dir * 0.0042f;
                var w = lat * 0.0008f;
                int i = _risers.Add(c - u - w, Vector2.zero);
                _risers.Add(c + u - w, Vector2.zero);
                _risers.Add(c + u + w, Vector2.zero);
                _risers.Add(c - u + w, Vector2.zero);
                _risers.Quad(i, i + 1, i + 2, i + 3);
            }
        }

        /// <summary>Suspente entre deux points. Flèche sagFrac × longueur (chaînette, en tronçons) ; un point ne descend jamais
        /// sous le sol. sagFrac nul : droite (tendue).</summary>
        void Link(Vector3 a, Vector3 b, Color lc, float diameter, float sagFrac, float alpha)
        {
            // Flèche négligeable (suspente tendue) : une seule droite ; la chaînette n'apparaît que si le tissu la couche.
            if (sagFrac <= 0.035f)
            {
                Segment(a, b, lc, diameter, alpha);
                return;
            }
            // Flèche faible ou modérée (suspente tendue ou peu couchée) : 2 tronçons suffisent ; forte : 4.
            int pieces = sagFrac > 0.2f ? 4 : 2;
            float len = Vector3.Distance(a, b);
            var prev = a;
            for (int i = 1; i <= pieces; i++)
            {
                float t = i / (float)pieces;
                var p = Vector3.Lerp(a, b, t) + Vector3.down * (sagFrac * len * 4f * t * (1f - t));
                // Relief : seulement les points intermédiaires (les extrémités sont au tissu ou aux maillons, au-dessus du sol).
                if (_ground != null && i < pieces)
                {
                    float g = _ground(p.x, p.z) + diameter;
                    if (p.y < g) p.y = g;
                }
                Segment(prev, p, lc, diameter, alpha);
                prev = p;
            }
        }

        /// <summary>Segment de suspente. lc : couleur LINÉAIRE (convertie une fois par image, voir UpdateRig).</summary>
        void Segment(Vector3 a, Vector3 b, Color lc, float diameter, float alpha = 1f)
        {
            int i = _lv.Count;
            _lv.Add(a); _lo.Add(b); _ld.Add(new Vector4(-1f, diameter, 1f, alpha)); _lc.Add(lc);
            _lv.Add(a); _lo.Add(b); _ld.Add(new Vector4(1f, diameter, 1f, alpha)); _lc.Add(lc);
            _lv.Add(b); _lo.Add(a); _ld.Add(new Vector4(-1f, diameter, -1f, alpha)); _lc.Add(lc);
            _lv.Add(b); _lo.Add(a); _ld.Add(new Vector4(1f, diameter, -1f, alpha)); _lc.Add(lc);
            _li.Add(i); _li.Add(i + 1); _li.Add(i + 3);
            _li.Add(i); _li.Add(i + 3); _li.Add(i + 2);
        }
    }
}
