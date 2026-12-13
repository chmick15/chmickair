using System;
using System.IO;
using System.Reflection;
using System.Linq;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures du lot V32-UI (finition de la refonte) : compas de vol, dialogues de l'écran titre, carte à trois zooms,
// bulletin météo avec rafales. Avec graphismes (pas --nographics) :
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V32UiCaptures.Run -captureTag avant
// Fichiers : unity/ChMickair/Captures/v32_ui/<étiquette>_<écran>__<largeur>x<hauteur>.png (défaut 1280x720 et 1920x1080).
// L'étiquette (avant / apres) sépare les deux états pour la comparaison.
namespace ChMickair.EditorTools
{
    public static class V32UiCaptures
    {
        const float Dt = 1f / 60f;
        const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;
        static string _dir, _tag, _size;
        static int _w, _h;

        public static void Run()
        {
            string tag = Arg("-captureTag") ?? "apres";
            _dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/v32_ui"));
            Directory.CreateDirectory(_dir);
            var sets = (Arg("-captureSets") ?? "1280x720,1920x1080").Split(',');
            foreach (var set in sets)
            {
                var parts = set.Split('x');
                _w = int.Parse(parts[0]);
                _h = int.Parse(parts[1]);
                _size = _w + "x" + _h;
                _tag = tag;
                SafeLang(0);
                TitleScenario();
                CompassScenario();
                MapScenario();
                BulletinScenario();
                FootHelpScenario();
                RingScenario();
                ControlsScenario();
                MissionsEsScenario();
            }
            Debug.Log("[Ch'Mickair] captures V32 (" + tag + ") terminées → " + _dir);
        }

        // ------------------------------------------------------------------ écran titre et ses dialogues

        static void TitleScenario()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Titre.unity");
            var ts = UnityEngine.Object.FindAnyObjectByType<TitleScreen>();
            var cam = UnityEngine.Object.FindAnyObjectByType<Camera>();
            if (ts == null || cam == null) { Debug.LogError("[Ch'Mickair] capture V32 : pas d'écran titre."); return; }
            ts.Build();
            ts.Refresh();
            Frames(ts, 1.2f);
            Shot(cam, "titre");
            var dialogs = new[]
            {
                (TitleScreen.TitleDialog.Quit, "titre_quitter"),
                (TitleScreen.TitleDialog.Settings, "titre_reglages"),
                (TitleScreen.TitleDialog.Credits, "titre_credits"),
                (TitleScreen.TitleDialog.Restart, "titre_recommencer"),
                (TitleScreen.TitleDialog.Pilot, "titre_pilote"),
            };
            foreach (var (d, name) in dialogs)
            {
                ts.ShowDialog(d);
                Frames(ts, 0.6f);
                Shot(cam, name);
            }
            ts.ShowDialog(TitleScreen.TitleDialog.None);
        }

