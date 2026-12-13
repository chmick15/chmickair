using System.Collections.Generic;
using ChMickair.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using SN = System.Numerics;

// Repère 3D des décollages (v32) : un anneau orange posé au sol, au point même du décollage (là où l'on s'arrête pour étaler
// la voile). On le trouve en marchant : la manche à air (6 m, à 15 m en aval) se voit de loin, l'anneau marque le lieu exact.
// L'anneau épouse le relief (ses sommets sont pris sur la hauteur de la région) et reste discret : pas de collision.
// Procédural, aucun fichier. Les décollages secrets n'ont pas de repère (il faut les trouver).
namespace ChMickair.Game.HikeFly
{
    public static class TakeoffMarkers
    {
        /// <summary>Segments de l'anneau, rayons intérieur et extérieur (m), relevé au-dessus du sol (m).</summary>
        const int Segments = 40;
        const float InnerM = 3.0f, OuterM = 4.2f, LiftM = 0.3f;

        static Material _mat;

        /// <summary>Crée un repère pour chaque décollage visible de la région. Renvoie leur nombre.</summary>
        public static int Build(RegionData region)
        {
            var root = new GameObject("Reperes decollage");
            int n = 0;
            foreach (var p in region.PoisOfType("takeoff"))
            {
                if (p.Secret) continue;
                var go = new GameObject("Repere " + p.Id);
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = Ring(region, p.X, p.Z);
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = Mat();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                n++;
            }
            return n;
        }

        static Mesh Ring(RegionData region, float cx, float cz)
        {
            var verts = new List<Vector3>(2 * Segments + 2);
            var tris = new List<int>(6 * Segments);
            for (int i = 0; i <= Segments; i++)
            {
                float a = i * Mathf.PI * 2f / Segments;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                verts.Add(Point(region, cx, cz, c, s, InnerM));
                verts.Add(Point(region, cx, cz, c, s, OuterM));
            }
            for (int i = 0; i < Segments; i++)
            {
                int a = 2 * i, b = 2 * i + 1, c = 2 * i + 2, d = 2 * i + 3;
                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(b); tris.Add(c); tris.Add(d);
            }
            var normals = new Vector3[verts.Count];
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
            var mesh = new Mesh { name = "Repere decollage" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.normals = normals;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Un point de l'anneau, en coordonnées Unity, sur le relief de la région (simulation → Unity).</summary>
        static Vector3 Point(RegionData region, float cx, float cz, float c, float s, float r)
        {
            float x = cx + c * r, z = cz + s * r;
            float y = region.GroundAt(x, z) + LiftM;
            return Conv.ToUnityXZ(new SN.Vector2(x, z), y);
        }

        /// <summary>Matériau orange partagé, double face (l'anneau se voit d'en haut comme de côté). Cherché une seule fois.</summary>
        static Material Mat()
        {
            if (_mat != null) return _mat;
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit") ?? Shader.Find("Sprites/Default");
            var col = new Color(1f, 0.5f, 0.12f, 1f);
            _mat = new Material(sh) { name = "ChMickair_RepereDecollage", color = col };
            _mat.SetColor("_BaseColor", col);
            _mat.SetFloat("_Smoothness", 0.1f);
            _mat.SetFloat("_Cull", 0f);
            _mat.doubleSidedGI = true;
            return _mat;
        }
    }
}
