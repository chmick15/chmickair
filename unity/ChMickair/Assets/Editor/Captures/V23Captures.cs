using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.Glider;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Game.Shop;
using ChMickair.Game.UI;
using ChMickair.Game.World;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures v23 : les sellettes. Aperçu boutique (un cadrage « Sellette » par modèle, même cadre, et les quatre côte à côte),
// vignettes de la liste (côte à côte), liste des sellettes, puis chaque modèle équipé en vol à la 3e personne.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V23Captures.Run -captureDir <dossier> [-captureW 1600 -captureH 900]
// Les réglages (vue de vol) sont rétablis à la fin ; la sauvegarde n'est jamais écrite (progression en cache temporaire).
namespace ChMickair.EditorTools
{
    public static class V23Captures
    {
        const float Dt = 1f / 60f;
        const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;

        /// <summary>Les quatre sellettes, au premier coloris (gris).</summary>
        static readonly string[] Models = { "harness_std_gris", "harness_light_gris", "harness_airbag_gris", "harness_cocoon_gris" };

        static string _dir;
        static int _w, _h;

        public static void Run()
        {
            _w = ArgInt("-captureW", 1600);
            _h = ArgInt("-captureH", 900);
            _dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/v23"));
            Directory.CreateDirectory(_dir);
            int oldView = GameSettings.ViewMode(true);

            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee."); return; }
            var inv = TestInventory();
            PlayerInventory.UseForTests(inv);
            boot.EnsureInit();
            var game = HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_v23.json"));
            inv.Mode = InventoryMode.Backpack;
            boot.ApplyEquipment(inv);
            var cam = boot.Cam;
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 0.6f);

            // 1. Aperçu boutique : un cadrage par modèle (même cadre), puis les quatre côte à côte.
            var shop = game.ShopWindow;
            game.OpenShop();
            Frames(boot, 0.6f);
            shop.SelectGroup(ShopWindow.Group.Harness);
            Frames(boot, 1.0f);
            var stage = Field<GearPreview>(shop, "_stage");
            if (stage == null) Debug.LogError("[Ch'Mickair] v23 : aperçu de la boutique introuvable (champ _stage).");
            var previews = new List<Texture2D>();
            foreach (var id in Models)
            {
                shop.Select(id);
                Frames(boot, 0.8f);
                if (stage != null)
                {
                    stage.SetView(140f, 8f, 1f);          // trois quarts arrière : le cadrage de la sellette
                    stage.Tick(0f);
                    var tex = ReadRT(stage.Texture);
                    previews.Add(tex);
                    Save(tex, "apercu_" + Key(id));
                    stage.SetView(90f, 8f, 1f);           // profil : pour juger la forme (et la veste qui cache ou non)
                    stage.Tick(0f);
                    Save(ReadRT(stage.Texture), "apercu_" + Key(id) + "_profil");
                    stage.SetView(140f, 8f, 1f);
                }
                Shot(cam, "boutique_fiche_" + Key(id));
            }
            Save(SideBySide(previews), "apercu_cote_a_cote");

            // 2. Liste des sellettes (vignettes à côté, et la liste à l'écran).
            shop.SelectGroup(ShopWindow.Group.Harness);
            Frames(boot, 2.5f);
            Shot(cam, "boutique_liste_sellettes");
            var thumbs = new List<Texture2D>();
            foreach (var id in Models)
            {
                var t = GearThumbs.Of(inv, id, cam) as RenderTexture;
                if (t != null) thumbs.Add(ReadRT(t));
            }
            Save(SideBySide(thumbs), "vignettes_cote_a_cote");
            game.CloseWindow();
            Frames(boot, 0.3f);