        static void Frames(TitleScreen ts, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) ts.Frame(Dt);
        }

        // ------------------------------------------------------------------ vol : compas (mode essentiel)

        static ValleyBootstrap Open(Inventory inv, string poi, string tag, out HikeFlyGame game)
        {
            PlayerInventory.UseForTests(inv);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            boot.EnsureInit();
            game = HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_v32_" + tag + "_" + _size + ".json"));
            boot.ApplyEquipment(inv);
            boot.TeleportTo(boot.Region.Poi(poi));
            Frames(boot, 0.6f);
            return boot;
        }

        static void CompassScenario()
        {
            var inv = new Inventory { Coins = 40 };
            inv.Articles.Add("acc_gps");
            inv.Articles.Add("acc_vario");
            inv.Articles.Add("acc_anemo");
            var boot = Open(inv, "deco_alpages", "vol", out _);
            var summit = boot.Region.Pois.FirstOrDefault(p => p.Type == "summit" && !p.Secret) ?? boot.Region.Pois.First();
            boot.Target.Set(summit.X, summit.Z);
            boot.StartFlightForBench(200f, 0f);
            boot.ApplyEquipment(inv);
            Frames(boot, 1.2f);
            Shot(boot.Cam, "vol_compas");
            boot.Hud.CloseOverlays();
        }

        // ------------------------------------------------------------------ carte : ×1, ×2, ×3

        static void MapScenario()
        {
            var inv = new Inventory { Coins = 40 };
            inv.Articles.Add("acc_gps");
            var boot = Open(inv, "deco_alpages", "carte", out _);
            boot.Hud.ShowMap();
            Frames(boot, 0.6f);
            Shot(boot.Cam, "carte_zoom1");
            var map = typeof(PlayHud).GetField("_map", Priv).GetValue(boot.Hud);
            var r = boot.Region.Hf;
            float cx = r.OriginX + r.SizeM * 0.5f, cz = r.OriginZ + r.SizeM * 0.5f;
            foreach (var z in new[] { 2f, 3f })
            {
                map.GetType().GetMethod("FocusView", BindingFlags.Public | BindingFlags.Instance).Invoke(map, new object[] { z, cx, cz });
                Frames(boot, 0.6f);
                Shot(boot.Cam, "carte_zoom" + z.ToString("0"));
            }
            boot.Hud.CloseOverlays();
        }

        // ------------------------------------------------------------------ bulletin météo (à pied, T)

        static void BulletinScenario()
        {
            var inv = new Inventory { Coins = 40 };
            inv.Articles.Add("acc_gps");
            var boot = Open(inv, "deco_alpages", "bulletin", out _);
            boot.Hud.ShowBulletin();
            Frames(boot, 0.6f);
            Shot(boot.Cam, "bulletin");
            boot.Hud.CloseOverlays();

            // Journée venteuse (front, 14 h) : rafales non nulles. Le réglage météo est rétabli ensuite.
            int oldIdx = GameSettings.WeatherIndex, oldSeed = GameSettings.WeatherSeed;
            float oldHour = GameSettings.WeatherHour;
            GameSettings.SetWeather(WeatherPreset.All().FindIndex(p => p.Id == "post_frontal"), 14f, 1);
            try
            {
                boot = Open(inv, "deco_alpages", "bulletin_venteux", out _);
                boot.Hud.ShowBulletin();
                Frames(boot, 0.6f);
                Shot(boot.Cam, "bulletin_venteux");
                boot.Hud.CloseOverlays();
            }
            finally { GameSettings.SetWeather(oldIdx, oldHour, oldSeed); }
        }

        // ------------------------------------------------------------------ aide à pied (touche O visible)

        static void FootHelpScenario()
        {
            var inv = new Inventory { Coins = 40 };
            inv.Articles.Add("acc_gps");
            var boot = Open(inv, "deco_alpages", "pied_aide", out _);
            Frames(boot, 0.8f);
            Shot(boot.Cam, "pied_aide");
        }

        // ------------------------------------------------------------------ jauges : freins et cadran G (mode complet)

        static void RingScenario()
        {
            int oldHud = GameSettings.HudSetting;
            GameSettings.SetHudMode(ChMickair.Sim.Hud.HudModes.Complete);
            try
            {
                var inv = new Inventory { Coins = 40 };
                inv.Articles.Add("acc_gps");
                inv.Articles.Add("acc_vario");
                var boot = Open(inv, "deco_alpages", "freins", out _);
                boot.StartFlightForBench(200f, 0f);
                boot.ApplyEquipment(inv);
                for (int i = 0; i < 90; i++)
                    boot.Frame(Dt, new PlayInput { Flight = new FlightInput { BrakeLeftAxis = 0.7f, BrakeRightAxis = 0.4f } });
                Shot(boot.Cam, "vol_freins_g");
                boot.Hud.CloseOverlays();
            }
            finally { GameSettings.SetHudMode(oldHud); }
        }

        // ------------------------------------------------------------------ menu Pilotage : carte « Appareil photo »

        static void ControlsScenario()
        {
            var inv = new Inventory { Coins = 40 };
            inv.Articles.Add("acc_gps");
            var boot = Open(inv, "deco_alpages", "pilotage", out _);
            boot.Hud.OpenMenu(MainMenu.Tab.Flight);
            Frames(boot, 0.6f);
            ScrollToTitle("V32U_CTRL_PHOTO_T");
            Frames(boot, 0.3f);
            Shot(boot.Cam, "menu_pilotage_photo");
            boot.Hud.CloseOverlays();
        }

        // ------------------------------------------------------------------ missions en espagnol : section « Sommets et photos »

        static void MissionsEsScenario()
        {
            int oldLang = Loc.LangIndex;
            SafeLang(2);
            try
            {
                var inv = new Inventory { Coins = 40 };
                inv.Articles.Add("acc_gps");
                var boot = Open(inv, "deco_alpages", "missions_es", out _);
                boot.Hud.OpenMenu(MainMenu.Tab.Missions);
                Frames(boot, 0.6f);
                ClickButtonWithText(Loc.Get("MS_SECTION_MISSIONS"));   // sous-onglet « Misiones » (la section s'ouvre sur l'école)
                Frames(boot, 0.5f);
                ScrollToTitle("V32D_GROUP");
                Frames(boot, 0.3f);
                Shot(boot.Cam, "missions_es_sommets");
                // Fin de la liste : les défis photo (touche O) sont les dernières entrées.
                var sr = FindScrollOfTitle("V32D_GROUP");
                if (sr != null) sr.verticalNormalizedPosition = 0f;
                Frames(boot, 0.3f);
                Shot(boot.Cam, "missions_es_photos");
                boot.Hud.CloseOverlays();
            }
            finally { SafeLang(oldLang); }
        }

        /// <summary>Change la langue. Un abonné resté actif d'une scène précédente (HikeFlyBag, objet détruit) fait lever une
        /// exception après l'écriture de la langue : la capture la signale et continue (les écrans suivants lisent la nouvelle langue).</summary>
        static void SafeLang(int i)
        {
            try { GameSettings.SetLanguage(i); }
            catch (Exception e) { Debug.LogWarning("[Ch'Mickair] capture : changement de langue vers " + i + " interrompu (" + e.GetType().Name + ")."); }
        }

        /// <summary>Clique (onClick) le bouton dont le texte est `text` (un seul bouton visible porte ce libellé).</summary>
        static void ClickButtonWithText(string text)
        {
            foreach (var b in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None))
            {
                var t = b.GetComponentInChildren<TMPro.TMP_Text>();
                if (t == null || t.text != text || !b.isActiveAndEnabled) continue;
                b.onClick.Invoke();
                return;
            }
            Debug.LogWarning("[Ch'Mickair] capture : bouton « " + text + " » introuvable.");
        }

        static UnityEngine.UI.ScrollRect FindScrollOfTitle(string key)
        {
            string text = Loc.Get(key);
            foreach (var tmp in UnityEngine.Object.FindObjectsByType<TMPro.TextMeshProUGUI>(FindObjectsSortMode.None))
                if (tmp.text == text && tmp.isActiveAndEnabled) return tmp.GetComponentInParent<UnityEngine.UI.ScrollRect>();
            return null;
        }

        /// <summary>Fait défiler la liste qui contient le titre (clé de texte) jusqu'à le montrer en haut de la zone.</summary>
        static void ScrollToTitle(string key)
        {
            string text = Loc.Get(key);
            foreach (var tmp in UnityEngine.Object.FindObjectsByType<TMPro.TextMeshProUGUI>(FindObjectsSortMode.None))
            {
                if (tmp.text != text || !tmp.isActiveAndEnabled) continue;
                var sr = tmp.GetComponentInParent<UnityEngine.UI.ScrollRect>();
                if (sr == null || sr.content == null || sr.viewport == null) continue;
                var rt = tmp.rectTransform;
                float dist = -Mathf.Min(0f, GetTopOffset(rt, sr.content));
                float range = Mathf.Max(1f, sr.content.rect.height - sr.viewport.rect.height);
                sr.verticalNormalizedPosition = Mathf.Clamp01(1f - dist / range);
                Debug.Log("[Ch'Mickair] défilement capture : " + key + " → " + sr.verticalNormalizedPosition.ToString("0.00"));
                return;
            }
            Debug.LogWarning("[Ch'Mickair] capture : titre introuvable pour " + key);
        }

        /// <summary>Position verticale d'un élément dans le contenu (négative vers le bas, en px de référence).</summary>
        static float GetTopOffset(RectTransform item, RectTransform content)
        {
            var local = content.InverseTransformPoint(item.position);
            return local.y;
        }

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        static void Shot(Camera cam, string name)
        {
            var tex = HudCapture.Frame(cam, _w, _h);
            File.WriteAllBytes(Path.Combine(_dir, _tag + "_" + name + "__" + _size + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
