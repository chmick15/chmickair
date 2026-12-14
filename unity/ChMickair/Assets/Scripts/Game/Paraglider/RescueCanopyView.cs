using System;
using System.Collections.Generic;
using ChMickair.Game;
using ChMickair.Sim;
using UnityEngine;
using UnityEngine.Rendering;

// Secours ouvert (v19, refonte retours 14/12) : la coupole du parachute de secours, ses suspentes et ses élévateurs.
// Affichée à la place de la voile principale (ParagliderView.Refresh) pendant que le secours descend, puis affaissée au sol
// à côté du pilote après le posé (jusqu'au remballage).
// Géométrie procédurale (aucun asset) : calotte ronde de 12 fuseaux aux deux coloris alternés, gonflés (bombés) entre les
// coutures, cheminée (évent) au sommet avec son renfort ; 12 suspentes d'environ 4,7 m convergeant vers UN point d'attache
// (le maillon) au-dessus du pilote, puis deux élévateurs vers ses épaules. Toile à double face (jamais invisible vue de
// dessous ou de dessus), ombres des deux côtés, maillage non sujet au culling (bornes larges).
namespace ChMickair.Game.Glider
{
    public sealed class RescueCanopyView : MonoBehaviour
    {
        public const int Gores = 12, Rings = 8;
        /// <summary>Rayon (m) : coupole d'environ 6,6 m de diamètre, hauteur de calotte (m) : ronde un peu aplatie.</summary>
        public const float Radius = 3.3f, Height = 2.0f;
        const float VentPhi = 0.12f;            // demi-angle de la cheminée (évent) au sommet
        const float ShoulderY = 0.5f;           // épaules au-dessus du repère pilote
        const float LinkAboveShoulderM = 1.0f;  // maillon d'attache au-dessus des épaules (longueur des élévateurs)
        const float ShoulderHalfWidthM = 0.22f;
        const float CollapseS = 2.2f;           // durée de l'affaissement au sol

        LineRenderer[] _lines;
        LineRenderer[] _risers;
        Transform _cap;
        Mesh _capMesh;
        float _landedS = -1f;
        Vector3 _groundSpot;

        /// <summary>Point d'attache des suspentes (maillon, repère monde) calculé à la dernière synchronisation.</summary>
        public Vector3 LinkWorld { get; private set; }
        /// <summary>Distance (m) maillon → bord de la coupole (longueur des suspentes) à la dernière synchronisation.</summary>
        public float LineLengthM { get; private set; }

        /// <summary>Crée la coupole sous un parent, aux deux coloris donnés (RVB 0..1).</summary>
        public static RescueCanopyView Create(Transform parent, Color colourA, Color colourB)
        {
            var go = new GameObject("Secours ouvert");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<RescueCanopyView>();
            v.Build(colourA, colourB);
            return v;
        }

        /// <summary>Libère le maillage de la coupole (v20) : il ne suit pas la destruction du GameObject.</summary>
        void OnDestroy() => ReleaseMesh();

        /// <summary>Libère le maillage de la coupole (v20). Appelé à la destruction et par le banc éditeur.</summary>
        public void ReleaseMesh()
        {
            if (_capMesh == null) return;
            if (Application.isPlaying) Destroy(_capMesh);
            else DestroyImmediate(_capMesh);
            _capMesh = null;
        }

        static string Key(string n, Color c) => n + "_" + ColorUtility.ToHtmlStringRGB(c);

