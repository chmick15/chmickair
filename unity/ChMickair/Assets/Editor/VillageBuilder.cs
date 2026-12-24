using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ChMickair.Game;
using ChMickair.Game.Buildings;
using ChMickair.Game.HikeFly;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using SN = System.Numerics;

// Construit les villages, le téléphérique et le petit mobilier de la vallée dans
// la scène Vallee.unity, à partir de la disposition de la SIMULATION
// (WorldLayout) : mêmes positions, mêmes emprises, mêmes hauteurs que les collisions.
//
// Explication
// -----------
// Pour chaque objet de WorldLayout : un GameObject placé à Conv.ToUnity(Pos), tourné
// par Conv.ToUnity(Rotation) et mis à l'échelle du bâtiment. Ses maillages
// procéduraux (ChaletModel, ChurchModel, CableCarModel, PropModels) existent en
// trois niveaux de détail pour les grands objets (LODGroup). Ses colliders
// reprennent les formes d'obstacles de la simulation : boîtes, prismes, cônes,
// capsules. Les maillages sont sauvegardés comme assets (Assets/Generated/Villages/
// Meshes) : la scène ne contient que des références. Seule la racine « Villages »
// est recréée ; le reste de la scène (terrain, végétation…) n'est pas touché.
//
// Lancement : menu « Ch'Mickair/Villages » ou
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.VillageBuilder.Build
namespace ChMickair.EditorTools
{
    public static class VillageBuilder
    {
        const string ScenePath = "Assets/Scenes/Vallee.unity";
        const string MeshDir = "Assets/Generated/Villages/Meshes";
        const string RootName = "Villages";
        // Seuils de hauteur d'écran (fraction) : LOD0 au-dessus de 10 %, LOD1 au-dessus de 2,5 %, LOD2 au-dessous.
        static readonly float[] LodScreen = { 0.10f, 0.025f, 0f };

        /// <summary>Un niveau de détail : maillage et matériaux (dans l'ordre des sous-maillages).</summary>
        sealed class LodMesh
        {
            public Mesh Mesh;
            public Material[] Mats;
        }

        static Dictionary<BMat, Material> _mats;
        static readonly Dictionary<string, LodMesh[]> _lodCache = new Dictionary<string, LodMesh[]>();
        static readonly Dictionary<string, Mesh> _colCache = new Dictionary<string, Mesh>();

        [MenuItem("Ch'Mickair/Villages")]
        public static void Build()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var region = RegionData.Load(Path.Combine(Application.streamingAssetsPath, "Regions/vallee_mickair"));
            var trails = new TrailNetwork(region);
            var npcs = new Npcs(region);
            var hamlets = new Hamlets(region, npcs);
            var cable = new CableCar(region);
            var shuttle = new Shuttle(region, trails, hamlets);
            var layout = new WorldLayout(region, trails, npcs, hamlets, cable, shuttle);

            // Nettoyage : racine et maillages générés précédemment.
            var old = GameObject.Find(RootName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old);
            if (AssetDatabase.IsValidFolder(MeshDir)) AssetDatabase.DeleteAsset(MeshDir);
            Directory.CreateDirectory(MeshDir);
            AssetDatabase.Refresh();
            _lodCache.Clear();
            _colCache.Clear();
            _mats = VillageMaterials.Build();

            var root = new GameObject(RootName).transform;
            var gBat = Group("Batiments", root);
            var gCable = Group("Teleferique", root);
            var gSmall = Group("Petits_objets", root);

