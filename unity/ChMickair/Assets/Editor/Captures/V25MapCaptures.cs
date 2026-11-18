using System;
using System.IO;
using System.Linq;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures v25 (filtres et sélection de la carte, touche M) : carte complète, filtre restreint (décollages seulement),
// élément choisi avec son itinéraire, focus clavier dans la liste. FR ou ES, 1600×900 à 100 % ou 1280×720 à 150 %.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V25MapCaptures.Run -captureLang fr -captureSets 1600x900x0,1280x720x2
// Images : docs/captures/menu/v25_carte_<écran>__<langue>_<échelle>_<largeur>x<hauteur>.png. Inventaire d'essai (pas de sauvegarde).
namespace ChMickair.EditorTools
{
    public static class V25MapCaptures
    {
        const float Dt = 1f / 60f;
        static string _dir, _tag = "";
        static int _w, _h;

        public static void Run()
        {
            _dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/menu"));
            Directory.CreateDirectory(_dir);
            var langs = (Arg("-captureLang") ?? "fr").Split(',');
            // « largeur x hauteur x réglage de texte » (0 = 100 %, 2 = 150 %), séparés par des virgules.
            var sets = (Arg("-captureSets") ?? "1600x900x0,1280x720x2").Split(',');
            int oldLang = Loc.LangIndex, oldScale = GameSettings.TextScaleIndex;
            try
            {
                foreach (var langArg in langs)
                {
                    foreach (var set in sets)
                    {
                        var parts = set.Split('x');
                        _w = int.Parse(parts[0]);
                        _h = int.Parse(parts[1]);
                        int scale = int.Parse(parts[2]);
                        V24DefisCaptures.ClearStaleSubscribers();
                        GameSettings.SetLanguage(langArg == "es" ? 2 : langArg == "en" ? 1 : 0);
                        GameSettings.SetTextScaleIndex(scale);
                        _tag = langArg + "_" + (scale == 0 ? "100" : scale == 1 ? "125" : "150") + "_" + _w + "x" + _h;
                        Debug.Log("[Ch'Mickair] v25 carte : " + _tag + " → " + _dir);
                        Scenario();
                    }
                }
            }
            finally
            {
                PlayerPrefs.SetInt("cm.lang", oldLang);
                PlayerPrefs.SetInt("cm.textscale", oldScale);
                PlayerPrefs.Save();
            }
        }

        static void Scenario()
        {
            var inv = new Inventory { Coins = 40 };
            PlayerInventory.UseForTests(inv);
            var boot = Open(inv);
            boot.Hud.ShowMap();
            Frames(boot, 0.5f);
            var map = MapOf(boot);
            // Carte complète : tous les filtres, aucun élément choisi.
            map.SetFilter(MapFilter.AllMask);
            Frames(boot, 0.3f);
            Shot(boot.Cam, "complete");
            // Filtre restreint : seulement les décollages (les autres cases sont décochées).
            map.SetFilter(MapFilter.Bit(MapCategory.Takeoff));
            Frames(boot, 0.3f);
            Shot(boot.Cam, "filtre_decollages");
            // Élément choisi : un sommet relié par un sentier (fiche et itinéraire), filtres complets.
            map.SetFilter(MapFilter.AllMask);
            var target = boot.Region.Pois.FirstOrDefault(p => p.Type == "summit" && !p.Secret && boot.Trails.HasRoute(p.Id))
                         ?? boot.Region.Pois.First(p => boot.Trails.HasRoute(p.Id));
            map.Select(target.Id);
            Frames(boot, 0.3f);
            Shot(boot.Cam, "selection_itineraire");
            // Focus clavier : Tab jusqu'à la liste, flèches sur l'élément suivant (cadre doré et surbrillance).
            UiKit.KeyboardNav = true;
            map.Nav(MapNav.NextZone);
            map.Nav(MapNav.NextZone);
            map.Nav(MapNav.Down);
            Frames(boot, 0.3f);
            Shot(boot.Cam, "liste_focus");
            UiKit.KeyboardNav = false;
        }

        // ------------------------------------------------------------------ outils

        static MapScreen MapOf(ValleyBootstrap boot)
        {
            var f = typeof(PlayHud).GetField("_map", BindingFlags.NonPublic | BindingFlags.Instance);
            return (MapScreen)f.GetValue(boot.Hud);
        }

        static ValleyBootstrap Open(Inventory inv)
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            boot.EnsureInit();
            HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_v25_carte.json"));
            boot.ApplyEquipment(inv);
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 0.6f);
            return boot;
        }

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        static void Shot(Camera cam, string screen)
        {
            var tex = HudCapture.Frame(cam, _w, _h);
            File.WriteAllBytes(Path.Combine(_dir, "v25_carte_" + screen + "__" + _tag + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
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
