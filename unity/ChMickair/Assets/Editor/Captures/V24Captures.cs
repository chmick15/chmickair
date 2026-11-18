using System;
using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Game.Shop;
using ChMickair.Game.UI;
using ChMickair.Game.Glider;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Révision v24 (boutique, sac, HUD, sellettes en vol) : même banc pour FR/EN/ES, 1280×720 ou 1600×900, 100/125/150 %.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V24Captures.Run -captureDir <dossier> -captureLang fr -captureW 1600 -captureH 900
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V24Captures.Flights -captureDir <dossier> -captureLang fr -captureW 1600 -captureH 900
// Avec GPU (sans --nographics) : les captures sont grises sans rendu. Les réglages du joueur sont rétablis à la fin.
// Journal `[v24]` : navigation (voisin ↓/→ de chaque bouton) et focus après achat.
namespace ChMickair.EditorTools
{
    public static class V24Captures
    {
        const float Dt = 1f / 60f;
        const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly string[] Sellettes = { "harness_std_gris", "harness_light_gris", "harness_airbag_orange", "harness_cocoon_gris" };
        static string _dir, _tag;
        static int _w, _h;

        public static void Run()
        {
            Setup(out string[] langs, out string[] scales);
            foreach (var langArg in langs)
            {
                // La langue se règle avant d'ouvrir la scène (les écrans s'abonnent à la langue à leur construction).
                V24DefisCaptures.ClearStaleSubscribers();   // v25 : abonnés des passes précédentes retirés avant le changement
                GameSettings.SetLanguage(LangIndex(langArg));
                foreach (var s in scales)
                {
                    int scale = int.Parse(s);
                    V24DefisCaptures.ClearStaleSubscribers();
                    GameSettings.SetTextScaleIndex(scale);
                    _tag = langArg + "_" + (scale == 0 ? "100" : scale == 1 ? "125" : "150") + "_" + _w + "x" + _h;
                    Debug.Log("[Ch'Mickair] v24 balayage " + _tag + " → " + _dir);
                    if (_bagOnly) BagOnly();
                    else
                    {
                        ShopAndBag();
                        HudModes();
                    }
                }
            }
            Restore();
        }

        /// <summary>`-captureSet sac` : seulement le sac (focus, listes), sans la boutique ni le HUD.</summary>
        static bool _bagOnly;

        static void BagOnly()
        {
            var inv = Base(Sellettes[0]);
            var boot = Open(inv, out var game);
            game.OpenShop();
            Frames(boot, 0.3f);
            game.CloseWindow();
            OpenWindow(game, 3);   // Window.Bag
            Frames(boot, 0.5f);
            Shot(boot.Cam, "sac");
            var use = FindButton("use:");
            var drop = FindButton("drop:");
            if (use != null)
            {
                UiKit.Events.SetSelectedGameObject(use.gameObject);
                Frames(boot, 0.2f);
                Shot(boot.Cam, "sac_focus_utiliser");
                var down = use.FindSelectableOnDown();
                var right = use.FindSelectableOnRight();
                Debug.Log("[v24] sac : ↓ depuis " + Name(use.gameObject) + " → " + Name(down ? down.gameObject : null) + " ; → → " + Name(right ? right.gameObject : null));
            }
            if (drop != null)
            {
                UiKit.Events.SetSelectedGameObject(drop.gameObject);
                Frames(boot, 0.2f);
                Shot(boot.Cam, "sac_focus_jeter");
                var left = drop.FindSelectableOnLeft();
                Debug.Log("[v24] sac : ← depuis " + Name(drop.gameObject) + " → " + Name(left ? left.gameObject : null));
            }
            game.CloseWindow();
            Frames(boot, 0.3f);
        }

        static int LangIndex(string langArg) => langArg == "es" ? 2 : langArg == "en" ? 1 : 0;