            foreach (var b in layout.Buildings)
            {
                var pos = Conv.ToUnity(b.Pos);
                var rot = RotOf(b.Yaw);
                var scale = new Vector3(b.Scale.X, b.Scale.Y, b.Scale.Z);
                switch (b.Kind)
                {
                    case BuildingKind.Chalet:
                    {
                        int variant = b.Variant;
                        int sub = (int)((WorldLayout.Fnv1a(b.Id) >> 9) & 1UL);
                        string key = $"chalet_{variant}_{sub}";
                        var lods = Lods(key, 3, lod => ChaletModel.Build(ChaletModel.StyleFor(variant, sub), lod));
                        var go = Spawn(b.Id, gBat, pos, rot, scale, lods);
                        AddChaletColliders(go);
                        break;
                    }
                    case BuildingKind.Hut:
                    {
                        // Abris des personnages : chalet de bois réduit (échelle uniforme s).
                        int variant = b.Variant == 1 ? 1 : 0;
                        var style = variant == 1 ? ChaletModel.StyleFor(2, 1) : ChaletModel.StyleFor(0, 1);
                        var lods = Lods($"hut_{variant}", 3, lod => ChaletModel.Build(style, lod));
                        var go = Spawn(b.Id, gBat, pos, rot, scale, lods);
                        AddChaletColliders(go);
                        // Socle de la simulation (Obstacles.AddBox du hameau), ramené à l'échelle 1 de l'objet.
                        float s = b.Scale.X;
                        AddBox(go, new Vector3(0f, -1.2f / s, 0f), new Vector3(2.8f / s, 1.5f / s, 3.6f / s));
                        // Enseigne sur la rambarde du balcon, côté rue (façade = +z en Unity : la simulation place la façade
                        // en −z, et Conv.ToUnity inverse z) : boutique de Théo, boutique de Lucie (Mickair Shop), maison de Marcel, refuge d'Anna.
                        string sign = HutSign(b.Group);
                        if (sign != null)
                        {
                            // Bâtiment des compétitions : trois lignes (FR, ES, EN) sur une planche plus haute.
                            var size = b.Group == Npcs.Organiser ? new Vector2(3.6f / s, 1.25f / s) : new Vector2(2.2f / s, 0.5f / s);
                            // Abri agrandi (bâtiment des compétitions) : la planche se pose devant la façade, qui est à 6,1 m du centre
                            // en repère local (le rapport d'échelle compte) ; les petits abris gardent leur position.
                            var at = b.Group == Npcs.Organiser ? new Vector3(0f, 3.25f / s, 6.4f) : new Vector3(0f, 3.25f / s, 4.05f / s);
                            ChMickair.Game.Shop.ShopSign.Build(go.transform, at, Quaternion.Euler(0f, 180f, 0f), size, sign);
                        }
                        break;
                    }
                    case BuildingKind.Church:
                    {
                        var lods = Lods("eglise", 3, lod => ChurchModel.Build(lod));
                        var go = Spawn(b.Id, gBat, pos, rot, scale, lods);
                        AddBox(go, new Vector3(0f, 4f, 0f), new Vector3(4.5f, 4f, 10f));
                        AddBox(go, new Vector3(0f, 10f, 11f), new Vector3(2.5f, 10f, 2.5f));
                        AddConvex(go, "eglise_fleche", () =>
                        {
                            var m = new BMesh();
                            m.Frustum(new Vector3(0f, 20f, 11f), new Vector3(0f, 29f, 11f), 3f, 0f, 8, BMat.Tin, caps: false);
                            return m;
                        });
                        break;
                    }
                    case BuildingKind.CableStation:
                    {
                        // Gare d'arrivée (station:top) : sortie, panneau « SORTIE » à la place de l'entrée (CableCarModel.Station).
                        bool arrival = b.Id == "station:top";
                        var lods = Lods(arrival ? "gare_arrivee" : "gare", 3, lod => CableCarModel.Station(lod, arrival));
                        var go = Spawn(b.Id, gCable, pos, rot, scale, lods);
                        AddStationColliders(go);
                        if (arrival)
                            // Hors de l'axe du pylône (x = 0) : à droite de la façade, lisible depuis le quai.
                            ChMickair.Game.Shop.ShopSign.Build(go.transform, new Vector3(3.6f, 8.4f, 3.14f), Quaternion.identity,
                                                               new Vector2(6.4f, 1.1f), "SORTIE · CUMULUS");
                        break;
                    }
                    case BuildingKind.ChairStation:
                    {
                        // v33 : gare de télésiège (même quai et même roue que le téléphérique, sans son panneau).
                        bool arrival = b.Id.EndsWith(":top", System.StringComparison.Ordinal);
                        var lods = Lods(arrival ? "gare_telesiege_arrivee" : "gare_telesiege", 3, lod => CableCarModel.Station(lod, arrival, true));
                        var go = Spawn(b.Id, gCable, pos, rot, scale, lods);
                        AddStationColliders(go);
                        string label = b.Id.Contains("venturi") ? "VENTURI" : "CUMULUS";
                        ChMickair.Game.Shop.ShopSign.Build(go.transform, new Vector3(3.6f, 8.4f, 3.14f), Quaternion.identity,
                                                           new Vector2(6.4f, 1.1f), (arrival ? "SORTIE · " : "TÉLÉSIÈGE · ") + label);
                        break;
                    }
                    case BuildingKind.Refuge:
                    {
                        // v33 : refuge du Cumulus (bâtiment du gardien) : terrasse en façade (+z), enseigne au-dessus de la porte.
                        var lods = Lods("refuge", 3, lod => RefugeModel.Build(lod));
                        var go = Spawn(b.Id, gBat, pos, rot, scale, lods);
                        AddBox(go, new Vector3(0f, 3.5f, 0f), new Vector3(7f, 3.5f, 5.5f));
                        // Planche de bois (RefugeModel) ; lettrage crème posé devant, face à la terrasse.
                        ChMickair.Game.Shop.ShopSign.Lettering(go.transform, new Vector3(0f, RefugeModel.SignY, 5.36f), Quaternion.Euler(0f, 180f, 0f),
                                                               new Vector2(6.4f, 0.8f), "REFUGE DU CUMULUS", new Color(0.98f, 0.93f, 0.8f));
                        break;
                    }
                    case BuildingKind.Fountain:
                    {
                        var lods = Lods("fontaine", 1, _ => PropModels.Fountain());
                        var go = Spawn(b.Id, gSmall, pos, rot, scale, lods);
                        AddConvex(go, "fontaine", () =>
                        {
                            var m = new BMesh();
                            m.Frustum(new Vector3(0f, -0.15f, 0f), new Vector3(0f, 0.55f, 0f), 1.1f, 1.0f, 16, BMat.Stone, caps: false);
                            return m;
                        });
                        break;
                    }
                }
            }

