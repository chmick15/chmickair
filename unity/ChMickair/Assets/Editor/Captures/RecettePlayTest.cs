using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Game.Shop;
using ChMickair.Game.UI;
using ChMickair.Game.World;
using ChMickair.Sim;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SN = System.Numerics;
using TaskStatus = ChMickair.Sim.TaskStatus;

// Recette jouée par un pilote scripté, dans le vrai jeu (scène Vallée en lecture, mêmes touches, réglages par défaut) : missions, défis,
// compétitions (5), boutique (6), fermeture, posés, amerrissage (7), voltige (13). Une ligne OK / ÉCHEC par cas dans <-captureDir>/recette.txt,
// une image par cas. Lancer SANS -quit : tools/unity_playtest.sh LOG -executeMethod ChMickair.EditorTools.RecettePlayTest.Run
//   -captureDir D [-recette missions,compet,montee,boutique,vol,acro]
namespace ChMickair.EditorTools
{
    public static class RecettePlayTest
    {
        const float Dt = 1f / 60f;
        const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static string _dir;
        static ValleyBootstrap _boot;
        static StreamWriter _out;
        static Queue<Action> _jobs;
        static int _idle, _warm, _ok, _ko;
        static bool _savedEnabled, _savedRun;
        static EnterPlayModeOptions _savedOptions;
        static readonly List<string> _errors = new List<string>();

        static Paraglider Pg => _boot.Parapente;

        public static void Run()
        {
            _dir = Path.GetFullPath(Arg("-captureDir") ?? Path.Combine(Application.dataPath, "../Captures/recette"));
            Directory.CreateDirectory(_dir);
            _savedEnabled = EditorSettings.enterPlayModeOptionsEnabled;
            _savedOptions = EditorSettings.enterPlayModeOptions;
            _savedRun = Application.runInBackground;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            Application.runInBackground = true;
            EditorApplication.LockReloadAssemblies();
            AssetDatabase.DisallowAutoRefresh();
            GameSettings.SetLanguage(0);
            GameSettings.SetTextScaleIndex(0);
            PlayerInventory.UseForTests(NewInventory(500));
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            EditorApplication.update += Pump;
            EditorApplication.isPlaying = true;
        }

        /// <summary>Inventaire neuf partout : le jeu garde celui du démarrage (HikeFlyGame.Inv et sa boutique), on les remplace aussi.</summary>
        static void Use(Inventory inv)
        {
            PlayerInventory.UseForTests(inv);
            if (_boot == null || !(_boot.Extension is HikeFlyGame g)) return;
            typeof(HikeFlyGame).GetProperty("Inv").SetValue(g, inv);
            var shop = typeof(HikeFlyGame).GetField("_shop", Priv).GetValue(g);
            if (shop != null) typeof(ShopWindow).GetField("_inv", Priv).SetValue(shop, inv);
        }

        static Inventory NewInventory(int coins)
        {
            var inv = new Inventory { Coins = coins, PilotName = "Recette" };
            var p = new MissionProgress(inv.Flags);
            foreach (var d in LessonCatalog.All()) p.PassLesson(d.Id);
            foreach (var l in LessonCatalog.All().Select(d => d.Licence).Concat(MissionCatalog.All().Select(m => m.Licence)).Concat(CompetitionCatalog.All().Select(c => c.Licence)).Distinct())
                if (!string.IsNullOrEmpty(l)) p.GrantLicence(l);
            new CompetitionProgress(inv.Flags).MarkMet();
            return inv;
        }

        static void Pump()
        {
            try
            {
                if (!EditorApplication.isPlaying) return;
                if (_warm++ < 60) return;
                if (_boot == null)
                {
                    _boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
                    _boot.Scripted = true;
                    AudioListener.volume = 0f;
                    _out = new StreamWriter(Path.Combine(_dir, "recette.txt")) { AutoFlush = true };
                    Application.logMessageReceived += OnLog;
                    _jobs = new Queue<Action>();
                    var only = Arg("-recette")?.Split(',');
                    bool Want(string s) => only == null || only.Contains(s);
                    if (Want("vol")) Vol();
                    if (Want("acro")) Acro();
                    if (Want("boutique")) Boutique();
                    if (Want("missions")) Missions();
                    if (Want("compet")) Compet();
                    if (Want("montee")) Montee();
                    if (Want("decro")) Decro();   // en dernier : il change de voile
                    return;
                }
                if (_idle > 0) { bool busy = (bool)typeof(ValleyBootstrap).GetField("_epreuveLoading", Priv).GetValue(_boot); _idle = busy ? 90 : _idle - 1; Step(default); return; }
                // Un cas par image de l'éditeur : les vues font leur LateUpdate entre deux cas.
                if (_jobs.Count == 0) { Finish(0); return; }
                var job = _jobs.Dequeue();
                try { job(); }
                catch (Exception e) { Check("exception", false, e.ToString()); }
            }
            catch (Exception e) { Debug.LogError("[Ch'Mickair] recette : " + e); Finish(1); }
        }

        static void OnLog(string msg, string stack, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error) { string l = msg.Split('\n')[0]; if (!_errors.Contains(l)) { _errors.Add(l); _out.WriteLine("ERREUR JOURNAL " + l + " | " + stack.Split('\n')[0]); } }
        }

        static void Finish(int code)
        {
            EditorApplication.update -= Pump;
            Application.logMessageReceived -= OnLog;
            _out?.WriteLine($"bilan : {_ok} OK, {_ko} ÉCHEC, {_errors.Count} erreurs au journal");
            _out?.Close();
            try { EditorApplication.isPlaying = false; } catch (Exception) { }
            EditorSettings.enterPlayModeOptions = _savedOptions;
            EditorSettings.enterPlayModeOptionsEnabled = _savedEnabled;
            Application.runInBackground = _savedRun;
            GameSettings.SetLanguage(0);
            GameSettings.SetTextScaleIndex(0);
            EditorApplication.UnlockReloadAssemblies();
            AssetDatabase.AllowAutoRefresh();
            Debug.Log($"[Ch'Mickair] recette : {_ok} OK, {_ko} ÉCHEC");
            EditorApplication.Exit(code);
        }

