using System;
using System.IO;
using System.Linq;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Game.World;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;
using SN = System.Numerics;

// Captures du chantier 5 (météo / thermiques) : carte avec les thermiques actifs (P1), oiseaux (P2), sonde d'air (P3) et les
// quatre modes de visualisation des colonnes (P7). Journée de cross, 12 h (V34 : midi ; matin 07:55 en fin de scénario), graine 5 ; carte des thermiques dans l'inventaire.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.Chantier5Captures.Run -captureDir <dossier>
// Images : <dossier>/c5_*.png (1600 × 900). Inventaire d'essai, aucune sauvegarde.
namespace ChMickair.EditorTools
{
    public static class Chantier5Captures
    {
        const float Dt = 1f / 60f;
        const int W = 1600, H = 900;
        static string _dir;

        public static void Run()
        {
            _dir = Arg("-captureDir") ?? "Captures/c5";
            Directory.CreateDirectory(_dir);
            var inv = new Inventory { Coins = 40 };
            inv.Add("thermal_map");
            PlayerInventory.UseForTests(inv);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            boot.EnsureInit();
            // Hors lecture dans l'éditeur, la musique en vol n'est pas initialisée (InGameMusic.SetTrack : source nulle) : on la coupe ici.
            var music = boot.GetComponent<ChMickair.Game.Audio.InGameMusic>();
            if (music != null) UnityEngine.Object.DestroyImmediate(music);
            HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_c5.json"));
            boot.ApplyEquipment(inv);
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            boot.SetWeatherOverride("cross_day", 12f, 5);   // V34 : midi (convection établie)
            int oldViz = (int)GameSettings.ThermalViz;
            try
            {
                GameSettings.SetThermalViz(0);
                Frames(boot, 1.0f);
                // P1 : la carte plein écran.
                boot.Hud.ShowMap();
                Frames(boot, 0.5f);
                Shot(boot.Cam, "carte_thermiques");
                
                CloseMap(boot);
                Frames(boot, 0.3f);

                // Vol : le pilote se place à 450 m d'une colonne forte, à mi-hauteur, cap sur elle.
                var th = boot.Weather.Thermals.Active.Where(t => t.EndAge <= 0f && t.Strength > 1.5f && t.Top - t.Bottom > 250f)
                              .OrderByDescending(t => t.Strength).First();
                float y = (th.Bottom + th.Top) * 0.5f;
                var c = ThermalField.CenterAt(th, y);
                var start = new SN.Vector3(c.X - 450f, y, c.Y);   // à l'ouest de la colonne, cap est
                boot.StartFlightAt(start, 90f);
                Frames(boot, 0.4f);
                foreach (var (mode, name) in new[] { (0, "mode0_aucune"), (1, "mode1_marqueurs"), (2, "mode2_colonnes"), (3, "mode3_complet") })
                {
                    GameSettings.SetThermalViz(mode);
                    Frames(boot, 0.3f);
                    Debug.Log("[Ch'Mickair] c5 " + name + " : colonnes=" + boot.ThermalVizView.ColumnCount + " sommets=" + boot.ThermalVizView.VertexCount
                              + " oiseaux=" + boot.ThermalBirds.Count);
                    Shot(boot.Cam, name);
                }
                // P2 : les oiseaux, vus de près (90 m avant le centre de la colonne, à la hauteur des oiseaux).
                GameSettings.SetThermalViz(0);
                Frames(boot, 0.1f);
                var b0 = boot.ThermalBirds.Poses[0];
                boot.StartFlightAt(new SN.Vector3(b0.Pos.X + 45f, b0.Pos.Y + 3f, b0.Pos.Z + 80f), 0f);   // l'oiseau est devant, à gauche du parapente
                Frames(boot, 0.05f);
                Shot(boot.Cam, "oiseaux");
                Debug.Log("[Ch'Mickair] c5 oiseaux : " + boot.ThermalBirds.Count + " vp=" + boot.Cam.WorldToViewportPoint(Conv.ToUnity(b0.Pos)));
                // P3 : la sonde (touche U) au bord de la colonne.
                GameSettings.SetThermalViz(0);
                Frames(boot, 0.2f);
                var probe = typeof(PlayHud).GetMethod("ProbeAir", BindingFlags.NonPublic | BindingFlags.Instance);
                probe.Invoke(boot.Hud, null);
                Frames(boot, 0.3f);
                Shot(boot.Cam, "sonde");
                Debug.Log("[Ch'Mickair] c5 HUD : chevauchements=" + boot.Hud.HudOverlapCount("c5"));
            }
            finally { GameSettings.SetThermalViz(oldViz); }
            Morning(boot);
        }

        static string HudMessage(ValleyBootstrap boot)
        {
            var f = typeof(PlayHud).GetField("_message", BindingFlags.NonPublic | BindingFlags.Instance);
            return ((TMPro.TextMeshProUGUI)f.GetValue(boot.Hud)).text;
        }