            // Pylônes, puis câbles (en repère Unity).
            int iP = 0;
            foreach (var p in layout.Pylons)
            {
                float h = p.Height, bw = p.BaseHalfWidth, tw = p.TopHalfWidth;
                // v33 : pylône de télésiège (tube, balanciers) ou de téléphérique (treillis).
                string key = (p.Chair ? "pylone_tele_" : "pylone_") + $"{F(h)}_{F(bw)}_{F(tw)}";
                var lods = Lods(key, 3, lod => p.Chair ? ChairliftModel.Pylon(h, bw, tw, lod) : CableCarModel.Pylon(h, bw, tw, lod));
                var go = Spawn($"pylone_{iP++}", gCable, Conv.ToUnity(p.Ground), RotOf(p.Yaw), Vector3.one, lods);
                AddPylonColliders(go, h, bw, tw);
            }
            var lines = new List<IList<Vector3>>();
            // Une polyligne par câble : dès que la portée suivante ne part pas du bout de la précédente, c'est une autre remontée (sinon la 1re portée
            // de chaque télésiège manquait, remplacée par un câble tendu entre deux remontées : les sièges ne tenaient à rien).
            foreach (bool up in new[] { true, false })
            {
                List<Vector3> pts = null;
                foreach (var c in layout.Cables)
                {
                    if (c.Up != up) continue;
                    var a = Conv.ToUnity(c.A);
                    // Même remontée : le bout de la portée précédente est au même endroit, à quelques centimètres près dans un angle de la ligne.
                    if (pts == null || (pts[pts.Count - 1] - a).sqrMagnitude > 4f) { pts = new List<Vector3> { a }; lines.Add(pts); }
                    pts.Add(Conv.ToUnity(c.B));
                }
            }
            var cablesGo = new GameObject("Cables");
            cablesGo.transform.SetParent(gCable, false);
            var cableMesh = CableCarModel.Cables(lines).ToMesh("cables", out var cableMats);
            cableMesh.name = "cables";
            SaveMesh(cableMesh);
            cablesGo.AddComponent<MeshFilter>().sharedMesh = cableMesh;
            cablesGo.AddComponent<MeshRenderer>().sharedMaterials = ToMats(cableMats);
            foreach (var c in layout.Cables)
                AddCapsule(cablesGo, Conv.ToUnity(c.A), Conv.ToUnity(c.B), WorldLayout.CableRadius);

