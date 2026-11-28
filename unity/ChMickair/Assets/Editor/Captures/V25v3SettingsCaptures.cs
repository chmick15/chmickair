using System;
using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Game.World;
using ChMickair.Sim;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Captures v25.3 (retours client sur le menu Réglages) : haut de la liste, focus sur « Musique en vol » (contraste),
// bas de la liste avec le champ du code secret en saisie (« bicicleta »), puis après validation (message).
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V25v3SettingsCaptures.Run -captureLang fr,es -captureSets 1600x900x0,1280x720x2
// Images : docs/captures/menu/v25_reglages_<écran>_<langue>_<échelle>_<largeur>x<hauteur>.png (ou -captureDir).
namespace ChMickair.EditorTools
{
    public static class V25v3SettingsCaptures
    {
        const float Dt = 1f / 60f;
        const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;
        static string _dir, _tag = "";
        static int _w, _h;

        public static void Run()
        {
            _dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/menu"));
            Directory.CreateDirectory(_dir);
            var langs = (Arg("-captureLang") ?? "fr").Split(',');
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
                        Debug.Log("[Ch'Mickair] v25.3 réglages : " + _tag + " → " + _dir);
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
            var inv = new Inventory { Coins = 40, PilotName = "Anaïs" };
            PlayerInventory.UseForTests(inv);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[Ch'Mickair] [v25.3] pas de ValleyBootstrap"); return; }
            boot.EnsureInit();
            HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_v25_3_reglages.json"));
            boot.ApplyEquipment(inv);
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 0.6f);
            var hud = boot.Hud;
            hud.CloseOverlays();
            hud.OpenMenu(MainMenu.Tab.Settings);
            var menu = typeof(PlayHud).GetField("_menu", Priv)?.GetValue(hud) as MainMenu;
            if (menu == null) { Debug.LogError("[Ch'Mickair] [v25.3] pas de menu"); return; }
            menu.SetTab(MainMenu.Tab.Settings);
            var page = ((RectTransform[])Get(menu, "_pages"))[(int)MainMenu.Tab.Settings];
            var sr = page.GetComponentInChildren<ScrollRect>(true);
            if (sr == null) { Debug.LogError("[Ch'Mickair] [v25.3] pas de défilement dans Réglages"); return; }

            UiKit.KeyboardNav = true;
            // Haut de la liste : première ligne (vitesse de marche) avec le cadre de focus.
            sr.verticalNormalizedPosition = 1f;
            Select(((UiKit.Picker)Get(menu, "_speed")).Button.gameObject);
            Frames(boot, 0.4f);
            Shot(boot.Cam, "haut");
            Debug.Log("[Ch'Mickair] [v25.3] liste : contenu " + sr.content.rect.height.ToString("F0") + " px, zone " + sr.viewport.rect.height.ToString("F0") + " px, curseur " + sr.verticalScrollbar.size.ToString("F2") + ", barre " + sr.verticalScrollbar.GetComponent<RectTransform>().rect.height.ToString("F0") + " px");

            // Contraste : la ligne « Musique en vol » a le focus (texte sombre sur fond doré).
            Select(((UiKit.Check)Get(menu, "_gameMusic")).Button.gameObject);
            Frames(boot, 0.4f);
            Shot(boot.Cam, "focus_musique");

            // Bas de la liste : le champ du code secret a le focus et contient « bicicleta » (en saisie).
            var field = (TMP_InputField)Get(menu, "_secretField");
            field.text = "bicicleta";
            Select(field.gameObject);
            // Saisie active (comme après un clic ou une Entrée). TMP refuse de s'activer sans EventSystem.current, absent
            // pendant une capture d'éditeur : on pose seulement son drapeau de saisie (isFocused), le reste vient de l'interface.
            typeof(TMP_InputField).GetField("m_AllowInput", Priv)?.SetValue(field, true);
            sr.verticalNormalizedPosition = 0f;
            Frames(boot, 0.4f);
            Debug.Log("[Ch'Mickair] [v25.3] champ du code : bas " + BottomOf(field.GetComponent<RectTransform>(), sr).ToString("F0") + " px dans la liste, défilement " + sr.verticalNormalizedPosition.ToString("F2") + ", saisie " + field.isFocused);
            Shot(boot.Cam, "bas_saisie");

            // Entrée pendant la saisie (même appel que la touche Entrée du champ) : valide le code, champ vidé.
            field.onSubmit.Invoke(field.text);
            Frames(boot, 0.4f);
            var status = (TMPro.TextMeshProUGUI)Get(menu, "_secretStatus");
            Debug.Log("[Ch'Mickair] [v25.3] message après « bicicleta » : " + status.text + " (champ : « " + field.text + " »)");
            Shot(boot.Cam, "bas_valide");

            UiKit.KeyboardNav = false;
            hud.CloseOverlays();
        }

        // ------------------------------------------------------------------ outils

        static void Select(GameObject go)
        {
            UiKit.Events.SetSelectedGameObject(go);
        }

        static object Get(object o, string name) => o.GetType().GetField(name, Priv).GetValue(o);

        /// <summary>Bas d'un élément dans le repère de la zone visible (0 = bord haut ; hauteur de la zone = bord bas).</summary>
        static float BottomOf(RectTransform item, ScrollRect sr)
        {
            var b = RectTransformUtility.CalculateRelativeRectTransformBounds(sr.viewport, item);
            return -b.min.y;
        }

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        static void Shot(Camera cam, string screen)
        {
            UiKit.FocusFrame.SyncAll();
            var tex = HudCapture.Frame(cam, _w, _h);
            File.WriteAllBytes(Path.Combine(_dir, "v25_reglages_" + screen + "_" + _tag + ".png"), tex.EncodeToPNG());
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