        /// <summary>V34 : (1) toast de lieu à pied puis décollage : le toast ne suit pas en vol ; (2) matin 07:55, visualisation « Complet » :
        /// message explicatif unique, sonde (U) avec la ligne qui dit pourquoi, hors vol : « Sonde utilisable en vol ».</summary>
        static void Morning(ValleyBootstrap boot)
        {
            int oldViz = (int)GameSettings.ThermalViz;
            try
            {
                boot.SetWeatherOverride("cross_day", 12f, 5);
                boot.PlaceForLesson(boot.Region.Poi("deco_cumulus"), WingStart.Packed);   // remet le pilote à pied (le vol précédent est quitté)
                Frames(boot, 0.2f);
                // Le toast que poste HikeFlyGame.PlaceText à l'arrivée à un décollage : portée « à pied ».
                boot.Hud.Message("Décollage du Cumulus — 2050 m\nDécollage atteint !", 6f, MessageKind.Toast, MessageScope.OnFoot);
                Frames(boot, 0.4f);
                Debug.Log("[Ch'Mickair] v34 a pied : message='" + HudMessage(boot).Replace("\n", " / ") + "'");
                Shot(boot.Cam, "v34_toast_a_pied");
                boot.StartFlightAt(new SN.Vector3(boot.Walker.Position.X, boot.Walker.Position.Y + 60f, boot.Walker.Position.Z), 0f);
                Frames(boot, 0.4f);
                Debug.Log("[Ch'Mickair] v34 en vol : message='" + HudMessage(boot).Replace("\n", " / ") + "'");
                Shot(boot.Cam, "v34_vol_sans_toast");

                boot.SetWeatherOverride("cross_day", 7.92f, 5);
                GameSettings.SetThermalViz(3);
                var p = boot.Parapente.PilotWorldPosition();
                boot.StartFlightAt(new SN.Vector3(p.X, p.Y, p.Z), 0f);
                Frames(boot, 0.5f);
                Debug.Log("[Ch'Mickair] v34 matin : actifs=" + boot.Weather.Thermals.Active.Count + " dispo=" + boot.ThermalAvailabilityNow()
                          + " message='" + HudMessage(boot).Replace("\n", " / ") + "'");
                Shot(boot.Cam, "v34_matin_message");
                GameSettings.SetThermalViz(0);
                typeof(PlayHud).GetMethod("ProbeAir", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(boot.Hud, null);
                Frames(boot, 0.4f);
                Shot(boot.Cam, "v34_matin_sonde");
                Debug.Log("[Ch'Mickair] v34 HUD matin : chevauchements=" + boot.Hud.HudOverlapCount("v34"));
            }
            finally { GameSettings.SetThermalViz(oldViz); }
        }

        /// <summary>Recette du 23/12/2026 : carte, HUD complet, IPS, radio et sonde sur l'écran 16:10 du client (1728 × 1117).</summary>
        public static void RunRecette()
        {
            _dir = Arg("-captureDir") ?? "Captures/c5";
            Directory.CreateDirectory(_dir);
            var inv = new Inventory { Coins = 40 };
            inv.Add("thermal_map");
            PlayerInventory.UseForTests(inv);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            boot.EnsureInit();
            var music = boot.GetComponent<ChMickair.Game.Audio.InGameMusic>();
            if (music != null) UnityEngine.Object.DestroyImmediate(music);
            HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_c5.json"));
            boot.ApplyEquipment(inv);
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            boot.SetWeatherOverride("cross_day", 12f, 5);
            bool ips = GameSettings.ShowIps;
            int hud = GameSettings.HudMode;
            const BindingFlags priv = BindingFlags.NonPublic | BindingFlags.Instance;
            void Wide(string name)
            {
                var tex = HudCapture.Frame(boot.Cam, 1728, 1117);
                File.WriteAllBytes(Path.Combine(_dir, "r_" + name + ".png"), tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
            }
            try
            {
                GameSettings.SetShowIps(true);
                Frames(boot, 1f);
                Wide("sol");
                var map = (MapScreen)typeof(PlayHud).GetField("_map", priv).GetValue(boot.Hud);
                boot.Hud.ShowMap(); Frames(boot, 0.5f); Wide("carte_tout");
                map.SetFilter(MapFilter.FlyMask); Frames(boot, 0.2f); Wide("carte_voler");
                map.SetFilter(MapFilter.WalkMask); Frames(boot, 0.2f); Wide("carte_marcher");
                map.SetFilter(MapFilter.AllMask);
                CloseMap(boot);
                GameSettings.SetHudMode(GameSettings.HudFull);
                boot.StartFlightAt(new SN.Vector3(boot.Region.Poi("deco_alpages").X, 1700f, boot.Region.Poi("deco_alpages").Z), 90f);
                Frames(boot, 0.6f);
                typeof(PlayHud).GetMethod("ProbeAir", priv).Invoke(boot.Hud, null);
                typeof(PlayHud).GetField("_probeAvail", priv).SetValue(boot.Hud, ThermalAvail.NoneNearby);
                var radio = typeof(PlayHud).GetField("_radio", priv).GetValue(boot.Hud);
                typeof(RadioBanner).GetMethod("Show", priv).Invoke(radio, new object[] { Loc.F("RADIO_LINE", Loc.F("RADIO_BULLETIN_OVERDEV", "12 km/h", Loc.Get("RADIO_TREND_UP"))) });
                Frames(boot, 0.3f);
                foreach (var g in ((RectTransform)typeof(RadioBanner).GetProperty("Panel").GetValue(radio)).GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
                {
                    g.enabled = true;
                    g.color = new Color(g.color.r, g.color.g, g.color.b, 1f);
                }
                Wide("vol_complet");
                Debug.Log("[Ch'Mickair] recette HUD : chevauchements=" + boot.Hud.HudOverlapCount("recette"));
            }
            finally { GameSettings.SetShowIps(ips); GameSettings.SetHudMode(hud); }
        }

        static void CloseMap(ValleyBootstrap boot)
        {
            var f = typeof(PlayHud).GetField("_map", BindingFlags.NonPublic | BindingFlags.Instance);
            var map = (MapScreen)f.GetValue(boot.Hud);
            if (map.IsOpen) map.Close();
        }

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        static void Shot(Camera cam, string name)
        {
            var tex = HudCapture.Frame(cam, W, H);
            File.WriteAllBytes(Path.Combine(_dir, "c5_" + name + ".png"), tex.EncodeToPNG());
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