        static void Check(string what, bool ok, string detail = "")
        {
            if (ok) _ok++; else _ko++;
            _out.WriteLine((ok ? "OK    " : "ÉCHEC ") + what + (detail == "" ? "" : " : " + detail));
        }

        // ------------------------------------------------------------------ outils

        static void Step(PlayInput input) => _boot.Frame(Dt, input);
        static void Wait(float s) { for (int i = 0; i < s / Dt; i++) Step(default); }
        static bool Until(float maxS, Func<PlayInput> keys, Func<bool> done)
        {
            for (int i = 0; i < maxS / Dt; i++) { if (done()) return true; Step(keys()); }
            return done();
        }

        static void Shot(string name)
        {
            var tex = HudCapture.Frame(_boot.Cam, 1440, 900);
            File.WriteAllBytes(Path.Combine(_dir, name + ".jpg"), ImageConversion.EncodeToJPG(tex, 85));
            UnityEngine.Object.Destroy(tex);
        }

        static bool Seen(TextMeshProUGUI t)
        {
            if (!t.isActiveAndEnabled || t.color.a < 0.05f) return false;
            var c = t.canvas;
            if (c == null || !c.rootCanvas.enabled || t.GetComponentInParent<RecetteOverlay>() != null) return false;
            foreach (var g in t.GetComponentsInParent<CanvasGroup>()) if (g.alpha < 0.05f) return false;
            return true;
        }

        static string Plain(string s) => System.Text.RegularExpressions.Regex.Replace(s, "<[^>]*>", "").Replace('\n', ' ').Trim();

        /// <summary>Textes visibles du HUD et des fenêtres (preuve de ce que lit le joueur).</summary>
        static string Texts(string contains = null)
            => string.Join(" / ", UnityEngine.Object.FindObjectsByType<TextMeshProUGUI>().Where(t => Seen(t) && Plain(t.text).Length > 6
                && (contains == null || t.text.Contains(contains))).Select(t => Plain(t.text)).Distinct().Take(14));

        static string Raw() => string.Join(" / ", UnityEngine.Object.FindObjectsByType<TextMeshProUGUI>().Where(Seen)
            .Select(t => t.text).Where(t => System.Text.RegularExpressions.Regex.IsMatch(t, @"\b[A-Z][A-Z0-9]*_[A-Z0-9_]{2,}\b|\{\d\}")).Distinct().Take(5));

        static float HeadWind(SN.Vector3 at)
        {
            var w = _boot.Weather.WindAt(at, (float)Pg.TimeS);
            return Mathf.Atan2(-w.X, w.Z) * Mathf.Rad2Deg;
        }

        /// <summary>À pied au décollage, comme le joueur : E (étaler), Haut (gonfler, courir), frein court quand la voile est au-dessus.</summary>
        static bool TakeOff(out float seconds)
        {
            float t0 = (float)Pg.TimeS, t = 0f;
            Step(new PlayInput { InteractPressed = true });
            bool spread = Until(15f, () => default, () => Pg.Stowage == Paraglider.WingStowage.Spread && _boot.CurrentMode == ValleyBootstrap.PlayMode.Glider);
            bool fly = spread && Until(60f, () =>
            {
                t += Dt;
                bool temper = Pg.CurrentState == Paraglider.State.Inflating && Pg.InflationRate > 0.9f;
                return new PlayInput { Flight = new FlightInput { MoveForward = 1f, BrakesBothKey = temper } };
            }, () => Pg.CurrentState == Paraglider.State.Flying);
            seconds = t;
            return fly;
        }

        /// <summary>Descend face au vent vers `target` : position de départ corrigée d'après le posé précédent. Rend l'écart (m).</summary>
        static float LandAt(Poi target, float missM, Action begin)
        {
            float back = 300f, miss = 999f;
            var g = new SN.Vector3(target.X, _boot.Region.GroundAt(target.X, target.Z), target.Z);
            for (int k = 0; k < 5; k++)
            {
                begin();
                float h = HeadWind(g + new SN.Vector3(0f, 20f, 0f)), r = h * Mathf.Deg2Rad;
                var fwd = new SN.Vector3(Mathf.Sin(r), 0f, -Mathf.Cos(r));
                var p = g - fwd * back; p.Y = g.Y + 45f;
                _boot.StartFlightAt(p, h);
                Until(120f, () => new PlayInput { Flight = new FlightInput { BrakesBothKey = Pg.HeightAboveGround() < 2.2f, BrakeFullKey = Pg.HeightAboveGround() < 1.2f } }, () => Pg.CurrentState != Paraglider.State.Flying);
                var at = Pg.PilotWorldPosition();
                float along = SN.Vector3.Dot(at - g, fwd);
                miss = new Vector2(at.X - g.X, at.Z - g.Z).magnitude;
                if (missM > 0f ? miss > missM : miss < 8f) break;
                back = missM > 0f ? back + missM : back + along;
            }
            return miss;
        }

        // ------------------------------------------------------------------ 5. missions, défis, compétitions

        static void Missions()
        {
            var list = MissionCatalog.All().Select(m => (m, false)).Concat(DailyChallenges.Models().Select(d => (DailyChallenges.Def(d), true)));
            foreach (var (m, daily) in list)
                _jobs.Enqueue(() =>
                {
                    Use(NewInventory(50));
                    if (_boot.CurrentMode == ValleyBootstrap.PlayMode.Glider) _boot.PlaceForLesson(_boot.Region.Poi("deco_ecole"), WingStart.Packed);
                    Wait(0.3f);
                    string id = (daily ? "défi du jour " : "mission ") + m.Id;
                    var ms = _boot.Missions;
                    ms.StartMission(m);
                    Wait(1f);
                    if (ms.Mission == null) { Check(id + " départ", false, "la mission ne démarre pas ; " + Texts()); return; }
                    string raw = Raw();
                    if (raw != "") Check(id + " textes", false, "clé brute : " + raw);
                    if (m.Kind == MissionKind.HikeFly) { Check(id + " départ à pied", _boot.CurrentMode == ValleyBootstrap.PlayMode.Hike); Shot("mission_" + m.Id); return; }
                    bool fly = TakeOff(out float s);
                    float h0 = Pg.HeightAboveGround();
                    string st = Pg.CurrentState.ToString();
                    if (fly) for (int i = 0; i < 15 / Dt; i++) Step(default);
                    Shot((daily ? "defi_" : "mission_") + m.Id);
                    bool crashed = Pg.CurrentState != Paraglider.State.Flying && Pg.CurrentState != Paraglider.State.Ground;
                    var w = _boot.Weather.WindAt(Pg.PilotWorldPosition(), (float)Pg.TimeS);
                    Check(id + " décollage", fly && !crashed, $"envol en {s:0.0} s, 15 s plus tard {Pg.CurrentState} à {Pg.HeightAboveGround():0} m du sol, vent {new Vector2(w.X, w.Z).magnitude * 3.6f:0} km/h, tâche {ms.Task?.Status}" + (fly ? "" : " ; " + st + " ; " + Texts()));
                });
        }

