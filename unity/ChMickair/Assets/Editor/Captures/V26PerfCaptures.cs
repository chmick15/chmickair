using System;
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
using UnityEngine.UI;

// Captures v26 (français) : performances des épreuves, codes secrets, récompenses de temps.
//   1. Écran de chargement avant la compétition « Course des Alpages » (nom de l'épreuve, barre, astuce).
//   2. La compétition en cours (IA experts au départ, classement) : docs/captures/jeu/v26_perf_competition_fr.png.
//   3. Toast de récompense de vol « +N pièces : 5 min de vol » (ValleyBootstrap.CountRewards, le vrai chemin).
//   4. Réglages : code « parapente » validé (message, champ vidé) ; code « arcoiris » validé (idem) ;
//   5. Boutique : la voile arc-en-ciel (code secret), possédée et sans prix.
// Progression d'essai (PlayerInventory.UseForTests) : rien n'est écrit dans la sauvegarde.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V26PerfCaptures.Run
// Sorties : docs/captures/jeu/v26_perf_*.png et docs/captures/menu/v26_codes_*.png (ou -captureDir, pour les deux).
namespace ChMickair.EditorTools
{
    public static class V26PerfCaptures
    {
        const float Dt = 1f / 60f;
        const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;
        static string _jeu, _menu;

        public static void Run()
        {
            string root = Arg("-captureDir");
            _jeu = root != null ? root : Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/jeu"));
            _menu = root != null ? root : Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/menu"));
            Directory.CreateDirectory(_jeu);
            Directory.CreateDirectory(_menu);
            V24DefisCaptures.ClearStaleSubscribers();
            GameSettings.SetLanguage(0);

            var inv = new Inventory { Coins = 40, PilotName = "Anaïs" };
            PlayerInventory.UseForTests(inv);
            var mp = new MissionProgress(inv.Flags);
            foreach (var l in new[] { "decollage", "cross", "siv" }) mp.GrantLicence(l);
            var cp = new CompetitionProgress(inv.Flags);
            cp.MarkMet();
            cp.Register("course_alpages");

            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[Ch'Mickair] [v26] pas de ValleyBootstrap"); return; }
            boot.EnsureInit();
            var game = HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_v26_captures.json"));
            boot.ApplyEquipment(inv);
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 0.6f);
            var hud = boot.Hud;
            hud.CloseOverlays();

            // 1. Écran de chargement de la compétition (même texte que le jeu : LOAD_EPREUVE + nom de l'épreuve).
            var def = CompetitionCatalog.Find("course_alpages");
            LoadingVeil.Show(MissionText.F("LOAD_EPREUVE", Loc.Get(def.NameKey)));
            Frames(boot, 0.4f);
            Shot(boot.Cam, _jeu, "v26_perf_chargement_competition_fr");
            LoadingVeil.Discard();

            // 2. La compétition au signal (départ commun, IA experts), puis en vol après le compte à rebours.
            boot.Competitions.Start(def, AiLevel.Expert);
            Frames(boot, 9.0f);
            Shot(boot.Cam, _jeu, "v26_perf_competition_fr");

            // 3. Récompense de vol : le temps compté passe par CountRewards (un bloc de 5 min complet, ici en un pas).
            boot.Competitions.Stop(null);
            Frames(boot, 0.2f);
            var count = typeof(ValleyBootstrap).GetMethod("CountRewards", Priv);
            count.Invoke(boot, new object[] { 300f, false });
            Frames(boot, 0.5f);
            Shot(boot.Cam, _jeu, "v26_perf_recompense_vol_fr");
            hud.Message("", 0.1f);

            // 4. Réglages : code « parapente », puis « arcoiris ». Le champ se vide après chaque code validé.
            hud.OpenMenu(MainMenu.Tab.Settings);
            var menu = typeof(PlayHud).GetField("_menu", Priv)?.GetValue(hud) as MainMenu;
            if (menu == null) { Debug.LogError("[Ch'Mickair] [v26] pas de menu"); return; }
            menu.SetTab(MainMenu.Tab.Settings);
            var page = ((RectTransform[])Get(menu, "_pages"))[(int)MainMenu.Tab.Settings];
            var sr = page.GetComponentInChildren<ScrollRect>(true);
            UiKit.KeyboardNav = true;
            var field = (TMP_InputField)Get(menu, "_secretField");
            var status = (TextMeshProUGUI)Get(menu, "_secretStatus");
            sr.verticalNormalizedPosition = 0f;
            foreach (var code in new[] { "parapente", "arcoiris" })
            {
                field.text = code;
                Select(field.gameObject);
                typeof(TMP_InputField).GetField("m_AllowInput", Priv)?.SetValue(field, true);
                Frames(boot, 0.2f);
                field.onSubmit.Invoke(field.text);   // Entrée pendant la saisie : valide le code
                Frames(boot, 0.4f);
                Debug.Log("[Ch'Mickair] [v26] code « " + code + " » : " + status.text + " (champ : « " + field.text + " »)");
                Shot(boot.Cam, _menu, "v26_codes_" + code + "_fr");
            }
            UiKit.KeyboardNav = false;
            hud.CloseOverlays();

            // 5. Boutique : la voile de départ en arc-en-ciel (code « arcoiris » déjà validé, voile possédée).
            game.OpenShop();
            Frames(boot, 0.4f);
            game.ShopWindow.Select("wing_niko_bio_s_arc_en_ciel");
            Frames(boot, 0.4f);
            Shot(boot.Cam, _menu, "v26_codes_boutique_arcoiris_fr");
            Debug.Log("[Ch'Mickair] [v26] captures terminées → " + _jeu + " et " + _menu);
        }

        // ------------------------------------------------------------------ outils

        static void Shot(Camera cam, string dir, string name)
        {
            var tex = HudCapture.Frame(cam, 1600, 900);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        static void Select(GameObject go) => UiKit.Events.SetSelectedGameObject(go);

        static object Get(object o, string name) => o.GetType().GetField(name, Priv).GetValue(o);

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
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
