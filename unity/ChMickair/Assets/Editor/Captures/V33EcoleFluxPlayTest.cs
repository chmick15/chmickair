using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.Glider;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Missions;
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
using UnityEngine.UI;

// Essai « en jeu » du lot V33-ECOLE-FLUX : la scène Vallée est lancée EN LECTURE, avec graphismes, et des périphériques
// virtuels (clavier, souris, manette) jouent :
//   A. échec d'une leçon → bandeau → fenêtre → Recommencer ×3 (L, clic, A) ; → Quitter (Échap, B, clic) ; bandeau + Échap ;
//      téléportation pendant le bandeau ; échec d'un niveau de stage et d'un défi (Recommencer, Quitter) ;
//   B. voile au sol : étaler (E) → plier (Espace) → ressortir (E) → gonfler et décoller (Haut) → posé → plier ;
//      après un échec (couché) ; avec la voile Rufus ; téléportation voile étalée (pas de voile fantôme) ;
//   C. textes : écrans de l'école, des leçons, des stages et des défis, en fr, en, es, à 1280 × 720 et 1920 × 1080 ;
//      chaque texte des panneaux est mesuré (débordement, coupure).
// Journal OK / ÉCHEC et captures : Captures/v33_ecole/. Lancement sans -quit (voir tools/unity_playtest.sh), verrou partagé.
namespace ChMickair.EditorTools
{
    public static class V33EcoleFluxPlayTest
    {
        const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Public;
        const float WatchdogS = 1500f;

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
        static HikeFlyGame _game;
        static MissionController _ms;
        static string _part = "";
        static readonly List<string> _overflow = new List<string>();

        // ------------------------------------------------------------------ lancement et boucle

        public static void Run()
        {
            _dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/v33_ecole"));
            Directory.CreateDirectory(_dir);
            _journal = new StreamWriter(Path.Combine(_dir, "journal.txt"), false) { AutoFlush = true };
            _savedEnabled = EditorSettings.enterPlayModeOptionsEnabled;
            _savedOptions = EditorSettings.enterPlayModeOptions;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            _savedLang = Loc.LangIndex;
            _savedEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            _savedBackground = InputSystem.settings.backgroundBehavior;
            _savedRunInBackground = Application.runInBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            Application.runInBackground = true;
            GameSettings.SetLanguage(0);
            Loc.ForceKeyLayout("azerty");
            var inv = new Inventory { Coins = 40, PilotName = "Anaïs" };
            var p = new MissionProgress(inv.Flags);
            p.GrantLicence("decollage", "2026-11-16");
            foreach (var d in LessonCatalog.All()) if (d.Index < 8) p.PassLesson(d.Id);
            PlayerInventory.UseForTests(inv);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            _watch = Stopwatch.StartNew();
            _co = Script();
            EditorApplication.update += Pump;
            Log("essai lancé (V33-ECOLE-FLUX)");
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
                Check("exception pendant l'essai (" + _part + ")", false, e.ToString());
                Finish(1);
            }
        }

        static void Finish(int code)
        {
            EditorApplication.update -= Pump;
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
            UnityEngine.Debug.Log("[Ch'Mickair] [v33-ecole] " + msg);
            _journal?.WriteLine(DateTime.Now.ToString("HH:mm:ss") + "  " + msg);
        }

        static void Check(string name, bool ok, string detail = null)
        {
            if (ok) _ok++; else _fail++;
            Log((ok ? "OK    " : "ÉCHEC ") + name + (string.IsNullOrEmpty(detail) ? "" : "  [" + detail + "]"));
        }

        static string LangCode => Loc.Code;