        static void Compet()
        {
            foreach (var d in CompetitionCatalog.All())
                _jobs.Enqueue(() =>
                {
                    Use(NewInventory(500));
                    var c = _boot.Competitions;
                    c.Stop(null);
                    if (_boot.CurrentMode == ValleyBootstrap.PlayMode.Glider) _boot.PlaceForLesson(_boot.Region.Poi("deco_ecole"), WingStart.Packed);
                    Wait(0.3f);
                    int before = PlayerInventory.Shared.Coins;
                    bool reg = c.Enlist(d);
                    var level = (AiLevel)0;
                    bool can = c.CanStart(d, level);
                    c.Start(d, level);
                    Wait(1f);
                    if (c.Run == null) { Check("compétition " + d.Id, false, $"ne démarre pas (inscrit {reg}, possible {can}) ; " + Texts()); return; }
                    string raw = Raw();
                    if (raw != "") Check("compétition " + d.Id + " textes", false, "clé brute : " + raw);
                    float t = 0f;
                    var p0 = Pg.PilotWorldPosition();
                    for (; t < 25f; t += Dt) Step(default);
                    Shot("compet_" + d.Id);
                    float moved = SN.Vector3.Distance(p0, Pg.PilotWorldPosition());
                    bool foot = !string.IsNullOrEmpty(d.WalkFrom);
                    int alive = c.Run.Entrants.Count(e => !e.IsPlayer && !e.Ended);
                    Check("compétition " + d.Id, foot ? _boot.CurrentMode == ValleyBootstrap.PlayMode.Hike : (moved > 50f || d.Kind == CompetitionKind.Endurance) && Pg.CurrentState == Paraglider.State.Flying,
                        $"inscription {before - PlayerInventory.Shared.Coins} pièces, {(foot ? "à pied" : $"{moved:0} m en 25 s, {Pg.CurrentState}")}, rang {c.ProvisionalRank}, IA en course {alive}/{c.Run.Entrants.Count - 1}");
                    if (foot)
                    {
                        // Défaut du 24/12/2026 : les temps d'arrivée des IA s'affichaient dès le départ de la marche.
                        var early = c.Run.Ranking().Where(x => x.Status == StandingStatus.Finished).ToList();
                        Check("compétition " + d.Id + " classement", early.Count == 0 && Texts(Loc.Get("CP_STATUS_WALKING")) != "", Texts(Loc.Get("CP_STATUS_WALKING")));
                    }
                    // Abandon par le menu : le jeu rend la main.
                    c.Quit();
                    Wait(0.5f);
                    Check("compétition " + d.Id + " abandon", c.Run == null);
                });
        }

