using System.Collections.Generic;
using System.IO;
using ChMickair.Sim;
using ChMickair.Vegetation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Végétation de la vallée, posée sur la scène Vallee.unity déjà construite (ValleyBuilder) :
//  - arbres : AUCUN arbre dans les Terrains. La forêt procédurale de la simulation
//    (ForestField, des millions d'arbres définis par cellule) est dessinée par le composant
//    ForestStreamer, dans un GameObject « Foret » : il reçoit les prototypes (maillages et
//    matériaux des 8 arbres, LOD0/LOD1/silhouette) ;
//  - détails : herbe et fleurs selon la couche de sol (prairie, alpage ; ni roche, neige,
//    sentier ni lac), moins sous la forêt ; rochers selon WorldLayout.GroundRock ;
//  - distances des détails, puis sauvegarde de la scène.
// Lancement : menu « Ch'Mickair/Végétation » ou
//   Unity -batchmode -projectPath unity/ChMickair -executeMethod ChMickair.EditorTools.Vegetation.VegetationBuilder.Build -quit
namespace ChMickair.EditorTools.Vegetation
{
    public static class VegetationBuilder
    {
        const string ScenePath = "Assets/Scenes/Vallee.unity";
        const string Root = "Assets/Generated/Vegetation";
        const int Tiles = 5;           // 5 × 5 tuiles de 4 800 m (ADR-029)
        const int DetailRes = 1024;
        const int PatchRes = 16;
        const int MaxDensity = 16;

        [MenuItem("Ch'Mickair/Végétation")]
        public static void Build()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var region = RegionData.Load(Path.Combine(Application.streamingAssetsPath, "Regions/vallee_mickair"));
            var trails = new TrailNetwork(region);

            // Actifs : dans une scène jetable (les silhouettes des arbres se rendent ici).
            if (AssetDatabase.IsValidFolder(Root)) AssetDatabase.DeleteAsset(Root);
            VegAssets.EnsureFolder(Root);
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.6f, 0.66f);
            var treeProtos = TreePrototypes.BuildAll();
            var detailProtos = VegetationDetails.BuildAll();
            Debug.Log($"[Ch'Mickair] Actifs créés ({clock.Elapsed.TotalSeconds:0.0} s).");

            // Scène : les 25 terrains construits par ValleyBuilder.
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var byName = new Dictionary<string, Terrain>();
            foreach (var t in Object.FindObjectsByType<Terrain>()) byName[t.name] = t;

            // Plus aucun arbre dans les Terrains : la forêt est dessinée par ForestStreamer.
            int detailCells = 0;
            for (int tx = 0; tx < Tiles; tx++)
                for (int tz = 0; tz < Tiles; tz++)
                {
                    var t = byName[$"Terrain_{tx}_{tz}"];
                    var td = t.terrainData;
                    td.treePrototypes = new TreePrototype[0];
                    td.SetTreeInstances(new UnityEngine.TreeInstance[0], true);
                    t.drawTreesAndFoliage = true;   // (herbe et fleurs ; aucun arbre)
                    t.treeDistance = 0f;

                    detailCells += PaintDetails(t, td, region, trails, detailProtos);
                    t.detailObjectDistance = 70f;
                    t.detailObjectDensity = 1f;
                    EditorUtility.SetDirty(td);
                }