        /// <summary>Sellettes en vol (3e personne, FR) : chaque modèle équipé en cours de vol, sans redémarrer ; puis le
        /// même vol avec la sellette changée (boutique ou Équipement passe par ApplyEquipment, comme OnShopChanged).</summary>
        public static void Flights()
        {
            Setup(out string[] langs, out string[] scales);
            GameSettings.SetLanguage(LangIndex(langs[0]));
            GameSettings.SetTextScaleIndex(0);
            _tag = langs[0] + "_100_" + _w + "x" + _h;
            var inv = Base(Sellettes[0]);
            var boot = Open(inv, out var game);
            GameSettings.SetViewMode(true, 2);   // 3e personne
            boot.StartFlightForBench(250f, 0f);
            Frames(boot, 2.0f);
            Shot(boot.Cam, "sellette_vol_" + Key(Sellettes[0]) + "_depart");
            // Changement en vol : pas de redémarrage. Chaque modèle passe au pilote qui vole.
            for (int i = 1; i < Sellettes.Length; i++)
            {
                inv.Equip(Sellettes[i]);
                boot.ApplyEquipment(inv);
                Frames(boot, 1.0f);
                Shot(boot.Cam, "sellette_vol_" + Key(Sellettes[i]) + "_apres_changement");
                Debug.Log("[Ch'Mickair] v24 sellette équipée en vol : " + inv.Worn(ShopSlot.Harness));
            }
            // Un modèle par vol neuf (référence de la même tenue, pour comparer les formes).
            foreach (var id in Sellettes)
            {
                inv.Equip(id);
                boot.ApplyEquipment(inv);
                boot.StartFlightForBench(250f, 0f);
                Frames(boot, 2.0f);
                Shot(boot.Cam, "sellette_vol_" + Key(id) + "_neuf");
                CloseOnPilot(boot.Cam, 2.3f, 140f, 0.25f);
                Shot(boot.Cam, "sellette_vol_gros_" + Key(id));
            }
            GameSettings.SetViewMode(true, 1);
            Restore();
        }

        // ------------------------------------------------------------------ boutique et sac

        static void ShopAndBag()
        {
            var inv = Base(null);
            var boot = Open(inv, out var game);
            game.OpenShop();
            Frames(boot, 0.6f);
            var shop = game.ShopWindow;
            // Voiles : liste des gammes, puis une fiche.
            shop.ShowGammes();
            Frames(boot, 0.4f);
            Shot(boot.Cam, "boutique_gammes");
            shop.Select("wing_niko_ecole_m_origine");
            Frames(boot, 0.4f);
            Shot(boot.Cam, "boutique_fiche_voile");
            // Chaque catégorie : liste et fiche.
            foreach (var g in new[] { ShopWindow.Group.Harness, ShopWindow.Group.Clothes, ShopWindow.Group.Walk, ShopWindow.Group.Accessory, ShopWindow.Group.Sell })
            {
                shop.SelectGroup(g);
                Frames(boot, 0.4f);
                Shot(boot.Cam, "boutique_liste_" + g);
            }
            // Sellettes (fiche de chaque modèle), veste, casque et gants.
            shop.SelectGroup(ShopWindow.Group.Harness);
            foreach (var id in Sellettes)
            {
                shop.Select(id);
                Frames(boot, 0.4f);
                Shot(boot.Cam, "boutique_fiche_" + Key(id));
            }
            shop.Select("jacket_alpin_rouge");
            Frames(boot, 0.4f);
            Shot(boot.Cam, "boutique_fiche_veste");

            // Focus après achat : la ligne de l'article acheté reprend le focus (clavier).
            shop.Select("jacket_pro_bleu");
            Frames(boot, 0.3f);
            var row = FindButton("art:jacket_pro_bleu");
            if (row != null) UiKit.Events.SetSelectedGameObject(row.gameObject);
            Frames(boot, 0.1f);
            shop.Buy();
            Frames(boot, 0.3f);
            Debug.Log("[v24] focus après achat : " + Name(UiKit.Events.currentSelectedGameObject) + " (attendu : art:jacket_pro_bleu)");
            Shot(boot.Cam, "boutique_apres_achat");
            game.CloseWindow();
            Frames(boot, 0.3f);

            // Sac : liste, puis focus sur « Utiliser » et « Jeter » (↓ et → doivent suivre l'ordre).
            OpenWindow(game, 3);   // Window.Bag
            Frames(boot, 0.5f);
            Shot(boot.Cam, "sac");
            var use = FindButton("use:");
            var drop = FindButton("drop:");
            if (use != null)
            {
                UiKit.Events.SetSelectedGameObject(use.gameObject);
                Frames(boot, 0.2f);
                Shot(boot.Cam, "sac_focus_utiliser");
                var down = use.FindSelectableOnDown();
                var right = use.FindSelectableOnRight();
                Debug.Log("[v24] sac : ↓ depuis " + Name(use.gameObject) + " → " + Name(down ? down.gameObject : null) + " ; → → " + Name(right ? right.gameObject : null));
            }
            if (drop != null)
            {
                UiKit.Events.SetSelectedGameObject(drop.gameObject);
                Frames(boot, 0.2f);
                Shot(boot.Cam, "sac_focus_jeter");
                var left = drop.FindSelectableOnLeft();
                Debug.Log("[v24] sac : ← depuis " + Name(drop.gameObject) + " → " + Name(left ? left.gameObject : null));
            }
            game.CloseWindow();
            Frames(boot, 0.3f);
        }