        static void Montee()
        {
            // Montée de la crête du Soaring jusqu'à l'arrivée : l'envol ne finit plus la course, il faut se poser à moins de 100 m.
            foreach (bool good in new[] { true, false })
                _jobs.Enqueue(() =>
                {
                    Use(NewInventory(500));
                    var c = _boot.Competitions;
                    var d = CompetitionCatalog.Find("montee_soaring");
                    var top = _boot.Region.Poi(d.Launch);
                    string climb = "";
                    bool early = false, walked = false;
                    int before = 0;
                    void Begin()
                    {
                        c.Stop(null);
                        if (_boot.CurrentMode == ValleyBootstrap.PlayMode.Glider) _boot.PlaceForLesson(_boot.Region.Poi("deco_ecole"), WingStart.Packed);
                        Wait(0.2f);
                        c.Enlist(d);
                        c.Start(d, (AiLevel)0);
                        before = PlayerInventory.Shared.Coins;
                        Wait(6f);
                        _boot.Walker.Teleport(new SN.Vector2(top.X, top.Z - 25f), top.HeadingDeg * Mathf.Deg2Rad);   // la marche est abrégée ; à l'écart de l'arrêt de la navette
                        Wait(1f);
                        walked = c.Run != null && c.Run.Entrants[0].Walked;
                        if (climb != "") return;   // le décollage n'est joué qu'une fois ; ensuite, seul le posé est ajusté
                        bool fly = TakeOff(out float s);
                        Wait(3f);
                        early = c.Run == null || c.Run.Entrants[0].Finished;
                        climb = $"envol {fly} en {s:0.0} s, arrivé {early} 3 s plus tard";
                    }
                    // Petite finale (la météo change à chaque essai : pas de correction d'un posé à l'autre). Trop loin : plusieurs côtés
                    // essayés, il y a des arbres autour du terrain.
                    var goal = _boot.Region.Poi(d.GatePois[0]);
                    float miss = 999f, back = 100f;
                    string tries = "";
                    for (int k = 0; k < 6; k++)
                    {
                        Begin();
                        var g = new SN.Vector3(goal.X, _boot.Region.GroundAt(goal.X, goal.Z), goal.Z);
                        float h = HeadWind(g + new SN.Vector3(0f, 20f, 0f)) + (good ? 90f : 0f), r = h * Mathf.Deg2Rad;   // réussi : à flanc, vent de travers ; face au vent, le terrain descend et la voile plane jusqu'à 150 m plus loin
                        var fwd = new SN.Vector3(Mathf.Sin(r), 0f, -Mathf.Cos(r));
                        float side = k * 60f * Mathf.Deg2Rad;
                        var p = g - fwd * (good ? back : 60f) + (good ? SN.Vector3.Zero : new SN.Vector3(Mathf.Sin(side), 0f, -Mathf.Cos(side)) * 260f);
                        p.Y = _boot.Region.GroundAt(p.X, p.Z) + 15f;
                        _boot.StartFlightAt(p, h);
                        Until(90f, () => new PlayInput { Flight = new FlightInput { BrakesBothKey = Pg.HeightAboveGround() < 2.2f, BrakeFullKey = Pg.HeightAboveGround() < 1.2f } }, () => Pg.CurrentState != Paraglider.State.Flying);
                        var at = Pg.PilotWorldPosition();
                        miss = new Vector2(at.X - g.X, at.Z - g.Z).magnitude;
                        bool down = Pg.CurrentState == Paraglider.State.Settling || Pg.CurrentState == Paraglider.State.Landed;
                        tries += $" [{Pg.CurrentState}, {(good ? back : 260f):0} m, dépassé de {SN.Vector3.Dot(at - g, fwd):0} m, à {miss:0} m]";
                        if (down && (good ? miss < 90f : miss > 110f)) break;
                        back = Mathf.Clamp(back + 0.7f * SN.Vector3.Dot(at - g, fwd), 40f, 260f);
                    }
                    for (float t = 0f; t < 12f && c.Run != null && !c.Run.Entrants[0].Ended && !c.Finished; t += Dt) Step(default);
                    Wait(1f);
                    var me = c.Run?.Entrants[0];
                    Shot(good ? "montee_arrivee" : "montee_pose_loin");
                    string raw = Raw(), reason = c.OutReasonLine();
                    Check(good ? "montée du Soaring, posé à l'arrivée" : "montée du Soaring, posé trop loin", me != null && walked && !early && me.Finished == good && me.Landed && raw == "",
                        $"au décollage {walked}, {climb} ; essais{tries} ; posé à {miss:0} m, arrivé {me?.Finished}, temps {me?.FinishS:0} s, {reason} ; {raw} ; {Texts()}");
                    // Avance rapide (Y) : les IA finissent, le résultat et les pièces tombent.
                    c.RequestFastForward(false);
                    for (float t = 0f; t < 60f && c.Run != null && !c.Finished; t += Dt) Step(default);
                    Wait(1f);
                    int gain = PlayerInventory.Shared.Coins - before;
                    Shot(good ? "montee_resultat" : "montee_resultat_hors_course");
                    Check(good ? "montée du Soaring, pièces de l'arrivée" : "montée du Soaring, hors course sans pièces", c.Finished && (good ? gain > 0 : gain <= 0),
                        $"gain {gain} pièces ; " + Texts());
                    c.Stop(null);
                });
            // Mission de Chusín, même parcours : survoler le terrain ne valide plus, il faut s'y poser.
            foreach (bool good in new[] { true, false })
                _jobs.Enqueue(() =>
                {
                    Use(NewInventory(50));
                    var ms = _boot.Missions;
                    var m = MissionCatalog.Find("hike_soaring");
                    var top = _boot.Region.Poi(m.Launch);
                    var goal = _boot.Region.Poi(m.GatePois[0]);
                    var g = new SN.Vector3(goal.X, _boot.Region.GroundAt(goal.X, goal.Z), goal.Z);
                    if (_boot.CurrentMode == ValleyBootstrap.PlayMode.Glider) _boot.PlaceForLesson(_boot.Region.Poi("deco_ecole"), WingStart.Packed);
                    Wait(0.3f);
                    ms.StartMission(m);
                    Wait(1f);
                    _boot.Walker.Teleport(new SN.Vector2(top.X, top.Z - 25f), top.HeadingDeg * Mathf.Deg2Rad);
                    Wait(1f);
                    bool fly = TakeOff(out _);
                    float h = _boot.Weather.WindAt(g + new SN.Vector3(0f, 20f, 0f), (float)Pg.TimeS).X < 0f ? 90f : 270f, r = h * Mathf.Deg2Rad;   // à flanc (est ou ouest), du côté d'où vient le vent
                    var fwd = new SN.Vector3(Mathf.Sin(r), 0f, -Mathf.Cos(r));
                    _boot.StartFlightAt(g + new SN.Vector3(0f, 60f, 0f), h);
                    Wait(2f);
                    bool still = ms.Task != null && ms.Task.Status == TaskStatus.Running;
                    int c0 = PlayerInventory.Shared.Coins;
                    var p = g - fwd * (good ? 100f : -90f);
                    p.Y = _boot.Region.GroundAt(p.X, p.Z) + 15f;
                    _boot.StartFlightAt(p, h);
                    Until(90f, () => new PlayInput { Flight = new FlightInput { BrakesBothKey = Pg.HeightAboveGround() < 2.2f, BrakeFullKey = Pg.HeightAboveGround() < 1.2f } }, () => Pg.CurrentState != Paraglider.State.Flying);
                    Until(12f, () => default, () => ms.Task == null || ms.Task.Status != TaskStatus.Running);
                    Wait(0.7f);
                    var at = Pg.PilotWorldPosition();
                    float miss = new Vector2(at.X - g.X, at.Z - g.Z).magnitude;
                    Shot(good ? "chusin_pose" : "chusin_pose_loin");
                    Check(good ? "mission de Chusín, posé au but" : "mission de Chusín, posé trop loin",
                        fly && still && ms.Task != null && (good ? ms.Task.Status == TaskStatus.Succeeded : ms.Task.Status == TaskStatus.Failed && ms.Task.FailKey == "MS_FAIL_PRECISION_FAR") && Raw() == "",
                        $"envol {fly}, en cours après le survol {still}, posé à {miss:0} m ({Pg.CurrentState}), {ms.Task?.Status} {ms.Task?.FailKey}, gain {PlayerInventory.Shared.Coins - c0} pièces ; {Raw()} ; {Texts()}");
                });
        }

        // ------------------------------------------------------------------ 6. boutique

