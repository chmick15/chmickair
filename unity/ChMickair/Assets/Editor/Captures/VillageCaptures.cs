using System.IO;
using ChMickair.Game;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SN = System.Numerics;

// Captures de contrôle des villages (rendu réel) :
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.VillageCaptures.Run -captureDir <dossier>
// (ne PAS passer --nographics : il faut le GPU pour rendre). Les vues sont données en repère
// de la SIMULATION (x, z ; y = hauteur) et converties par Conv.
namespace ChMickair.EditorTools
{
    public static class VillageCaptures
    {
        public static void Run()
        {
            string dir = Arg("-captureDir") ?? "Captures";
            Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var region = RegionData.Load(Path.Combine(Application.streamingAssetsPath, "Regions/vallee_mickair"));
            var trails = new TrailNetwork(region);
            var npcs = new Npcs(region);
            var hamlets = new Hamlets(region, npcs);
            var cable = new CableCar(region);
            var shuttle = new Shuttle(region, trails, hamlets);
            var layout = new WorldLayout(region, trails, npcs, hamlets, cable, shuttle);

            var cam = new GameObject("CaptureCam").AddComponent<Camera>();
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 80000f;
            cam.fieldOfView = 60f;

            var poi = region.Poi("saint_aile");
            var church = layout.Buildings.Find(b => b.Kind == BuildingKind.Church);
            var house = layout.Buildings.Find(b => b.Kind == BuildingKind.Chalet && b.Group == "saint_aile");
            var fountain = layout.Buildings.Find(b => b.Id == "fountain:granges");
            var stop = layout.Props.Find(p => p.Kind == PropKind.BusStop);
            var pylon = layout.Pylons.Count > 1 ? layout.Pylons[1] : null;

            // Référence de hauteur : sol de la simulation + hauteur de l'œil.
            SN.Vector3 At(float x, float z, float eye) => new SN.Vector3(x, region.GroundAt(x, z) + eye, z);

            // 1. Au sol, dans Saint-Aile, vers l'église, d'un point dégagé (aucun chalet à moins de 6 m).
            var bats = layout.Buildings;
            if (church != null)
            {
                var target = new SN.Vector3(church.Pos.X, church.Pos.Y + 9f, church.Pos.Z);
                var eye = FreeEye(region, church.Pos, 40f, 1.7f, bats);
                Shot(cam, region, dir, "a_saint_aile_sol", eye, target, 60f);
                // Gros plan de l'église (flèche, clocher, nef).
                var churchEye = FreeEye(region, church.Pos, 52f, 1.7f, bats);
                Shot(cam, region, dir, "g_eglise", churchEye, new SN.Vector3(church.Pos.X, church.Pos.Y + 14f, church.Pos.Z), 50f);
            }

            // 2. Vue aérienne de Saint-Aile et de sa gare, du sud-ouest.
            var villageC = new SN.Vector3(poi.X, region.GroundAt(poi.X, poi.Z), poi.Z);
            Shot(cam, region, dir, "b_saint_aile_aerien",
                 At(villageC.X - 150f, villageC.Z - 210f, 170f), new SN.Vector3(villageC.X, villageC.Y + 10f, villageC.Z), 60f);

            // 3. Hameau (Les Granges) : la fontaine et les chalets voisins.
            var hamletHouse = layout.Buildings.Find(b => b.Kind == BuildingKind.Chalet && b.Group == "granges");
            if (fountain != null && hamletHouse != null)
                Shot(cam, region, dir, "c_hameau", At(hamletHouse.Pos.X - 26f, hamletHouse.Pos.Z + 22f, 1.7f),
                     new SN.Vector3((fountain.Pos.X + hamletHouse.Pos.X) * 0.5f, fountain.Pos.Y + 4f, (fountain.Pos.Z + hamletHouse.Pos.Z) * 0.5f), 60f);

            // 4. Gare de départ et premier pylône, depuis le côté.
            var bottom = cable.Bottom;
            var d0 = cable.DirAt(0f);
            var fwd = SN.Vector3.Normalize(new SN.Vector3(d0.X, 0f, d0.Z));
            var right = new SN.Vector3(-fwd.Z, 0f, fwd.X);
            Shot(cam, region, dir, "d_gare_pylones",
                 bottom - fwd * 34f + right * 38f + new SN.Vector3(0f, 6f, 0f),
                 bottom + fwd * 70f + new SN.Vector3(0f, 10f, 0f), 60f);

            // 5. Arrêt de navette, de près.
            if (stop != null)
                Shot(cam, region, dir, "e_arret_navette",
                     new SN.Vector3(stop.Pos.X + 3.2f, stop.Pos.Y + 1.6f, stop.Pos.Z + 2.6f),
                     new SN.Vector3(stop.Pos.X, stop.Pos.Y + 2.2f, stop.Pos.Z), 60f);

            // 6. Pylône en treillis et câbles, de loin.
            if (pylon != null)
                Shot(cam, region, dir, "f_pylone", At(pylon.Ground.X - 110f, pylon.Ground.Z + 120f, 1.7f),
                     new SN.Vector3(pylon.Ground.X, pylon.Ground.Y + pylon.Height * 0.5f, pylon.Ground.Z), 60f);

            Debug.Log("[Ch'Mickair] Captures des villages écrites dans " + dir);
        }

        // Premier point à `radius` autour de `target` (sim) qui ne touche aucun bâtiment (marge 6 m).
        static SN.Vector3 FreeEye(RegionData region, SN.Vector3 target, float radius, float eyeH, System.Collections.Generic.List<Building> bats)
        {
            for (int k = 0; k < 48; k++)
            {
                float a = k * 2f * System.MathF.PI / 48f;
                float x = target.X + System.MathF.Cos(a) * radius, z = target.Z + System.MathF.Sin(a) * radius;
                float minD = float.MaxValue;
                foreach (var b in bats)
                {
                    float dx = b.Pos.X - x, dz = b.Pos.Z - z;
                    minD = System.MathF.Min(minD, System.MathF.Sqrt(dx * dx + dz * dz) - b.HalfFootprint.Length());
                }
                if (minD > 6f) return new SN.Vector3(x, region.GroundAt(x, z) + eyeH, z);
            }
            return new SN.Vector3(target.X, region.GroundAt(target.X, target.Z) + eyeH, target.Z - radius);
        }

        // Caméra à `eye` (sim) regardant `target` (sim) ; image 1600 × 900.
        static void Shot(Camera cam, RegionData region, string dir, string name, SN.Vector3 eye, SN.Vector3 target, float fov)
        {
            cam.fieldOfView = fov;
            cam.transform.position = Conv.ToUnity(eye);
            cam.transform.LookAt(Conv.ToUnity(target));
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            foreach (var t in Object.FindObjectsByType<Terrain>()) t.Flush();
            cam.Render();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }

        static string Arg(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
