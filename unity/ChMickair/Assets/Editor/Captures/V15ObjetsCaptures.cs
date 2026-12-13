using System.IO;
using ChMickair.Game;
using ChMickair.Game.Play;
using ChMickair.Game.Sky;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures v15 (objets : GPS, radio, lunettes de soleil), dans la vallée, en vol au-dessus du décollage :
//  1. GPS en vol sans / avec le GPS emporté (l'écran GPS disparaît sans lui, le vario reste) ;
//  2. bandeau « Radio : … » : bulletin reçu 20 s après le décollage (radio et GPS emportés) ;
//  3. regard vers le soleil (cross de l'après-midi, 17 h, soleil au sud-ouest) : 1re personne sans / avec lunettes,
//     puis 3e personne sans lunettes (éblouissement discret).
//   tools/unity_batch.sh --nographics -executeMethod ChMickair.EditorTools.V15ObjetsCaptures.Run -captureDir <dossier>
namespace ChMickair.EditorTools
{
    public static class V15ObjetsCaptures
    {
        const int W = 1600, H = 900;
        const float Dt = 1f / 60f;

        public static void Run()
        {
            string dir = Arg("-captureDir") ?? "Captures/objets";
            Directory.CreateDirectory(dir);

            // Réglages du joueur : la météo et la vue sont remises en place à la fin.
            int oldWx = GameSettings.WeatherIndex;
            float oldHour = GameSettings.WeatherHour;
            int oldClock = GameSettings.ClockIndex;   // v29 : vitesse du temps (remplace l'ancien réglage « météo qui évolue »)
            int oldSeed = PlayerPrefs.GetInt("cm.wxseed", 1);
            int oldView = GameSettings.ViewMode(true);
            int cross = WeatherPreset.All().FindIndex(p => p.Id == "cross_day");
            GameSettings.SetWeather(cross, 17f, 1);
            GameSettings.SetClock(0);                  // temps figé à 17 h pour la capture
            GameSettings.SetViewMode(true, 0);

            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null)
            {
                Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee.");
                return;
            }
            PlayerInventory.UseForTests(Carry(false, false, false));
            boot.EnsureInit();
            // Ciel (volume de post-traitement « CielPostTraitement ») : créé ici, car SkySystem ne tourne pas hors de la
            // boucle Unity. Même heure que la météo de la partie, donc même soleil.
            SkyRig.ApplyEditorState(boot.Region, 17f, 0.4f, SkyQuality.High);
            var cam = boot.Cam;
            var glare = cam.GetComponent<SunGlareEffect>();
            Frames(boot, 0.5f);

            // 1. GPS : sans, puis avec (même vol).
            PlayerInventory.UseForTests(Carry(false, false, false));
            boot.StartFlightForBench(60f, 0f);
            Frames(boot, 1.5f);
            Shot(cam, dir, "v15_objets_gps_sans");
            PlayerInventory.UseForTests(Carry(true, false, false));
            Frames(boot, 0.5f);
            Shot(cam, dir, "v15_objets_gps_avec");

            // 2. Radio : bulletin à 20 s de vol, bandeau visible ensuite 7 s (GPS et radio emportés).
            PlayerInventory.UseForTests(Carry(true, true, false));
            Frames(boot, 21.2f);
            Shot(cam, dir, "v15_objets_radio_bandeau");

            // 3. Soleil : même regard (16° du soleil), sans puis avec lunettes, en 1re personne.
            PlayerInventory.UseForTests(Carry(false, false, false));
            Frames(boot, 0.3f);
            Vector3 toSun = Conv.ToUnity(boot.Weather.SunDirection()).normalized;
            Aim(cam, toSun);
            glare.Refresh();
            Debug.Log($"[v15objets] 1re personne sans lunettes : éblouissement {glare.Level:0.00}");
            Shot(cam, dir, "v15_objets_soleil_sans_lunettes", true);

            PlayerInventory.UseForTests(Carry(false, false, true));
            Frames(boot, 0.3f);
            Aim(cam, toSun);
            glare.Refresh();
            Debug.Log($"[v15objets] 1re personne avec lunettes : éblouissement {glare.Level:0.00}");
            Shot(cam, dir, "v15_objets_soleil_avec_lunettes", true);

            // 3e personne (poursuite), sans lunettes : l'éblouissement reste discret.
            GameSettings.SetViewMode(true, 1);
            PlayerInventory.UseForTests(Carry(false, false, false));
            Frames(boot, 0.3f);
            Aim(cam, toSun);
            glare.Refresh();
            Debug.Log($"[v15objets] 3e personne sans lunettes : éblouissement {glare.Level:0.00}");
            Shot(cam, dir, "v15_objets_soleil_3e_personne", true);

            GameSettings.SetWeather(oldWx, oldHour, oldSeed);
            GameSettings.SetClock(oldClock);
            GameSettings.SetViewMode(true, oldView);
            Debug.Log("[Ch'Mickair] Captures objets v15 écrites dans " + Path.GetFullPath(dir));
        }

        /// <summary>Inventaire d'essai : les accessoires demandés, sans écriture dans la sauvegarde du joueur.</summary>
        static Inventory Carry(bool gps, bool radio, bool glasses)
        {
            var inv = new Inventory();
            if (gps) inv.Articles.Add("acc_gps");
            if (radio) inv.Articles.Add("acc_radio");
            if (glasses) inv.Articles.Add("acc_glasses");
            return inv;
        }

        /// <summary>Oriente la caméra à environ 16° du soleil (sans l'axe exact : le disque reste dans le cadre).</summary>
        static void Aim(Camera cam, Vector3 toSun)
        {
            Vector3 side = Vector3.Cross(Vector3.up, toSun).normalized;
            Vector3 dir = Quaternion.AngleAxis(16f, side) * toSun;
            cam.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
        }

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        static void Shot(Camera cam, string dir, string name, bool postProcessing = false)
        {
            var tex = HudCapture.Frame(cam, W, H, postProcessing);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            Debug.Log("[Ch'Mickair] capture " + name);
        }

        static string Arg(string name)
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