        static void Boutique()
        {
            HikeFlyGame game = null; ShopWindow shop = null;
            void Open(int coins)
            {
                if (_boot.CurrentMode == ValleyBootstrap.PlayMode.Glider) _boot.PlaceForLesson(_boot.Region.Poi("deco_ecole"), WingStart.Packed);
                var inv = NewInventory(coins);
                Use(inv);
                game = _boot.Extension as HikeFlyGame;
                game.OpenShop();
                Wait(0.2f);
                shop = typeof(HikeFlyGame).GetFields(Priv).Where(f => f.FieldType == typeof(ShopWindow)).Select(f => f.GetValue(game) as ShopWindow).FirstOrDefault(x => x != null)
                       ?? typeof(HikeFlyGame).GetFields(Priv).Select(f => f.GetValue(game)).Where(o => o != null).SelectMany(o => o.GetType().GetFields(Priv).Where(f => f.FieldType == typeof(ShopWindow)).Select(f => f.GetValue(o) as ShopWindow)).FirstOrDefault(x => x != null);
            }
            foreach (var m in WingRange.Models)
                _jobs.Enqueue(() =>
                {
                    Open(5000);
                    if (shop == null) { Check("boutique " + m.Key, false, "fenêtre introuvable"); return; }
                    var inv = PlayerInventory.Shared;
                    var bad = new List<string>();
                    foreach (var size in WingRange.Sizes)
                    {
                        string id = ShopCatalog.WingId(m.Key, size, m.Colours[m.Colours.Length - 1].Secret ? m.Colours[0].Key : m.Colours[m.Colours.Length - 1].Key);
                        if (inv.Owns(id)) continue;
                        int price = inv.PriceOf(id), c0 = inv.Coins;
                        string worn = inv.Worn(ShopSlot.Wing);
                        shop.SelectSlot(ShopSlot.Wing);
                        shop.Select(id);
                        Wait(0.05f);
                        shop.ToggleTry(); Wait(0.05f);
                        if (inv.Coins != c0 || inv.Worn(ShopSlot.Wing) != worn) bad.Add(size + " : l'essai change l'équipement ou les pièces");
                        shop.ToggleTry();
                        shop.Buy();
                        if (!inv.Owns(id)) { if (size != "M") { shop.Buy(); } }   // hors PTV : second appui demandé
                        if (!inv.Owns(id)) { shop.Buy(); }
                        if (!inv.Owns(id)) { bad.Add($"{size} : pas achetée ({price} pièces, solde {c0})"); continue; }
                        if (c0 - inv.Coins != price) bad.Add($"{size} : débit {c0 - inv.Coins} au lieu de {price}");
                    }
                    if (m.Key == "piej_cross" || m.Key == "chmick_acro") Shot("boutique_" + m.Key);
                    Check("boutique voile " + m.Key, bad.Count == 0, string.Join(" ; ", bad));
                });
            _jobs.Enqueue(() =>
            {
                Open(5000);
                var inv = PlayerInventory.Shared;
                string id = ShopCatalog.WingId("piej_cross", "M", WingRange.Models.First(x => x.Key == "piej_cross").Colours[0].Key);
                shop.SelectSlot(ShopSlot.Wing); shop.Select(id); Wait(0.05f);
                shop.Buy(); if (!inv.Owns(id)) shop.Buy();
                int c = inv.Coins, back = inv.SellPriceOf(id);
                bool wornAfterBuy = inv.Worn(ShopSlot.Wing) == id;
                shop.Select(id); shop.Sell(); if (inv.Owns(id)) shop.Sell();
                Check("boutique vente", !inv.Owns(id) && inv.Coins - c == back, $"reprise affichée {back}, créditée {inv.Coins - c}, portée après achat {wornAfterBuy}");
                Check("boutique voile portée après vente", ShopCatalog.Exists(inv.Worn(ShopSlot.Wing)) && inv.Owns(inv.Worn(ShopSlot.Wing)), inv.Worn(ShopSlot.Wing));
                inv.Coins = 0;
                shop.Select(id); shop.Buy(); shop.Buy();
                Check("boutique sans pièces", !inv.Owns(id) && inv.Coins == 0, Texts("pièce"));
                Shot("boutique_sans_pieces");
            });
            _jobs.Enqueue(() =>
            {
                Open(0);
                var g = game;
                string r1 = g.EnterSecretCode("kim_possible").ToString(), r2 = g.EnterSecretCode("kim_possible").ToString();
                Check("boutique code kim_possible", r1 != r2, "1er " + r1 + ", 2e " + r2);
            });
            foreach (int sex in new[] { 0, 1 })
            {
                _jobs.Enqueue(() =>
                {
                    Open(20000);
                    var inv = PlayerInventory.Shared;
                    inv.PilotSex = (PilotSex)sex;
                    int n = 0; var bad = new List<string>();
                    foreach (var a in ShopCatalog.All.Where(a => !a.IsWing && ShopCatalog.IsClothing(a)).GroupBy(a => a.Garment.NameKey).Select(x => x.First()))
                    {
                        if (inv.PriceOf(a.Id) <= 0 && !inv.Owns(a.Id)) continue;
                        shop.SelectSlot(a.Slot); shop.Select(a.Id);
                        if (!inv.Owns(a.Id)) { shop.Buy(); if (!inv.Owns(a.Id)) shop.Buy(); }
                        if (inv.Owns(a.Id) && inv.Worn(a.Slot) != a.Id) shop.Equip();
                        if (!inv.Owns(a.Id) || inv.Worn(a.Slot) != a.Id) bad.Add(a.Id + (inv.Owns(a.Id) ? " non porté" : " non acheté"));
                        n++;
                    }
                    _idle = 60;   // les anciens modèles de l'aperçu se détruisent en fin d'image
                    Check("boutique vêtements " + (sex == 0 ? "homme" : "femme"), bad.Count == 0, n + " modèles ; " + string.Join(", ", bad));
                });
                _jobs.Enqueue(() => Shot("boutique_vetements_" + (sex == 0 ? "homme" : "femme")));
            }

            foreach (int lang in new[] { 0, 1, 2 })
                foreach (int scale in new[] { 0, 2 })
                    _jobs.Enqueue(() =>
                    {
                        GameSettings.SetLanguage(lang);
                        GameSettings.SetTextScaleIndex(scale);
                        Open(300);
                        var cut = new HashSet<string>();
                        foreach (ShopSlot slot in Enum.GetValues(typeof(ShopSlot)))
                        {
                            if (ShopCatalog.Of(slot).Count == 0) continue;
                            shop.SelectSlot(slot); Wait(0.05f);
                            Canvas.ForceUpdateCanvases();
                            foreach (var t in UnityEngine.Object.FindObjectsByType<TextMeshProUGUI>())
                                if (Seen(t) && t.isTextTruncated) cut.Add(slot + " « " + t.text.Replace('\n', ' ') + " »");
                        }
                        shop.SelectSlot(ShopSlot.Wing); Wait(0.05f);
                        Shot($"boutique_textes_{lang}_{(scale == 0 ? 100 : 150)}");
                        string raw = Raw();
                        Check($"boutique textes langue {lang} à {(scale == 0 ? 100 : 150)} %", cut.Count == 0 && raw == "", string.Join(" ; ", cut.Take(8)) + raw);
                        GameSettings.SetLanguage(0);
                        GameSettings.SetTextScaleIndex(0);
                    });
            _jobs.Enqueue(() => { _boot.Hud.CloseOverlays(); Step(new PlayInput { MenuPressed = true }); Wait(0.2f); Check("boutique fermée par Échap", !_boot.Extension.Modal); });
        }