        /// <summary>Interfaces en vol : complète, réduite, immersion (même vol, même décor).</summary>
        static void HudModes()
        {
            var inv = Base(Sellettes[0]);
            var boot = Open(inv, out var game);
            GameSettings.SetViewMode(true, 1);
            string[] names = { "complete", "reduite", "immersion" };
            for (int m = 0; m < 3; m++)
            {
                GameSettings.SetHudMode(m);
                boot.StartFlightForBench(250f, 0f);
                Frames(boot, 2.5f);
                Shot(boot.Cam, "hud_vol_" + names[m]);
            }
            GameSettings.SetHudMode(GameSettings.HudFull);
        }

        // ------------------------------------------------------------------ outils

        /// <summary>Inventaire d'essai : quatre sellettes, voiles, vêtements de vol et accessoires ; pièces pour la boutique.</summary>
        static Inventory Base(string harness)
        {
            var inv = new Inventory { Coins = 150, Mode = InventoryMode.Backpack };
            string[] items = {
                "wing_niko_ecole_m_origine", "wing_piej_cross_m_origine", "jacket_alpin_rouge", "helmet_pro_bleu", "gloves_cuir_noir",
                "acc_gps", "harness_std_gris", "harness_light_gris", "harness_airbag_orange", "harness_cocoon_gris",
            };
            foreach (var id in items) inv.Articles.Add(id);
            // Utilitaires du sac : consommables (Utiliser) et un objet sans effet (Jeter seul).
            inv.Add("water", 2);
            inv.Add("bar", 1);
            inv.Add("cord", 1);
            inv.Equip("wing_niko_ecole_m_origine");
            inv.Equip("jacket_alpin_rouge");
            inv.Equip("helmet_pro_bleu");
            inv.Equip(harness ?? "harness_light_gris");
            PlayerInventory.UseForTests(inv);
            return inv;
        }

        static ValleyBootstrap Open(Inventory inv, out HikeFlyGame game)
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            boot.EnsureInit();
            game = HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_v24.json"));
            boot.ApplyEquipment(inv);
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 0.6f);
            return boot;
        }

        static int _oldLang, _oldScale;

        /// <summary>Langues (`-captureLang fr,en,es`) et tailles de texte (`-captureScales 0,1,2`) ; résolution `-captureW/H`.</summary>
        static void Setup(out string[] langs, out string[] scales)
        {
            _oldLang = Loc.LangIndex;
            _oldScale = GameSettings.TextScaleIndex;
            _w = ArgInt("-captureW", 1600);
            _h = ArgInt("-captureH", 900);
            _dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/v24"));
            Directory.CreateDirectory(_dir);
            langs = (Arg("-captureLang") ?? "fr").Split(',');
            scales = (Arg("-captureScales") ?? "0,1,2").Split(',');
            _bagOnly = Arg("-captureSet") == "sac";
        }

        /// <summary>Réglages du joueur rétablis (écrits directement : les écrans de la scène s'abonnent à la langue).</summary>
        static void Restore()
        {
            PlayerPrefs.SetInt("cm.lang", _oldLang);
            PlayerPrefs.SetInt("cm.textscale", _oldScale);
            PlayerPrefs.Save();
        }

        static void OpenWindow(HikeFlyGame game, int window)
        {
            var m = typeof(HikeFlyGame).GetMethod("OpenWindow", Priv);
            if (m == null) { Debug.LogError("[Ch'Mickair] OpenWindow absent"); return; }
            m.Invoke(game, new object[] { Enum.ToObject(m.GetParameters()[0].ParameterType, window) });
        }

        /// <summary>Premier bouton visible dont le nom commence par `prefix` (les boutons du sac et de la boutique portent un nom).</summary>
        static Button FindButton(string prefix)
        {
            foreach (var b in UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None))
                if (b != null && b.gameObject.activeInHierarchy && b.name.StartsWith(prefix, StringComparison.Ordinal)) return b;
            return null;
        }

        static string Name(GameObject go) => go == null ? "(aucun)" : go.name;

        static string Key(string id) => id.Split('_')[1];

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
            if (best == null) { Debug.LogError("[Ch'Mickair] v24 : aucun pilote en vol."); return; }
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
            File.WriteAllBytes(Path.Combine(_dir, "v24_" + screen + "__" + _tag + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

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
