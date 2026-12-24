using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.UI;
using ChMickair.Game.World;
using ChMickair.Game.Play;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using SN = System.Numerics;

// Séquences filmées du jeu (vidéo de promotion, fond de l'écran titre) : la scène Vallée en LECTURE, des vols scriptés avec les
// mêmes touches que le joueur, une caméra libre, une image JPG par 1/30 s dans <-captureDir>/<séquence>/0001.jpg…
// Lancer SANS -quit et sans -nographics :
//   Unity -batchmode -projectPath unity/ChMickair -executeMethod ChMickair.EditorTools.PromoCaptures.Run -captureDir D
//         [-promoShots wingover,loop] [-promoStep 10 : une image sur 10, pour régler les cadrages]
// Montage : tools/promo_video3.sh.
namespace ChMickair.EditorTools
{
    public static class PromoCaptures
    {
        const float Fps = 30f;
        const float WatchdogS = 1500f;

        sealed class Shot
        {
            public string Name;
            public float PreS, DurS;
            public Action Setup;
            public Func<float, PlayInput> Keys = _ => default;
            /// <summary>Caméra : temps (s, 0 au début de la prise) → place la caméra. Null : caméra du jeu.</summary>
            public Action<float> View;
            public int W = 1920, H = 1080;
        }

        static string _dir;
        static ValleyBootstrap _boot;
        static Camera _cam;
        static List<Shot> _shots;
        static int _i = -1, _n, _step = 1, _warm, _lastFrame = -1;
        static System.Diagnostics.Stopwatch _watch;
        static bool _savedEnabled, _savedRun;
        static EnterPlayModeOptions _savedOptions;
        static int _savedViewAir, _savedViewFoot, _savedViz;
        static Vector3 _p, _v;      // pilote lissé (repère Unity) et sa vitesse
        static RenderTexture _rt;
        static Texture2D _tex;

        public static void Run()
        {
            _dir = Path.GetFullPath(Arg("-captureDir") ?? Path.Combine(Application.dataPath, "../Captures/promo"));
            Directory.CreateDirectory(_dir);
            _step = int.TryParse(Arg("-promoStep"), out int st) ? Mathf.Max(1, st) : 1;
            _savedEnabled = EditorSettings.enterPlayModeOptionsEnabled;
            _savedOptions = EditorSettings.enterPlayModeOptions;
            _savedRun = Application.runInBackground;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            Application.runInBackground = true;
            _savedViewAir = GameSettings.ViewMode(true);
            _savedViewFoot = GameSettings.ViewMode(false);
            _savedViz = (int)GameSettings.ThermalViz;
            PlayerInventory.UseForTests(Gear("chmick_acro"));   // jamais la vraie partie du joueur
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            // Pas de rechargement des scripts pendant le tournage : il effacerait la simulation en cours.
            EditorApplication.LockReloadAssemblies();
            AssetDatabase.DisallowAutoRefresh();
            _watch = System.Diagnostics.Stopwatch.StartNew();
            EditorApplication.update += Pump;
            EditorApplication.isPlaying = true;
        }

        static void Pump()
        {
            try
            {
                if (_watch.Elapsed.TotalSeconds > WatchdogS) { Debug.LogError("[Ch'Mickair] promo : temps dépassé."); Finish(2); return; }
                if (!EditorApplication.isPlaying || Time.frameCount == _lastFrame) return;
                _lastFrame = Time.frameCount;
                Time.captureDeltaTime = 1f / Fps;
                if (_warm++ < 60) return;
                if (_boot == null)
                {
                    _boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
                    _boot.Scripted = true;
                    _cam = _boot.Cam;
                    AudioListener.volume = 0f;
                    QualitySettings.vSyncCount = 0;
                    Application.targetFrameRate = -1;
                    QualitySettings.shadowDistance = Mathf.Max(QualitySettings.shadowDistance, 400f);
                    var only = Arg("-promoShots")?.Split(',');
                    _shots = Build().Where(s => only == null || only.Contains(s.Name)).ToList();
                    Next();
                    return;
                }
                Tick();
            }
            catch (Exception e) { Debug.LogError("[Ch'Mickair] promo : " + e); Finish(1); }
        }

