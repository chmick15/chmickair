using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures de la v17 (1600×900) : fiche de la Crête du Soaring avec « Vent idéal » et vent au site (carte), menu
// « Aller à… » en espagnol (nom de lieu traduit), bulletin par fœhn (« Vol déconseillé »).
//   tools/unity_batch.sh --nographics -executeMethod ChMickair.EditorTools.V17Captures.Run -captureDir <dossier absolu>
// Sortie par défaut : Captures/v17 (copie en docs/captures/jeu/v17_*.png une fois relues).
namespace ChMickair.EditorTools
{
    public static class V17Captures
    {
        const int W = 1600, H = 900;
        const float Dt = 1f / 60f;
        const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;

        public static void Run()
        {
            string dir = Arg("-captureDir") ?? "Captures/v17";
            Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null)
            {
                Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee.");
                return;
            }
            boot.EnsureInit();
            var cam = boot.Cam;
            var hud = boot.Hud;
            int lang = Loc.LangIndex;
            Debug.Log("[Ch'Mickair] Captures v17 → " + dir);

            // 1. Carte : fiche de la Crête du Soaring (vent idéal, vent au site ; sans anémomètre : la manche à air).
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            hud.CloseOverlays();
            hud.ShowMap();
            var map = typeof(PlayHud).GetField("_map", Priv)?.GetValue(hud) as MapScreen;
            if (map != null) map.Select("deco_soaring");
            Frames(boot, 0.4f);
            Shot(cam, dir, "v17_carte_vent_ideal");
            hud.CloseOverlays();

            // 2. Menu « Aller à… » en espagnol : les noms de lieux viennent de strings.csv.
            GameSettings.SetLanguage(2);
            hud.CloseOverlays();
            hud.OpenMenu(MainMenu.Tab.Sites);
            Frames(boot, 0.5f);
            Shot(cam, dir, "v17_menu_aller_es");
            hud.CloseOverlays();
            GameSettings.SetLanguage(lang);

            // 3. Bulletin par fœhn : « Vol déconseillé : fœhn », aucun décollage conseillé.
            boot.SetWeatherOverride("foehn", 11f);
            hud.CloseOverlays();
            hud.ShowBulletin();
            Frames(boot, 0.5f);
            Shot(cam, dir, "v17_bulletin_foehn");
            hud.CloseOverlays();

            Debug.Log("[Ch'Mickair] Captures v17 terminées.");
        }

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        static void Shot(Camera cam, string dir, string name)
        {
            var tex = HudCapture.Frame(cam, W, H);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            Debug.Log("[Ch'Mickair] capture " + name);
        }

        static string Arg(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
