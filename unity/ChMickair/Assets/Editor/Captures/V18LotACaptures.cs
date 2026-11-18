using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Missions;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Game.World;
using ChMickair.Sim;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures du lot A de la v18 (retours des tests joueurs) : premier lancement (accueil et message sous le HUD),
// carte (étiquettes), glossaire, HUD réduit pendant une leçon, infobulle de leçon, messages en vol.
// Le HUD à pied est celui de la capture d'accueil (le marcheur est à pied au départ ; une téléportation est refusée en vol).
// Sortie : docs/captures/jeu/v18_*.png (ou -captureDir).
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V18LotACaptures.Run -captureDir <dossier>
namespace ChMickair.EditorTools
{
    public static class V18LotACaptures
    {
        const float Dt = 1f / 60f;
        const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;

        public static void Run()
        {
            int w = 1600, h = 900;
            string dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/jeu"));
            Directory.CreateDirectory(dir);
            // Premier lancement : aucune sauvegarde (rien n'est écrit dans celle du joueur).
            PlayerInventory.UseForTests(new Inventory(), firstLaunch: true);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null)
            {
                Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee.");
                return;
            }
            boot.EnsureInit();
            HikeFlyGame.Install(boot, null);
            var cam = boot.Cam;
            var hud = boot.Hud;
            Debug.Log("[Ch'Mickair] Captures du lot A v18 → " + dir + " (" + w + "×" + h + ")");

            // 1. Premier lancement : menu sur « Aller à… », carte d'accueil et gros bouton vers l'école.
            hud.CloseOverlays();
            hud.OpenStartMenu();
            Frames(boot, 0.6f);
            Shot(cam, dir, "v18_accueil_premier_lancement", w, h);

            // 2. Le menu fermé : le message d'accueil sous le HUD, sans chevaucher le titre ni les stats.
            hud.CloseOverlays();
            Frames(boot, 1.0f);
            Shot(cam, dir, "v18_accueil_message_sous_hud", w, h);

            // 3. Carte : étiquettes des PNJ en petit, icônes non recouvertes, école mise en avant (aucun brevet).
            hud.ShowMap();
            Frames(boot, 0.4f);
            Shot(cam, dir, "v18_carte_etiquettes", w, h);
            hud.CloseOverlays();

            // 4. Glossaire (menu, bouton « Glossaire » : même appel que le bouton).
            var menu = typeof(PlayHud).GetField("_menu", Priv)?.GetValue(hud) as MainMenu;
            hud.OpenMenu(MainMenu.Tab.Sites);
            typeof(MainMenu).GetMethod("ShowGlossary", Priv)?.Invoke(menu, new object[] { true });
            Frames(boot, 0.5f);
            Shot(cam, dir, "v18_glossaire", w, h);
            hud.CloseOverlays();

            // 5. Leçon 3 (décollage) en vol : interface réduite pendant l'école (réglage du joueur inchangé).
            var mc = boot.Missions;
            mc.StartLesson(LessonCatalog.All()[2]);
            boot.StartFlightForBench(60f, 0f);
            Frames(boot, 1.5f);
            Shot(cam, dir, "v18_lecon_hud_reduit", w, h);

            // 6. Infobulle de la leçon (survol du panneau : ouverte ici par son état, la souris n'est pas pilotée en batch).
            // Elle est ouverte après la dernière image de simulation : MissionHud.Update la masque sinon (hors survol).
            var mh = typeof(MissionController).GetField("_hud", Priv)?.GetValue(mc) as MissionHud;
            var tip = typeof(MissionHud).GetField("_tip", Priv)?.GetValue(mh) as RectTransform;
            var tipText = typeof(MissionHud).GetField("_tipText", Priv)?.GetValue(mh) as TextMeshProUGUI;
            if (tip != null && tipText != null)
            {
                tipText.text = Glossary.LessonTooltip();
                tip.gameObject.SetActive(true);
                Canvas.ForceUpdateCanvases();
            }
            Shot(cam, dir, "v18_lecon_infobulle", w, h);
            if (tip != null) tip.gameObject.SetActive(false);

            // 7. Messages en vol : un « Crash » et un message ordinaire, une seule ligne à l'écran, sans chevauchement.
            boot.Hud.Message(Loc("EVENT_TREE"), 6f, MessageKind.Crash);
            boot.Hud.Message(Loc("TOAST_WELCOME"), 4f, MessageKind.Toast);
            Frames(boot, 0.4f);
            Shot(cam, dir, "v18_messages_en_vol", w, h);
            mc.Stop(null);

            PlayerInventory.UseForTests(new Inventory());   // rien d'autre n'est écrit
            Debug.Log("[Ch'Mickair] Captures du lot A v18 terminées.");
        }

        static string Loc(string key) => ChMickair.Game.UI.Loc.Get(key);

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        static void Shot(Camera cam, string dir, string name, int w, int h)
        {
            var tex = HudCapture.Frame(cam, w, h);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        static string Arg(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