        static void Next()
        {
            if (++_i >= _shots.Count) { Finish(0); return; }
            var s = _shots[_i];
            _n = 0;
            _boot.Hud.CloseOverlays();
            s.Setup();
            Directory.CreateDirectory(Path.Combine(_dir, s.Name));
            // Avant la prise : quelques secondes de vol sans image.
            for (int k = 0; k < Mathf.RoundToInt(s.PreS * Fps); k++) Advance(s, k / Fps);
            _p = Target(); _v = Vector3.zero;
            Debug.Log("[Ch'Mickair] promo état : " + s.Name + " marche " + _boot.Walker.Speed.ToString("0.0") + " m/s, pause " + _boot.Clock.Paused + ", mode " + _boot.CurrentMode);
            Debug.Log("[Ch'Mickair] promo : " + s.Name);
        }

        static void Advance(Shot s, float t)
        {
            for (int k = 0; k < 2; k++) _boot.Frame(0.5f / Fps, s.Keys(t + k * 0.5f / Fps));
        }

        static void Tick()
        {
            var s = _shots[_i];
            // Les vues ont fait leur LateUpdate depuis le dernier pas : cadrer, filmer, puis avancer d'une image.
            var q = Target();
            _v = Vector3.Lerp(_v, (q - _p) * Fps, 0.15f);
            _p = q;
            float t = _n / Fps;
            s.View?.Invoke(t);
            if (_n > 0 && _n % _step == 0) Save(s, _n / _step);
            if (++_n > s.DurS * Fps) { Next(); return; }
            Advance(s, s.PreS + t);
        }

        static void Save(Shot s, int index)
        {
            if (_rt == null || _rt.width != s.W || _rt.height != s.H)
            {
                if (_rt != null) UnityEngine.Object.Destroy(_rt);
                _rt = new RenderTexture(new RenderTextureDescriptor(s.W, s.H, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4, sRGB = true });
                _tex = new Texture2D(s.W, s.H, TextureFormat.RGB24, false);
            }
            _cam.targetTexture = _rt;
            _cam.aspect = s.W / (float)s.H;
            _cam.Render();
            RenderTexture.active = _rt;
            _tex.ReadPixels(new Rect(0, 0, s.W, s.H), 0, 0);
            RenderTexture.active = null;
            _cam.targetTexture = null;
            _cam.ResetAspect();
            File.WriteAllBytes(Path.Combine(_dir, s.Name, index.ToString("0000") + ".jpg"), ImageConversion.EncodeToJPG(_tex, 94));
        }

        static void Finish(int code)
        {
            EditorApplication.update -= Pump;
            Time.captureDeltaTime = 0f;
            GameSettings.SetViewMode(true, _savedViewAir);
            GameSettings.SetViewMode(false, _savedViewFoot);
            GameSettings.SetThermalViz(_savedViz);
            try { if (EditorApplication.isPlaying) EditorApplication.isPlaying = false; } catch (Exception) { }
            EditorSettings.enterPlayModeOptions = _savedOptions;
            EditorSettings.enterPlayModeOptionsEnabled = _savedEnabled;
            Application.runInBackground = _savedRun;
            EditorApplication.UnlockReloadAssemblies();
            AssetDatabase.AllowAutoRefresh();
            Debug.Log("[Ch'Mickair] promo terminée (" + code + ") : " + _watch.Elapsed.TotalSeconds.ToString("0") + " s → " + _dir);
            EditorApplication.Exit(code);
        }

        // ------------------------------------------------------------------ outils de prise de vue

