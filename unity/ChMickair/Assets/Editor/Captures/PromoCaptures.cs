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
    public static partial class PromoCaptures
    {
        /// <summary>Images par seconde filmées : 30, ou -promoFps 60 (bande-annonce).</summary>
        static float Fps = 30f;
        const float WatchdogS = 2700f;

        sealed class Shot
        {
            public string Name;
            public float PreS, DurS;
            public Action Setup;
            public Func<float, PlayInput> Keys = _ => default;
            /// <summary>Caméra : temps (s, 0 au début de la prise) → place la caméra. Null : caméra du jeu.</summary>
            public Action<float> View;
            public int W = 1920, H = 1080;
            /// <summary>Vitesse du jeu pendant la prise (0,5 = ralenti) ; Ui : l'interface du jeu est filmée aussi.</summary>
            public float Speed = 1f;
            public bool Ui;
            /// <summary>Appelé à chaque image filmée, avant l'avance du jeu.</summary>
            public Action<float> Each;
            /// <summary>Répétition avant la prise : la trajectoire du milieu pilote-voile est relevée puis lissée, et la caméra suit cette courbe calme (Calm) au lieu d'être
            /// accrochée au pilote qui balance.</summary>
            public bool Smooth;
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
            Fps = float.TryParse(Arg("-promoFps"), out float fps) ? fps : 30f;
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
                    // Qualité Ultra fixe, sans l'enregistrer : la « qualité auto » baisse la définition quand l'ordinateur travaille.
                    typeof(GameSettings).GetField("_gfx", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).SetValue(null, GameSettings.PresetUltra);
                    GameSettings.ApplyPipeline();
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
            _boot.Clock.StepScale = 1.0;
            if (++_i >= _shots.Count) { Finish(0); return; }
            var s = _shots[_i];
            _n = 0;
            _boot.Hud.CloseOverlays();
            _calm = null;
            if (s.Smooth)
            {
                s.Setup();
                for (int k = 0; k < Mathf.RoundToInt(s.PreS * Fps); k++) Advance(s, k / Fps);
                int n = Mathf.RoundToInt(s.DurS * Fps) + 2;
                var raw = new Vector3[n];
                for (int k = 0; k < n; k++) { raw[k] = Mid(); Advance(s, s.PreS + k / Fps * s.Speed, s.Speed); }
                _calm = Smoothed(raw, CalmS * Fps);
            }
            s.Setup();
            Directory.CreateDirectory(Path.Combine(_dir, s.Name));
            // Avant la prise : quelques secondes de vol sans image.
            for (int k = 0; k < Mathf.RoundToInt(s.PreS * Fps); k++) Advance(s, k / Fps);
            _p = Target(); _v = Vector3.zero;
            Debug.Log("[Ch'Mickair] promo état : " + s.Name + " marche " + _boot.Walker.Speed.ToString("0.0") + " m/s, pause " + _boot.Clock.Paused + ", mode " + _boot.CurrentMode);
            Debug.Log("[Ch'Mickair] promo : " + s.Name);
        }

        const float CalmS = 0.9f;
        static Vector3[] _calm;
        /// <summary>Point suivi par la caméra à cette image : trajectoire lissée de la répétition.</summary>
        static Vector3 Calm() => _calm != null ? _calm[Mathf.Clamp(_n, 0, _calm.Length - 1)] : Mid();

        /// <summary>Lissage gaussien (sigma en images) ; aux bouts, la courbe est prolongée en ligne droite.</summary>
        static Vector3[] Smoothed(Vector3[] p, float sigma)
        {
            int n = p.Length, w = Mathf.CeilToInt(sigma * 2.5f), m = Mathf.Min(n - 1, Mathf.CeilToInt(sigma));
            var v0 = (p[m] - p[0]) / m; var v1 = (p[n - 1] - p[n - 1 - m]) / m;
            var o = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                var sum = Vector3.zero; float ws = 0f;
                for (int d = -w; d <= w; d++)
                {
                    int j = i + d; float g = Mathf.Exp(-0.5f * d * d / (sigma * sigma));
                    sum += g * (j < 0 ? p[0] + v0 * j : j >= n ? p[n - 1] + v1 * (j - n + 1) : p[j]); ws += g;
                }
                o[i] = sum / ws;
            }
            return o;
        }

        static void Advance(Shot s, float t, float speed = 1f)
        {
            var pg = _boot.Parapente;
            if (pg != null && _boot.CurrentMode == ValleyBootstrap.PlayMode.Glider && Arg("-promoTrace") != null && (int)(t * 2f) != (int)((t - speed / Fps) * 2f))
                Debug.Log($"[Ch'Mickair] promo vol {s.Name} t{t:0.0} V{pg.Airspeed:0.0} lean{pg.Acro.LeanSmoothDeg:0} {pg.Acro.Mode} freins {pg.BrakeLeft:0.00}/{pg.BrakeRight:0.00} G{pg.GLoad:0.0} set {pg.Spec.AcroSet} h{pg.HeightAboveGround():0}");
            _boot.Clock.StepScale = speed * (1.0 - 1e-6);   // même nombre de pas à chaque image, quelle que soit la vitesse du plan
            int sub = Fps > 45f ? 1 : 2;   // toujours 1/60 s au plus par pas
            for (int k = 0; k < sub; k++) _boot.Frame(speed / Fps / sub, s.Keys(t + k * speed / Fps / sub));
        }

        static void Tick()
        {
            var s = _shots[_i];
            // Les vues ont fait leur LateUpdate depuis le dernier pas : cadrer, filmer, puis avancer d'une image.
            var q = Target();
            _v = Vector3.Lerp(_v, (q - _p) * Fps, 0.15f * 30f / Fps);
            _p = q;
            float t = _n / Fps;
            s.Each?.Invoke(t);
            s.View?.Invoke(t);
            if (s.View == null && Arg("-promoTrace") != null)
            {
                var hm = _cam.GetComponent<ChMickair.Game.Glider.FirstPersonView>()?.Head;
                if (hm != null) Debug.Log(FormattableString.Invariant($"[Ch'Mickair] promo tete {s.Name} {_n} {hm.Offset.X:0.0000} {hm.Offset.Y:0.0000} {hm.Offset.Z:0.0000} {hm.PitchDeg:0.00} {hm.YawDeg:0.00} {hm.RollDeg:0.00} G{_boot.Parapente.GLoad:0.00}"));
            }
            if (_n > 0 && _n % _step == 0) Save(s, _n / _step);
            if (++_n > s.DurS * Fps) { Next(); return; }
            Advance(s, s.PreS + t * s.Speed, s.Speed);
        }

        static void Save(Shot s, int index)
        {
            string file = Path.Combine(_dir, s.Name, index.ToString("0000") + ".jpg");
            if (s.Ui)
            {
                var ui = HudCapture.Frame(_cam, s.W, s.H);
                File.WriteAllBytes(file, ImageConversion.EncodeToJPG(ui, 94));
                UnityEngine.Object.Destroy(ui);
                return;
            }
            if (_rt == null || _rt.width != s.W || _rt.height != s.H)
            {
                if (_rt != null) UnityEngine.Object.Destroy(_rt);
                _rt = new RenderTexture(new RenderTextureDescriptor(s.W, s.H, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4, sRGB = true });
                _tex = new Texture2D(s.W, s.H, TextureFormat.RGB24, false);
            }
            _cam.targetTexture = _rt;
            _cam.aspect = s.W / (float)s.H;
            var visor = s.View == null ? UnityEngine.Object.FindAnyObjectByType<ChMickair.Game.Glider.VisorEdge>() : null;
            if (visor != null) visor.FilmWith(_cam);
            _cam.Render();
            if (visor != null) visor.FilmWith(null);
            RenderTexture.active = _rt;
            _tex.ReadPixels(new Rect(0, 0, s.W, s.H), 0, 0);
            RenderTexture.active = null;
            _cam.targetTexture = null;
            _cam.ResetAspect();
            File.WriteAllBytes(file, ImageConversion.EncodeToJPG(_tex, 94));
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

        /// <summary>Équipe le joueur ; en vol, il est d'abord ramené à pied (le jeu ne change pas de voile en l'air).</summary>
        static void Wear(Inventory inv)
        {
            if (_boot.CurrentMode == ValleyBootstrap.PlayMode.Glider) _boot.PlaceForLesson(_boot.Region.Poi("deco_ecole"), WingStart.Packed);
            PlayerInventory.UseForTests(inv); _boot.ApplyEquipment(inv);
        }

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

        // ------------------------------------------------------------------ histoire (v0.35) : outils

        static HikeFlyGame Game => _boot.Extension as HikeFlyGame;
        static T Priv<T>(object o, string field) => (T)o.GetType().GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(o);
        static void SetPriv(object o, string field, object v) => o.GetType().GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(o, v);

        static void Cam(Vector3 pos, Vector3 look, float fov, float minAgl = 0.5f)
        {
            pos.y = Mathf.Max(pos.y, Ground(pos) + minAgl);
            _cam.fieldOfView = fov;
            _cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos));
        }

        static Vector3 OnGround(float x, float z) => new Vector3(x, Ground(new Vector3(x, 0f, z)), z);
        static Vector3 Dir(float azimuth) => Quaternion.Euler(0f, azimuth, 0f) * Vector3.forward;
        static void Run(float seconds, Func<PlayInput> keys = null) { for (int k = 0; k < seconds * 60f; k++) _boot.Frame(1f / 60f, keys == null ? default : keys()); }

        static readonly Dictionary<string, (Vector3, Quaternion)> _npcHome = new Dictionary<string, (Vector3, Quaternion)>();
        static Transform Npc(string id) => UnityEngine.Object.FindObjectsByType<NpcAnchor>().First(a => a.Id == id).transform;
        /// <summary>Déplace la figure d'un personnage pour une prise (la simulation ne change pas), tournée vers `look`.</summary>
        static Transform MoveNpc(string id, Vector3 at, Vector3 look)
        {
            var t = Npc(id);
            if (!_npcHome.ContainsKey(id)) _npcHome[id] = (t.position, t.rotation);
            var d = look - at; d.y = 0f;
            t.SetPositionAndRotation(at, Quaternion.LookRotation(d));
            HideMark(t);
            return t;
        }
        /// <summary>Cache le repère « quête à faire » au-dessus d'un personnage (gros plans).</summary>
        static void HideMark(Transform npc) { var m = npc.Find("RepereQuete"); if (m != null) m.localScale = Vector3.zero; }
        static void NpcsHome() { foreach (var kv in _npcHome) Npc(kv.Key).SetPositionAndRotation(kv.Value.Item1, kv.Value.Item2); _npcHome.Clear(); }

        /// <summary>Finit le trajet en cours (télésiège, cabine, navette) : sinon le joueur y reste assis à la prise suivante.</summary>
        static void EndRide()
        {
            for (int k = 0; k < 60 * 60 && (_boot.Lifts.Busy || _boot.Lifts.Waiting || Game.Travelling); k++) _boot.Frame(1f / 60f, new PlayInput { SkipPressed = k % 30 == 0 });
        }

        /// <summary>Le joueur à pied, en (x, z) Unity, tourné vers `look`.</summary>
        static void Stand(Vector3 at, Vector3 look)
        {
            EndRide();
            if (_boot.CurrentMode == ValleyBootstrap.PlayMode.Glider) _boot.PlaceForLesson(_boot.Region.Poi("deco_ecole"), WingStart.Packed);
            _boot.Walker.Teleport(new SN.Vector2(at.x, -at.z));
            var d = look - at;
            _boot.Walker.Heading = Mathf.Atan2(d.x, d.z);
            Run(0.6f);
        }

        // Figures : mêmes gestes que sim-tests/AcroFiguresTests.cs.
        static Func<float, PlayInput> Loop() => t =>
        {
            var k = new FlightInput();
            if (t < 6f) k.SpeedbarKey = true; else if (t < 7.3f) { k.BrakesBothKey = true; k.BrakeFullKey = true; }
            return Fly(k);
        };

        static Func<float, PlayInput> Sat(float hold)
        {
            float latch = -1f; int above = 0;
            return t =>
            {
                if (t < 0.02f) { latch = -1f; above = 0; }
                var k = new FlightInput();
                if (latch >= 0f)
                {
                    if (t - latch < hold) { k.BrakesBothKey = true; k.BrakeFullKey = true; }
                    else if (t - latch < hold + 3.5f) k.SpeedbarKey = true;
                    return Fly(k);
                }
                if (t < 2f) return Fly(k);
                if (Mathf.Abs(_boot.Parapente.Acro.LeanSmoothDeg) >= 40f) { if (++above >= 3) { latch = t; Debug.Log("[Ch'Mickair] promo : figure engagée à " + t.ToString("0.0") + " s"); return Fly(k); } } else above = 0;
                return WingOver(t);
            };
        }

        static PlayInput Heli(float t)
        {
            var k = new FlightInput();
            if (t > 1f && t < 3f) { k.BrakesBothKey = true; k.BrakeFullKey = true; }
            else if (t >= 3f && t < 10f) { k.BrakeLeftKey = true; k.BrakeFullKey = true; }
            else if (t >= 10f && t < 13.5f) k.SpeedbarKey = true;
            return Fly(k);
        }

        /// <summary>Les scènes de l'histoire : une journée dans la vallée, de l'aube au village jusqu'au soir (tools/promo_histoire.sh).</summary>
        static void Story(List<Shot> list)
        {
            var r = _boot.Region;
            Vector3 U(string id) { var p = r.Poi(id); return new Vector3(p.X, p.Y, -p.Z); }
            var va = U("saint_aile");
            const float lx = -5700f, lz = -1500f;   // au-dessus du lac, devant Port-Thermique

            list.Add(new Shot { Name = "h_aube", PreS = 0f, DurS = 7f,
                Setup = () => { Wear(Gear("")); _boot.SetWeatherOverride("calm", 8.1f, 5); Stand(va + Dir(200f) * 30f, va); },
                View = t => Cam(va + Dir(135f - 4f * t) * (165f - 9f * t) + Vector3.up * (52f - 4.5f * t), va + Vector3.up * 14f, 48f) });
            list.Add(new Shot { Name = "h_bus", PreS = 0f, DurS = 6f,
                Setup = () =>
                {
                    Wear(Gear("")); _boot.SetWeatherOverride("calm", 8f, 5);
                    var st = _boot.Shuttle.Stops["atterro_saint_aile"].Pos;
                    Stand(Conv.ToUnity(st), va);
                    Debug.Log("[Ch'Mickair] promo bus : " + Game.DepartShuttle("atterro_saint_aile", "saint_aile"));
                    for (int k = 0; k < 60 * 400 && !(Priv<bool>(Game, "_shuttling") && _boot.Walker.VehicleRemainingS < 14f && _boot.Walker.VehicleRemainingS > 0f); k++) _boot.Frame(1f / 60f, default);
                    SetPriv(Game, "_travelIndex", 0);
                    Debug.Log("[Ch'Mickair] promo bus : en route, reste " + _boot.Walker.VehicleRemainingS);
                },
                View = t => { if (Game.VehicleView(out var c, out float h, out _)) { _busAt = c; _busH = h; } Cam(_busAt + Dir(_busH + 38f + 5f * t) * 9.5f + Vector3.up * 1.6f, _busAt + Vector3.up * 0.3f, 52f, 0.9f); } });
            list.Add(new Shot { Name = "h_village", PreS = 1.2f, DurS = 6f, Keys = t => new PlayInput { Move = new Vector2(0f, 1f) },
                Setup = () => { Wear(Gear("")); _boot.SetWeatherOverride("calm", 9f, 5); Stand(va + Dir(230f) * 24f, va + Dir(50f) * 60f); },
                View = t => Look(_boot.Walker.Heading * Mathf.Rad2Deg + 196f + 3f * t, 9f, 5.2f, 1.2f, 58f, 0.38f, 0.42f, 0.6f) });
            // Portraits : le joueur est à deux pas, ils le regardent et lui parlent.
            foreach (var (id, hour, az) in new[] { ("lucie", 9.5f, 28f), ("marcel", 10f, -26f), ("organisateur", 9.5f, -28f), ("aubin", 17f, 26f), ("vendeur", 10f, 28f), ("elena", 10f, -26f), ("bruno", 10f, 26f) })
                list.Add(new Shot { Name = "h_" + id, PreS = 2.5f, DurS = 4f,
                    Setup = () => { Wear(Gear("")); _boot.SetWeatherOverride("calm", hour, 5); var n = Npc(id); HideMark(n); Stand(n.position + n.forward * 2.9f, n.position); },
                    View = t => { var n = Npc(id); var hd = n.position + Vector3.up * 1.52f; Cam(hd + Quaternion.Euler(0f, az, 0f) * n.forward * (1.95f - 0.07f * t) + Vector3.up * 0.02f, hd + n.right * -0.1f * Mathf.Sign(az), 34f); } });
            list.Add(new Shot { Name = "h_boutique", PreS = 0.6f, DurS = 6f, Ui = true,
                Setup = () =>
                {
                    var inv = Gear(""); inv.Coins = 900; Wear(inv); _boot.SetWeatherOverride("calm", 10f, 5);
                    var n = Npc("vendeur"); Stand(n.position + n.forward * 2.4f, n.position);
                    Game.OpenShop();
                    SetPriv(Priv<ChMickair.Game.Shop.ShopWindow>(Game, "_shop"), "_inv", inv);
                },
                Each = t =>
                {
                    var shop = Priv<ChMickair.Game.Shop.ShopWindow>(Game, "_shop");
                    string[] show = { "chmick_acro", "piej_cross", "chmick_vortex", "chmick_cometa", "chmick_pivot", "chmick_acro" };
                    int i = Mathf.Min(show.Length - 1, (int)(t / 0.97f));
                    if (i == _shopAt) return;
                    _shopAt = i;
                    shop.SelectSlot(ShopSlot.Wing);
                    shop.Select(ShopCatalog.WingId(show[i], "M", WingRange.Models.First(m => m.Key == show[i]).Colours[i == 5 ? 1 : 0].Key));
                } });
            list.Add(new Shot { Name = "h_ecole", PreS = 0.2f, DurS = 7f,
                Keys = t =>
                {
                    var pg = _boot.Parapente;
                    bool temper = pg.CurrentState == Paraglider.State.Inflating && pg.InflationRate > 0.9f;
                    return new PlayInput { Move = new Vector2(0f, 1f), Flight = new FlightInput { MoveForward = 1f, BrakesBothKey = temper } };
                },
                Setup = () =>
                {
                    Game.CloseWindow(); GameSettings.SetThermalViz(0); Wear(Gear("")); _boot.SetWeatherOverride("calm", 10.5f, 5);
                    _boot.PlaceForLesson(r.Poi("deco_ecole"), WingStart.Spread);
                    float h = r.Poi("deco_ecole").HeadingDeg;
                    var p = Target(); var at = p + Dir(h + 80f) * 3.4f;
                    MoveNpc("moniteur", OnGround(at.x, at.z), p);
                    _ecole = p;
                },
                View = t => { float h = r.Poi("deco_ecole").HeadingDeg; _look = Vector3.Lerp(_ecole, _p, 0.75f) + Vector3.up * 1.7f; Cam(_ecole + Dir(h + 105f) * 8.5f + Dir(h) * (0.6f * t) + Vector3.up * 1.3f, _look, 58f, 0.7f); } });
            list.Add(new Shot { Name = "h_siege", PreS = 0f, DurS = 5f,
                Setup = () =>
                {
                    NpcsHome();
                    var inv = Gear(""); inv.Add("cable_pass"); inv.Coins = 500; Wear(inv); _boot.SetWeatherOverride("calm", 11f, 5);
                    var l = _boot.Lifts.Lines.First(x => x.Spec.Id == ChairliftCatalog.VenturiId);
                    Stand(Conv.ToUnity(l.Bottom), Conv.ToUnity(l.Top));
                    _boot.Lifts.Board(l, true);
                    for (int k = 0; k < 60 * 300 && !_boot.Lifts.Riding; k++) _boot.Frame(1f / 60f, default);
                    Run(34f);
                },
                View = t => { Game.VehicleView(out var c, out float h, out _); Cam(c + Dir(h + 38f + 6f * t) * 5.2f + Vector3.up * 1.1f, c + Vector3.up * 0.2f, 56f, 1f); } });
            list.Add(new Shot { Name = "h_cable", PreS = 0f, DurS = 6f,
                Setup = () =>
                {
                    EndRide(); _boot.TeleportTo(r.Poi("saint_aile"));
                    var inv = Gear(""); inv.Add("cable_pass"); Wear(inv); _boot.SetWeatherOverride("calm", 11f, 5);
                    var l = _boot.Lifts.Cable;
                    Stand(Conv.ToUnity(l.BoardPoint(true)), Conv.ToUnity(l.Top));
                    _boot.Lifts.Board(l, true);
                    for (int k = 0; k < 60 * 300 && !_boot.Lifts.Riding; k++) _boot.Frame(1f / 60f, default);
                    for (int k = 0; k < 60 * 600 && _boot.Lifts.Progress < l.Length * 0.45f; k++) _boot.Frame(1f / 60f, default);
                    Debug.Log("[Ch'Mickair] promo câble : " + _boot.Lifts.Progress + " / " + l.Length);
                },
                View = t => { Game.VehicleView(out var c, out float h, out _); Cam(c + Dir(h - 30f + 7f * t) * 13f + Vector3.up * (4.5f - 0.3f * t), c, 55f, 2f); } });
            list.Add(new Shot { Name = "h_marche", PreS = 1.5f, DurS = 6f, Keys = t => new PlayInput { Move = new Vector2(0f, 1f) },
                Setup = () =>
                {
                    EndRide(); _boot.TeleportTo(r.Poi("deco_cumulus")); Wear(Gear("")); _boot.SetWeatherOverride("calm", 12f, 5);
                    var route = _boot.Trails.RouteToPoi(r.PoiPosition("deco_cumulus"), "pic_cumulus");
                    var a = Conv.ToUnity(route[Mathf.Min(route.Count - 2, route.Count * 6 / 10)]); var b = Conv.ToUnity(route[Mathf.Min(route.Count - 1, route.Count * 6 / 10 + 2)]);
                    Stand(a, b);
                },
                View = t => Look(_boot.Walker.Heading * Mathf.Rad2Deg + 158f + 5f * t, 10f, 7.5f + 0.8f * t, 1.2f, 55f, 0.4f, 0.4f, 0.6f) });
            list.Add(new Shot { Name = "h_deco", PreS = 0.4f, DurS = 16f,
                Keys = t =>
                {
                    var pg = _boot.Parapente;
                    bool temper = pg.CurrentState == Paraglider.State.Inflating && pg.InflationRate > 0.9f;
                    return new PlayInput { Move = new Vector2(0f, 1f), Flight = new FlightInput { MoveForward = 1f, BrakesBothKey = temper || (pg.CurrentState == Paraglider.State.Ground && pg.Airspeed > 7f && t % 1.2f < 0.5f) } };
                },
                Setup = () => { EndRide(); GameSettings.SetThermalViz(0); Wear(Gear("")); _boot.SetWeatherOverride("calm", 12f, 5); _boot.PlaceForLesson(r.Poi("deco_cumulus"), WingStart.Spread); },
                View = t => Look(r.Poi("deco_cumulus").HeadingDeg + 150f - 5.5f * t, 7f, 13f + 0.35f * t, 2.4f, 58f) });
            list.Add(new Shot { Name = "h_survol", PreS = 2f, DurS = 6f, Keys = t => Fly(new FlightInput { SpeedbarKey = true }),
                Setup = () => { GameSettings.SetThermalViz(0); Wear(Gear("")); Air("calm", 13f, 6500f - 190f, 920f, 653f + 78f, 90f); },
                View = t => Look(90f + 150f + 3f * t, 26f, 15f, 1.5f, 66f, 0.5f, 0.62f) });

            // Voltige : au-dessus du lac, en fin d'après-midi.
            void Acro(string name, string wing, PilotSex sex, float y, float hour, float pre, float dur, Func<float, PlayInput> keys, Action<float> view, float speed = 1f, Action after = null)
                => list.Add(new Shot { Name = name, PreS = pre, DurS = dur, Keys = keys, View = view, Speed = speed,
                    Setup = () => { NpcsHome(); GameSettings.SetThermalViz(0); GameSettings.SetViewMode(true, view == null ? 0 : 1); Wear(Gear(wing, sex)); Air("calm", hour, lx, lz, y, 90f); after?.Invoke(); } });
            Acro("h_wingover", "", PilotSex.Man, 1080f, 17.5f, 6.5f, 8f, WingOver, t => Look(255f - 7f * t, 8f, 12f, 1.8f, 62f));
            Acro("h_spirale", "chmick_vortex", PilotSex.Woman, 1300f, 17f, 6f, 5f, Spiral, t => Look(120f + 26f * t, 34f, 12f, 1.2f, 64f));
            Acro("h_heli", "chmick_pivot", PilotSex.Woman, 1150f, 17f, 3.4f, 5f, Heli, t => Look(60f + 8f * t, 4f, 12f, 2.6f, 62f));
            Acro("h_sat", "chmick_acro", PilotSex.Man, 1150f, 17.8f, 6.2f, 8f, Sat(3f), t => Look(250f + 6f * t, 8f, 13f, 0.8f, 64f), 0.65f);
            Acro("h_loop", "chmick_vortex", PilotSex.Woman, 1150f, 17.8f, 5.6f, 8f, Loop(), t => Look(4f + 5f * t, 4f, 14.5f, 1.6f, 64f), 0.55f);
            Acro("h_loopfpv", "chmick_vortex", PilotSex.Woman, 1150f, 17.8f, 6.2f, 4.5f, Loop(), null, 0.9f);
            Acro("h_infinity", "chmick_acro", PilotSex.Man, 1350f, 18.0f, 6.6f, 14f, Sat(9f), t => Look(240f + 11f * t, 6f + 1.5f * t, 14f, 0f, 64f), 0.8f);

            // Le soir : la vallée te connaît.
            list.Add(new Shot { Name = "h_soir", PreS = 1f, DurS = 9f,
                Setup = () =>
                {
                    _boot.TeleportTo(r.Poi("saint_aile")); Wear(Gear("")); _boot.SetWeatherOverride("calm", 18.6f, 5);
                    // Sur la place, devant l'église.
                    var church = _boot.Layout.Buildings.Where(x => x.Kind == BuildingKind.Church).OrderBy(x => Vector3.Distance(Conv.ToUnity(x.Pos), va)).First();
                    var cp = Conv.ToUnity(church.Pos);
                    var away = va - cp; away.y = 0f; away = away.magnitude > 5f ? away.normalized : Dir(120f);
                    _feteAz = Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg;
                    var c = OnGround(cp.x + away.x * 30f, cp.z + away.z * 30f);
                    Stand(c, cp);
                    string[] ids = { "lucie", "marcel", "vendeur", "organisateur", "moniteur", "elena", "bruno", "julia", "gaspard", "flavie", "aubin" };
                    for (int i = 0; i < ids.Length; i++)
                    {
                        float a = _feteAz + 180f + Mathf.Lerp(-105f, 105f, i / (ids.Length - 1f));
                        var at = c + Dir(a) * (2.9f + 0.7f * (i % 2));
                        MoveNpc(ids[i], OnGround(at.x, at.z), c);
                    }
                },
                View = t => { var c = Target(); float e = Mathf.SmoothStep(0f, 1f, t / 9f); Cam(c + Dir(_feteAz + 20f - 26f * e) * Mathf.Lerp(3.2f, 10.5f, e) + Vector3.up * Mathf.Lerp(1.9f, 3.6f, e), c + Vector3.up * Mathf.Lerp(1.35f, 2.6f, e), 55f, 1.4f); } });
        }

        static Vector3 _busAt, _ecole, _look;
        static float _busH, _feteAz;
        static int _shopAt = -1;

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
            Story(list);
            Trailer(list);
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
