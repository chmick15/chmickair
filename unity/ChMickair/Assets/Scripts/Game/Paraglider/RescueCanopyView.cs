using System.Collections.Generic;
using ChMickair.Game;
using ChMickair.Sim;
using UnityEngine;

// Secours ouvert (v19) : la coupole du parachute de secours et ses suspentes vers les épaules du pilote. Affichée à la place
// de la voile principale (ParagliderView.Refresh) pendant que le secours descend. Géométrie procédurale : une calotte
// (demi-ellipsoïde, ~7 m de diamètre), deux coloris en secteurs alternés (le coloris de l'article), suspentes en LineRenderer.
namespace ChMickair.Game.Glider
{
    public sealed class RescueCanopyView : MonoBehaviour
    {
        const int Sectors = 8, Rings = 4;
        const float Radius = 3.4f, Height = 2.2f;
        const float ShoulderY = 0.5f;

        LineRenderer[] _lines;
        Transform _cap;
        Mesh _capMesh;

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

        void Build(Color a, Color b)
        {
            var capGo = new GameObject("Coupole", typeof(MeshFilter), typeof(MeshRenderer));
            capGo.transform.SetParent(transform, false);
            _cap = capGo.transform;
            _capMesh = BuildDome(Radius, Height, Sectors, Rings);
            capGo.GetComponent<MeshFilter>().sharedMesh = _capMesh;
            var r = capGo.GetComponent<MeshRenderer>();
            r.sharedMaterials = new[]
            {
                GliderMaterials.Lit("RescueA", a, 0.3f),
                GliderMaterials.Lit("RescueB", b, 0.3f),
            };
            var cord = GliderMaterials.Lit("RescueCord", new Color(0.12f, 0.12f, 0.12f), 0.2f);
            _lines = new LineRenderer[Sectors];
            for (int i = 0; i < Sectors; i++)
            {
                var lg = new GameObject("Suspente " + i);
                lg.transform.SetParent(transform, false);
                var lr = lg.AddComponent<LineRenderer>();
                lr.positionCount = 2;
                lr.startWidth = lr.endWidth = 0.035f;
                lr.material = cord;
                lr.useWorldSpace = true;
                _lines[i] = lr;
            }
        }

        /// <summary>Place la coupole au-dessus du pilote, dans son axe (elle suit l'oscillation), et tire les suspentes vers ses
        /// épaules. Refonte (§ 3c) : pendant le lancer elle n'est pas dessinée ; puis elle sort du sac au-dessus des épaules,
        /// s'élève et se gonfle (échelle de 0,15 à 1) jusqu'à la fin de la phase d'ouverture.</summary>
        public void Sync(Paraglider sim)
        {
            if (sim == null) return;
            float infl = sim.Rescue.DomeInflation;
            bool shown = infl > 0.001f;
            if (_cap.gameObject.activeSelf != shown) _cap.gameObject.SetActive(shown);
            for (int i = 0; i < Sectors; i++) if (_lines[i].enabled != shown) _lines[i].enabled = shown;
            if (!shown) return;
            var rot = Conv.ToUnity(sim.Pilot.Orientation);
            var canopy = Conv.ToUnity(sim.RescueDomeWorldPosition());
            var pilot = Conv.ToUnity(sim.PilotWorldPosition()) + rot * (Vector3.up * ShoulderY);
            float k = Mathf.Lerp(0.15f, 1f, infl);
            transform.SetPositionAndRotation(canopy, rot);
            _cap.localScale = new Vector3(k, Mathf.Lerp(0.5f, 1f, infl), k);
            for (int i = 0; i < Sectors; i++)
            {
                float th = (i + 0.5f) * Mathf.PI * 2f / Sectors;
                var rim = canopy + rot * new Vector3(Mathf.Cos(th) * Radius * 0.92f * k, 0f, Mathf.Sin(th) * Radius * 0.92f * k);
                // Les suspentes arrivent aux deux épaules (avant et arrière, côtés alternés).
                var shoulder = pilot + rot * new Vector3(i % 2 == 0 ? 0.2f : -0.2f, 0f, i < Sectors / 2 ? 0.15f : -0.15f);
                _lines[i].SetPosition(0, rim);
                _lines[i].SetPosition(1, shoulder);
            }
        }

        /// <summary>Calotte : demi-ellipsoïde de rayon R et de hauteur H, pôle en haut ; secteurs alternés sur deux sous-maillages.</summary>
        static Mesh BuildDome(float radius, float height, int sectors, int rings)
        {
            var verts = new List<Vector3>();
            for (int r = 0; r <= rings; r++)
            {
                float phi = Mathf.PI * 0.5f * r / rings;   // 0 : pôle, π/2 : bord
                for (int s = 0; s <= sectors; s++)
                {
                    float th = Mathf.PI * 2f * s / sectors;
                    verts.Add(new Vector3(radius * Mathf.Sin(phi) * Mathf.Cos(th), height * Mathf.Cos(phi), radius * Mathf.Sin(phi) * Mathf.Sin(th)));
                }
            }
            var t0 = new List<int>();
            var t1 = new List<int>();
            int row = sectors + 1;
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < sectors; s++)
                {
                    int a = r * row + s, b = a + 1, c = a + row, d = c + 1;
                    var t = s % 2 == 0 ? t0 : t1;
                    t.Add(a); t.Add(c); t.Add(b);
                    t.Add(b); t.Add(c); t.Add(d);
                }
            var mesh = new Mesh { name = "Coupole secours", subMeshCount = 2 };
            mesh.SetVertices(verts);
            mesh.SetTriangles(t0, 0);
            mesh.SetTriangles(t1, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