        static Inventory Gear(string wing, PilotSex sex = PilotSex.Man, params string[] more)
        {
            var inv = new Inventory { Coins = 100, PilotName = "Ch'Mick", PilotSex = sex, Mode = InventoryMode.Simple };
            // « » : la voile d'origine (orange et bleu nuit, les couleurs de la marque).
            string id = wing == "" ? ShopCatalog.DefaultWing : ShopCatalog.WingId(wing, "M", WingRange.Models.First(m => m.Key == wing).Colours[0].Key);
            foreach (var a in new[] { id }.Concat(more))
                if (ShopCatalog.Exists(a)) { inv.GrantArticle(a); inv.Equip(a); }
                else Debug.LogWarning("[Ch'Mickair] promo : article inconnu " + a);
            return inv;
        }

        static void Wear(Inventory inv) { PlayerInventory.UseForTests(inv); _boot.ApplyEquipment(inv); }

        static Vector3 Target()
        {
            if (_boot.CurrentMode == ValleyBootstrap.PlayMode.Glider) return Conv.ToUnity(_boot.Parapente.PilotWorldPosition());
            var hv = HikerView.Current;
            return hv != null ? hv.transform.position : Conv.ToUnity(_boot.Walker.Position);
        }

        static float Ground(Vector3 p) => _boot.Region.GroundAt(p.x, -p.z);

        /// <summary>Caméra à `dist` m du pilote dans la direction (azimut monde, élévation), visant `lift` m au-dessus de lui ;
        /// `fx` : place du pilote en largeur (0 gauche, 0,5 centre).</summary>
        static void Look(float azimuth, float elevation, float dist, float lift, float fov, float fx = 0.5f, float fy = 0.5f, float minAgl = 1.2f)
        {
            var aim = _p + Vector3.up * lift;
            var pos = aim + Quaternion.Euler(-elevation, azimuth, 0f) * Vector3.forward * dist;
            pos.y = Mathf.Max(pos.y, Ground(pos) + minAgl);
            _cam.fieldOfView = fov;
            float h = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad), w = h * _shots[_i].W / _shots[_i].H;
            var rot = Quaternion.LookRotation(aim - pos) * Quaternion.Euler(Mathf.Atan((fy - 0.5f) * 2f * h) * -Mathf.Rad2Deg, -Mathf.Atan((fx - 0.5f) * 2f * w) * Mathf.Rad2Deg, 0f);
            _cam.transform.SetPositionAndRotation(pos, rot);
        }

        static void Air(string weather, float hour, float x, float z, float y, float heading)
        {
            _boot.SetWeatherOverride(weather, hour, 5);
            _boot.StartFlightAt(new SN.Vector3(x, y, z), heading);
        }

        static PlayInput Fly(FlightInput f) => new PlayInput { Flight = f };

        // Pilotes scriptés : les mêmes que les bancs d'essai (sim-tests/AcroFiguresTests.cs).
        static PlayInput WingOver(float t)
        {
            var k = new FlightInput();
            if (t > 2f)
            {
                float ph = (t - 2f) / 2.2f; int n = (int)ph;
                if (ph - n < 0.5f) { if (n % 2 == 0) { k.BrakeRightKey = true; k.ShiftRight = 1f; } else { k.BrakeLeftKey = true; k.ShiftLeft = 1f; } }
            }
            return Fly(k);
        }

        static PlayInput Spiral(float t)
        {
            var k = new FlightInput();
            if (t > 1f) { k.BrakeRightKey = true; k.ShiftRight = 1f; }
            return Fly(k);
        }

        static PlayInput Thermal(float t) => Fly(new FlightInput { BrakeRightKey = true, ShiftRight = 0.6f });
        static PlayInput Walk(float t) => new PlayInput { Move = new Vector2(0f, 1f), Run = t > 1f };

