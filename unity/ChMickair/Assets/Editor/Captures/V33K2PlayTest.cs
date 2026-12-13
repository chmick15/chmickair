using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Game.World;
using ChMickair.Sim;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// Essai « en jeu » simulé (v33, lots V33-COMMANDES-2 et -3) : la scène Vallée est lancée EN LECTURE, avec graphismes, et des
// périphériques virtuels (clavier, souris, manette ajoutés à l'Input System) pilotent le jeu. Chaque vérification est
// journalisée OK / ÉCHEC dans Captures/v33_commandes3/journal.txt (sonde V33InputProbe en cas d'échec) ; des captures aux moments clés (même dossier).
//
// Lancement (sans -quit, pour que la lecture reste ouverte) : voir tools/unity_playtest.sh (verrou partagé avec
// tools/unity_batch.sh). Le domaine n'est pas rechargé pendant l'essai (réglage restauré à la fin).
namespace ChMickair.EditorTools
{
    public static class V33K2PlayTest
    {
        const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Static;
        const float WatchdogS = 900f;

        static IEnumerator _co;
        static Stopwatch _watch;
        static StreamWriter _journal;
        static string _dir;
        static int _ok, _fail;
        static bool _savedEnabled;
        static EnterPlayModeOptions _savedOptions;
        static int _savedLang;
        static InputSettings.EditorInputBehaviorInPlayMode _savedEditorInput;
        static InputSettings.BackgroundBehavior _savedBackground;
        static bool _savedRunInBackground;

        static Keyboard _kb;
        static Mouse _mouse;
        static Gamepad _pad;
        static ValleyBootstrap _boot;
        static PlayHud _hud;
        static MainMenu _menu;
        static TMP_InputField _pilotName, _secret;
        static TextMeshProUGUI _secretStatus;

        // ------------------------------------------------------------------ lancement et boucle

        public static void Run()
        {
            _dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/v33_commandes3"));
            Directory.CreateDirectory(_dir);
            _journal = new StreamWriter(Path.Combine(_dir, "journal.txt"), false) { AutoFlush = true };
            _savedEnabled = EditorSettings.enterPlayModeOptionsEnabled;
            _savedOptions = EditorSettings.enterPlayModeOptions;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            _savedLang = Loc.LangIndex;
            // Lecture hors fenêtre (batch) : sans cela, le clavier et la souris virtuels sont ignorés par l'Éditeur.
            _savedEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            _savedBackground = InputSystem.settings.backgroundBehavior;
            _savedRunInBackground = Application.runInBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            Application.runInBackground = true;
            GameSettings.SetLanguage(0);
            Loc.ForceKeyLayout("azerty");
            PlayerInventory.UseForTests(new Inventory { Coins = 40, PilotName = "Anaïs" });
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            _watch = Stopwatch.StartNew();
            _co = Script();
            EditorApplication.update += Pump;
            Log("essai lancé");
        }

        static void Pump()
        {
            if (_watch.Elapsed.TotalSeconds > WatchdogS)
            {
                Check("délai de l'essai", false, "temps dépassé");
                Finish(2);
                return;
            }
            try
            {
                if (!_co.MoveNext()) Finish(0);
            }
            catch (Exception e)
            {
                Check("exception pendant l'essai", false, e.ToString());
                Finish(1);
            }
        }

        static void Finish(int code)
        {
            EditorApplication.update -= Pump;
            V33InputProbe.Unhook();
            Log($"bilan : {_ok} OK, {_fail} ÉCHEC");
            _journal?.Close();
            try
            {
                if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
            }
            catch (Exception) { }
            EditorSettings.enterPlayModeOptions = _savedOptions;
            InputSystem.settings.editorInputBehaviorInPlayMode = _savedEditorInput;
            InputSystem.settings.backgroundBehavior = _savedBackground;
            Application.runInBackground = _savedRunInBackground;
            EditorSettings.enterPlayModeOptionsEnabled = _savedEnabled;
            Loc.ForceKeyLayout(null);
            Loc.SetPadMode(false);
            GameSettings.SetLanguage(_savedLang);
            EditorApplication.Exit(code);
        }