            var forest = GameObject.Find("Foret") ?? new GameObject("Foret");
            var streamer = forest.GetComponent<ForestStreamer>() ?? forest.AddComponent<ForestStreamer>();
            streamer.Protos = new TreeProto[ForestStreamer.ProtoCount];
            for (int sp = 0; sp < 4; sp++)
                for (int v = 0; v < TreePrototypes.Variants; v++)
                {
                    var prefab = treeProtos[TreePrototypes.Index((TreeSpecies)sp, v)];
                    streamer.Protos[TreePrototypes.Index((TreeSpecies)sp, v)] = ProtoOf(prefab, TreePrototypes.RefRadius((TreeSpecies)sp));
                }
            EditorUtility.SetDirty(streamer);

            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Ch'Mickair] Végétation posée : {detailCells} cellules de détail, forêt procédurale ({ForestStreamer.ProtoCount} prototypes), {clock.Elapsed.TotalSeconds:0} s au total.");
        }

        /// <summary>Maillages et matériaux d'un prototype (enfants de la prefab : Tronc, Feuillage_LOD0/1, Billboard).</summary>
        static TreeProto ProtoOf(GameObject prefab, float refRadius)
        {
            Mesh MeshOf(string child) => prefab.transform.Find(child)?.GetComponent<MeshFilter>()?.sharedMesh;
            Material MatOf(string child) => prefab.transform.Find(child)?.GetComponent<MeshRenderer>()?.sharedMaterial;
            return new TreeProto
            {
                Trunk = MeshOf("Tronc"), TrunkMat = MatOf("Tronc"),
                Leaves0 = MeshOf("Feuillage_LOD0"), Leaves1 = MeshOf("Feuillage_LOD1"), LeafMat = MatOf("Feuillage_LOD0"),
                Billboard = MeshOf("Billboard"), BillboardMat = MatOf("Billboard"),
                RefRadius = refRadius,
            };
        }

        /// <summary>Peint les couches de détail d'une tuile. Retourne le nombre de cellules non nulles.</summary>
        static int PaintDetails(Terrain t, TerrainData td, RegionData region, TrailNetwork trails, DetailPrototype[] protos)
        {
            td.detailPrototypes = protos;
            td.SetDetailResolution(DetailRes, PatchRes);
            int res = DetailRes;
            float size = td.size.x;
            float cell = size / res;
            var p0 = t.transform.position;
            float[,,] alpha = td.GetAlphamaps(0, 0, td.alphamapWidth, td.alphamapHeight);
            int aw = alpha.GetLength(1), ah = alpha.GetLength(0);

            var maps = new int[protos.Length][,];
            for (int l = 0; l < maps.Length; l++) maps[l] = new int[res, res];
            var rocks = RockCounts(region, p0, size, cell, res);

            int used = 0;
            for (int yi = 0; yi < res; yi++)
                for (int xi = 0; xi < res; xi++)
                {
                    // Coordonnées simulation de la cellule (x, z = −z Unity).
                    float wx = p0.x + (xi + 0.5f) * cell;
                    float sz = -(p0.z + (yi + 0.5f) * cell);
                    int ax = Mathf.Min(aw - 1, xi * aw / res), ay = Mathf.Min(ah - 1, yi * ah / res);
                    // Couches : 0 prairie, 1 alpage (et sentiers), 2 sous-bois, 3 roche (parois, crêtes, berges),
                    // 5 éboulis clair (cônes, ravines : pas d'herbe).
                    float prairie = alpha[ay, ax, 0], alpage = alpha[ay, ax, 1], forestFloor = alpha[ay, ax, 2];
                    float rock = Mathf.Clamp01(alpha[ay, ax, 3] + alpha[ay, ax, 5]);
                    float trail = trails.DistanceToTrail(wx, sz) < 1.5f ? 1f : 0f;
                    float forest = region.ForestDensity(wx, sz);
                    float patch = Mathf.Clamp01((Mathf.PerlinNoise(wx * 0.004f + 13f, sz * 0.004f + 2f) - 0.3f) * 2f);

                    // Herbe : prairie et alpage, moins sous les arbres, par plaques.
                    float grass = (prairie + 0.8f * alpage + 0.35f * forestFloor) * (1f - 0.8f * forest) * (1f - trail) * (1f - rock) * (0.35f + 0.65f * patch);
                    int g = Mathf.Min(MaxDensity, Mathf.RoundToInt(Mathf.Clamp01(grass) * 12f));
                    if (g > 0)
                    {
                        maps[Mathf.PerlinNoise(wx * 0.02f + 40f, sz * 0.02f) > 0.5f ? VegetationDetails.GrassA : VegetationDetails.GrassB][yi, xi] = g;
                        used++;
                    }

                    // Fleurs : dans les prairies, en taches.
                    float flower = prairie * Mathf.Clamp01((Mathf.PerlinNoise(wx * 0.02f + 11f, sz * 0.02f + 5f) - 0.55f) * 4f) * (1f - forest);
                    int f = Mathf.Min(MaxDensity, Mathf.RoundToInt(flower * 6f));
                    if (f > 0)
                    {
                        maps[Mathf.PerlinNoise(wx * 0.05f, sz * 0.05f) > 0.5f ? VegetationDetails.Dandelion : VegetationDetails.Celandine][yi, xi] = f;
                        used++;
                    }

                    // Rochers : cailloux de la simulation (WorldLayout.GroundRock).
                    for (int r = 0; r < 2; r++)
                        if (rocks[r][yi, xi] > 0)
                        {
                            maps[VegetationDetails.RockA + r][yi, xi] = Mathf.Min(MaxDensity, rocks[r][yi, xi]);
                            used++;
                        }
                }
            for (int l = 0; l < maps.Length; l++) td.SetDetailLayer(0, 0, l, maps[l]);
            return used;
        }

        /// <summary>Compte les rochers de la simulation tombant dans la tuile, par cellule de détail
        /// (grille de candidats de 1,6 m ; 55 % gardés pour limiter le nombre d'objets).</summary>
        static int[][,] RockCounts(RegionData region, Vector3 p0, float size, float cell, int res)
        {
            var counts = new int[2][,];
            counts[0] = new int[res, res];
            counts[1] = new int[res, res];
            float x0 = p0.x, x1 = p0.x + size;
            float z0 = p0.z, z1 = p0.z + size;   // Unity z (= −z simulation)
            int i0 = Mathf.FloorToInt(x0 / WorldLayout.RockCell), i1 = Mathf.FloorToInt(x1 / WorldLayout.RockCell);
            int j0 = Mathf.FloorToInt(-z1 / WorldLayout.RockCell), j1 = Mathf.FloorToInt(-z0 / WorldLayout.RockCell);
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    if (!WorldLayout.GroundRock(region, i, j, out var rock)) continue;
                    unchecked
                    {
                        uint h = (uint)(i * 73856093) ^ (uint)(j * 19349663);
                        h ^= h >> 13;
                        if (h % 100u >= 55u) continue;
                    }
                    float rx = rock.Pos.X, rz = -rock.Pos.Z;
                    if (rx < x0 || rx >= x1 || rz < z0 || rz >= z1) continue;
                    int xi = Mathf.Min(res - 1, (int)((rx - x0) / cell));
                    int yi = Mathf.Min(res - 1, (int)((rz - z0) / cell));
                    counts[(i + 3 * j) & 1][yi, xi]++;
                }
            return counts;
        }
    }
}