        static List<Shot> Build()
        {
            const float lakeX = -8600f, lakeZ = -900f;
            var r = _boot.Region;
            Poi P(string id) => r.Poi(id);
            float couloir = P("deco_couloir_speedfly").HeadingDeg, h0 = couloir * Mathf.Deg2Rad;
            var list = new List<Shot>();

            list.Add(new Shot { Name = "wingover", PreS = 6f, DurS = 8f, Keys = WingOver, W = 2560, H = 1440,
                Setup = () => { Wear(Gear("chmick_acro")); Air("calm", 17f, lakeX + 600f, lakeZ, 1500f, 270f); },
                View = t => Look(320f - 6f * t, -5f, 13f, 2.6f, 52f) });
            // Fond de l'écran titre : le pilote à droite, sous la voile entière, en virage, montagnes derrière (tools/title_background.py).
            foreach (int w in new[] { 2560, 2520 })
                list.Add(new Shot { Name = w == 2560 ? "titre" : "titre21", PreS = 6f, DurS = 8f, Keys = WingOver, W = w, H = w == 2560 ? 1440 : 1080,
                    Setup = () => { Wear(Gear("")); Air("calm", 16.5f, lakeX + 900f, lakeZ + 200f, 1250f, 270f); },
                    View = t => Look(238f, 0f, 14f, 3f, 50f, 0.69f, 0.5f) });
            list.Add(new Shot { Name = "wingover2", PreS = 9f, DurS = 7f, Keys = WingOver,
                Setup = () => { Wear(Gear("chmick_vortex", PilotSex.Woman)); Air("calm", 11f, lakeX + 900f, lakeZ, 1100f, 270f); },
                View = t => Look(60f + 6f * t, 6f, 13f, 2.4f, 55f) });
            list.Add(new Shot { Name = "spirale", PreS = 5f, DurS = 6f, Keys = Spiral,
                Setup = () => { Wear(Gear("chmick_pivot", PilotSex.Woman)); Air("calm", 11f, lakeX, lakeZ, 1700f, 270f); },
                View = t => Look(120f + 10f * t, 30f, 13f, 2f, 55f) });
            list.Add(new Shot { Name = "speedfly", PreS = 1f, DurS = 8f,
                Setup = () =>
                {
                    GameSettings.SetViewMode(true, 1);
                    Wear(Gear("chmick_cometa", PilotSex.Man));
                    float x = P("deco_couloir_speedfly").X + Mathf.Sin(h0) * 220f, z = P("deco_couloir_speedfly").Z - Mathf.Cos(h0) * 220f;
                    Air("calm", 11f, x, z, r.GroundAt(x, z) + 20f, couloir);
                },
                View = t => Look(couloir + 180f + 25f - 5f * t, 6f, 13f, 1.8f, 60f) });
            list.Add(new Shot { Name = "thermique", PreS = 1f, DurS = 8f, Keys = Thermal,
                Setup = () =>
                {
                    Wear(Gear("piej_cross", PilotSex.Woman));
                    _boot.TeleportTo(P("deco_alpages"));
                    _boot.SetWeatherOverride("cross_day", 13f, 5);
                    for (int k = 0; k < 60; k++) _boot.Frame(1f / 60f, default);
                    GameSettings.SetThermalViz(2);
                    var at = _boot.Walker.Position;
                    var th = _boot.Weather.Thermals.Active.Where(m => m.EndAge <= 0f && m.Strength > 1.5f && m.Top - m.Bottom > 250f)
                        .OrderBy(m => SN.Vector2.Distance(new SN.Vector2(m.X, m.Z), new SN.Vector2(at.X, at.Z))).First();
                    float y = th.Bottom + (th.Top - th.Bottom) * 0.55f;
                    var c = ThermalField.CenterAt(th, y);
                    _boot.StartFlightAt(new SN.Vector3(c.X - 40f, y, c.Y), 0f);
                },
                View = t => Look(200f + 7f * t, 4f, 25f, 5f, 58f) });
            list.Add(new Shot { Name = "decollage", PreS = 0.4f, DurS = 14f,
                Keys = t =>
                {
                    var pg = _boot.Parapente;
                    bool temper = pg.CurrentState == Paraglider.State.Inflating && pg.InflationRate > 0.9f;
                    return new PlayInput { Move = new Vector2(0f, 1f), Flight = new FlightInput { MoveForward = 1f, BrakesBothKey = temper || (pg.CurrentState == Paraglider.State.Ground && pg.Airspeed > 7f && t % 1.2f < 0.5f) } };
                },
                Setup = () => { GameSettings.SetThermalViz(0); Wear(Gear("niko_bio")); _boot.SetWeatherOverride("calm", 11f, 5); _boot.PlaceForLesson(P("deco_alpages"), WingStart.Spread); },
                View = t => Look(P("deco_alpages").HeadingDeg + 62f, 3f, 13f, 2.2f, 55f) });
            list.Add(new Shot { Name = "rando", PreS = 1.5f, DurS = 5f, Keys = Walk,
                Setup = () => { Wear(Gear("niko_bio", PilotSex.Woman)); _boot.SetWeatherOverride("calm", 9f, 5); _boot.PlaceForLesson(P("deco_alpages"), WingStart.Packed); for (int k = 0; k < 60; k++) _boot.Frame(1f / 60f, default); },
                View = t => Look(_boot.Walker.Heading * Mathf.Rad2Deg + 150f + 5f * t, 5f, 4.6f, 1.1f, 55f, 0.4f, 0.42f, 0.4f) });
            list.Add(new Shot { Name = "velo", PreS = 1.5f, DurS = 5f, Keys = Walk,
                Setup = () =>
                {
                    Wear(Gear("niko_bio", PilotSex.Woman));
                    _boot.SetWeatherOverride("calm", 9f, 5);
                    _boot.PlaceForLesson(P("deco_ecole"), WingStart.Packed);
                    for (int k = 0; k < 40; k++) _boot.Frame(1f / 60f, default);
                    (_boot.Extension as HikeFlyGame)?.EnterSecretCode("bicicleta");
                    for (int k = 0; k < 30; k++) _boot.Frame(1f / 60f, default);
                    for (int j = 0; j < 3 && !_boot.Walker.Riding; j++)
                    {
                        _boot.Frame(1f / 60f, new PlayInput { BikePressed = true });
                        for (int k = 0; k < 24; k++) _boot.Frame(1f / 60f, default);
                    }
                },
                View = t => Look(_boot.Walker.Heading * Mathf.Rad2Deg + 60f - 6f * t, 4f, 5.2f, 1f, 50f, 0.5f, 0.45f, 0.4f) });
            list.Add(new Shot { Name = "multi", PreS = 0f, DurS = 9f,
                Keys = t => Fly(new FlightInput { SpeedbarKey = true }),
                Setup = () =>
                {
                    Wear(Gear("piej_cross"));
                    _boot.Online.CreateLocalRoom("Ch'Mick", new NetSessionConfig { Discipline = "slalom", DurationS = 300, Rounds = 1, Laps = 1, AiCount = 0 }, 5);
                    for (int k = 0; k < 240; k++) _boot.Frame(1f / 60f, default);
                    Debug.Log("[Ch'Mickair] promo multi : lancement " + _boot.Online.Client.Launch());
                    for (int k = 0; k < 60 * 5; k++) _boot.Frame(1f / 60f, default);
                },
                View = t => Look(_boot.Parapente.HeadingDeg + 180f + 12f, 6f, 17f, 3f, 62f, 0.32f) });
            list.Add(new Shot { Name = "soir", PreS = 3f, DurS = 9f,
                Setup = () => { if (_boot.Online.Active) _boot.Online.Leave(); Wear(Gear("niko_bio")); Air("calm", 19.3f, lakeX + 1500f, lakeZ, 1250f, 270f); },
                View = t => Look(90f + 3f * t, 3f, 24f - t, 3f, 50f) });
            return list;
        }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
