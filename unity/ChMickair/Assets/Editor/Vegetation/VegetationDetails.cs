using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Détails du Terrain (herbe, fleurs, rochers) fabriqués à partir des modèles CC0 Poly Haven :
//   0 herbe A, 1 herbe B  : touffes (texture alpha de grass_medium_01 / _02) ;
//   2 pissenlit, 3 ficaire : fleurs (dandelion_01 / celandine_01) ;
//   4, 5 rochers : rock_07 et boulder_01 (FBX fusionné, normalisé à ~1,6 m).
// Les rochers suivent WorldLayout.GroundRock (cailloux de la simulation, non bloquants).
namespace ChMickair.EditorTools.Vegetation
{
    public static class VegetationDetails
    {
        public const string Dir = "Assets/Generated/Vegetation/Details";
        public const int GrassA = 0, GrassB = 1, Dandelion = 2, Celandine = 3, RockA = 4;
        public const int Count = 6;
        static readonly string[] RockIds = { "rock_07", "boulder_01" };

        public static DetailPrototype[] BuildAll()
        {
            VegAssets.EnsureFolder(Dir);
            var protos = new DetailPrototype[Count];
            var green = new Color(0.36f, 0.48f, 0.18f);
            var dry = new Color(0.58f, 0.52f, 0.26f);
            protos[GrassA] = Grass(PlantTexture("grass_medium_01", "herbe_01"), green, dry, DetailRenderMode.Grass, 0.45f, 0.85f);
            protos[GrassB] = Grass(PlantTexture("grass_medium_02", "herbe_02"), green, dry, DetailRenderMode.Grass, 0.4f, 0.75f);
            protos[Dandelion] = Grass(PlantTexture("dandelion_01", "pissenlit"), Color.white, Color.white, DetailRenderMode.GrassBillboard, 0.22f, 0.4f);
            protos[Celandine] = Grass(PlantTexture("celandine_01", "ficaire"), Color.white, Color.white, DetailRenderMode.GrassBillboard, 0.2f, 0.36f);
            for (int r = 0; r < RockIds.Length; r++)
                protos[RockA + r] = new DetailPrototype
                {
                    prototype = RockPrefab(RockIds[r]),
                    usePrototypeMesh = true,
                    renderMode = DetailRenderMode.VertexLit,
                    minWidth = 0.6f, maxWidth = 1.8f, minHeight = 0.6f, maxHeight = 1.8f,
                    healthyColor = Color.white, dryColor = Color.white,
                };
            return protos;
        }

        static DetailPrototype Grass(Texture2D tex, Color healthy, Color dryC, DetailRenderMode mode, float minH, float maxH)
            => new DetailPrototype
            {
                prototypeTexture = tex,
                renderMode = mode,
                healthyColor = healthy,
                dryColor = dryC,
                minWidth = minH, maxWidth = maxH,
                minHeight = minH, maxHeight = maxH,
                noiseSpread = 0.5f,
            };

        /// <summary>Plante Poly Haven : couleur + alpha séparés, recomposés en PNG RGBA (512 px).</summary>
        static Texture2D PlantTexture(string id, string name)
        {
            string dir = $"Assets/ThirdParty/PolyHaven/Models/{id}";
            var img = Img.Load($"{dir}/{id}_diff_2k.jpg", $"{dir}/{id}_alpha_2k.jpg", 512);
            img.Dilate();
            return img.Save($"{Dir}/{name}.png", true, 512);
        }

        /// <summary>FBX Poly Haven → un seul maillage (sommets dans l'espace local, centré,
        /// posé sur y = 0, plus grande emprise horizontale ≈ 1,6 m) + matériau opaque.</summary>
        static GameObject RockPrefab(string id)
        {
            string dir = $"Assets/ThirdParty/PolyHaven/Models/{id}";
            var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{dir}/{id}.fbx");
            if (src == null)
            {
                Debug.LogError($"[Ch'Mickair] Modèle de rocher absent : {dir}/{id}.fbx (lancer tools/fetch_assets_vegetation.sh).");
                return null;
            }
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
            var filters = inst.GetComponentsInChildren<MeshFilter>();
            var raw = Combine(filters, inst.transform, Matrix4x4.identity);
            var b = raw.bounds;
            float s = 1.6f / Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.z));
            var post = Matrix4x4.Scale(Vector3.one * s) * Matrix4x4.Translate(new Vector3(-b.center.x, -b.min.y, -b.center.z));
            var full = Combine(filters, inst.transform, post);
            Object.DestroyImmediate(inst);
            var mesh = Decimate(full, MaxRockTriangles);
            mesh.name = $"Rocher_{id}";
            Debug.Log($"[Ch'Mickair] Rocher {id} : {full.triangles.Length / 3} triangles → {mesh.triangles.Length / 3} (facteur {s:0.000}).");

