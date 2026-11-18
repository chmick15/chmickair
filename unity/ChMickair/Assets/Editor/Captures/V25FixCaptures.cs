using System;
using System.IO;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.UI;
using ChMickair.Game.World;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;

// v25 (restes des testeurs, passe 150 %) : une passe = une langue × une taille de texte, à la résolution demandée.
// Enchaîne les bancs existants (missions, compétitions, écrans v24 : défis, navette, carte, GPS, leçon) puis le
// banc v24 du sac, de la boutique et du HUD (qui boucle sur -captureLang et -captureScales), et une capture de
// l'équipement (fiche « Norme / Trim » à 150 %).
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V25FixCaptures.Run -captureDir <racine> -captureLang fr,en,es
//     -captureW 1280 -captureH 720 -captureScales 0,2
// Sortie : <racine>/<langue>_<100|125|150>_<L>x<H>/*.png ; banc v24 : <racine>/<langue>_<taille>_<L>x<H>_<écran>.png.
// Sans --nographics (le rendu doit tourner). Les réglages (langue, taille du texte) sont rétablis à la fin.
namespace ChMickair.EditorTools
{
    public static class V25FixCaptures
    {
        static int _w, _h;

        public static void Run()
        {
            _w = ArgInt("-captureW", 1280);
            _h = ArgInt("-captureH", 720);
            string root = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/v25"));
            Directory.CreateDirectory(root);
            // -captureSkipPasses : seulement le banc sac/boutique/HUD (les passes sont déjà dans la racine).
            string[] langs = Arg("-captureSkipPasses") != null ? new string[0] : (Arg("-captureLang") ?? "fr,en,es").Split(',');
            string[] scales = (Arg("-captureScales") ?? "0,2").Split(',');
            int oldLang = Loc.LangIndex;
            int oldScale = GameSettings.TextScaleIndex;
            foreach (var langArg in langs)
            {
                // Les fenêtres des passes précédentes sont détruites : leurs abonnements (langue, taille) sont retirés
                // avant chaque changement, sinon le changement les appelle et lève une exception.
                V24DefisCaptures.ClearStaleSubscribers();
                GameSettings.SetLanguage(LangIndex(langArg));
                foreach (var s in scales)
                {
                    int scale = int.Parse(s);
                    V24DefisCaptures.ClearStaleSubscribers();
                    GameSettings.SetTextScaleIndex(scale);
                    string tag = langArg + "_" + (scale == 0 ? "100" : scale == 1 ? "125" : "150") + "_" + _w + "x" + _h;
                    string sub = Path.Combine(root, tag);
                    Directory.CreateDirectory(sub);
                    Debug.Log("[Ch'Mickair] v25 : passe " + tag + " → " + sub);
                    V24DefisCaptures._w = _w;   // la résolution de leurs prises de vue (sinon 0 × 0)
                    V24DefisCaptures._h = _h;
                    V24DefisCaptures.ClearStaleSubscribers();
                    // Les bancs existants écrivent dans -captureDir (la racine) : leurs images sont rangées dans la passe.
                    MissionCaptures.Run();
                    CompetitionCaptures.Run();
                    V24DefisCaptures.OwnShots(sub);
                    GearShots(sub);
                    foreach (var f in Directory.GetFiles(root, "*.png"))
                        File.Move(f, Path.Combine(sub, Path.GetFileName(f)));
                }
            }
            // Sac, boutique et HUD (banc v24) : boucle sur -captureLang et -captureScales ; ses images restent à la racine.
            V24DefisCaptures.ClearStaleSubscribers();
            V24Captures.Run();
            PlayerPrefs.SetInt("cm.lang", oldLang);
            PlayerPrefs.SetInt("cm.textscale", oldScale);
            PlayerPrefs.Save();
            Debug.Log("[Ch'Mickair] v25 terminé → " + root);
        }

        /// <summary>Équipement (onglet Équipement, voile sélectionnée) : fiche « Norme / Trim » et liste.</summary>
        static void GearShots(string dir)
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee."); return; }
            var inv = new Inventory { Coins = 150, Mode = InventoryMode.Backpack };
            foreach (var id in new[] { "wing_niko_ecole_m_origine", "wing_piej_cross_m_origine", "jacket_alpin_rouge",
                                       "helmet_pro_bleu", "gloves_cuir_noir", "acc_gps", "harness_std_gris" })
                inv.Articles.Add(id);
            inv.Equip("wing_niko_ecole_m_origine");
            inv.Equip("jacket_alpin_rouge");
            inv.Equip("helmet_pro_bleu");
            inv.Equip("harness_std_gris");
            PlayerInventory.UseForTests(inv);
            boot.EnsureInit();
            UiKit.KeyboardNav = true;
            boot.Hud.OpenMenu(MainMenu.Tab.Gear);
            V24DefisCaptures.Frames(boot, 0.6f);
            V24DefisCaptures.Shot(boot.Cam, dir, "v25_equipement_voile");
            // Réglages : section son (musique d'accompagnement en vol, volume).
            boot.Hud.OpenMenu(MainMenu.Tab.Settings);
            V24DefisCaptures.Frames(boot, 0.6f);
            // Capture seulement : la page défile jusqu'en bas, où sont la musique en vol et son volume.
            foreach (var sr in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.ScrollRect>(FindObjectsSortMode.None))
                if (sr != null && sr.gameObject.activeInHierarchy && sr.content != null && sr.content.rect.height > 500f) sr.verticalNormalizedPosition = 0f;
            V24DefisCaptures.Frames(boot, 0.3f);
            V24DefisCaptures.Shot(boot.Cam, dir, "v25_reglages_musique");
            boot.Hud.CloseOverlays();
            V24DefisCaptures.Frames(boot, 0.2f);
            UiKit.KeyboardNav = false;
            PlayerInventory.UseForTests(new Inventory());
        }

        static int LangIndex(string langArg) => langArg == "es" ? 2 : langArg == "en" ? 1 : 0;

        static int ArgInt(string name, int fallback)
        {
            string v = Arg(name);
            return int.TryParse(v, out int n) ? n : fallback;
        }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
