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

// Essai « en jeu » du lot V33-RETRY-POSE (2026-12-07) : la scène Vallée en LECTURE, avec graphismes, clavier virtuel.
// Leçon « Décollage » (au sol, voile étalée) : crash → relevé en cours → « Recommencer » à trois instants du relevé
// (tout de suite, à mi-relevé, juste avant la fin) × trois répétitions (L, bouton « Recommencer », L) → au départ :
// pilote debout (simulation et vue), voile non étirée (même étendue qu'au départ neuf), textes du HUD à leur taille,
// puis décollage (Haut tenu) réussi. Journal OK / ÉCHEC et captures avant / après : Captures/v33_retry/.
// Même harnais que V33EcoleFluxPlayTest (lancement sans -quit, verrou partagé).
namespace ChMickair.EditorTools
{
    public static class V33RetryPosePlayTest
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
        static ValleyBootstrap _boot;
        static PlayHud _hud;
        static HikeFlyGame _game;
        static MissionController _ms;
        static string _prefix = "apres";
        static string _lessonId = "decollage";
        static float _runMaxText;
        static string _runMaxWhich = "";

        public static void Run()
        {
            _dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/v33_retry"));
            Directory.CreateDirectory(_dir);
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) { if (args[i] == "-retryPrefix") _prefix = args[i + 1]; if (args[i] == "-retryLesson") _lessonId = args[i + 1]; }
            _journal = new StreamWriter(Path.Combine(_dir, "journal_" + _prefix + ".txt"), false) { AutoFlush = true };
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
            foreach (var d in LessonCatalog.All()) if (d.Index < 2) p.PassLesson(d.Id);
            PlayerInventory.UseForTests(inv);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            _watch = Stopwatch.StartNew();
            _co = Script();
            EditorApplication.update += Pump;
            Log("essai lancé (V33-RETRY-POSE, " + _prefix + ")");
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
            Log($"bilan : {_ok} OK, {_fail} ÉCHEC");
            _journal?.Close();
            try { if (EditorApplication.isPlaying) EditorApplication.isPlaying = false; } catch (Exception) { }
            EditorSettings.enterPlayModeOptions = _savedOptions;
            InputSystem.settings.editorInputBehaviorInPlayMode = _savedEditorInput;
            InputSystem.settings.backgroundBehavior = _savedBackground;
            Application.runInBackground = _savedRunInBackground;
            EditorSettings.enterPlayModeOptionsEnabled = _savedEnabled;
            Loc.ForceKeyLayout(null);
            GameSettings.SetLanguage(_savedLang);
            EditorApplication.Exit(code);
        }

        static void Log(string msg)
        {
            UnityEngine.Debug.Log("[Ch'Mickair] [v33-retry] " + msg);
            _journal?.WriteLine(DateTime.Now.ToString("HH:mm:ss") + "  " + msg);
        }

        static void Check(string name, bool ok, string detail = null)
        {
            if (ok) _ok++; else _fail++;
            Log((ok ? "OK    " : "ÉCHEC ") + name + (string.IsNullOrEmpty(detail) ? "" : "  [" + detail + "]"));
        }

        static void Shot(string name)
        {
            UiKit.FocusFrame.SyncAll();
            var tex = HudCapture.Frame(_boot.Cam, 1600, 900);
            File.WriteAllBytes(Path.Combine(_dir, _prefix + "_" + name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Log("capture " + _prefix + "_" + name + ".png");
        }

        static void Keys(params Key[] keys) => InputSystem.QueueStateEvent(_kb, new KeyboardState(keys));
        static void KeysRelease() => InputSystem.QueueStateEvent(_kb, new KeyboardState());

        static IEnumerable TapKey(Key k)
        {
            Keys(k);
            yield return null;
            yield return null;
            KeysRelease();
            yield return null;
            yield return null;
        }

        static IEnumerable Wait(int frames)
        {
            for (int i = 0; i < frames; i++) yield return null;
        }

        static IEnumerable Until(Func<bool> cond, float s)
        {
            var w = Stopwatch.StartNew();
            while (!cond() && w.Elapsed.TotalSeconds < s) yield return null;
        }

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

        static void Crash()
        {
            var m = typeof(Paraglider).GetMethod("Crash", BindingFlags.Instance | BindingFlags.NonPublic);
            m.Invoke(_boot.Parapente, new object[] { "EVENT_CRASH" });
        }

        static Paraglider Pg => _boot.Parapente;
        static int WingViews => UnityEngine.Object.FindObjectsByType<ParagliderView>().Length;

        static string State => $"mode={_boot.CurrentMode} état={Pg?.CurrentState} voile={Pg?.Stowage} LF={Pg?.LyingFraction:F2} relevé={Pg?.StandingUp} " +
                               $"debout={Pg?.PilotState.Standing} couché={Pg?.PilotState.Lying} fermé={Pg?.CollapsedFraction:F2} " +
                               $"tâche={(_ms.Task == null ? "-" : _ms.Task.Status.ToString())} leçon={_ms.Lesson?.Id ?? "-"} voiles={WingViews}";

        /// <summary>Inclinaison du corps de la vue (degrés entre l'axe haut de la racine et la verticale).</summary>
        static float ViewTiltDeg()
        {
            var v = _boot.Wing;
            return v == null ? -1f : Vector3.Angle(v.transform.up, Vector3.up);
        }

        /// <summary>Étendue de la voile (diagonale des limites des maillages de la voile et des suspentes, m).</summary>
        static float WingExtent()
        {
            var v = _boot.Wing;
            if (v == null) return -1f;
            bool any = false;
            var b = new Bounds();
            foreach (var r in v.GetComponentsInChildren<Renderer>(false))
            {
                if (r.transform.IsChildOf(v.Pilot.transform)) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            return any ? b.size.magnitude : -1f;
        }

        /// <summary>Plus grande taille de police affichée (px de canevas × échelle) parmi les textes visibles du HUD ; `which` dit lequel.</summary>
        static float BiggestText(out string which)
        {
            float best = 0f;
            which = "";
            foreach (var t in UnityEngine.Object.FindObjectsByType<TMP_Text>())
            {
                if (!t.isActiveAndEnabled || string.IsNullOrEmpty(t.text) || t.color.a < 0.05f) continue;
                var canvas = t.canvas;
                if (canvas == null) continue;   // textes du monde (panneaux) : hors du HUD
                var root = canvas.rootCanvas;
                float scale = root != null && root.transform.lossyScale.x > 1e-4f ? t.transform.lossyScale.x / root.transform.lossyScale.x : 1f;
                float size = (t.enableAutoSizing ? t.fontSize : t.fontSize) * scale;
                if (size > best)
                {
                    best = size;
                    string txt = t.text.Replace("\n", " ⏎ ");
                    which = $"{t.name} ({size:F0} px, base {t.fontSize:F0}, échelle {scale:F2}) « {(txt.Length > 60 ? txt.Substring(0, 60) + "…" : txt)} »";
                }
            }
            return best;
        }

        static RectTransform InviteRoot()
        {
            var gi = Get<object>(_hud, "_wingInvite");
            return gi == null ? null : Get<RectTransform>(gi, "_root");
        }

        static Rect ScreenRect(RectTransform rt)
        {
            if (rt == null || !rt.gameObject.activeInHierarchy) return Rect.zero;
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            // Pastilles : l'étendue réelle est celle des enfants actifs (le cadre « Invites » fait 900 px de large).
            float x0 = c[0].x, y0 = c[0].y, x1 = c[2].x, y1 = c[2].y;
            if (rt.name == "Invites")
            {
                bool any = false;
                foreach (RectTransform ch in rt)
                {
                    if (!ch.gameObject.activeSelf) continue;
                    ch.GetWorldCorners(c);
                    if (!any) { x0 = c[0].x; y0 = c[0].y; x1 = c[2].x; y1 = c[2].y; any = true; }
                    else { x0 = Mathf.Min(x0, c[0].x); y0 = Mathf.Min(y0, c[0].y); x1 = Mathf.Max(x1, c[2].x); y1 = Mathf.Max(y1, c[2].y); }
                }
                if (!any) return Rect.zero;
            }
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        static bool Overlaps(RectTransform a, RectTransform b)
        {
            var ra = ScreenRect(a);
            var rb = ScreenRect(b);
            return ra.width > 0f && rb.width > 0f && ra.Overlaps(rb);
        }

        static LessonDef Lesson(string id) => School.Find(id, LessonCatalog.All());

        // ------------------------------------------------------------------ scénario

        static float _freshExtent, _freshText;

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
            _kb = InputSystem.AddDevice<Keyboard>("V33R clavier virtuel");
            foreach (var _ in Wait(6)) yield return null;
            _hud.CloseOverlays();
            foreach (var _ in Wait(20)) yield return null;

            var lesson = Lesson(_lessonId);
            // Départ neuf : la référence (pilote debout, voile étalée, taille des textes).
            _ms.StartLesson(lesson);
            foreach (var _ in Wait(60)) yield return null;
            _freshExtent = WingExtent();
            _freshText = BiggestText(out string freshWhich);
            Log($"départ neuf ({_lessonId}) : inclinaison {ViewTiltDeg():F1}°, étendue de la voile {_freshExtent:F2} m, plus grand texte {freshWhich} · {State}");
            Shot("00_depart_neuf");
            foreach (var _ in Launch("départ neuf", true, "00")) yield return null;

            string[] instants = { "debut", "milieu", "fin" };
            float[] lfTarget = { 0.97f, 0.5f, 0.06f };   // fraction de la position couchée de départ
            string[] how = { "L", "bouton", "L" };
            for (int k = 0; k < instants.Length; k++)
                for (int rep = 0; rep < 3; rep++)
                {
                    string tag = $"{instants[k]} #{rep + 1} ({how[rep]})";
                    _ms.StartLesson(lesson);
                    foreach (var _ in Wait(40)) yield return null;
                    // Crash au sol (même chemin que la simulation), puis relevé (automatique, ou demandé dès que possible).
                    Crash();
                    // Le corps se couche (pieds au sol) ; s'il reste debout (voile encore portée), on refait tomber le pilote.
                    foreach (var _ in Until(() => Pg.LyingFraction >= 0.5f || Pg.StandingUp, 4f)) yield return null;
                    for (int t = 0; t < 3 && Pg.LyingFraction < 0.5f && !Pg.StandingUp; t++)
                    {
                        _ms.StartLesson(lesson);
                        foreach (var _ in Wait(40)) yield return null;
                        Crash();
                        foreach (var _ in Until(() => Pg.LyingFraction >= 0.5f || Pg.StandingUp, 4f)) yield return null;
                    }
                    foreach (var _ in Until(() => Pg.StandingUp || Pg.CurrentState != Paraglider.State.Crashed || Pg.CanStandUp, 12f)) yield return null;
                    if (!Pg.StandingUp && Pg.CanStandUp) Pg.StandUp();
                    float lf0 = Pg.LyingFraction;
                    float want = lf0 * lfTarget[k];
                    foreach (var _ in Until(() => !Pg.StandingUp || Pg.LyingFraction <= want, 6f)) yield return null;
                    Log($"{tag} : relevé depuis LF {lf0:F2}, Recommencer à LF {Pg.LyingFraction:F2}");
                    bool during = Pg.StandingUp && Pg.CurrentState == Paraglider.State.Crashed;
                    Check($"{tag} : relevé en cours au moment de Recommencer", during, State);
                    if (rep == 0) Shot($"{k + 1}a_{instants[k]}_avant_recommencer");
                    if (how[rep] == "L") foreach (var _ in TapKey(Key.L)) yield return null;
                    else _game.RetryAttempt();   // le bouton « Recommencer » de la fenêtre d'échec
                    foreach (var _ in Wait(3)) yield return null;
                    float tilt = ViewTiltDeg();
                    float lfView = _boot.Wing != null ? _boot.Wing.Pose.LyingFraction : -1f;
                    Check($"{tag} : leçon repartie, voile étalée, une seule voile",
                          _ms.Lesson?.Id == lesson.Id && _ms.Task != null && _ms.Task.Status == TaskStatus.Running && Pg.Stowage == Paraglider.WingStowage.Spread
                          && Pg.CurrentState == Paraglider.State.Inflating && WingViews == 1, State);
                    Check($"{tag} : pilote debout (simulation : LF 0, debout, pas couché, voile ouverte)",
                          Pg.LyingFraction == 0f && Pg.PilotState.Standing && !Pg.PilotState.Lying && Pg.CollapsedFraction == 0f && !Pg.StandingUp, State);
                    Check($"{tag} : pilote debout (vue : LF 0, corps droit)", lfView == 0f && tilt >= 0f && tilt < 3f, $"LF vue {lfView:F2}, inclinaison {tilt:F1}°");
                    foreach (var _ in Wait(30)) yield return null;
                    float ext = WingExtent();
                    Check($"{tag} : voile non étirée (étendue {ext:F2} m, départ neuf {_freshExtent:F2} m)", ext > 0f && Mathf.Abs(ext - _freshExtent) < 0.15f * _freshExtent, State);
                    float txt = BiggestText(out string which);
                    Check($"{tag} : textes du HUD à leur taille (plus grand {txt:F0} px, départ neuf {_freshText:F0} px)", txt <= _freshText + 1f, which);
                    // Conseil de la reprise : cause (écrasé : conseil du moniteur) + exercice ; au-dessus des invites, sans les couvrir.
                    string adv = _ms.LastRetryAdvice;
                    Check($"{tag} : conseil de reprise affiché (cause et exercice)",
                          _hud.AdviceShown && adv.Length > 40 && adv.ToLowerInvariant().Contains(Loc.Get("SCH_ADV_CRASH").Substring(0, 12).ToLowerInvariant()), adv);
                    Check($"{tag} : le conseil ne recouvre pas les invites de la voile", !Overlaps(_hud.AdviceRect, InviteRoot()), $"conseil {ScreenRect(_hud.AdviceRect)} · invites {ScreenRect(InviteRoot())}");
                    if (rep == 0) Shot($"{k + 1}b_{instants[k]}_apres_recommencer");
                    if (rep == 1)
                    {
                        foreach (var _ in TapKey(Key.Escape)) yield return null;
                        foreach (var _ in Wait(4)) yield return null;
                        Check($"{tag} : Échap referme le conseil (sans ouvrir le menu)", !_hud.AdviceShown && !_hud.MenuOpen, State);
                    }
                    foreach (var _ in Launch(tag, rep == 0, $"{k + 1}c_{instants[k]}")) yield return null;
                }
            // Posé : la voile en l'air s'annonce « S+Maj : tuer la voile » avant « Espace : plier » ; S+Maj la tue.
            foreach (var _ in KillAfterLanding()) yield return null;

            // Voile pliée pendant l'essai puis L : conseil « voile rangée ».
            _ms.StartLesson(lesson);
            foreach (var _ in Wait(40)) yield return null;
            var wf = Stopwatch.StartNew();
            while (_boot.CurrentMode != ValleyBootstrap.PlayMode.Hike && wf.Elapsed.TotalSeconds < 25) { Keys(Key.Space); yield return null; }
            KeysRelease();
            foreach (var _ in Wait(10)) yield return null;
            foreach (var _ in TapKey(Key.L)) yield return null;
            foreach (var _ in Wait(30)) yield return null;
            Check("voile pliée pendant l'essai puis L : conseil « laisse la voile étalée »",
                  _hud.AdviceShown && _ms.LastRetryAdvice.ToLowerInvariant().Contains(Loc.Get("V33T_CAUSE_PACKED").Substring(0, 12).ToLowerInvariant()), _ms.LastRetryAdvice);
            Shot("95_conseil_voile_rangee");

            // Taille du texte 125 % et 150 % (réglage d'accessibilité) : Recommencer à mi-relevé ×3, textes bornés, pas de croissance.
            int savedScale = GameSettings.TextScaleIndex;
            for (int sc = 1; sc <= 2; sc++)
            {
                GameSettings.SetTextScaleIndex(sc);
                float first = -1f;
                for (int rep = 0; rep < 3; rep++)
                {
                    _ms.StartLesson(lesson);
                    foreach (var _ in Wait(40)) yield return null;
                    Crash();
                    foreach (var _ in Until(() => Pg.StandingUp || Pg.CanStandUp, 8f)) yield return null;
                    if (!Pg.StandingUp && Pg.CanStandUp) Pg.StandUp();
                    foreach (var _ in Wait(30)) yield return null;
                    // L (ou le bouton si la fenêtre d'échec vient de s'ouvrir) ; une seconde fois si la touche est tombée pendant l'ouverture.
                    for (int t = 0; t < 2 && !(_ms.Active && !_ms.Finished); t++)   // V33-RETRY-3 : tant que l'essai n'est pas reparti (relevé fini = Landed aussi)
                    {
                        // V33-RETRY-3 : état au moment de Recommencer (fenêtre, menu « Au sol », mémoire, énergie, bandeau).
                        Log($"  diag {GameSettings.TextScale:P0} #{rep + 1} essai {t + 1} : fenêtre={_game.Modal} sol={_boot.GroundMenuOpen} " +
                            $"menu={_boot.Hud.MenuOpen} peutRecommencer={_ms.CanRetryNow} mémoire={_ms.RetryKind} bandeau={_ms.BannerVisible} " +
                            $"énergie={_boot.Walker.Energy:F2} · {State}");
                        if (_game.Modal) _game.RetryAttempt();
                        else foreach (var _ in TapKey(Key.L)) yield return null;
                        foreach (var _ in Wait(30)) yield return null;
                    }
                    float txt = BiggestText(out string which);
                    if (first < 0f) first = txt;
                    float cap = Mathf.Max(62f, 34f) * GameSettings.TextScale + 1f;
                    Check($"taille du texte {GameSettings.TextScale:P0}, Recommencer #{rep + 1} : essai reparti, textes bornés ({txt:F0} px ≤ {cap:F0}) et sans croissance (1er : {first:F0} px)",
                          txt <= cap && txt <= first + 1f && Pg.LyingFraction == 0f && ViewTiltDeg() < 3f && _ms.Active && !_ms.Finished, which + " · " + State);
                    if (rep == 2) Shot($"9{sc}_texte_{(int)(GameSettings.TextScale * 100)}_apres_3_recommencer");
                }
            }
            GameSettings.SetTextScaleIndex(savedScale);
            _ms.Stop(null);
            _ms.QuitAttempt();
            Check("essai terminé", true);
        }

        /// <summary>Petit vol au-dessus de l'atterrissage, posé (freins), puis invites de la voile au sol : « tuer » tant que la voile est
        /// en l'air (Settling), « repartir · plier » une fois au sol ; S + Maj tenus tuent la voile.</summary>
        static IEnumerable KillAfterLanding()
        {
            _ms.Stop(null);
            _ms.QuitAttempt();
            _boot.SetWeatherOverride("calm", 11f);
            _boot.PlaceForLesson(_boot.Region.Poi(LessonCatalog.Landing), WingStart.Packed);
            foreach (var _ in Wait(10)) yield return null;
            _boot.StartFlightForBench(4f, 0f);
            var w = Stopwatch.StartNew();
            var seen = new List<string>();
            string killPrompt = null, landedPrompt = null;
            bool killShot = false;
            while (w.Elapsed.TotalSeconds < 40 && Pg.CurrentState != Paraglider.State.Landed && Pg.CurrentState != Paraglider.State.Crashed)
            {
                var st = Pg.CurrentState.ToString();
                if (seen.Count == 0 || seen[seen.Count - 1] != st) seen.Add(st);
                if (Pg.CurrentState == Paraglider.State.Settling)
                {
                    string p = _boot.WingGroundPromptText();
                    if (killPrompt == null && p != "") killPrompt = p;
                    if (!killShot && p != "") { killShot = true; foreach (var _ in Wait(2)) yield return null; Shot("96_pose_invite_tuer_la_voile"); }
                    Keys(Key.S, Key.LeftShift);   // tuer la voile : freins à fond (S + Maj)
                }
                else if (w.Elapsed.TotalSeconds > 2) Keys(Key.S); else KeysRelease();
                yield return null;
            }
            KeysRelease();
            Log("posé : états vus " + string.Join(" → ", seen));
            foreach (var _ in Until(() => Pg.CurrentState == Paraglider.State.Landed, 15f)) yield return null;
            if (_boot.GroundMenuOpen) foreach (var _ in TapKey(Key.Escape)) yield return null;
            foreach (var _ in Until(() => _boot.WingGroundPromptText() != "", 6f)) yield return null;
            landedPrompt = _boot.WingGroundPromptText();
            Check("posé, voile encore en l'air : invite « S+Maj : tuer la voile » (avant de plier)", killPrompt == Loc.Get(WingGroundPrompt.KillKey), (killPrompt ?? "(pas de phase voile en l'air)") + " · " + string.Join(" → ", seen));
            Check("voile tuée, au sol : invite « repartir · Espace : plier »", landedPrompt == Loc.Get("V33E_PROMPT_LANDED"), landedPrompt + " · " + State);
            Shot("97_voile_au_sol_invite_plier");
            var wf = Stopwatch.StartNew();
            while (_boot.CurrentMode != ValleyBootstrap.PlayMode.Hike && wf.Elapsed.TotalSeconds < 25) { Keys(Key.Space); yield return null; }
            KeysRelease();
            Check("Espace : voile pliée, à pied", _boot.CurrentMode == ValleyBootstrap.PlayMode.Hike, State);
            _boot.ClearWeatherOverride();
        }

        /// <summary>Haut tenu (course et gonflage) jusqu'au vol, au plus 60 s ; freins (S) tenus si la voile monte trop vite.
        /// Surveille à chaque image le plus grand texte du HUD ; capture au moment où la voile passe au-dessus de la tête.</summary>
        static IEnumerable Launch(string tag, bool shots = false, string shotName = "")
        {
            var w = Stopwatch.StartNew();
            var seen = new List<string>();
            float maxTilt = 0f, maxText = 0f, maxAir = 0f, maxH = 0f;
            string maxWhich = "";
            double t0 = Pg.TimeS;
            var p0 = Pg.PilotWorldPosition();
            bool flew = false, overheadShot = false;
            while (!flew && w.Elapsed.TotalSeconds < 60)
            {
                bool brake = Pg.CurrentState == Paraglider.State.Inflating && Pg.InflationRate > 0.9f;
                if (brake) Keys(Key.W, Key.S); else Keys(Key.W);
                var st = Pg.CurrentState.ToString();
                if (seen.Count == 0 || seen[seen.Count - 1] != st) seen.Add(st);
                maxTilt = Mathf.Max(maxTilt, ViewTiltDeg());
                maxAir = Mathf.Max(maxAir, Pg.Airspeed);
                maxH = Mathf.Max(maxH, Pg.HeightAboveGround());
                float tx = BiggestText(out string which);
                if (tx > maxText) { maxText = tx; maxWhich = which; }
                if (shots && !overheadShot && Pg.CurrentState == Paraglider.State.Ground)
                {
                    overheadShot = true;
                    foreach (var _ in Wait(20)) { Keys(Key.W); yield return null; }
                    Shot(shotName + "_voile_au_dessus");
                    string pr = _boot.WingGroundPromptText();
                    Check($"{tag} : voile au-dessus de la tête : invite « courir · S+Maj : tuer la voile »",
                          Pg.CurrentState != Paraglider.State.Ground || pr == Loc.Get(WingGroundPrompt.KillOrRunKey), pr);
                }
                flew = Pg.CurrentState == Paraglider.State.Flying;
                yield return null;
            }
            KeysRelease();
            foreach (var _ in Wait(10)) yield return null;
            float dist = Vector2.Distance(new Vector2(p0.X, p0.Z), new Vector2(Pg.PilotWorldPosition().X, Pg.PilotWorldPosition().Z));
            Check($"{tag} : décollage (Haut tenu) réussi", flew, string.Join(" → ", seen) + $" en {w.Elapsed.TotalSeconds:F1} s réelles / {Pg.TimeS - t0:F1} s simulées, {dist:F0} m parcourus, air max {maxAir:F1} m/s, hauteur max {maxH:F1} m · {State}");
            Check($"{tag} : corps jamais couché pendant le gonflage (inclinaison max {maxTilt:F1}°)", maxTilt < 45f);
            Check($"{tag} : textes du HUD à leur taille pendant le décollage (plus grand {maxText:F0} px, départ neuf {_freshText:F0} px)", maxText <= Mathf.Max(_freshText, 62f) + 1f, maxWhich);
            if (shots) Shot(shotName + "_decollage");
        }
    }
}