        // ------------------------------------------------------------------ 7. vol

        static void Vol()
        {
            MissionDef saint = MissionCatalog.All().First(m => m.Kind == MissionKind.Precision && m.Target == "atterro_saint_aile");
            foreach (int side in new[] { -1, 1 })
                _jobs.Enqueue(() =>
                {
                    Use(NewInventory(50));
                    _boot.ApplyEquipment(PlayerInventory.Shared);
                    _boot.SetWeatherOverride("calm", 11f, 5);
                    var p = _boot.Region.Poi("atterro_port");
                    _boot.StartFlightAt(new SN.Vector3(p.X, _boot.Region.GroundAt(p.X, p.Z) + 600f, p.Z), 0f);
                    Wait(5f);
                    Step(new PlayInput { CollapseLeft = side < 0, CollapseRight = side > 0 });
                    Wait(0.4f);
                    float closed = Pg.CollapsedFraction, h0 = Pg.HeadingDeg, alt0 = Pg.HeightAboveGround();
                    Shot("vol_fermeture_" + (side < 0 ? "gauche" : "droite"));
                    // Contre : frein et sellette du côté ouvert.
                    Until(4f, () => new PlayInput { Flight = side < 0 ? new FlightInput { BrakeRightKey = true, ShiftRight = 1f } : new FlightInput { BrakeLeftKey = true, ShiftLeft = 1f } }, () => Pg.CollapsedFraction < 0.03f);
                    Wait(5f);
                    Check("fermeture " + (side < 0 ? "gauche" : "droite"), closed > 0.1f && Pg.CollapsedFraction < 0.05f && Pg.CurrentState == Paraglider.State.Flying,
                        $"{closed * 100f:0} % fermé, puis {Pg.CollapsedFraction * 100f:0} % ; cap dévié de {Mathf.DeltaAngle(h0, Pg.HeadingDeg):0}°, {alt0 - Pg.HeightAboveGround():0} m perdus en 9 s");
                });
            foreach (bool good in new[] { true, false })
                _jobs.Enqueue(() =>
                {
                    Use(NewInventory(50));
                    _boot.ApplyEquipment(PlayerInventory.Shared);
                    var ms = _boot.Missions;
                    int c0 = PlayerInventory.Shared.Coins;
                    float miss = LandAt(_boot.Region.Poi(saint.Target), good ? 0f : 150f, () =>
                    {
                        _boot.PlaceForLesson(_boot.Region.Poi(saint.Launch), WingStart.Packed); Wait(0.2f);
                        ms.StartMission(saint); Wait(0.3f);
                    });
                    string state = Pg.CurrentState.ToString();
                    float settle = 0f;
                    while (settle < 12f && ms.Task != null && ms.Task.Status == TaskStatus.Running) { Step(default); settle += Dt; }
                    Wait(0.7f);
                    state += $", jugé {settle:0.0} s après le contact";
                    Shot(good ? "vol_pose_precis" : "vol_pose_rate");
                    string txt = Texts();
                    if (good) Check("posé précis", ms.Task != null && ms.Task.Status == TaskStatus.Succeeded, $"à {miss:0} m du centre, {state}, tâche {ms.Task?.Status} {ms.Task?.FailKey}, gain {PlayerInventory.Shared.Coins - c0} pièces ; {txt}");
                    else
                    {
                        // Défaut du 24/12/2026 : « Atterrissage réussi ! » s'affichait avec « Mission échouée ».
                    string bravo = Texts(Loc.Get("EVENT_LANDED").Split('!')[0].Trim());
                    Check("posé raté, message", bravo == "" && Texts("m/s") != "", bravo != "" ? bravo : Texts("m/s"));
                    Check("posé raté expliqué", ms.Task != null && ms.Task.Status == TaskStatus.Failed, $"à {miss:0} m, {state}, motif {ms.Task?.FailKey} ; {txt}");
                        Check("posé raté relance proposée", ms.CanRetryNow);
                        Step(new PlayInput { RestartLessonPressed = true });
                        _idle = 90;   // écran de chargement : il se lève au fil des images
                    }
                });
            _jobs.Enqueue(() =>
                    {
                        var ms = _boot.Missions;
                        Shot("vol_pose_rate_relance");
                        Check("posé raté relance", ms.Mission != null && ms.Task != null && ms.Task.Status == TaskStatus.Running && _boot.CurrentMode == ValleyBootstrap.PlayMode.Hike, $"{ms.Task?.Status}, {_boot.CurrentMode}");
                    });
            _jobs.Enqueue(() =>
            {
                Use(NewInventory(50));
                _boot.ApplyEquipment(PlayerInventory.Shared);
                _boot.Missions.Stop(null);
                _boot.SetWeatherOverride("calm", 11f, 5);
                const float x = -8600f, z = -900f;
                _boot.StartFlightAt(new SN.Vector3(x, Pg.LakeLevel + 25f, z), 270f);
                int n0 = Pg.WaterRecoveries;
                bool wet = Until(90f, () => default, () => Pg.OnWater);
                Wait(1f);
                string msg = Texts(), st = Pg.CurrentState.ToString();
                Shot("vol_amerrissage_1_eau");
                bool shore = Until(30f, () => default, () => Pg.WaterRecoveries > n0);
                Wait(1.5f);
                Shot("vol_amerrissage_2_berge");
                var p = Pg.PilotWorldPosition();
                Check("amerrissage : eau détectée", wet, st + " ; " + msg);
                Check("amerrissage : retour à la berge", shore && _boot.Region.GroundAt(p.X, p.Z) > Pg.LakeLevel, $"à {Vector2.Distance(new Vector2(x, z), new Vector2(p.X, p.Z)):0} m, sol {_boot.Region.GroundAt(p.X, p.Z) - Pg.LakeLevel:0.0} m au-dessus de l'eau, {Pg.CurrentState}, {Pg.Stowage} ; {Texts()}");
            });
        }

