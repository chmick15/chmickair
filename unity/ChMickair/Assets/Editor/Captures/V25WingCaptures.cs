using System;
using System.IO;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Shop;
using ChMickair.Game.UI;
using ChMickair.Game.World;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;

// v25 (gammes de voiles) : la boutique sur chaque gamme (liste et fiche de gamme), la fiche de chaque modèle (vingt-quatre),
// en FR, EN, ES, à 100 et 150 % de taille de texte, en 1280×720 et 1600×900 ; puis quelques voiles nouvelles en vol.
// Chaque prise écrit son journal de débordements (audit.txt, par V24DefisCaptures.Shot) : à zéro avant de regarder les images.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V25WingCaptures.Run -captureDir <racine>
//     -captureLang fr,en,es -captureScales 0,2 -captureSizes 1280x720,1600x900
// Sortie : <racine>/<langue>_<100|150>_<L>x<H>/{gammes, gamme_<gamme>, fiche_<modèle>}.png ; vols : <racine>/vol_<modèle>_<L>x<H>.png.
// Sans --nographics (le rendu doit tourner). Les réglages (langue, taille du texte, vue) sont rétablis à la fin.
namespace ChMickair.EditorTools
{
    public static class V25WingCaptures
    {
        static readonly string[] Gammes = { "Niko", "Piej", "Nanard", "Ch'Mick" };

        /// <summary>Voiles nouvelles, en vol (une par gamme et deux de plus), à leur coloris d'origine.</summary>
        static readonly string[] FlightWings =
        {
            "wing_niko_tranquila_m_origine", "wing_piej_ruta_m_origine", "wing_nanard_brisa_m_origine",
            "wing_chmick_acro_m_origine", "wing_chmick_vortex_m_origine",
        };

        public static void Run()
        {
            string root = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/v25_gammes"));
            Directory.CreateDirectory(root);
            string[] langs = (Arg("-captureLang") ?? "fr,en,es").Split(',');
            string[] scales = (Arg("-captureScales") ?? "0,2").Split(',');
            string[] sizes = (Arg("-captureSizes") ?? "1280x720,1600x900").Split(',');
            int oldLang = Loc.LangIndex;
            int oldScale = GameSettings.TextScaleIndex;
            foreach (var size in sizes)
            {
                var wh = size.Split('x');
                V24DefisCaptures._w = int.Parse(wh[0]);
                V24DefisCaptures._h = int.Parse(wh[1]);
                foreach (var langArg in langs)
                    foreach (var s in scales)
                    {
                        int scale = int.Parse(s);
                        V24DefisCaptures.ClearStaleSubscribers();
                        GameSettings.SetLanguage(LangIndex(langArg));
                        GameSettings.SetTextScaleIndex(scale);
                        string tag = langArg + "_" + (scale == 0 ? "100" : scale == 1 ? "125" : "150") + "_" + size;
                        string sub = Path.Combine(root, tag);
                        Directory.CreateDirectory(sub);
                        Debug.Log("[Ch'Mickair] v25 gammes : passe " + tag);
                        ShopPass(sub);
                    }
            }
            // Vols : la langue et la taille de texte de référence (FR, 100 %), une prise par voile nouvelle.
            V24DefisCaptures.ClearStaleSubscribers();
            GameSettings.SetLanguage(0);
            GameSettings.SetTextScaleIndex(0);
            foreach (var size in sizes)
            {
                var wh = size.Split('x');
                V24DefisCaptures._w = int.Parse(wh[0]);
                V24DefisCaptures._h = int.Parse(wh[1]);
                foreach (var id in FlightWings) FlightPass(root, id, size);
            }
            GameSettings.SetViewMode(true, 1);
            GameSettings.SetLanguage(oldLang);
            GameSettings.SetTextScaleIndex(oldScale);
            PlayerPrefs.Save();
            Debug.Log("[Ch'Mickair] v25 gammes terminé → " + root);
        }

        /// <summary>Boutique : la vue des gammes, puis pour chaque gamme sa liste et la fiche de chacun de ses modèles.</summary>
        static void ShopPass(string sub)
        {
            var inv = Base();
            var boot = Open(inv, out var game);
            game.OpenShop();
            V24DefisCaptures.Frames(boot, 0.6f);
            var shop = game.ShopWindow;
            shop.ShowGammes();
            V24DefisCaptures.Frames(boot, 0.4f);
            V24DefisCaptures.Shot(boot.Cam, sub, "gammes");
            foreach (var gamme in Gammes)
            {
                var models = WingRange.Models;
                string first = null;
                foreach (var m in models) if (m.Gamme == gamme) { first = m.Key; break; }
                shop.Select(ShopCatalog.WingId(first, "M", "origine"));
                shop.OpenGamme(gamme);
                V24DefisCaptures.Frames(boot, 0.4f);
                V24DefisCaptures.Shot(boot.Cam, sub, "gamme_" + gamme.ToLowerInvariant().Replace("'", ""));
                foreach (var m in models)
                {
                    if (m.Gamme != gamme) continue;
                    shop.Select(ShopCatalog.WingId(m.Key, "M", "origine"));
                    V24DefisCaptures.Frames(boot, 0.4f);
                    V24DefisCaptures.Shot(boot.Cam, sub, "fiche_" + m.Key);
                }
            }
            shop.ShowGammes();
            V24DefisCaptures.Frames(boot, 0.2f);
        }

        /// <summary>Une voile nouvelle en vol (3e personne, départ à 250 m, comme les bancs de la sellette).</summary>
        static void FlightPass(string root, string articleId, string size)
        {
            var inv = Base();
            inv.Articles.Add(articleId);
            inv.Equip(articleId);
            var boot = Open(inv, out var game);
            GameSettings.SetViewMode(true, 2);
            boot.StartFlightForBench(250f, 0f);
            V24DefisCaptures.Frames(boot, 2.5f);
            string key = articleId.Substring("wing_".Length, articleId.LastIndexOf("_m_", StringComparison.Ordinal) - "wing_".Length);
            V24DefisCaptures.Shot(boot.Cam, root, "vol_" + key + "_" + size);
        }

        static Inventory Base()
        {
            var inv = new Inventory { Coins = 400, Mode = InventoryMode.Backpack };
            foreach (var id in new[] { "wing_niko_bio_s_origine", "harness_std_gris", "jacket_std_bleu", "helmet_std_blanc",
                                       "gloves_std_noir", "pants_std_kaki", "shoes_std_brun" })
                inv.Articles.Add(id);
            return inv;
        }

        static ValleyBootstrap Open(Inventory inv, out HikeFlyGame game)
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            boot.EnsureInit();
            game = HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_v25_gammes.json"));
            boot.ApplyEquipment(inv);
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            V24DefisCaptures.Frames(boot, 0.6f);
            return boot;
        }

        static int LangIndex(string langArg) => langArg == "es" ? 2 : langArg == "en" ? 1 : 0;

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
