using System;
using System.IO;
using System.Linq;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Game.Shop;
using ChMickair.Game.UI;
using ChMickair.Game.World;
using ChMickair.Sim;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures v22 : boutique (listes et fiches : sellette, secours, vêtement, voile, accessoire ; vignettes), HUD en vol avec GPS
// et compteur G, carte (Décollage des Alpages, étiquettes des personnages). Par langue, taille du texte (100/125/150 %) et
// résolution. Un audit des textes TMP (débordement, troncature) est écrit à côté des images (audit_<lang>_<res>.txt).
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V22Captures.Run -captureDir <dossier> -captureLang fr -captureScales 0,2 -captureW 1600 -captureH 900
// Les réglages du joueur (langue, taille du texte) sont rétablis à la fin ; la sauvegarde n'est jamais écrite.
namespace ChMickair.EditorTools
{
    public static class V22Captures
    {
        const float Dt = 1f / 60f;
        const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;

        static string _dir, _tag, _audit;
        static int _w, _h;

        public static void Run()
        {
            _w = ArgInt("-captureW", 1600);
            _h = ArgInt("-captureH", 900);
            _dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/boutique"));
            Directory.CreateDirectory(_dir);
            string langArg = Arg("-captureLang") ?? "fr";
            int lang = langArg == "es" ? 2 : langArg == "en" ? 1 : 0;
            string scalesArg = Arg("-captureScales") ?? "0,1,2";
            int oldLang = ArgInt("-restoreLang", Loc.LangIndex);
            int oldScale = ArgInt("-restoreScale", GameSettings.TextScaleIndex);
            _audit = Path.Combine(_dir, "audit_" + langArg + "_" + _w + "x" + _h + ".txt");
            File.WriteAllText(_audit, "");

            GameSettings.SetLanguage(lang);
            foreach (var s in scalesArg.Split(','))
            {
                int scale = int.Parse(s);
                GameSettings.SetTextScaleIndex(scale);
                _tag = langArg + "_" + (scale == 0 ? "100" : scale == 1 ? "125" : "150") + "_" + _w + "x" + _h;
                Debug.Log("[Ch'Mickair] Captures v22 " + _tag + " → " + _dir);
                ShopAndFlightShots();
            }

            PlayerPrefs.SetInt("cm.lang", oldLang);
            PlayerPrefs.SetInt("cm.textscale", oldScale);
            PlayerPrefs.Save();
            Debug.Log("[Ch'Mickair] Captures v22 terminées : " + langArg + " " + _w + "×" + _h + " → " + _dir);
        }

        static void ShopAndFlightShots()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee."); return; }
            var inv = TestInventory();
            PlayerInventory.UseForTests(inv);
            boot.EnsureInit();
            var game = HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_v22.json"));
            inv.Mode = InventoryMode.Backpack;
            boot.ApplyEquipment(inv);
            var cam = boot.Cam;
            var hud = boot.Hud;
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 0.6f);

            // Boutique : listes (sellettes, vêtements, voiles, accessoires) et fiches.
            var shop = game.ShopWindow;
            game.OpenShop();
            Frames(boot, 0.6f);
            shop.SelectGroup(ShopWindow.Group.Harness);
            Frames(boot, 2.5f);
            Shot(cam, "boutique_liste_sellettes");
            shop.Select("harness_light_gris");
            Frames(boot, 0.6f);
            Shot(cam, "boutique_fiche_sellette");
            shop.Select(ShopCatalog.Of(ShopSlot.Rescue).First(a => a.Id != ShopCatalog.DefaultRescue).Id);
            Frames(boot, 0.6f);
            Shot(cam, "boutique_fiche_secours");
            shop.SelectGroup(ShopWindow.Group.Clothes);
            Frames(boot, 2.5f);
            Shot(cam, "boutique_liste_vetements");
            shop.Select("jacket_alpin_rouge");
            Frames(boot, 0.6f);
            Shot(cam, "boutique_fiche_vetement");
            shop.SelectGroup(ShopWindow.Group.Wing);
            shop.Select("wing_piej_cross_m_origine");
            shop.OpenGamme("Piej");
            Frames(boot, 2.5f);
            Shot(cam, "boutique_liste_voiles");
            shop.Select("wing_piej_cross_m_origine");
            Frames(boot, 0.6f);
            Shot(cam, "boutique_fiche_voile");
            shop.SelectGroup(ShopWindow.Group.Accessory);
            shop.Select("acc_radio");
            Frames(boot, 0.8f);
            Shot(cam, "boutique_accessoire_radio");
            game.CloseWindow();
            Frames(boot, 0.3f);

            // Carte : Décollage des Alpages et les personnages de l'école.
            hud.ShowMap();
            Frames(boot, 0.6f);
            var map = Field<MapScreen>(hud, "_map");
            if (map != null) map.Select("deco_alpages");
            Frames(boot, 0.4f);
            Shot(cam, "carte");
            hud.CloseOverlays();
            Frames(boot, 0.2f);

            // En vol : HUD avec GPS et compteur G.
            boot.StartFlightForBench(250f, 0f);
            Frames(boot, 2.5f);
            hud.CloseOverlays();
            Shot(cam, "hud_vol");
            boot.StartFlightForBench(250f, 0f);   // nouvelle vue propre pour la suite
            Frames(boot, 0.2f);
        }

        /// <summary>Inventaire d'essai : voile, sellette, veste, casque, gants, secours et GPS ; radio possédée.</summary>
        static Inventory TestInventory()
        {
            var inv = new Inventory { Coins = 400, Mode = InventoryMode.Backpack };
            var rescue = ShopCatalog.Of(ShopSlot.Rescue).First(a => a.Id != ShopCatalog.DefaultRescue).Id;
            string[] items = {
                "wing_niko_ecole_m_origine", "wing_piej_cross_m_origine", "harness_light_gris", "harness_airbag_orange",
                "jacket_alpin_rouge", "jacket_pro_vert", "helmet_pro_bleu", "gloves_cuir_noir", "acc_gps", "acc_radio", rescue
            };
            foreach (var id in items) inv.Articles.Add(id);
            inv.Equip("wing_niko_ecole_m_origine");
            inv.Equip("harness_light_gris");
            inv.Equip("jacket_alpin_rouge");
            inv.Equip("helmet_pro_bleu");
            inv.Equip(rescue);
            return inv;
        }

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        static void Shot(Camera cam, string screen)
        {
            string name = screen + "__" + _tag;
            Audit(screen);
            var tex = HudCapture.Frame(cam, _w, _h);
            File.WriteAllBytes(Path.Combine(_dir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        /// <summary>Textes visibles qui débordent leur cadre (hauteur ou largeur sans retour à la ligne) ou sont tronqués.</summary>
        static void Audit(string screen)
        {
            foreach (var t in UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None))
            {
                if (t == null || !t.gameObject.activeInHierarchy || string.IsNullOrEmpty(t.text)) continue;
                t.ForceMeshUpdate();
                var r = t.rectTransform.rect;
                float dh = t.preferredHeight - r.height;
                float dw = t.enableWordWrapping ? 0f : t.preferredWidth - r.width;
                bool trunc = t.isTextTruncated;
                if (dh > 2f || dw > 2f || trunc)
                    File.AppendAllText(_audit, _tag + " | " + screen + " | " + t.gameObject.name + " | " + t.text.Replace("\n", " ")
                        + " | dh=" + dh.ToString("0.0") + " dw=" + dw.ToString("0.0") + (trunc ? " TRONQUE" : "") + "\n");
            }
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