        // ------------------------------------------------------------------ 13. voltige

        delegate void Pilot(float t, LessonTask task, ref FlightInput k);

        static void WingOverKeys(float t, float t0, ref FlightInput k)
        {
            float ph = (t - t0) / 2.2f; int n = (int)ph; float frac = ph - n;
            if (frac < 0.5f) { if (n % 2 == 0) { k.BrakeRightKey = true; k.ShiftRight = 1f; } else { k.BrakeLeftKey = true; k.ShiftLeft = 1f; } }
        }

        /// <summary>Décrochage pendant une mission à balises : aucun texte l'un sur l'autre, et la voile revole mains hautes (retour client du 24/12/2026).</summary>
        static void Decro()
        {
            foreach (var (wing, lang, scale) in new[] { ("piej_vieja", 0, 0), ("piej_boree", 0, 2), ("chmick_javelot", 2, 1), ("chmick_epure", 1, 0) })
                _jobs.Enqueue(() =>
                {
                    int lang0 = Loc.LangIndex, scale0 = GameSettings.TextScaleIndex, hud0 = GameSettings.HudMode;
                    var inv = NewInventory(50);
                    string id = ShopCatalog.WingId(wing, "M", WingRange.Models.First(m => m.Key == wing).Colours[0].Key);
                    inv.GrantArticle(id); inv.Equip(id);
                    Use(inv);
                    var gates = MissionCatalog.Find("gates_cumulus");
                    _boot.PlaceForLesson(_boot.Region.Poi(gates.Launch), WingStart.Packed);
                    _boot.ApplyEquipment(inv);
                    _boot.SetWeatherOverride("calm", 11f, 5);
                    GameSettings.SetLanguage(lang); GameSettings.SetTextScaleIndex(scale); GameSettings.SetHudMode(ChMickair.Sim.Hud.HudModes.Complete);
                    _boot.Missions.StartMission(gates);
                    _boot.StartFlightForBench(700f, 90f);
                    Wait(3f);
                    var pull = new PlayInput { Flight = new FlightInput { BrakesBothKey = true, BrakeFullKey = true } };
                    string tag = wing + "_" + lang + "_" + scale;
                    int over = 0;
                    bool stall = Until(10f, () => pull, () => Pg.Stalled);
                    for (int i = 0; i < (scale == 0 ? 90 : 360); i++) Step(pull);   // décrochage bref, ou tenu longtemps
                    Shot("decro_" + tag + "_1"); over += _boot.Hud.HudOverlapCount("décrochage " + tag);
                    string t1 = Texts("CROCHAGE") + Texts("STALL") + Texts("RDIDA") + Texts("Chute") + Texts("Fermeture");
                    for (int i = 0; i < 25; i++) Step(default);
                    Shot("decro_" + tag + "_2"); over += _boot.Hud.HudOverlapCount("reprise " + tag);
                    float h = Pg.HeightAboveGround(), t0 = Time.time;
                    bool back = Until(15f, () => default, () => !Pg.Stalled && Pg.CollapsedFraction < 0.05f && Pg.Airspeed > 7f);
                    string trace = $"FlatArea {Pg.Spec.FlatArea:0.00} :";
                    bool never = true;
                    for (int i = 0; i < 20; i++) { Wait(1f); never &= !Pg.Stalled; if (i % 2 == 1) trace += $" {Pg.Vario:0.0}/{Pg.AngleOfAttackDeg:0}°/{Pg.PitchDeg:0}°/{(Pg.Stalled ? "D" : "v")}{Pg.CollapsedFraction:0.0}"; }
                    Check("mission lancée " + tag, _boot.Missions.Mission != null, trace);
                    bool flying = never && Pg.CollapsedFraction < 0.05f && Mathf.Abs(Pg.Vario) < 3f;
                    Check("décrochage en mission " + tag, stall && back && flying && over == 0 && t1 != "",
                        $"décroché {stall}, message « {t1} », chevauchements {over}, reprise {back}, vol stable 20 s après {flying} (vario {Pg.Vario:0.0}), {h - Pg.HeightAboveGround():0} m perdus");
                    _boot.Missions.Stop(null);
                    GameSettings.SetLanguage(lang0); GameSettings.SetTextScaleIndex(scale0); GameSettings.SetHudMode(hud0);
                });
        }