        void Build(Color a, Color b)
        {
            var capGo = new GameObject("Coupole", typeof(MeshFilter), typeof(MeshRenderer));
            capGo.transform.SetParent(transform, false);
            _cap = capGo.transform;
            _capMesh = BuildDome(Radius, Height, Gores, Rings);
            capGo.GetComponent<MeshFilter>().sharedMesh = _capMesh;
            var r = capGo.GetComponent<MeshRenderer>();
            // Clé de cache par coloris : sinon le premier coloris créé servait à tous les secours (article porté ignoré).
            r.sharedMaterials = new[]
            {
                GliderMaterials.Lit(Key("RescueA", a), a, 0.25f, 0f, 0, 20f, 1f, true),
                GliderMaterials.Lit(Key("RescueB", b), b, 0.25f, 0f, 0, 20f, 1f, true),
                GliderMaterials.Lit("RescueVent", new Color(0.92f, 0.92f, 0.9f), 0.2f, 0f, 0, 20f, 1f, true),
            };
            r.shadowCastingMode = ShadowCastingMode.TwoSided;
            r.receiveShadows = true;
            r.allowOcclusionWhenDynamic = false;   // jamais écartée par l'occlusion : la coupole doit rester visible
            var cord = GliderMaterials.Lit("RescueCord", new Color(0.86f, 0.86f, 0.82f), 0.2f);
            var strap = GliderMaterials.Lit("RescueRiser", new Color(0.12f, 0.12f, 0.12f), 0.3f);
            _lines = new LineRenderer[Gores];
            for (int i = 0; i < Gores; i++) _lines[i] = MakeLine("Suspente " + i, cord, 0.03f);
            _risers = new LineRenderer[2];
            for (int i = 0; i < 2; i++) _risers[i] = MakeLine("Élévateur " + (i == 0 ? "gauche" : "droit"), strap, 0.06f);
        }

        LineRenderer MakeLine(string name, Material m, float width)
        {
            var lg = new GameObject(name);
            lg.transform.SetParent(transform, false);
            var lr = lg.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.startWidth = lr.endWidth = width;
            lr.material = m;
            lr.useWorldSpace = true;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.allowOcclusionWhenDynamic = false;
            return lr;
        }