            var mat = VegAssets.Opaque($"{Dir}/Mat_{id}.mat",
                AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{id}_diff_2k.jpg"),
                AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{id}_nor_gl_2k.jpg"), 0.15f, Color.white);
            VegAssets.SaveMesh(mesh, $"{Dir}/Rocher_{id}.asset");
            var root = new GameObject($"Rocher_{id}");
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            root.AddComponent<MeshRenderer>().sharedMaterial = mat;
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{Dir}/Rocher_{id}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>Rochers de détail (v20) : ≈ 300 triangles au plus (2 500 avant) ; ils sont vus de loin, à 1,6 m.</summary>
        const int MaxRockTriangles = 300;

        /// <summary>Simplification par regroupement de sommets : on fusionne les sommets d'une même
        /// case de grille (de plus en plus grande) jusqu'à passer sous `maxTris`. UV et normales
        /// du premier sommet de chaque case sont gardées (la texture reste plaquée).</summary>
        static Mesh Decimate(Mesh src, int maxTris)
        {
            var verts = src.vertices;
            var norms = src.normals;
            var uvs = src.uv;
            var tris = src.triangles;
            float[] cells = { 0.02f, 0.03f, 0.04f, 0.05f, 0.06f, 0.08f, 0.1f, 0.12f, 0.15f, 0.2f, 0.25f, 0.3f, 0.36f, 0.42f, 0.5f };
            var nv = new List<Vector3>();
            var nn = new List<Vector3>();
            var nuv = new List<Vector2>();
            var nt = new List<int>();
            foreach (float c in cells)
            {
                var map = new Dictionary<(int, int, int), int>();
                var remap = new int[verts.Length];
                nv.Clear(); nn.Clear(); nuv.Clear(); nt.Clear();
                for (int i = 0; i < verts.Length; i++)
                {
                    var p = verts[i];
                    var key = (Mathf.FloorToInt(p.x / c), Mathf.FloorToInt(p.y / c), Mathf.FloorToInt(p.z / c));
                    if (!map.TryGetValue(key, out int idx))
                    {
                        idx = nv.Count;
                        map[key] = idx;
                        nv.Add(p);
                        nn.Add(norms.Length > i ? norms[i] : Vector3.up);
                        nuv.Add(uvs.Length > i ? uvs[i] : Vector2.zero);
                    }
                    remap[i] = idx;
                }
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    int a = remap[tris[t]], b = remap[tris[t + 1]], d = remap[tris[t + 2]];
                    if (a == b || b == d || a == d) continue;
                    nt.Add(a); nt.Add(b); nt.Add(d);
                }
                if (nt.Count / 3 <= maxTris) break;
            }
            var m = new Mesh { indexFormat = nv.Count < 65000 ? IndexFormat.UInt16 : IndexFormat.UInt32 };
            m.SetVertices(nv);
            m.SetNormals(nn);
            m.SetUVs(0, nuv);
            m.SetTriangles(nt, 0);
            m.RecalculateBounds();
            return m;
        }

        static Mesh Combine(MeshFilter[] filters, Transform root, Matrix4x4 post)
        {
            var list = new List<CombineInstance>();
            foreach (var mf in filters)
            {
                if (mf.sharedMesh == null) continue;
                list.Add(new CombineInstance
                {
                    mesh = mf.sharedMesh,
                    transform = post * root.worldToLocalMatrix * mf.transform.localToWorldMatrix,
                });
            }
            var m = new Mesh { indexFormat = IndexFormat.UInt32 };
            m.CombineMeshes(list.ToArray(), true, true);
            return m;
        }
    }
}