        static void Acro()
        {
            // Mêmes gestes que V33AcroFigureLessonsTests, mais par le jeu : météo de la leçon, dosage clavier par défaut, voile prêtée.
            Pilot WingOver() => (float t, LessonTask task, ref FlightInput k) => { if (task.Index % 2 == 0) k.ShiftLeft = 1f; else k.ShiftRight = 1f; };
            Pilot Loop()
            {
                float pull = -1f;
                return (float t, LessonTask task, ref FlightInput k) =>
                {
                    if (task.Index == 0) { k.SpeedbarKey = true; return; }
                    if (task.Index == 1 && pull < 0f) pull = t;
                    if (pull >= 0f && t - pull < 1.3f) { k.BrakesBothKey = true; k.BrakeFullKey = true; }
                };
            }
            Pilot Spiral() => (float t, LessonTask task, ref FlightInput k) =>
            {
                if (task.Index == 0) { k.SpeedbarKey = true; return; }
                if (task.Index <= 2) { k.BrakeRightKey = true; k.ShiftRight = 1f; k.SpeedbarKey = true; }
            };
            Pilot Sat(float hold)
            {
                float latch = -1f; int above = 0;
                return (float t, LessonTask task, ref FlightInput k) =>
                {
                    if (latch >= 0f)
                    {
                        if (t - latch < hold) { k.BrakesBothKey = true; k.BrakeFullKey = true; }
                        else if (t - latch < hold + 3.5f) k.SpeedbarKey = true;
                        return;
                    }
                    if (t < 2f) return;
                    if (Math.Abs(Pg.Acro.LeanSmoothDeg) >= 40f) { if (++above >= 3) { latch = t; return; } } else above = 0;
                    WingOverKeys(t, 2f, ref k);
                };
            }
            Pilot Heli() => (float t, LessonTask task, ref FlightInput k) =>
            {
                float u = t - 1f;
                if (u < 0f) return;
                if (u < 2f) { k.BrakesBothKey = true; k.BrakeFullKey = true; }
                else if (u < 8.5f) { k.BrakeLeftKey = true; k.BrakeFullKey = true; }
                else if (u < 12f) k.SpeedbarKey = true;
            };
            var figs = new (string Id, Func<Pilot> P)[]
            {
                ("av_wingover", WingOver), ("acro_looping", Loop), ("acro_spirale", Spiral), ("acro_sat", () => Sat(1.5f)), ("acro_helico", Heli), ("acro_infinity", () => Sat(9f)),
            };
            foreach (var d0 in LessonCatalog.All().Where(l => (Arg("-lecon") == null || l.Id == Arg("-lecon")) && (l.Id.StartsWith("acro") || l.Id == "av_wingover")))
            {
                var d = d0;
                var f = figs.FirstOrDefault(x => x.Id == d.Id);
                if (f.P == null) f = figs.FirstOrDefault(x => x.Id.Length > 6 && d.Id.StartsWith(x.Id.Substring(0, 7)));
                _jobs.Enqueue(() =>
                {
                    var results = new List<string>();
                    bool passed = false;
                    for (int k = 0; k < 3 && !passed; k++)
                    {
                        Use(NewInventory(50));
                        _boot.ApplyEquipment(PlayerInventory.Shared);
                        _boot.Missions.StartLesson(d);
                        Step(default);
                        var task = _boot.Missions.Task as LessonTask;
                        if (task == null) { Check("acro " + d.Id, false, "la leçon ne démarre pas ; " + Texts()); return; }
                        if (f.P == null) { Shot("acro_" + d.Id); Check("acro " + d.Id + " démarre", true, $"{task.Count} étapes, {Pg.HeightAboveGround():0} m ; pas de pilote scripté"); return; }
                        var pilot = f.P();
                        float t = 0f; bool shot = false; int best = 0;
                        for (; t < 70f && task.Status == TaskStatus.Running; t += Dt)
                        {
                            var key = new FlightInput();
                            pilot(t, task, ref key);
                            Step(new PlayInput { Flight = key });
                            best = Math.Max(best, task.Index);
                            if (!shot && task.Index >= 2) { shot = true; Shot("acro_" + d.Id); }
                        }
                        passed = task.Status == TaskStatus.Succeeded;
                        results.Add($"essai {k + 1} {task.Status} en {t:0} s, étape {best}/{task.Count}{(task.FailKey == "" ? "" : ", motif « " + Loc.Get(task.FailKey) + " »")}, {Pg.HeightAboveGround():0} m");
                    }
                    Check("acro " + d.Id + " (leçon " + (d.Index + 1) + ")", passed, string.Join(" ; ", results));
                    string raw = Raw(); if (raw != "") Check("acro " + d.Id + " textes", false, raw);
                });
            }
            _jobs.Enqueue(() =>
            {
                Until(12f, () => default, () => _boot.Extension.Modal);   // le bandeau s'efface, puis la fenêtre du moniteur s'ouvre (jeu en pause)
                if (_boot.Extension.Modal) { Step(new PlayInput { MenuPressed = true }); Wait(0.3f); }
                Check("fenêtre du moniteur fermée par Échap", !_boot.Extension.Modal && !_boot.Hud.MenuOpen, $"fenêtre {_boot.Extension.Modal}, menu {_boot.Hud.MenuOpen}, dialogue {_boot.Hud.Modal}");
                _boot.Missions.Stop(null);
                var inv = NewInventory(50);
                string id = ShopCatalog.WingId("nanard_soar", "M", WingRange.Models.First(m => m.Key == "nanard_soar").Colours[0].Key);
                inv.GrantArticle(id); inv.Equip(id);
                Use(inv); _boot.ApplyEquipment(inv);
                _boot.SetWeatherOverride("calm", 11f, 5);
                var p = _boot.Region.Poi("atterro_port");
                _boot.StartFlightAt(new SN.Vector3(p.X, _boot.Region.GroundAt(p.X, p.Z) + 800f, p.Z), 0f);
                Wait(3f);
                float brake = 0f, vmin = 99f, vz = 0f;
                bool stall = Until(10f, () => { brake = Mathf.Max(brake, Pg.BrakeLeft); vmin = Mathf.Min(vmin, Pg.Airspeed); vz = Mathf.Min(vz, Pg.Vario); return new PlayInput { Flight = new FlightInput { BrakesBothKey = true, BrakeFullKey = true } }; }, () => Pg.Stalled);
                for (int i = 0; i < 12; i++) Step(new PlayInput { Flight = new FlightInput { BrakesBothKey = true, BrakeFullKey = true } });
                string msg = Texts("CROCHAGE");
                stall &= msg != "";
                Shot("acro_decrochage_nanard");
                float h = Pg.HeightAboveGround();
                bool back = Until(12f, () => default, () => !Pg.Stalled && Pg.CollapsedFraction < 0.05f && Pg.Airspeed > 7f);
                Wait(4f);
                Check("décrochage Nanard", stall && back && Pg.CurrentState == Paraglider.State.Flying, $"voile {inv.Worn(ShopSlot.Wing)}, frein réel {brake:0.00}, vitesse mini {vmin:0.0} m/s, chute maxi {vz:0.0} m/s, décroché {stall}, message « {msg} », sortie {back}, {h - Pg.HeightAboveGround():0} m perdus");
            });
        }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