        static void Shot(string name, int w = 1600, int h = 900)
        {
            UiKit.FocusFrame.SyncAll();
            var tex = HudCapture.Frame(_boot.Cam, w, h);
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

        static void MouseAt(Vector2 pos, bool left = false)
        {
            var s = new MouseState { position = pos };
            if (left) s = s.WithButton(MouseButton.Left);
            InputSystem.QueueStateEvent(_mouse, s);
        }

        static IEnumerable TapPad(GamepadButton b)
        {
            Pad(b);
            yield return null;
            yield return null;
            PadRelease();
            yield return null;
            yield return null;
        }

        static IEnumerable TapKey(Key k)
        {
            Keys(k);
            yield return null;
            yield return null;
            KeysRelease();
            yield return null;
            yield return null;
        }

        /// <summary>Espace maintenu (pliage rapide) jusqu'au retour à pied, au plus `s` secondes.</summary>
        static IEnumerable FoldHeld(float s)
        {
            var w = Stopwatch.StartNew();
            while (_boot.CurrentMode != ValleyBootstrap.PlayMode.Hike && w.Elapsed.TotalSeconds < s)
            {
                Keys(Key.Space);
                yield return null;
            }
            KeysRelease();
            yield return null;
            yield return null;
        }

        static void OnFoot(string poi) => _boot.PlaceForLesson(PoiOf(poi), WingStart.Packed);

        /// <summary>Lieu par identifiant ; « pente_ecole » est la pente-école de l'école (lieu calculé, LessonCatalog.SiteOf).</summary>
        static Poi PoiOf(string id) => id == LessonCatalog.SoftSiteId ? LessonCatalog.SiteOf(School_Find("pil_droit"), _boot.Region) : _boot.Region.Poi(id);

        static IEnumerable HoldKey(Key k, float s)
        {
            var w = Stopwatch.StartNew();
            while (w.Elapsed.TotalSeconds < s)
            {
                Keys(k);
                yield return null;
            }
            KeysRelease();
            yield return null;
        }

        static IEnumerable Click(RectTransform rt)
        {
            var c = rt.TransformPoint(rt.rect.center);
            var p = RectTransformUtility.WorldToScreenPoint(null, c);
            var ped = new UnityEngine.EventSystems.PointerEventData(UiKit.Events) { position = p };
            var hits = new List<UnityEngine.EventSystems.RaycastResult>();
            UiKit.Events.RaycastAll(ped, hits);
            Log($"clic sur {rt.name} à {p} (écran {UnityEngine.Screen.width}×{UnityEngine.Screen.height}) : premier objet touché = {(hits.Count > 0 ? TPath(hits[0].gameObject.transform) : "aucun")}");
            MouseAt(p);
            yield return null;
            MouseAt(p, true);
            yield return null;
            yield return null;
            MouseAt(p);
            yield return null;
            yield return null;
        }

        static IEnumerable WaitSeconds(float s)
        {
            var w = Stopwatch.StartNew();
            while (w.Elapsed.TotalSeconds < s) yield return null;
        }

        static IEnumerable Wait(int frames)
        {
            for (int i = 0; i < frames; i++) yield return null;
        }

        /// <summary>Attend une condition (au plus `s` secondes réelles).</summary>
        static IEnumerable Until(Func<bool> cond, float s)
        {
            var w = Stopwatch.StartNew();
            while (!cond() && w.Elapsed.TotalSeconds < s) yield return null;
        }

        // ------------------------------------------------------------------ état du jeu (réflexion pour les membres privés)

        static T Get<T>(object o, string name)
        {
            var t = o.GetType();
            while (t != null)
            {
                var f = t.GetField(name, Priv);
                if (f != null) return (T)f.GetValue(o);
                var p = t.GetProperty(name, Priv);
                if (p != null) return (T)p.GetValue(o);
                t = t.BaseType;
            }
            throw new MissingFieldException(o.GetType().Name, name);
        }

        static HikeFlySchool School => Get<HikeFlySchool>(_game, "_school");
        static bool WindowOpen => _game.Modal;
        static bool FailWindow => _game.Modal && School.ShowingFailure;
        static bool BannerShown
        {
            get
            {
                var hud = Get<MissionHud>(_ms, "_hud");
                var r = Get<RectTransform>(hud, "_result");
                return r != null && r.gameObject.activeInHierarchy;
            }
        }
        static bool WeatherForced => Get<bool>(_boot, "_weatherForced");
        static int WingViews => UnityEngine.Object.FindObjectsByType<ParagliderView>().Length;
        static int MarkerRoots
        {
            get
            {
                int n = 0;
                foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                    if (go.name == "LeconReperes" || go.name == "MissionBalises") n++;
                return n;
            }
        }
        static string State => $"mode={_boot.CurrentMode} état={_boot.Parapente?.CurrentState} voile={_boot.Parapente?.Stowage} " +
                               $"tâche={(_ms.Task == null ? "-" : _ms.Task.Status.ToString())} leçon={_ms.Lesson?.Id ?? "-"} niveau={_ms.Exercise?.Id ?? "-"} " +
                               $"défi={_ms.Mission?.Id ?? "-"} fenêtre={WindowOpen} échec={(_game.Modal && School.ShowingFailure)} bandeau={BannerShown} " +
                               $"mémoire={_ms.RetryKind} météo={(WeatherForced ? "imposée" : "libre")} voiles={WingViews} repères={MarkerRoots} énergie={_boot.Walker.Energy:F2}";

        static Button FindButton(string label)
        {
            var panel = School.Panel;
            foreach (var b in panel.GetComponentsInChildren<Button>(false))
            {
                var t = b.GetComponentInChildren<TextMeshProUGUI>();
                if (t != null && t.text == label) return b;
            }
            return null;
        }

        static void Crash()
        {
            var m = typeof(Paraglider).GetMethod("Crash", BindingFlags.Instance | BindingFlags.NonPublic);
            m.Invoke(_boot.Parapente, new object[] { "EVENT_CRASH" });
        }

        /// <summary>Échec réel d'un essai : le parapente s'écrase (même chemin que la simulation), puis la fenêtre est attendue.</summary>
        static IEnumerable FailAndWaitWindow(string what)
        {
            foreach (var _ in Wait(30)) yield return null;
            Crash();
            foreach (var _ in Until(() => _ms.Finished, 5f)) yield return null;
            Check(what + " : essai raté (écrasé)", _ms.Finished && _ms.Task.Status == TaskStatus.Failed, State);
            foreach (var _ in Until(() => FailWindow, 12f)) yield return null;
            foreach (var _ in Wait(6)) yield return null;   // mise en page de la fenêtre, HUD de l'image suivante
            Check(what + " : fenêtre Recommencer / Quitter ouverte", FailWindow, State);
            Check(what + " : bandeau retiré quand la fenêtre s'ouvre (pas de superposition)", !BannerShown);
            Check(what + " : boutons Recommencer et Quitter présents",
                  FindButton(Loc.Get("V33E_BTN_RETRY")) != null && FindButton(Loc.Get("V33E_BTN_QUIT")) != null);
            var sel = UiKit.Events != null ? UiKit.Events.currentSelectedGameObject : null;
            Check(what + " : focus clavier / manette sur Recommencer",
                  sel != null && sel.GetComponentInChildren<TextMeshProUGUI>() != null && sel.GetComponentInChildren<TextMeshProUGUI>().text == Loc.Get("V33E_BTN_RETRY"),
                  sel != null ? sel.name : "aucun");
        }

        static void CheckQuitState(string how)
        {
            Check("Quitter (" + how + ") : fenêtre fermée, essai fermé, plus de bandeau",
                  !WindowOpen && _ms.Task == null && !BannerShown && _ms.RetryKind == AttemptKind.None && !WeatherForced, State);
        }

        // ------------------------------------------------------------------ mesure des textes

        /// <summary>Textes visibles sous `root` : coupés (isTextOverflowing), plus larges ou plus hauts que leur cadre, ou qui
        /// sortent de leur bouton. Ajoute les défauts à _overflow ; renvoie leur nombre.</summary>
        static int MeasureTexts(Transform root, string screen)
        {
            if (root == null || !root.gameObject.activeInHierarchy) return 0;
            int n = 0;
            foreach (var t in root.GetComponentsInChildren<TextMeshProUGUI>(false))
            {
                if (!t.isActiveAndEnabled || string.IsNullOrEmpty(t.text) || t.color.a < 0.05f) continue;
                t.ForceMeshUpdate();
                var r = t.rectTransform.rect;
                string why = null;
                if (t.isTextOverflowing) why = "coupé";
                else if (t.overflowMode == TextOverflowModes.Overflow)
                {
                    var b = t.textBounds;
                    if (t.textWrappingMode == TextWrappingModes.NoWrap && b.size.x > r.width + 2f) why = $"déborde en largeur ({b.size.x:F0} > {r.width:F0})";
                    else if (b.size.y > r.height + 3f && r.height > 0f) why = $"déborde en hauteur ({b.size.y:F0} > {r.height:F0})";
                }
                if (why == null)
                {
                    var btn = t.GetComponentInParent<Button>();
                    if (btn != null && btn.transform != t.transform)
                    {
                        var br = (RectTransform)btn.transform;
                        var tb = t.textBounds;
                        var min = br.InverseTransformPoint(t.rectTransform.TransformPoint(tb.min));
                        var max = br.InverseTransformPoint(t.rectTransform.TransformPoint(tb.max));
                        var rr = br.rect;
                        if (min.x < rr.xMin - 1f || max.x > rr.xMax + 1f || min.y < rr.yMin - 2f || max.y > rr.yMax + 2f) why = "sort de son bouton";
                    }
                }
                if (why == null) continue;
                n++;
                string txt = t.text.Replace("\n", " ⏎ ");
                if (txt.Length > 70) txt = txt.Substring(0, 70) + "…";
                _overflow.Add($"{screen} [{LangCode}] {TPath(t.transform)} : {why} « {txt} »");
            }
            return n;
        }

        static string TPath(Transform t)
        {
            var s = t.name;
            for (int i = 0; i < 3 && t.parent != null; i++)
            {
                t = t.parent;
                s = t.name + "/" + s;
            }
            return s;
        }

        /// <summary>Capture de l'écran courant aux deux tailles, avec la mesure des textes à la taille de la capture.</summary>
        static void Screen2(string name, params Func<Transform>[] roots)
        {
            foreach (var size in new[] { new Vector2Int(1280, 720), new Vector2Int(1920, 1080) })
            {
                int bad = 0;
                HudCapture.AfterLayout = () => { foreach (var r in roots) bad += MeasureTexts(r(), name + " " + size.x); };
                Shot($"{LangCode}_{size.x}_{name}", size.x, size.y);
                HudCapture.AfterLayout = null;
                Check($"textes dans leurs cadres : {name} ({LangCode}, {size.x} × {size.y})", bad == 0, bad == 0 ? null : bad + " texte(s), voir la fin du journal");
            }
        }

        static Transform SchoolRoot() => School.Panel;
        static Transform MissionRoot() => Get<MissionHud>(_ms, "_hud").Canvas;
        static Transform PromptRoot() => Get<TextMeshProUGUI>(_hud, "_prompt").transform;
        static Transform InviteRoot() => Get<object>(_hud, "_wingInvite") is object gi ? Get<RectTransform>(gi, "_root") : null;

        /// <summary>Invite de la voile au sol visible à l'écran (pastilles actives).</summary>
        static bool InviteShown()
        {
            var r = InviteRoot();
            if (r == null || !r.gameObject.activeInHierarchy) return false;
            foreach (Transform c in r) if (c.gameObject.activeSelf) return true;
            return false;
        }
        static Transform HelpRoot() => Get<TextMeshProUGUI>(_hud, "_help").transform;

        // ------------------------------------------------------------------ scénario

        static IEnumerator Script()
        {
            EditorApplication.isPlaying = true;
            while (!EditorApplication.isPlaying) yield return null;
            foreach (var _ in Wait(120)) yield return null;
            _boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            Check("scène de jeu lancée (lecture, graphismes)", _boot != null && _boot.Hud != null && _boot.Cam != null);
            if (_boot == null) yield break;
            _hud = _boot.Hud;
            _ms = _boot.Missions;
            _game = _boot.Extension as HikeFlyGame;
            Check("extension Hike & Fly présente", _game != null);
            if (_game == null) yield break;
            _kb = InputSystem.AddDevice<Keyboard>("V33E clavier virtuel");
            _mouse = InputSystem.AddDevice<Mouse>("V33E souris virtuelle");
            _pad = InputSystem.AddDevice<Gamepad>("V33E manette virtuelle");
            foreach (var _ in Wait(6)) yield return null;
            _hud.CloseOverlays();
            foreach (var _ in Wait(20)) yield return null;

            foreach (var _ in PartA()) yield return null;
            foreach (var _ in PartB()) yield return null;
            foreach (var _ in PartC()) yield return null;

            Log("---- textes hors cadre (" + _overflow.Count + ")");
            foreach (var l in _overflow) Log("    " + l);
            Check("essai terminé", true);
        }

        // ---- A. échec → Recommencer / Quitter

        static IEnumerable PartA()
        {
            _part = "A";
            Log("---- A. échec d'une leçon, d'un niveau de stage, d'un défi");
            var lesson = School_Find("pil_approche_u");   // arrivée en vol à 70 m au-dessus de l'atterrissage
            _boot.Walker.Energy = 0.9;
            _ms.StartLesson(lesson);
            foreach (var _ in Wait(30)) yield return null;
            Check("leçon lancée (en vol, voile en l'air)", _ms.Lesson?.Id == lesson.Id && _boot.CurrentMode == ValleyBootstrap.PlayMode.Glider, State);
            double startEnergy = _boot.Walker.Energy;
            int markers0 = MarkerRoots;

            // Bandeau visible, puis fenêtre.
            foreach (var _ in Wait(30)) yield return null;
            Crash();
            foreach (var _ in Until(() => _ms.Finished, 5f)) yield return null;
            foreach (var _ in Wait(10)) yield return null;
            Check("échec (écrasé) : bandeau d'échec affiché", BannerShown, State);
            Shot("A01_bandeau_echec_lecon");
            foreach (var _ in Until(() => FailWindow, 12f)) yield return null;
            foreach (var _ in Wait(6)) yield return null;
            Check("fenêtre d'échec ouverte après le délai de lecture", FailWindow, State);
            Check("bandeau retiré sous la fenêtre", !BannerShown);
            Shot("A02_fenetre_echec_lecon");

            // Recommencer ×3 : L (clavier), clic (souris), A (manette, focus sur Recommencer), puis LS (manette).
            string[] how = { "L", "clic", "A (manette)", "LS (manette)" };
            for (int i = 0; i < how.Length; i++)
            {
                if (i > 0) foreach (var _ in FailAndWaitWindow("essai " + (i + 1))) yield return null;
                _boot.Walker.Energy = 0.2;   // fatigue pendant l'essai : Recommencer rend l'énergie du départ
                if (how[i] == "L") foreach (var _ in TapKey(Key.L)) yield return null;
                else if (how[i] == "clic")
                {
                    var b = FindButton(Loc.Get("V33E_BTN_RETRY"));
                    if (b != null) foreach (var _ in Click((RectTransform)b.transform)) yield return null;
                }
                else if (how[i] == "A (manette)") foreach (var _ in TapPad(GamepadButton.South)) yield return null;
                else foreach (var _ in TapPad(GamepadButton.LeftStick)) yield return null;
                foreach (var _ in Wait(40)) yield return null;
                Check($"Recommencer ({how[i]}) : leçon repartie au départ, propre",
                      !WindowOpen && _ms.Lesson?.Id == lesson.Id && _ms.Task != null && _ms.Task.Status == TaskStatus.Running && !BannerShown
                      && _boot.CurrentMode == ValleyBootstrap.PlayMode.Glider && _boot.Parapente.CurrentState == Paraglider.State.Flying && WeatherForced, State);
                Check($"Recommencer ({how[i]}) : énergie du premier départ rendue", Math.Abs(_boot.Walker.Energy - startEnergy) < 0.02, $"{_boot.Walker.Energy:F2} / {startEnergy:F2}");
                Check($"Recommencer ({how[i]}) : pas de doublon (une voile, un jeu de repères)", WingViews == 1 && MarkerRoots == markers0, State);
            }
            Shot("A03_apres_4_recommencer");

            // Quitter : Échap, B, clic.
            foreach (var q in new[] { "Échap", "B (manette)", "clic sur Quitter" })
            {
                if (_ms.Lesson == null) _ms.StartLesson(lesson);
                foreach (var _ in FailAndWaitWindow("Quitter " + q)) yield return null;
                if (q == "Échap") foreach (var _ in TapKey(Key.Escape)) yield return null;
                else if (q == "B (manette)") foreach (var _ in TapPad(GamepadButton.East)) yield return null;
                else
                {
                    var b = FindButton(Loc.Get("V33E_BTN_QUIT"));
                    Check("bouton Quitter trouvé", b != null);
                    if (b != null) foreach (var _ in Click((RectTransform)b.transform)) yield return null;
                }
                foreach (var _ in Wait(20)) yield return null;
                CheckQuitState(q);
                Check("Quitter (" + q + ") : le menu Échap ne s'est pas ouvert", !_hud.MenuOpen);
                foreach (var _ in WaitSeconds(ResultBanner.AutoHideS > 4f ? 4f : 1f)) yield return null;
                Check("Quitter (" + q + ") : rien ne se rouvre ensuite", !WindowOpen && !BannerShown, State);
                _ms.Stop(null);
            }
            Shot("A04_apres_quitter");

            // Échap sur le bandeau : il disparaît, la fenêtre s'ouvre tout de suite ; le menu ne s'ouvre pas.
            _ms.StartLesson(lesson);
            foreach (var _ in Wait(40)) yield return null;
            Crash();
            foreach (var _ in Until(() => BannerShown, 3f)) yield return null;
            Check("bandeau à l'écran avant Échap", BannerShown, State);
            foreach (var _ in TapKey(Key.Escape)) yield return null;
            foreach (var _ in Wait(6)) yield return null;
            Check("Échap sur le bandeau : bandeau retiré, menu non ouvert", !BannerShown && !_hud.MenuOpen, State);
            foreach (var _ in Until(() => FailWindow, 2f)) yield return null;
            Check("Échap sur le bandeau : fenêtre de choix ouverte sans attendre", FailWindow, State);
            foreach (var _ in TapKey(Key.Escape)) yield return null;
            foreach (var _ in Wait(10)) yield return null;
            CheckQuitState("Échap ×2");

            // Bandeau expiré sans fenêtre possible (menu ouvert) : il ne reste pas ; la fenêtre vient après le menu.
            _ms.StartLesson(lesson);
            foreach (var _ in Wait(40)) yield return null;
            Crash();
            foreach (var _ in Wait(4)) yield return null;
            _hud.OpenMenu(MainMenu.Tab.Missions);
            foreach (var _ in WaitSeconds(ResultBanner.AutoHideS + 1f)) yield return null;
            _hud.CloseOverlays();
            foreach (var _ in Wait(10)) yield return null;
            Check("bandeau expiré (délai) : plus à l'écran après le menu", !BannerShown, State);
            foreach (var _ in Until(() => FailWindow, 3f)) yield return null;
            Check("la fenêtre de choix vient après le menu", FailWindow, State);
            foreach (var _ in TapPad(GamepadButton.East)) yield return null;
            foreach (var _ in Wait(10)) yield return null;
            CheckQuitState("B après le menu");

            // Téléportation pendant le bandeau : bandeau et fenêtre oubliés.
            _ms.StartLesson(lesson);
            foreach (var _ in Wait(40)) yield return null;
            Crash();
            foreach (var _ in Until(() => BannerShown, 3f)) yield return null;
            OnFoot("pente_ecole");   // départ ailleurs (le menu « Aller à… » est refusé en vol)
            foreach (var _ in WaitSeconds(4f)) yield return null;
            Check("téléportation pendant le bandeau : ni bandeau, ni fenêtre, essai fermé",
                  !BannerShown && !WindowOpen && _ms.Task == null && _ms.RetryKind == AttemptKind.None, State);

            // Nouvelle leçon pendant le bandeau : remplacé, propre.
            _ms.StartLesson(lesson);
            foreach (var _ in Wait(40)) yield return null;
            Crash();
            foreach (var _ in Until(() => BannerShown, 3f)) yield return null;
            var other = School_Find("pil_approche_s");
            _ms.StartLesson(other);
            foreach (var _ in WaitSeconds(4f)) yield return null;
            Check("nouvelle leçon pendant le bandeau : bandeau retiré, pas de fenêtre de l'ancienne",
                  !BannerShown && !WindowOpen && _ms.Lesson?.Id == other.Id && _ms.Task.Status == TaskStatus.Running, State);
            _ms.Stop(null);

            // Niveau de stage raté : fenêtre « Niveau raté », Recommencer (A), puis Quitter (B).
            var stage = StageCatalog.All().Find(e => e.Start == LessonStart.Air);
            _ms.StartExercise(stage);
            foreach (var _ in Wait(30)) yield return null;
            Check("niveau de stage lancé (" + stage.Id + ")", _ms.Exercise == stage, State);
            foreach (var _ in FailAndWaitWindow("niveau de stage")) yield return null;
            Shot("A05_fenetre_echec_stage");
            foreach (var _ in TapPad(GamepadButton.South)) yield return null;
            foreach (var _ in Wait(40)) yield return null;
            Check("stage : Recommencer (A) → niveau reparti", !WindowOpen && _ms.Exercise == stage && _ms.Task.Status == TaskStatus.Running && !BannerShown, State);
            foreach (var _ in FailAndWaitWindow("niveau de stage (2)")) yield return null;
            foreach (var _ in TapPad(GamepadButton.East)) yield return null;
            foreach (var _ in Wait(10)) yield return null;
            CheckQuitState("stage, B");

            // Défi raté : fenêtre « Défi raté », Recommencer (L : écran de chargement, départ à pied), puis Quitter (Échap).
            var mission = MissionCatalog.All().Find(m => m.Kind == MissionKind.Distance);
            OnFoot("pente_ecole");
            foreach (var _ in Wait(10)) yield return null;
            _ms.StartMission(mission);
            foreach (var _ in Wait(30)) yield return null;
            _boot.StartFlightForBench(40f, 0f);
            foreach (var _ in Wait(30)) yield return null;
            Check("défi lancé (" + mission.Id + "), en vol", _ms.Mission?.Id == mission.Id && _boot.CurrentMode == ValleyBootstrap.PlayMode.Glider, State);
            foreach (var _ in FailAndWaitWindow("défi")) yield return null;
            Shot("A06_fenetre_echec_defi");
            foreach (var _ in TapKey(Key.L)) yield return null;
            foreach (var _ in Until(() => _ms.Mission?.Id == mission.Id && _ms.Task != null && _ms.Task.Status == TaskStatus.Running, 15f)) yield return null;
            foreach (var _ in Wait(20)) yield return null;
            Check("défi : Recommencer (L) → écran de chargement puis départ à pied au décollage",
                  !WindowOpen && _ms.Mission?.Id == mission.Id && _ms.Task.Status == TaskStatus.Running && _boot.CurrentMode == ValleyBootstrap.PlayMode.Hike && !BannerShown, State);
            _boot.StartFlightForBench(40f, 0f);
            foreach (var _ in FailAndWaitWindow("défi (2)")) yield return null;
            foreach (var _ in TapKey(Key.Escape)) yield return null;
            foreach (var _ in Wait(10)) yield return null;
            CheckQuitState("défi, Échap");

            // Abandon (voile pliée pendant l'essai) : message, et L recommence.
            _ms.StartLesson(School_Find("pil_droit"));
            foreach (var _ in Wait(60)) yield return null;
            Check("leçon au sol lancée, voile étalée", _boot.Parapente.Stowage == Paraglider.WingStowage.Spread && _ms.Lesson != null, State);
            foreach (var _ in FoldHeld(25f)) yield return null;
            Check("voile pliée pendant la leçon : essai interrompu, à pied", _ms.Task == null && _boot.CurrentMode == ValleyBootstrap.PlayMode.Hike && !BannerShown, State);
            Check("voile pliée : L reste possible (mémoire)", _ms.RetryKind == AttemptKind.Lesson && _ms.CanRetryNow, State);
            foreach (var _ in TapKey(Key.L)) yield return null;
            foreach (var _ in Wait(40)) yield return null;
            Check("L après l'abandon : la leçon repart, voile étalée", _ms.Lesson != null && _ms.Lesson.Id == "pil_droit" && _boot.Parapente.Stowage == Paraglider.WingStowage.Spread && WingViews == 1, State);
            _ms.Stop(null);
            _ms.QuitAttempt();
        }

        static LessonDef School_Find(string id) => ChMickair.Sim.School.Find(id, LessonCatalog.All());

        // ---- B. voile au sol

        static IEnumerable PartB()
        {
            _part = "B";
            Log("---- B. ranger / remettre la voile");
            var site = PoiOf("pente_ecole");
            _boot.SetWeatherOverride(LessonCatalog.GroundPreset, 11f);   // vent de la pente-école (gonflage possible)
            _boot.PlaceForLesson(site, WingStart.Packed);
            foreach (var _ in Wait(30)) yield return null;
            string prompt = _boot.PromptText();
            Check("à pied à la pente-école : invite « E : étaler la voile »", prompt.Contains(Loc.Get("PROMPT_LAUNCH")) || prompt.Contains(Loc.Get("PROMPT_LAUNCH_FREE")), prompt);
            Screen2("B01_invite_etaler", PromptRoot);
            foreach (var _ in TapKey(Key.E)) yield return null;
            foreach (var _ in Until(() => _boot.Parapente.Stowage == Paraglider.WingStowage.Spread, 15f)) yield return null;
            foreach (var _ in Wait(20)) yield return null;
            Check("E : voile étalée, une seule voile", _boot.Parapente.Stowage == Paraglider.WingStowage.Spread && _boot.CurrentMode == ValleyBootstrap.PlayMode.Glider && WingViews == 1, State);
            string ready = _boot.WingGroundPromptText();
            Check("voile étalée : invite « Haut : gonfler et décoller · Espace : plier »", ready == Loc.Get("V33E_PROMPT_READY") && ready.Contains("Espace"), ready);
            Check("voile étalée : l'invite est à l'écran (pastilles)", InviteShown());
            Screen2("B02_voile_etalee", InviteRoot);
            foreach (var _ in TapKey(Key.Space)) yield return null;
            foreach (var _ in Wait(5)) yield return null;
            string folding = _boot.WingGroundPromptText();
            Check("Espace : pliage en cours, invite « Espace maintenu : plus vite »", _boot.Parapente.Stowage == Paraglider.WingStowage.Folding && folding == Loc.Get("V33E_PROMPT_FOLDING"), folding + " · " + State);
            Screen2("B02b_pliage_en_cours", InviteRoot);
            foreach (var _ in FoldHeld(25f)) yield return null;
            foreach (var _ in Wait(10)) yield return null;
            Check("Espace (maintenu) : voile pliée et rangée, retour à pied, aucune voile au sol",
                  _boot.CurrentMode == ValleyBootstrap.PlayMode.Hike && _boot.Parapente.Stowage == Paraglider.WingStowage.Packed && WingViews == 0, State);
            foreach (var _ in TapKey(Key.I)) yield return null;
            foreach (var _ in Wait(10)) yield return null;
            Check("I : ouvre le sac (ne plie ni ne sort la voile)", WindowOpen && _boot.Parapente.Stowage == Paraglider.WingStowage.Packed, State);
            foreach (var _ in TapKey(Key.I)) yield return null;
            foreach (var _ in Wait(10)) yield return null;
            Check("I : referme le sac", !WindowOpen);

            // Ressortir (E), puis gonfler et décoller (Haut tenu) dans la leçon « Décollage » (voile face au vent de la pente).
            foreach (var _ in TapKey(Key.E)) yield return null;
            foreach (var _ in Until(() => _boot.Parapente.Stowage == Paraglider.WingStowage.Spreading, 3f)) yield return null;
            string spreading = _boot.WingGroundPromptText();
            Check("étalage en cours : invite « Étalage de la voile… »", spreading == Loc.Get("V33E_PROMPT_SPREADING"), spreading);
            foreach (var _ in Until(() => _boot.Parapente.Stowage == Paraglider.WingStowage.Spread, 15f)) yield return null;
            foreach (var _ in Wait(20)) yield return null;
            Check("E (2e fois) : voile ressortie et étalée, une seule voile", _boot.Parapente.Stowage == Paraglider.WingStowage.Spread && WingViews == 1, State);
            _ms.StartLesson(School_Find("decollage"));
            foreach (var _ in Wait(40)) yield return null;
            var w = Stopwatch.StartNew();
            bool flew = false;
            var seen = new List<string>();
            while (!flew && w.Elapsed.TotalSeconds < 45)
            {
                Keys(Key.W);
                var st = _boot.Parapente.CurrentState.ToString();
                if (seen.Count == 0 || seen[seen.Count - 1] != st) seen.Add(st);
                flew = _boot.Parapente.CurrentState == Paraglider.State.Flying;
                yield return null;
            }
            KeysRelease();
            Check("Haut tenu : gonflage puis décollage", flew, string.Join(" → ", seen) + " · " + State);
            Shot("B03_decollage");
            _ms.Stop(null);
            _ms.QuitAttempt();
            _boot.SetWeatherOverride("calm", 11f);   // posé sans vent : le pilote ne repart pas en gonflage
            // Posé : petit vol juste au-dessus du terrain plat de l'atterrissage.
            OnFoot(LessonCatalog.All().Find(l => l.Id == "approche").Landing);
            foreach (var _ in Wait(10)) yield return null;
            _boot.StartFlightForBench(4f, 0f);
            var wl = Stopwatch.StartNew();
            var seenL = new List<string>();
            while (wl.Elapsed.TotalSeconds < 30 && _boot.Parapente.CurrentState != Paraglider.State.Landed && _boot.Parapente.CurrentState != Paraglider.State.Crashed)
            {
                var st = _boot.Parapente.CurrentState.ToString();
                if (seenL.Count == 0 || seenL[seenL.Count - 1] != st) seenL.Add(st);
                if (wl.Elapsed.TotalSeconds > 2) Keys(Key.S); else KeysRelease();   // arrondi, freins aux deux mains
                yield return null;
            }
            KeysRelease();
            Log("posé : états vus " + string.Join(" → ", seenL));
            foreach (var _ in WaitSeconds(2.5f)) yield return null;
            Check("posé (ou couché) après un vol court", _boot.Parapente.CurrentState == Paraglider.State.Landed || _boot.Parapente.CurrentState == Paraglider.State.Crashed, State);
            foreach (var _ in Until(() => _boot.Parapente.CurrentState == Paraglider.State.Landed, 10f)) yield return null;
            if (_boot.GroundMenuOpen) foreach (var _ in TapKey(Key.Escape)) yield return null;
            foreach (var _ in Until(() => _boot.WingGroundPromptText() != "", 10f)) yield return null;
            string help = _boot.WingGroundPromptText();
            Check("posé : invite « Z : repartir · Espace : plier la voile » (clavier)", help == Loc.Get("V33E_PROMPT_LANDED") && help.Contains("Espace"), help + " · " + State);
            Check("posé : l'invite est à l'écran (pastilles)", InviteShown());
            Screen2("B04_pose_invite_plier", InviteRoot);
            // Manette : l'aide dit X.
            foreach (var _ in TapPad(GamepadButton.DpadLeft)) yield return null;
            foreach (var _ in Wait(6)) yield return null;
            string padHelp = _boot.WingGroundPromptText();
            Check("posé, manette : invite « X : plier la voile »", Loc.PadMode && padHelp.Contains("X : ") && !padHelp.Contains("Espace"), padHelp);
            Screen2("B05_pose_invite_plier_manette", InviteRoot);
            Pad(GamepadButton.West);
            foreach (var _ in Wait(4)) yield return null;
            var wx = Stopwatch.StartNew();
            while (_boot.CurrentMode != ValleyBootstrap.PlayMode.Hike && wx.Elapsed.TotalSeconds < 25)
            {
                Pad(GamepadButton.West);   // X maintenu = pliage rapide
                yield return null;
            }
            PadRelease();
            foreach (var _ in Wait(10)) yield return null;
            Check("X (manette) : voile pliée après le posé, à pied, aucune voile restée au sol",
                  _boot.CurrentMode == ValleyBootstrap.PlayMode.Hike && WingViews == 0, State);
            foreach (var _ in TapKey(Key.LeftShift)) yield return null;   // retour au clavier

            // Après un échec de leçon (couché) : Quitter, se relever, plier.
            _ms.StartLesson(School_Find("pil_approche_u"));
            foreach (var _ in Wait(40)) yield return null;
            foreach (var _ in FailAndWaitWindow("plier après échec")) yield return null;
            foreach (var _ in TapKey(Key.Escape)) yield return null;
            foreach (var _ in Wait(10)) yield return null;
            foreach (var _ in Until(() => _boot.Parapente.CurrentState == Paraglider.State.Landed || _boot.Parapente.CurrentState == Paraglider.State.Crashed, 25f)) yield return null;
            foreach (var _ in Until(() => _boot.Parapente.CanFold, 20f)) yield return null;
            if (_boot.GroundMenuOpen) foreach (var _ in TapKey(Key.Escape)) yield return null;
            Check("après l'échec : la voile peut être pliée (pilote relevé)", _boot.Parapente.CanFold, State);
            foreach (var _ in FoldHeld(25f)) yield return null;
            Check("après l'échec : Espace plie, retour à pied, aucune voile au sol", _boot.CurrentMode == ValleyBootstrap.PlayMode.Hike && WingViews == 0, State);

            // Téléportation voile étalée : pas de voile fantôme à l'ancien endroit.
            _boot.PlaceForLesson(site, WingStart.Packed);
            foreach (var _ in Wait(10)) yield return null;
            foreach (var _ in TapKey(Key.E)) yield return null;
            foreach (var _ in Until(() => _boot.Parapente.Stowage == Paraglider.WingStowage.Spread, 15f)) yield return null;
            OnFoot("deco_alpages");   // remise en place ailleurs, voile étalée
            foreach (var _ in Wait(20)) yield return null;
            Check("téléportation voile étalée : voile au sac, aucune voile restée au sol",
                  _boot.CurrentMode == ValleyBootstrap.PlayMode.Hike && _boot.Parapente.Stowage == Paraglider.WingStowage.Packed && WingViews == 0, State);

            // Voile Rufus (personnage spécial) : étaler, plier.
            var inv = PlayerInventory.Shared;
            SpecialPilot.Unlock(inv);
            SpecialPilot.Choose(inv, true);
            _boot.ApplyEquipment(inv);
            foreach (var _ in Wait(10)) yield return null;
            foreach (var _ in TapKey(Key.E)) yield return null;
            foreach (var _ in Until(() => _boot.Parapente.Stowage == Paraglider.WingStowage.Spread, 15f)) yield return null;
            foreach (var _ in Wait(20)) yield return null;
            Check("Rufus : voile étalée (une seule)", _boot.Parapente.Stowage == Paraglider.WingStowage.Spread && WingViews == 1, State);
            Shot("B06_rufus_etalee");
            foreach (var _ in FoldHeld(25f)) yield return null;
            Check("Rufus : pliée, à pied, aucune voile au sol", _boot.CurrentMode == ValleyBootstrap.PlayMode.Hike && WingViews == 0, State);
            Check("Rufus : voile portée = Rufus (sac cohérent)", inv.Worn(ShopSlot.Wing) == SpecialPilot.WingArticle, inv.Worn(ShopSlot.Wing));
            SpecialPilot.Choose(inv, false);
            _boot.ApplyEquipment(inv);
            _boot.ClearWeatherOverride();
        }

        // ---- C. textes en fr, en, es

        static IEnumerable PartC()
        {
            _part = "C";
            Log("---- C. textes dans leurs cadres (fr, en, es ; 1280 × 720 et 1920 × 1080)");
            var lesson = School_Find("pil_approche_u");
            for (int lang = 0; lang < 3; lang++)
            {
                GameSettings.SetLanguage(lang);
                foreach (var _ in Wait(10)) yield return null;
                Log("langue " + LangCode);
                _hud.CloseOverlays();

                // Moniteur : menu, leçons, diplômes.
                _game.OpenSchool(false);
                foreach (var _ in Wait(10)) yield return null;
                Screen2("C01_moniteur_menu", SchoolRoot);
                Invoke(School, "Show", Enum.Parse(School.GetType().GetNestedType("View", BindingFlags.NonPublic), "Lessons"));
                foreach (var _ in Wait(10)) yield return null;
                UiKit.SnapTree(School.Panel);
                Screen2("C02_moniteur_lecons", SchoolRoot);
                Invoke(School, "Show", Enum.Parse(School.GetType().GetNestedType("View", BindingFlags.NonPublic), "Diplomas"));
                foreach (var _ in Wait(10)) yield return null;
                Screen2("C03_moniteur_diplomes", SchoolRoot);
                _game.CloseWindow();

                // Leçon au sol (check-list, panneau de leçon) puis échec : bandeau et fenêtre.
                _ms.StartLesson(School_Find("prevol"));
                foreach (var _ in Wait(30)) yield return null;
                Screen2("C04_lecon_checklist", MissionRoot, PromptRoot);
                _ms.StartLesson(lesson);
                foreach (var _ in Wait(40)) yield return null;
                Screen2("C05_lecon_en_vol", MissionRoot);
                Crash();
                foreach (var _ in Until(() => BannerShown, 3f)) yield return null;
                Screen2("C06_bandeau_echec_lecon", MissionRoot);
                foreach (var _ in Until(() => FailWindow, 10f)) yield return null;
                Screen2("C07_fenetre_echec_lecon", SchoolRoot);
                foreach (var _ in TapKey(Key.Escape)) yield return null;
                foreach (var _ in Wait(6)) yield return null;

                // Réussite : fenêtre du moniteur (la suite).
                var r = ChMickair.Sim.School.ResultOf(School_Find("pil_approche_s"), true, "", "", _ms.Progress, LessonCatalog.All());
                _game.ShowSchoolResult(r);
                foreach (var _ in Wait(10)) yield return null;
                Screen2("C08_fenetre_reussite_lecon", SchoolRoot);
                _game.CloseWindow();

                // Stage et défi ratés.
                var stage = StageCatalog.All().Find(e => e.Start == LessonStart.Air);
                _ms.StartExercise(stage);
                foreach (var _ in Wait(40)) yield return null;
                Crash();
                foreach (var _ in Until(() => BannerShown, 3f)) yield return null;
                Screen2("C09_bandeau_echec_stage", MissionRoot);
                foreach (var _ in Until(() => FailWindow, 10f)) yield return null;
                Screen2("C10_fenetre_echec_stage", SchoolRoot);
                foreach (var _ in TapKey(Key.Escape)) yield return null;
                foreach (var _ in Wait(6)) yield return null;

                var mission = MissionCatalog.All().Find(m => m.Kind == MissionKind.Precision);
                OnFoot("pente_ecole");
                foreach (var _ in Wait(10)) yield return null;
                _ms.StartMission(mission);
                foreach (var _ in Wait(30)) yield return null;
                Screen2("C11_defi_a_pied", MissionRoot, PromptRoot);
                _boot.StartFlightForBench(40f, 0f);
                foreach (var _ in Wait(40)) yield return null;
                Crash();
                foreach (var _ in Until(() => BannerShown, 3f)) yield return null;
                Screen2("C12_bandeau_echec_defi", MissionRoot);
                foreach (var _ in Until(() => FailWindow, 10f)) yield return null;
                Screen2("C13_fenetre_echec_defi", SchoolRoot);
                foreach (var _ in TapKey(Key.Escape)) yield return null;
                foreach (var _ in Wait(6)) yield return null;
                _ms.Stop(null);
            }
            GameSettings.SetLanguage(0);
        }

        static void Invoke(object o, string method, params object[] args)
        {
            var m = o.GetType().GetMethod(method, Priv);
            m.Invoke(o, args);
        }
    }
}