            // Petits objets : arrêts de navette, poteaux, balises, croix, manches à air, personnages.
            int nSmall = 0;
            var waymarks = new List<(Vector3 pos, Quaternion rot)>();
            foreach (var p in layout.Props)
            {
                var pos = Conv.ToUnity(p.Pos);
                var rot = RotOf(p.Yaw);
                GameObject go;
                switch (p.Kind)
                {
                    case PropKind.Windsock:
                    {
                        // Mât fixe ; la manche est un pivot enfant (WindsockView) qui suit le vent.
                        go = Spawn(p.Id, gSmall, pos, rot, Vector3.one, Lods("manche_mat", 1, _ => PropModels.WindsockMast()));
                        AddCylinder(go, 0.07f, -0.2f, 6f);
                        var sleeve = new GameObject("Manche");
                        sleeve.transform.SetParent(go.transform, false);
                        sleeve.transform.localPosition = new Vector3(0f, 5.9f, 0f);
                        AddRenderer(sleeve, Lods("manche_toile", 1, _ => PropModels.WindsockSleeve())[0]);
                        go.AddComponent<WindsockView>().Sleeve = sleeve.transform;
                        break;
                    }
                    case PropKind.SummitCross:
                        go = Spawn(p.Id, gSmall, pos, rot, Vector3.one, Lods("croix", 1, _ => PropModels.SummitCross()));
                        AddBox(go, new Vector3(0f, 1.75f, 0f), new Vector3(0.125f, 2.25f, 0.125f));
                        AddBox(go, new Vector3(0f, 3f, 0f), new Vector3(1f, 0.125f, 0.125f));
                        break;
                    case PropKind.BusStop:
                        go = Spawn(p.Id, gSmall, pos, rot, Vector3.one, Lods("arret_navette", 1, _ => PropModels.BusStop()));
                        AddCylinder(go, 0.05f, -0.2f, 2.6f);
                        AddBox(go, new Vector3(0f, 2.5f, 0f), new Vector3(0.025f, 0.3f, 0.45f));
                        break;
                    case PropKind.Parking:
                    {
                        // Parking de départ (v33) : dalle de gravier qui suit le relief (coins au sol), sans collision.
                        var local = new Vector3[p.Corners.Length];
                        for (int i = 0; i < local.Length; i++) local[i] = Conv.ToUnity(p.Corners[i]) - pos;
                        go = Spawn(p.Id, gSmall, pos, rot, Vector3.one, Lods("parking_" + p.Id.Replace(':', '_'), 1, _ => PropModels.ParkingSlab(local)));
                        break;
                    }
                    case PropKind.Signpost:
                        go = Spawn(p.Id, gSmall, pos, rot, Vector3.one, Lods("poteau", 1, _ => PropModels.Signpost()));
                        AddCylinder(go, 0.07f, -0.2f, 2.8f);
                        break;
                    case PropKind.Waymark:
                        // Balises (v20) : regroupées dans un seul maillage (BuildWaymarks), pas un objet ni un tirage par balise.
                        waymarks.Add((pos, rot));
                        break;
                    case PropKind.Plaza:
                        // Place de hameau (v26) : décor au sol, sans collision.
                        go = Spawn(p.Id, gSmall, pos, rot, Vector3.one, Lods("place_hameau", 1, _ => PropModels.Plaza()));
                        break;
                    case PropKind.Bench:
                        // Banc (v26) : décor sans collision (plus bas que le corps).
                        go = Spawn(p.Id, gSmall, pos, rot, Vector3.one, Lods("banc", 1, _ => PropModels.Bench()));
                        break;
                    case PropKind.Person:
                    {
                        // Ancre seulement : la figure (tête, visage, tenue) est construite à l'exécution (NpcFigures).
                        go = new GameObject(p.Id);
                        go.transform.SetParent(gSmall, false);
                        go.transform.SetPositionAndRotation(pos, rot);
                        go.AddComponent<NpcAnchor>().Id = p.Ref;
                        AddCylinder(go, 0.3f, 0f, 1.8f);
                        break;
                    }
                    default:
                        continue;
                }
                nSmall++;
            }