            // 3. En vol, à la 3e personne : chaque modèle équipé, le même décor et le même cadrage.
            GameSettings.SetViewMode(true, 2);
            foreach (var id in Models)
            {
                EquipHarness(inv, id);
                boot.ApplyEquipment(inv);
                boot.StartFlightForBench(250f, 0f);
                Frames(boot, 2.0f);
                Shot(cam, "vol_" + Key(id));
                // Gros plan de la sellette en vol, trois quarts arrière (même cadrage que l'aperçu).
                CloseOnPilot(cam, 2.3f, 140f, 0.25f);
                Shot(cam, "vol_gros_" + Key(id));
            }
            GameSettings.SetViewMode(true, oldView);
            Debug.Log("[Ch'Mickair] Captures v23 terminées → " + _dir);
        }

        /// <summary>Inventaire d'essai : les quatre sellettes possédées, voile, veste, casque et gants de départ.</summary>
        static Inventory TestInventory()
        {
            var inv = new Inventory { Coins = 400, Mode = InventoryMode.Backpack };
            foreach (var id in Models) inv.Articles.Add(id);
            inv.Articles.Add("wing_niko_ecole_m_origine");
            inv.Articles.Add("jacket_alpin_rouge");
            inv.Articles.Add("helmet_pro_bleu");
            inv.Equip("wing_niko_ecole_m_origine");
            inv.Equip("jacket_alpin_rouge");
            inv.Equip("helmet_pro_bleu");
            EquipHarness(inv, Models[0]);
            return inv;
        }

        static void EquipHarness(Inventory inv, string id)
        {
            inv.Equip(id);
        }

        static string Key(string id) => id.Split('_')[1];

        /// <summary>Place la caméra derrière le pilot de vol le plus proche de la caméra (distance, yaw relatif à son dos, hauteur).</summary>
        static void CloseOnPilot(Camera cam, float dist, float yaw, float height)
        {
            PilotRig best = null;
            float bd = float.MaxValue;
            foreach (var r in UnityEngine.Object.FindObjectsByType<PilotRig>(FindObjectsSortMode.None))
            {
                if (r == null || !r.isActiveAndEnabled) continue;
                float d = (r.transform.position - cam.transform.position).sqrMagnitude;
                if (d < bd) { bd = d; best = r; }
            }
            if (best == null) { Debug.LogError("[Ch'Mickair] v23 : aucun pilote en vol."); return; }
            var p = best.transform.position + Vector3.up * height;
            var rot = best.transform.rotation;
            var offset = rot * (Quaternion.Euler(-4f, yaw, 0f) * Vector3.forward * dist);
            cam.transform.position = p + offset;
            cam.transform.LookAt(p);
        }

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        static void Shot(Camera cam, string screen)
        {
            var tex = HudCapture.Frame(cam, _w, _h);
            File.WriteAllBytes(Path.Combine(_dir, "v23_sellette_" + screen + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        static void Save(Texture2D tex, string name)
        {
            if (tex == null) return;
            File.WriteAllBytes(Path.Combine(_dir, "v23_sellette_" + name + ".png"), tex.EncodeToPNG());
        }

        /// <summary>Copie d'une texture de rendu vers une texture lisible (même taille).</summary>
        static Texture2D ReadRT(RenderTexture rt)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            return tex;
        }

        /// <summary>Images de même taille, côte à côte (une ligne).</summary>
        static Texture2D SideBySide(List<Texture2D> items)
        {
            items.RemoveAll(t => t == null);
            if (items.Count == 0) return null;
            int w = items[0].width, h = items[0].height;
            var outTex = new Texture2D(w * items.Count, h, TextureFormat.RGBA32, false);
            for (int i = 0; i < items.Count; i++)
                outTex.SetPixels(i * w, 0, w, h, items[i].GetPixels(0, 0, w, h));
            outTex.Apply();
            return outTex;
        }

        static T Field<T>(object o, string name) where T : class
            => o?.GetType().GetField(name, Priv)?.GetValue(o) as T;

        static int ArgInt(string name, int fallback)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++)
                if (a[i] == name && int.TryParse(a[i + 1], out int v)) return v;
            return fallback;
        }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++)
                if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