        static void Log(string msg)
        {
            UnityEngine.Debug.Log("[Ch'Mickair] [v33-2] " + msg);
            _journal?.WriteLine(DateTime.Now.ToString("HH:mm:ss") + "  " + msg);
        }

        static void Check(string name, bool ok, string detail = null)
        {
            if (ok) _ok++; else _fail++;
            Log((ok ? "OK    " : "ÉCHEC ") + name + (string.IsNullOrEmpty(detail) ? "" : "  [" + detail + "]"));
            // v33-3 : en cas d'échec, la sonde (états vus par l'Input System à chaque mise à jour) depuis la vérification précédente.
            if (!ok)
                foreach (var l in V33InputProbe.Lines) Log("    sonde " + l);
            V33InputProbe.Lines.Clear();
        }

        static void Shot(string name)
        {
            UiKit.FocusFrame.SyncAll();
            var tex = HudCapture.Frame(_boot.Cam, 1600, 900);
            File.WriteAllBytes(Path.Combine(_dir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Log("capture " + name + ".png");
        }

        // ------------------------------------------------------------------ périphériques virtuels

        static void Pad(params GamepadButton[] buttons) => InputSystem.QueueStateEvent(_pad, new GamepadState(buttons));
        static void PadRelease() => InputSystem.QueueStateEvent(_pad, new GamepadState());
        static void PadStick(Vector2 s) => InputSystem.QueueStateEvent(_pad, new GamepadState { leftStick = s });
        static void Keys(params Key[] keys) => InputSystem.QueueStateEvent(_kb, new KeyboardState(keys));
        static void KeysRelease() => InputSystem.QueueStateEvent(_kb, new KeyboardState());

        static void MouseAt(Vector2 pos, bool left = false, Vector2 scroll = default)
        {
            var s = new MouseState { position = pos, scroll = scroll };
            if (left) s = s.WithButton(MouseButton.Left);
            InputSystem.QueueStateEvent(_mouse, s);
        }

        static Vector2 ScreenCenter(RectTransform rt)
        {
            var c = rt.TransformPoint(rt.rect.center);
            return RectTransformUtility.WorldToScreenPoint(null, c);
        }

        static Vector2 ScreenCenterOf(Vector3 world) => RectTransformUtility.WorldToScreenPoint(null, world);

        /// <summary>Une touche de manette : appui une image, relâchée l'image suivante.</summary>
        static IEnumerable TapPad(GamepadButton b)
        {
            // Tenue deux images : la lecture de la manette se fait dans Update, à un ordre d'images qui peut manquer un appui d'une image.
            if (V33InputProbe.Recording) V33InputProbe.Lines.Add($"harnais : appui {b} (image {Time.frameCount})");
            Pad(b);
            yield return null;
            yield return null;
            if (V33InputProbe.Recording) V33InputProbe.Lines.Add($"harnais : relâche {b} (image {Time.frameCount})");
            PadRelease();
            yield return null;
        }

        static IEnumerable TapKey(Key k)
        {
            Keys(k);
            yield return null;
            KeysRelease();
            yield return null;
        }

        static IEnumerable WaitSeconds(float s)
        {
            var w = Stopwatch.StartNew();
            while (w.Elapsed.TotalSeconds < s) yield return null;
        }

        /// <summary>Zoom de la caméra, quelle que soit la vue (poursuite : facteur ; orbite : distances à pied et en vol).</summary>
        static string Zoom() => $"zoom={Get<float>(_boot, "_camZoom"):F3} pied={Get<float>(_boot, "_dist"):F3} vol={Get<float>(_boot, "_gDist"):F3} vue={_boot.View}";

        static IEnumerable Wait(int frames)
        {
            for (int i = 0; i < frames; i++) yield return null;
        }

        /// <summary>Clic sur la touche du clavier à l'écran qui porte ce libellé (souris).</summary>
        static IEnumerable ClickKey(string label)
        {
            var rt = FindKey(label);
            if (rt == null)
            {
                Check("touche « " + label + " » trouvée", false);
                yield break;
            }
            var p = ScreenCenter(rt);
            MouseAt(p);
            yield return null;
            MouseAt(p, true);
            yield return null;
            MouseAt(p);
            yield return null;
            yield return null;
        }

        static RectTransform FindKey(string label)
        {
            foreach (var t in UnityEngine.Object.FindObjectsByType<TextMeshProUGUI>())
            {
                if (t.text != label || t.transform.parent == null || !t.transform.parent.name.StartsWith("Touche ")) continue;
                if (!t.isActiveAndEnabled) continue;
                return (RectTransform)t.transform.parent;
            }
            return null;
        }

        static string KeyLabel(int row, int col)
        {
            var go = GameObject.Find("Touche " + row + "." + col);
            if (go == null) return null;
            var t = go.GetComponentInChildren<TextMeshProUGUI>(true);
            return t != null ? t.text : null;
        }

        // ------------------------------------------------------------------ réflexion (membres privés du jeu)

        static T Get<T>(object o, string name)
        {
            var f = o.GetType().GetField(name, Priv);
            if (f == null) throw new MissingFieldException(o.GetType().Name, name);
            return (T)f.GetValue(o);
        }

        static Transform MenuRoot() => Get<RectTransform>(_menu, "_panel");

        static string Text(TMP_InputField f) => f == null ? "<nul>" : "« " + f.text + " »";

        static bool AnyTextContains(Transform root, string fragment)
        {
            foreach (var t in root.GetComponentsInChildren<TextMeshProUGUI>(false))
                if (t.text != null && t.text.Contains(fragment)) return true;
            return false;
        }

        // ------------------------------------------------------------------ scénario

        static IEnumerator Script()
        {
            // 1. Lecture : la scène démarre, les périphériques virtuels sont ajoutés.
            EditorApplication.isPlaying = true;
            while (!EditorApplication.isPlaying) yield return null;
            foreach (var _ in Wait(120)) yield return null;
            _boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            Check("scène de jeu lancée (lecture, graphismes)", _boot != null && _boot.Hud != null && _boot.Cam != null);
            if (_boot == null) yield break;
            _hud = _boot.Hud;
            _kb = InputSystem.AddDevice<Keyboard>("V33K2 clavier virtuel");
            _mouse = InputSystem.AddDevice<Mouse>("V33K2 souris virtuelle");
            _pad = InputSystem.AddDevice<Gamepad>("V33K2 manette virtuelle");
            V33InputProbe.Hook();
            V33InputProbe.Extra = () => $"menu={_hud.MenuOpen} texte={(_pilotName != null ? _pilotName.text : "-")}";
            foreach (var _ in Wait(6)) yield return null;
            Check("périphériques virtuels actifs (clavier, souris, manette)",
                  Keyboard.current == _kb && Mouse.current == _mouse && Gamepad.current == _pad,
                  $"clavier={Keyboard.current?.displayName} souris={Mouse.current?.displayName} manette={Gamepad.current?.displayName}");
            _hud.CloseOverlays();
            foreach (var _ in Wait(20)) yield return null;

            // 2. Clavier à l'écran à la manette : champ du nom.
            _hud.OpenMenu(MainMenu.Tab.Settings);
            foreach (var _ in Wait(20)) yield return null;
            _menu = Get<MainMenu>(_hud, "_menu");
            _menu.SetTab(MainMenu.Tab.Settings);
            foreach (var _ in Wait(10)) yield return null;
            _pilotName = Get<TMP_InputField>(_menu, "_pilotName");
            _secret = Get<TMP_InputField>(_menu, "_secretField");
            _secretStatus = Get<TextMeshProUGUI>(_menu, "_secretStatus");
            Check("champs du nom et du code secret présents", _pilotName != null && _secret != null);

            foreach (var _ in TapPad(GamepadButton.South)) yield return null;
            Check("A (manette) : dernier périphérique = manette", Loc.PadMode);
            UiKit.KeyboardNav = true;
            UiKit.Events.SetSelectedGameObject(_pilotName.gameObject);
            foreach (var _ in Wait(3)) yield return null;
            foreach (var _ in TapPad(GamepadButton.South)) yield return null;
            foreach (var _ in Wait(6)) yield return null;
            Log($"diagnostic : sélection={UiKit.Events.currentSelectedGameObject?.name} module={UiKit.Events.currentInputModule?.GetType().Name} champ actif={_pilotName.isActiveAndEnabled} interactif={_pilotName.interactable} focus={_pilotName.isFocused}");
            Check("A sur le champ du nom : saisie active", _pilotName.isFocused);
            Check("clavier à l'écran ouvert (saisie + manette)", VirtualKeyboard.Open && GameObject.Find("Touche 1.0") != null);
            Shot("01_clavier_manette_ouvert");

            V33InputProbe.Recording = true;
            V33InputProbe.Lines.Clear();
            // Effacer le nom (B) : 6 caractères.
            for (int i = 0; i < 8; i++) foreach (var _ in TapPad(GamepadButton.East)) yield return null;
            Check("B : efface le texte (sans fermer le menu)", _pilotName.text == "" && _menu != null && _hud != null,
                  Text(_pilotName));

            // X : majuscules (la touche L s'affiche en majuscule), puis « Lea » : L (X), e, a.
            foreach (var _ in TapPad(GamepadButton.West)) yield return null;
            Check("X : majuscules (touche « L » affichée en majuscule)", KeyLabel(2, 8) == "L", KeyLabel(2, 8));
            foreach (var _ in TapPad(GamepadButton.DpadDown)) yield return null;
            for (int i = 0; i < 8; i++) foreach (var _ in TapPad(GamepadButton.DpadRight)) yield return null;
            foreach (var _ in TapPad(GamepadButton.South)) yield return null;
            Check("croix et A : tape « L » (curseur sur la touche L)", _pilotName.text == "L", Text(_pilotName));
            foreach (var _ in TapPad(GamepadButton.West)) yield return null;
            Check("X : minuscules", KeyLabel(2, 8) == "l", KeyLabel(2, 8));
            foreach (var _ in TapPad(GamepadButton.DpadUp)) yield return null;
            for (int i = 0; i < 6; i++) foreach (var _ in TapPad(GamepadButton.DpadLeft)) yield return null;
            foreach (var _ in TapPad(GamepadButton.South)) yield return null;
            foreach (var _ in TapPad(GamepadButton.DpadLeft)) yield return null;
            foreach (var _ in TapPad(GamepadButton.DpadLeft)) yield return null;
            foreach (var _ in TapPad(GamepadButton.South)) yield return null;
            Check("croix et A : « Le a » → « Lea »", _pilotName.text == "Lea", Text(_pilotName));

            // Souris : clic sur la touche k (le clavier reste ouvert, le champ garde le focus).
            foreach (var _ in ClickKey("k")) yield return null;
            Check("clic souris sur une touche : tapée", _pilotName.text == "Leak", Text(_pilotName));
            Check("clic sur le clavier : le champ garde le focus", _pilotName.isFocused && VirtualKeyboard.Open);
            Shot("02_clavier_souris_clic");

            // Start : valider (fin de saisie, clavier fermé).
            foreach (var _ in TapPad(GamepadButton.Start)) yield return null;
            foreach (var _ in Wait(4)) yield return null;
            Check("Start : valider (clavier fermé, champ rendu)", !VirtualKeyboard.Open && !_pilotName.isFocused, Text(_pilotName));
            Check("nom validé dans le profil", PlayerInventory.Shared.PilotName == "Leak", PlayerInventory.Shared.PilotName);
            Check("Start (valider) n'a pas fermé le menu", _hud.MenuOpen);


            // 3. Code secret : Annuler rétablit le texte d'origine ; « kim_possible » validé avec Start.
            UiKit.Events.SetSelectedGameObject(_secret.gameObject);
            foreach (var _ in Wait(3)) yield return null;
            foreach (var _ in TapPad(GamepadButton.South)) yield return null;
            foreach (var _ in Wait(5)) yield return null;
            Check("code secret : clavier ouvert", VirtualKeyboard.Open && _secret.isFocused);
            foreach (var _ in ClickKey("z")) yield return null;
            foreach (var _ in ClickKey("z")) yield return null;
            Check("code secret : « zz » tapé", _secret.text == "zz", Text(_secret));
            foreach (var _ in ClickKey("Annuler")) yield return null;
            foreach (var _ in Wait(4)) yield return null;
            Check("Annuler : texte d'origine rétabli, clavier fermé", _secret.text == "" && !VirtualKeyboard.Open, Text(_secret));
            // Le jeu ignore A 0,25 s après une fermeture par touche (A encore tenu ne rouvre pas le champ) : un joueur ne
            // rappuie pas si vite ; en lecture batch, 10 images durent moins de 0,25 s.
            foreach (var _ in WaitSeconds(0.4f)) yield return null;

            UiKit.Events.SetSelectedGameObject(_secret.gameObject);
            foreach (var _ in Wait(3)) yield return null;
            foreach (var _ in TapPad(GamepadButton.South)) yield return null;
            foreach (var _ in Wait(5)) yield return null;
            Check("code secret : clavier rouvert", VirtualKeyboard.Open);
            foreach (var c in "kim_possible")
            {
                string label = c == '_' ? "_" : c.ToString();
                foreach (var _ in ClickKey(label)) yield return null;
            }
            Check("code secret : « kim_possible » tapé", _secret.text == "kim_possible", Text(_secret));
            Shot("03_code_secret_clavier");
            foreach (var _ in TapPad(GamepadButton.Start)) yield return null;
            foreach (var _ in Wait(6)) yield return null;
            string status = _secretStatus != null ? _secretStatus.text : "";
            Check("Start : code accepté (personnage débloqué)", status == Loc.Get("SECRET_CODE_CHARACTER") && _secret.text == "", status);
            Shot("04_code_secret_accepte");
            Check("Start (valider le code) n'a pas fermé le menu", _hud.MenuOpen);
            foreach (var _ in WaitSeconds(0.4f)) yield return null;

            // 4. Clavier de la manette fermé par une touche du clavier (saisie au clavier réel).
            UiKit.Events.SetSelectedGameObject(_pilotName.gameObject);
            foreach (var _ in Wait(3)) yield return null;
            foreach (var _ in TapPad(GamepadButton.South)) yield return null;
            foreach (var _ in Wait(5)) yield return null;
            Check("nom : clavier rouvert à la manette", VirtualKeyboard.Open);
            foreach (var _ in TapKey(Key.LeftShift)) yield return null;
            foreach (var _ in Wait(3)) yield return null;
            Check("touche du clavier : clavier à l'écran fermé, champ gardé", !VirtualKeyboard.Open && _pilotName.isFocused && !Loc.PadMode);
            _pilotName.DeactivateInputField();
            foreach (var _ in Wait(3)) yield return null;

            // 5. Aide des commandes : clavier puis manette (libellés par périphérique).
            _menu.SetTab(MainMenu.Tab.Flight);
            foreach (var _ in Wait(12)) yield return null;
            Check("aide (clavier) : pavé 8 2 4 6 et touches", AnyTextContains(MenuRoot(), "pavé 8 2 4 6"));
            Check("aide (clavier) : aucun libellé manette", !AnyTextContains(MenuRoot(), "LT + RT"));
            Shot("05_aide_clavier");
            foreach (var _ in TapPad(GamepadButton.DpadDown)) yield return null;
            foreach (var _ in Wait(12)) yield return null;
            Check("aide (manette) : libellés manette", AnyTextContains(MenuRoot(), "LT + RT"));
            Check("aide (manette) : aucun pavé ni Alt", !AnyTextContains(MenuRoot(), "pavé 8 2 4 6") && !AnyTextContains(MenuRoot(), "Ctrl + molette"));
            Shot("06_aide_manette");
            _hud.CloseOverlays();
            foreach (var _ in Wait(10)) yield return null;

            // 6. Sur le sentier, à pied : pavé 4 et Alt + flèche tournent la caméra ; molette = zoom.
            Keys(Key.Numpad4);
            var q0 = _boot.Cam.transform.rotation;
            foreach (var _ in Wait(30)) yield return null;
            KeysRelease();
            foreach (var _ in Wait(3)) yield return null;
            float turn = Quaternion.Angle(q0, _boot.Cam.transform.rotation);
            Check("à pied : pavé 4 tourne la caméra", turn > 5f, turn.ToString("F1") + "°");

            Keys(Key.LeftAlt, Key.LeftArrow);
            foreach (var _ in Wait(2)) yield return null;
            var q1 = _boot.Cam.transform.rotation;
            foreach (var _ in Wait(30)) yield return null;
            KeysRelease();
            foreach (var _ in Wait(3)) yield return null;
            float turnAlt = Quaternion.Angle(q1, _boot.Cam.transform.rotation);
            Check("à pied : Alt + flèche gauche tourne la caméra", turnAlt > 5f, turnAlt.ToString("F1") + "°");

            string zoom0 = Zoom();
            MouseAt(new Vector2(800, 450));
            yield return null;
            MouseAt(new Vector2(800, 450), false, new Vector2(0, 1));
            yield return null;
            MouseAt(new Vector2(800, 450));
            foreach (var _ in Wait(3)) yield return null;
            string zoom1 = Zoom();
            Check("à pied : molette = zoom (caméra de la vue en cours)", zoom1 != zoom0, $"{zoom0} → {zoom1}");

            // v33-3 : vue orbitale à pied (réglage), un cran = ~10 % de distance (avant : 1 cm, invisible).
            int savedHikeView = GameSettings.ViewMode(false);
            GameSettings.SetViewMode(false, (int)ValleyBootstrap.ViewMode.Orbit);
            foreach (var _ in Wait(3)) yield return null;
            float orbit0 = Get<float>(_boot, "_dist");
            MouseAt(new Vector2(800, 450), false, new Vector2(0, 1));
            yield return null;
            MouseAt(new Vector2(800, 450));
            foreach (var _ in Wait(3)) yield return null;
            float orbit1 = Get<float>(_boot, "_dist");
            Check("à pied, vue orbitale : un cran de molette rapproche nettement (≥ 5 %)", orbit1 < orbit0 * 0.95f, $"{orbit0:F2} → {orbit1:F2} m");
            GameSettings.SetViewMode(false, savedHikeView);
            foreach (var _ in Wait(3)) yield return null;

            // 7. En vol : molette = frein S par paliers ; Alt = accélérateur ; Ctrl = zoom ; F et Y ; photo (Select + Start).
            _hud.CloseOverlays();
            _boot.StartFlightForBench(150f, 0f);
            foreach (var _ in Wait(150)) yield return null;
            Check("en vol (parapente)", _boot.CurrentMode.ToString() == "Glider", _boot.CurrentMode.ToString());

            int brake0 = GameSettings.BrakeCapPct;
            MouseAt(new Vector2(800, 450));
            yield return null;
            MouseAt(new Vector2(800, 450), false, new Vector2(0, 1));
            yield return null;
            MouseAt(new Vector2(800, 450));
            foreach (var _ in Wait(3)) yield return null;
            int brake1 = GameSettings.BrakeCapPct;
            Check("en vol : molette = plafond du frein S par paliers de 10 %", brake1 - brake0 == 10, $"{brake0} % → {brake1} %");
            Shot("07_vol_molette_frein");
            MouseAt(new Vector2(800, 450), false, new Vector2(0, -1));
            yield return null;
            MouseAt(new Vector2(800, 450));
            foreach (var _ in Wait(3)) yield return null;
            Check("en vol : molette vers le bas revient d'un cran", GameSettings.BrakeCapPct == brake0, GameSettings.BrakeCapPct + " %");

            int speed0 = GameSettings.SpeedbarCapPct;
            int brakeBeforeAlt = GameSettings.BrakeCapPct;
            // L'accélérateur est à 100 % par défaut (le plafond) : le premier cran se fait vers le bas (−10 %).
            Keys(Key.LeftAlt);
            yield return null;
            MouseAt(new Vector2(800, 450), false, new Vector2(0, speed0 >= 100 ? -1 : 1));
            yield return null;
            MouseAt(new Vector2(800, 450));
            foreach (var _ in Wait(3)) yield return null;
            KeysRelease();
            foreach (var _ in Wait(2)) yield return null;
            Check("Alt + molette : plafond de l'accélérateur (le frein ne change pas)",
                  Mathf.Abs(GameSettings.SpeedbarCapPct - speed0) == 10 && GameSettings.BrakeCapPct == brakeBeforeAlt,
                  $"accélérateur {speed0} % → {GameSettings.SpeedbarCapPct} %, frein {brakeBeforeAlt} %");
            // Remise à l'état d'origine.
            Keys(Key.LeftAlt);
            yield return null;
            MouseAt(new Vector2(800, 450), false, new Vector2(0, speed0 >= 100 ? 1 : -1));
            yield return null;
            MouseAt(new Vector2(800, 450));
            foreach (var _ in Wait(2)) yield return null;
            KeysRelease();
            foreach (var _ in Wait(2)) yield return null;

            string gZoom0 = Zoom();
            int brakeBeforeCtrl = GameSettings.BrakeCapPct;
            Keys(Key.LeftCtrl);
            yield return null;
            MouseAt(new Vector2(800, 450), false, new Vector2(0, 1));
            yield return null;
            MouseAt(new Vector2(800, 450));
            foreach (var _ in Wait(3)) yield return null;
            KeysRelease();
            foreach (var _ in Wait(2)) yield return null;
            string gZoom1 = Zoom();
            Check("Ctrl + molette : zoom caméra (le frein ne change pas)",
                  gZoom1 != gZoom0 && GameSettings.BrakeCapPct == brakeBeforeCtrl,
                  $"{gZoom0} → {gZoom1}, frein {brakeBeforeCtrl} % → {GameSettings.BrakeCapPct} %");

            var qf0 = _boot.Cam.transform.rotation;
            Keys(Key.Numpad6);
            foreach (var _ in Wait(30)) yield return null;
            KeysRelease();
            foreach (var _ in Wait(3)) yield return null;
            float flightTurn = Quaternion.Angle(qf0, _boot.Cam.transform.rotation);
            Check("en vol : pavé 6 tourne la caméra", flightTurn > 5f, flightTurn.ToString("F1") + "°");

            // Entrées lues (même lecteur que le jeu) : F recentre sans avance rapide ; Y = avance rapide ; Select + Start = photo.
            Keys(Key.F);
            InputSystem.Update();
            var rf = PlayInputReader.Read();
            Check("F : recentre, sans avance rapide", rf.RecentrePressed && !rf.FastEndPressed);
            KeysRelease();
            InputSystem.Update();
            Keys(Key.Y);
            InputSystem.Update();
            var ry = PlayInputReader.Read();
            Check("Y : avance rapide jusqu'à la fin, F non", ry.FastEndPressed && !ry.RecentrePressed);
            KeysRelease();
            InputSystem.Update();

            Pad(GamepadButton.Select, GamepadButton.Start);
            InputSystem.Update();
            var rp = PlayInputReader.Read();
            Check("Select + Start : appareil photo (sans menu)", rp.PhotoPressed && !rp.MenuPressed);
            PadRelease();
            InputSystem.Update();
            Pad(GamepadButton.Start);
            InputSystem.Update();
            var rs = PlayInputReader.Read();
            Check("Start seul : menu, pas la photo", rs.MenuPressed && !rs.PhotoPressed);
            PadRelease();
            InputSystem.Update();
            foreach (var _ in Wait(4)) yield return null;

            Shot("08_vol_fin");
            Check("essai terminé", true);
        }
    }
}