            BuildWaymarks(waymarks, gSmall);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Ch'Mickair] Villages : {layout.Buildings.Count} bâtiments, {layout.Pylons.Count} pylônes, " +
                      $"{layout.Cables.Count} portées de câble, {nSmall} petits objets, {waymarks.Count} balises (un maillage).");
        }

        /// <summary>Balises de sentier (v20) : un seul maillage combiné pour toutes les balises (une sous-passe par matériau),
        /// au lieu d'un objet et d'un appel de tirage chacun (343 avant). Sans collider : les collisions viennent de la simulation.</summary>
        static void BuildWaymarks(List<(Vector3 pos, Quaternion rot)> marks, Transform parent)
        {
            if (marks.Count == 0) return;
            var tpl = PropModels.Waymark().ToMesh("balise", out var used);
            var mats = ToMats(used);
            int subs = tpl.subMeshCount;
            if (mats.Length != subs) Debug.LogWarning($"[Ch'Mickair] Balise : {mats.Length} matériaux pour {subs} sous-maillages.");
            var tv = tpl.vertices;
            var tn = tpl.normals;
            var tuv = tpl.uv;
            var vs = new List<Vector3>(tv.Length * marks.Count);
            var ns = new List<Vector3>(tv.Length * marks.Count);
            var uvs = new List<Vector2>(tv.Length * marks.Count);
            var tris = new List<int>[subs];
            for (int s = 0; s < subs; s++) tris[s] = new List<int>();
            foreach (var (pos, rot) in marks)
            {
                var m = Matrix4x4.TRS(pos, rot, Vector3.one);
                int b = vs.Count;
                for (int i = 0; i < tv.Length; i++)
                {
                    vs.Add(m.MultiplyPoint3x4(tv[i]));
                    ns.Add(tn.Length > i ? m.MultiplyVector(tn[i]).normalized : Vector3.up);
                    uvs.Add(tuv.Length > i ? tuv[i] : Vector2.zero);
                }
                for (int s = 0; s < subs; s++)
                    foreach (int idx in tpl.GetTriangles(s)) tris[s].Add(b + idx);
            }
            var mesh = new Mesh { name = "Balises", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vs);
            mesh.SetNormals(ns);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = subs;
            for (int s = 0; s < subs; s++) mesh.SetTriangles(tris[s], s);
            mesh.RecalculateBounds();
            SaveMesh(mesh);
            var go = new GameObject("Balises");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
        }

        // ------------------------------------------------------------ objets et maillages

        static Transform Group(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static Quaternion RotOf(float yawRad) => Conv.ToUnity(SN.Quaternion.CreateFromAxisAngle(SN.Vector3.UnitY, yawRad));

        static string F(float v) => v.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', '_');

        static Material[] ToMats(BMat[] used)
        {
            var mats = new Material[used.Length];
            for (int i = 0; i < used.Length; i++) mats[i] = _mats[used[i]];
            return mats;
        }

        /// <summary>Maillages de `count` niveaux de détail, créés une fois par clé (assets).</summary>
        static LodMesh[] Lods(string key, int count, Func<int, BMesh> build)
        {
            if (_lodCache.TryGetValue(key, out var cached)) return cached;
            var list = new LodMesh[count];
            for (int lod = 0; lod < count; lod++)
            {
                string name = count == 1 ? key : $"{key}_L{lod}";
                var mesh = build(lod).ToMesh(name, out var used);
                SaveMesh(mesh);
                list[lod] = new LodMesh { Mesh = mesh, Mats = ToMats(used) };
            }
            _lodCache[key] = list;
            return list;
        }

        static void SaveMesh(Mesh mesh)
        {
            AssetDatabase.CreateAsset(mesh, $"{MeshDir}/{mesh.name}.asset");
        }

        /// <summary>Crée l'objet : un seul maillage, ou LODGroup à trois niveaux.</summary>
        static GameObject Spawn(string name, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, LodMesh[] lods)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            if (lods.Length == 1)
            {
                AddRenderer(go, lods[0]);
                return go;
            }
            var group = go.AddComponent<LODGroup>();
            var arr = new LOD[lods.Length];
            for (int i = 0; i < lods.Length; i++)
            {
                var child = new GameObject($"LOD{i}");
                child.transform.SetParent(go.transform, false);
                var r = AddRenderer(child, lods[i]);
                arr[i] = new LOD(LodScreen[i], new Renderer[] { r });
            }
            group.SetLODs(arr);
            group.RecalculateBounds();
            return go;
        }

        static MeshRenderer AddRenderer(GameObject go, LodMesh lod)
        {
            go.AddComponent<MeshFilter>().sharedMesh = lod.Mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = lod.Mats;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
            return mr;
        }

        // ------------------------------------------------------------ colliders
        // Chaque collider reprend une forme d'obstacle de WorldLayout, dans le repère de l'objet.

        static void AddBox(GameObject go, Vector3 center, Vector3 half)
        {
            var bc = go.AddComponent<BoxCollider>();
            bc.center = center;
            bc.size = half * 2f;
        }

        static void AddCylinder(GameObject go, float r, float y0, float y1)
        {
            AddConvex(go, $"cylindre_{F(r)}_{F(y0)}_{F(y1)}", () =>
            {
                var m = new BMesh();
                m.Cylinder(new Vector3(0f, y0, 0f), new Vector3(0f, y1, 0f), r, 8, BMat.Steel);
                return m;
            });
        }

        static void AddCapsule(GameObject go, Vector3 a, Vector3 b, float r)
        {
            var child = new GameObject("Capsule");
            child.transform.SetParent(go.transform, false);
            var d = b - a;
            float len = d.magnitude;
            child.transform.localPosition = (a + b) * 0.5f;
            child.transform.localRotation = len > 1e-4f ? Quaternion.FromToRotation(Vector3.up, d / len) : Quaternion.identity;
            var cc = child.AddComponent<CapsuleCollider>();
            cc.direction = 1;
            cc.radius = r;
            cc.height = len + 2f * r;
        }

        /// <summary>Collider convexe dont le maillage est généré une fois par clé.</summary>
        static void AddConvex(GameObject go, string key, Func<BMesh> build)
        {
            if (!_colCache.TryGetValue(key, out var mesh))
            {
                mesh = build().ToMesh($"col_{key}", out _);
                SaveMesh(mesh);
                _colCache[key] = mesh;
            }
            var child = new GameObject("Collision");
            child.transform.SetParent(go.transform, false);
            var mc = child.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            mc.convex = true;
        }

        /// <summary>Chalet : murs, prisme du toit, balcon et cheminée (AddChaletShapes à l'échelle 1).</summary>
        static void AddChaletColliders(GameObject go)
        {
            AddBox(go, new Vector3(0f, 2.85f, 0f), new Vector3(4.6f, 3.35f, 6.1f));
            AddConvex(go, "chalet_toit", () =>
            {
                var m = new BMesh();
                var outline = new[] { new Vector2(-5.65f, 6.1f), new Vector2(5.65f, 6.1f), new Vector2(0f, 9.95f) };
                m.Extrude(outline, new Vector3(0f, 0f, -6.9f), Vector3.right, Vector3.up, Vector3.forward, 13.8f, BMat.Beam);
                return m;
            });
            AddBox(go, new Vector3(0f, 3.8f, 6.7f), new Vector3(4.2f, 0.55f, 0.7f));
            AddBox(go, new Vector3(2.2f, 9.65f, -3.0f), new Vector3(0.4f, 1.2f, 0.4f));
        }

        /// <summary>Texte de l'enseigne d'un abri de personnage (null : pas d'enseigne).</summary>
        static string HutSign(string group)
        {
            if (group == "vendeur") return "BOUTIQUE DE THÉO · VOL LIBRE";
            if (group == "lucie") return "MICKAIR SHOP · LUCIE";   // boutique de Lucie : même nom que la carte (v17)
            if (group == "marcel") return "MAISON DE MARCEL";
            if (group == "anna") return "REFUGE DE LA BRISE";
            // École de vol libre (v16) : trois langues, deux lignes (FR en tête ; ES et EN sur la seconde).
            if (group == ChMickair.Sim.School.MonitorId) return "ÉCOLE DE VOL LIBRE\nESCUELA · FLIGHT SCHOOL";
            if (group == Npcs.Organiser) return "COMPÉTITIONS · VOL LIBRE\nCOMPETICIONES · VUELO LIBRE\nCOMPETITIONS · FREE FLIGHT";
            // Nouveaux abris (v26) : missions, conseils et location.
            if (group == "mathilde") return "LIVRAISONS · MATHILDE";
            if (group == "ramon") return "CONSEILS · RAMÓN";
            if (group == "gaspard") return "FERME DES PRÉS";
            if (group == "elena") return "PHOTOS · ELENA";
            if (group == "bruno") return "LOCATION · BRUNO";
            if (group == "chus") return "SPEEDFLY · CHUS";
            if (group == "nieves") return "HAMEAU DES TUILES · NIEVES";
            if (group == "odile") return "PRÉS · ODILE";
            if (group == "sylvain") return "GRAND DÉCOLLAGE · SYLVAIN";
            // Nouveaux abris (v30) : défis, récits, conseils et échanges.
            if (group == "chusin") return "SAINT-AILE · CHUSÍN";
            if (group == "elias") return "ALPAGES · ELIAS";
            if (group == "adan") return "CUMULUS · ADAN";
            if (group == "julia") return "VENTURI · JULIA";
            if (group == "flavie") return "PORT-THERMIQUE · FLAVIE";
            if (group == "lima") return "ATTERRISSAGE DU LAC · LIMA";
            return null;
        }

        /// <summary>Gare : hall, toit, quatre poteaux, pilier et roue, auvent et fascia (WorldLayout.BuildCableCar).</summary>
        static void AddStationColliders(GameObject go)
        {
            AddBox(go, new Vector3(0f, 3.5f, 6f), new Vector3(8f, 3.5f, 3f));
            AddBox(go, new Vector3(0f, 7.25f, 6f), new Vector3(8.5f, 0.25f, 3.7f));
            foreach (float x in new[] { -6.5f, 6.5f })
                foreach (float z in new[] { 2.5f, -8f })
                    AddBox(go, new Vector3(x, 5.25f, z), new Vector3(0.25f, 5.25f, 0.25f));
            AddBox(go, new Vector3(0f, 4f, -3f), new Vector3(0.3f, 4f, 0.3f));
            AddConvex(go, "gare_roue", () =>
            {
                var m = new BMesh();
                m.Cylinder(new Vector3(0f, 7.825f, -3f), new Vector3(0f, 8.175f, -3f), 1.7f, 12, BMat.Dark);
                return m;
            });
            AddBox(go, new Vector3(0f, 10.6f, -2.8f), new Vector3(7.5f, 0.64f, 6.5f));
            AddBox(go, new Vector3(0f, 10.1f, -9.3f), new Vector3(7.7f, 0.45f, 0.15f));
        }

        /// <summary>Pylône : quatre montants (capsules), semelles, noyau en tronc de cône, traverse et supports.</summary>
        static void AddPylonColliders(GameObject go, float h, float bw, float tw)
        {
            var corners = new[] { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(1f, 1f), new Vector2(-1f, 1f) };
            foreach (var c in corners)
            {
                AddCapsule(go, new Vector3(c.x * bw, -1f, c.y * bw), new Vector3(c.x * tw, h, c.y * tw), 0.16f);
                AddBox(go, new Vector3(c.x * bw, -0.6f, c.y * bw), new Vector3(0.6f, 1f, 0.6f));
            }
            AddConvex(go, $"pylone_noyau_{F(h)}_{F(bw)}_{F(tw)}", () =>
            {
                var m = new BMesh();
                m.Frustum(new Vector3(0f, -1f, 0f), new Vector3(0f, h, 0f), bw, tw, 8, BMat.MetalGrey, caps: false);
                return m;
            });
            AddBox(go, new Vector3(0f, h + 0.05f, 0f), new Vector3(2.8f, 0.25f, 0.3f));
            foreach (float sx in new[] { -1f, 1f })
                AddBox(go, new Vector3(sx * 1.5f, h + 0.3f, 0f), new Vector3(0.175f, 0.15f, 1.6f));
        }

        // Couleur de la veste d'un randonneur, stable pour un même nom.
    }
}