        /// <summary>Place la coupole au-dessus du pilote, dans son axe (elle suit l'oscillation), et tire les suspentes vers le
        /// maillon puis les épaules. Pendant le lancer elle n'est pas dessinée ; puis elle sort du sac au-dessus des épaules,
        /// s'élève et se gonfle (échelle de 0,15 à 1) jusqu'à la fin de la phase d'ouverture. Après le posé (secours à
        /// remballer), elle s'affaisse au sol à côté du pilote. `ground` : relief monde (x, z) → y, ou null (sol plat).</summary>
        public void Sync(Paraglider sim, Func<float, float, float> ground = null, float dt = 0f)
        {
            if (sim == null) return;
            bool landed = sim.Rescue.Used;
            float infl = landed ? 1f : sim.Rescue.DomeInflation;
            bool shown = infl > 0.001f;
            if (!landed) _landedS = -1f;
            if (_cap.gameObject.activeSelf != shown) _cap.gameObject.SetActive(shown);
            for (int i = 0; i < Gores; i++) if (_lines[i].enabled != shown) _lines[i].enabled = shown;
            for (int i = 0; i < 2; i++) if (_risers[i].enabled != shown) _risers[i].enabled = shown;
            if (!shown) return;
            var rot = Conv.ToUnity(sim.Pilot.Orientation);
            var pilotPos = Conv.ToUnity(sim.PilotWorldPosition());
            var canopy = Conv.ToUnity(sim.RescueDomeWorldPosition());
            float k = Mathf.Lerp(0.15f, 1f, infl);
            float ky = Mathf.Lerp(0.5f, 1f, infl);
            float spread = 1f;   // 1 : coupole ronde ; > 1 : étalée au sol
            float collapse = 0f;
            if (landed)
            {
                // Posé : la coupole redescend et s'affaisse à côté du pilote (à 2,2 m sur sa droite, sur le relief).
                if (_landedS < 0f)
                {
                    _landedS = 0f;
                    var side = Quaternion.Euler(0f, rot.eulerAngles.y, 0f) * Vector3.right;
                    var p = pilotPos + side * 2.2f;
                    _groundSpot = new Vector3(p.x, ground != null ? ground(p.x, p.z) : pilotPos.y - RescueChute.TouchdownHeightM, p.z);
                }
                _landedS += dt;
                collapse = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_landedS / CollapseS));
                canopy = Vector3.Lerp(canopy, _groundSpot, collapse);
                rot = Quaternion.Slerp(rot, Quaternion.Euler(0f, rot.eulerAngles.y, 0f), collapse);
                ky = Mathf.Lerp(1f, 0.1f, collapse);
                spread = Mathf.Lerp(1f, 1.25f, collapse);
            }
            var shoulders = pilotPos + rot * (Vector3.up * ShoulderY);
            var link = shoulders + rot * (Vector3.up * (LinkAboveShoulderM * (1f - 0.8f * collapse)));   // posé : les suspentes mollissent vers le harnais
            LinkWorld = link;
            transform.SetPositionAndRotation(canopy, rot);
            _cap.localScale = new Vector3(k * spread, ky, k * spread);
            // Les 12 suspentes partent du bord de la coupole (une par couture) vers le maillon unique.
            float len = 0f;
            for (int i = 0; i < Gores; i++)
            {
                float th = i * Mathf.PI * 2f / Gores;
                var rim = canopy + rot * new Vector3(Mathf.Cos(th) * Radius * k * spread, 0f, Mathf.Sin(th) * Radius * k * spread);
                _lines[i].SetPosition(0, rim);
                _lines[i].SetPosition(1, link);
                len += Vector3.Distance(rim, link);
            }
            LineLengthM = len / Gores;
            // Deux élévateurs du maillon aux épaules.
            for (int i = 0; i < 2; i++)
            {
                var sh = shoulders + rot * new Vector3(i == 0 ? -ShoulderHalfWidthM : ShoulderHalfWidthM, 0f, 0f);
                _risers[i].SetPosition(0, link);
                _risers[i].SetPosition(1, sh);
            }
        }

        /// <summary>Calotte ronde : `gores` fuseaux, chacun de 3 colonnes (coutures et milieu bombé) et `rings` anneaux du bord au
        /// pied de la cheminée. Fuseaux alternés sur deux sous-maillages, anneau d'évent sur un troisième. Origine au centre du
        /// bord (y = 0), sommet à y = height.</summary>
        public static Mesh BuildDome(float radius, float height, int gores, int rings)
        {
            var verts = new List<Vector3>();
            var t0 = new List<int>();
            var t1 = new List<int>();
            var tv = new List<int>();
            const int cols = 3;
            int rowLen = cols;
            for (int g = 0; g < gores; g++)
            {
                int baseIdx = verts.Count;
                for (int r = 0; r <= rings; r++)
                {
                    // VentPhi : cheminée ; premier anneau serré (renfort de l'évent, étroit) ; π/2 : bord.
                    float phi = r == 0 ? VentPhi : Mathf.Lerp(VentPhi + 0.07f, Mathf.PI * 0.5f, (r - 1) / (float)(rings - 1));
                    for (int c = 0; c < cols; c++)
                    {
                        float u = c / (float)(cols - 1);
                        float th = (g + u) * Mathf.PI * 2f / gores;
                        // Le fuseau se bombe entre ses coutures (la toile gonflée), plus près du bord qu'au sommet.
                        float bulge = 1f + 0.07f * Mathf.Sin(Mathf.PI * u) * Mathf.Sin(phi);
                        float rr = radius * Mathf.Sin(phi) * bulge;
                        verts.Add(new Vector3(rr * Mathf.Cos(th), height * Mathf.Cos(phi) * (1f + 0.02f * Mathf.Sin(Mathf.PI * u)), rr * Mathf.Sin(th)));
                    }
                }
                for (int r = 0; r < rings; r++)
                    for (int c = 0; c < cols - 1; c++)
                    {
                        int a = baseIdx + r * rowLen + c, b = a + 1, d = a + rowLen, e = d + 1;
                        var t = r == 0 ? tv : (g % 2 == 0 ? t0 : t1);
                        t.Add(a); t.Add(d); t.Add(b);
                        t.Add(b); t.Add(d); t.Add(e);
                    }
            }
            var mesh = new Mesh { name = "Coupole secours", subMeshCount = 3 };
            mesh.SetVertices(verts);
            mesh.SetTriangles(t0, 0);
            mesh.SetTriangles(t1, 1);
            mesh.SetTriangles(tv, 2);
            mesh.RecalculateNormals();
            // Bornes élargies : la coupole s'étale (affaissement) et ne doit jamais être écartée par le culling.
            mesh.RecalculateBounds();
            var bd = mesh.bounds;
            bd.Expand(new Vector3(2f, 1f, 2f));
            mesh.bounds = bd;
            return mesh;
        }
    }
}
