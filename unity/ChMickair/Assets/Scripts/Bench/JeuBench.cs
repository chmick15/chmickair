using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Unity.Profiling;
using ChMickair.Game.Glider;
using ChMickair.Game.Play;
using ChMickair.Sim;
using ChMickair.Game.UI;
using ChMickair.Vegetation;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Banc d'essai du JEU dans le BUILD JOUEUR : temps d'image par système, dans trois situations.
//   <app>/Contents/MacOS/ChMickair -screen-width 1600 -screen-height 900 --bench-jeu=village|decollage|vol
// (une situation par lancement ; fenêtre 1600 × 900 ; vSync coupé). Pour chaque situation : une mesure de référence
// (tous les systèmes), puis une mesure par système coupé (terrain, forêt, villages, ciel et nuages, HUD, voile).
// Le coût d'un système = image de référence − image sans ce système ; « voile » = tissu + suspentes + pilote.
// Journal : « [Ch'Mickair] BancJeu … ». Sans l'argument, rien ne se passe.
//   village    : à pied, 3e personne, au village de Saint-Aile, à l'arrêt.
//   decollage  : au décollage des Alpages, voile étalée et prête (3e personne).
//   vol        : en vol à 300 m au-dessus du décollage des Alpages, 1re personne.
//   defi        : (v26) un défi de balises (gates_alpages) en cours, 3e personne ; mesure après le départ.
//   competition : (v26) la compétition course_alpages (IA experts) au signal ; mesure pendant la manche.
//                 Journal : « [Ch'Mickair] BancJeu defi|competition | … » (IPS, p95, allocations, IA pleines, objets).
namespace ChMickair.Game.World
{
    public static class JeuBench
    {
        const string Flag = "--bench-jeu=";
        const string ShotFlag = "--bench-shot=";
        // Préréglage graphique du banc (v20) : --bench-preset=auto|bas|moyen|haut|ultra (défaut : auto).
        const string PresetFlag = "--bench-preset=";
        static string _shot, _preset = "auto";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            foreach (var a in Environment.GetCommandLineArgs())
                if (a.StartsWith(ShotFlag, StringComparison.Ordinal)) _shot = a.Substring(ShotFlag.Length);
            foreach (var a in Environment.GetCommandLineArgs())
                if (a.StartsWith(PresetFlag, StringComparison.Ordinal)) _preset = a.Substring(PresetFlag.Length).ToLowerInvariant();
            foreach (var a in Environment.GetCommandLineArgs())
                if (a.StartsWith(Flag, StringComparison.Ordinal))
                {
                    if (_started) return;
                    _started = true;
                    var go = new GameObject("BancJeu");
                    go.AddComponent<Runner>().Situation = a.Substring(Flag.Length);
                    // Le build démarre sur l'écran titre (v20) : le banc charge la Vallée et attend son ValleyBootstrap.
                    if (SceneManager.GetActiveScene().name != "Vallee")
                    {
                        UnityEngine.Object.DontDestroyOnLoad(go);
                        SceneManager.LoadScene("Vallee");
                    }
                    return;
                }
        }
        static bool _started;

        sealed class Runner : MonoBehaviour
        {
            public string Situation = "village";
            ValleyBootstrap _boot;
            readonly List<GameObject> _off = new List<GameObject>();
            readonly List<MonoBehaviour> _offBehaviours = new List<MonoBehaviour>();

            IEnumerator Start()
            {
                yield return null;
                yield return null;
                while (ValleyBootstrap.Instance == null) yield return null;   // la Vallée se charge (scène d'après le titre)
                _boot = ValleyBootstrap.Instance;
                _boot.EnsureInit();
                _boot.Scripted = true;
                _boot.Hud.CloseOverlays();
                // Préréglage demandé (par défaut Auto), VSync coupé et images illimitées : rendu 1600 × 900 px.
                GameSettings.SetVSync(false);
                GameSettings.SetFpsIndex(0);
                GameSettings.SetQuality(PresetIndex(_preset));
                GameSettings.ApplyPipeline();
                GameSettings.ApplyDisplay();
                if (_preset == "v19") ApplyV19Look();
                yield return Prepare();
                if (!string.IsNullOrEmpty(_shot)) ScreenCapture.CaptureScreenshot(_shot);
                yield return Run(0.5f, new PlayInput());
                Report();
                if (Situation == "defi" || Situation == "competition") yield return PerfRun();
                else yield return Variants();
                Debug.Log("[Ch'Mickair] BancJeu terminé.");
                Application.Quit();
            }

            IEnumerator Prepare()
            {
                switch (Situation)
                {
                    case "village":
                        GameSettings.SetViewMode(false, 2);
                        _boot.TeleportTo(_boot.Region.Poi("saint_aile"));
                        break;
                    case "decollage":
                        GameSettings.SetViewMode(true, 2);
                        _boot.TeleportTo(_boot.Region.Poi("deco_alpages"));
                        yield return Run(1.0f, new PlayInput());
                        yield return Run(Time.unscaledDeltaTime, new PlayInput { InteractPressed = true });
                        float t = 0f;
                        while (_boot.Parapente.Stowage != Paraglider.WingStowage.Spread && t < 25f)
                        {
                            yield return Run(1f / 60f, new PlayInput());
                            t += 1f / 60f;
                        }
                        break;
                    case "vol":
                        GameSettings.SetViewMode(true, 0);
                        _boot.TeleportTo(_boot.Region.Poi("deco_alpages"));
                        _boot.StartFlightForBench(300f, _boot.Region.Poi("deco_alpages").HeadingDeg);
                        break;
                    case "defi":
                        GameSettings.SetViewMode(true, 2);
                        _boot.Missions.StartMission(MissionCatalog.Find("gates_alpages"));
                        break;
                    case "competition":
                        GameSettings.SetViewMode(true, 2);
                        GrantBenchLicences();
                        _boot.Competitions.Progress.MarkMet();
                        _boot.Competitions.Enlist(CompetitionCatalog.Find("course_alpages"));
                        _boot.Competitions.Start(CompetitionCatalog.Find("course_alpages"), AiLevel.Expert);
                        break;
                    default:
                        Debug.LogError("[Ch'Mickair] BancJeu : situation inconnue « " + Situation + " »");
                        Application.Quit();
                        break;
                }
                yield return Run(2.0f, new PlayInput());
            }

            /// <summary>Avance le jeu de `seconds` (une image par tour) ; le temps d'image est lu entre deux tours.</summary>
            IEnumerator Run(float seconds, PlayInput input)
            {
                float left = seconds;
                while (left > 0f)
                {
                    float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.001f, 0.05f);
                    _boot.Frame(dt, input);
                    left -= dt;
                    yield return null;
                }
            }

            void Report()
            {
                var cam = _boot.Cam;
                var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                string f = string.Format(CultureInfo.InvariantCulture,
                    "[Ch'Mickair] BancJeu {0} : préréglage {10} (effectif {11}), écran {1}×{2} points, rendu {3}×{4} px, 3D {5:0} %, MSAA {6}, ombres {7:0} m / {8} cascades / {12} px, vSync {9}, GPU {13} ({14} Mo)",
                    Situation, Screen.width, Screen.height, cam.pixelWidth, cam.pixelHeight, GameSettings.RenderScale * 100f,
                    urp != null ? urp.msaaSampleCount : -1, urp != null ? urp.shadowDistance : -1f,
                    urp != null ? urp.shadowCascadeCount : -1, QualitySettings.vSyncCount,
                    _preset, GameSettings.EffectivePreset,
                    urp != null ? urp.mainLightShadowmapResolution : -1,
                    SystemInfo.graphicsDeviceName, SystemInfo.graphicsMemorySize);
                Debug.Log(f);
            }

            /// <summary>Approximation de l'image v19 (avant v20) : ombres à 1 500 m sur 4 cascades, MSAA × 4 et SMAA, forêt
            /// 170/420/1 100 m avec ombres, ciel en qualité haute, bloom, échelle 100 %, ombres de tous les terrains.
            /// Non reproduit : rochers à 2 500 triangles, balises en objets séparés, copie opaque (objets de la scène).</summary>
            void ApplyV19Look()
            {
                var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                if (urp != null)
                {
                    urp.shadowDistance = 1500f;
                    urp.shadowCascadeCount = 4;
                    urp.mainLightShadowmapResolution = 2048;
                    urp.msaaSampleCount = 4;
                    urp.renderScale = 1f;
                }
                var data = _boot.Cam.GetComponent<UniversalAdditionalCameraData>();
                if (data != null) data.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                var forest = FindAnyObjectByType<ForestStreamer>();
                if (forest != null) forest.SetRanges(170f, 420f, 1100f, true);
                var sky = FindAnyObjectByType<ChMickair.Game.Sky.SkySystem>();
                if (sky != null) sky.SetGraphics(ChMickair.Game.Sky.SkyQuality.High, true);
                ValleyBootstrap.BenchAllTerrainShadows = true;
            }

            /// <summary>Nom du préréglage (auto, bas, moyen, haut, ultra) → index de GameSettings.</summary>
            static int PresetIndex(string name)
            {
                switch (name)
                {
                    case "bas": return GameSettings.PresetLow;
                    case "moyen": return GameSettings.PresetMedium;
                    case "haut": return GameSettings.PresetHigh;
                    case "ultra": return GameSettings.PresetUltra;
                    case "v19": return GameSettings.PresetHigh;
                    default: return GameSettings.PresetAuto;
                }
            }

            static void GrantBenchLicences()
            {
                var mp = new MissionProgress(PlayerInventory.Shared.Flags);
                foreach (var l in new[] { "decollage", "cross", "siv" }) mp.GrantLicence(l);
            }

            /// <summary>v26 : mesure d'une épreuve en cours (défi ou compétition) : attend le départ, puis 6 s d'images.
            /// Par image : temps d'image, allocations (ProfilerRecorder « GC Allocated In Frame »), passages du ramasse-miettes.
            /// Compte aussi les IA en physique complète (voile dessinée et simulée), les voiles et les rendus de la scène.</summary>
            IEnumerator PerfRun()
            {
                float waited = 0f;
                while (waited < 15f && _boot.Competitions != null && _boot.Competitions.PlayerHeld)
                {
                    yield return Run(1f / 60f, new PlayInput());
                    waited += 1f / 60f;
                }
                yield return Run(1.0f, new PlayInput());
                ZeroTiming();
                ChMickair.Game.Competition.CompetitionTiming.Reset();
                GliderTiming.AllocCloth = GliderTiming.AllocPilot = GliderTiming.AllocLines = GliderTiming.AllocSync = GliderTiming.AllocPre = 0;
                var rec =ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 1);
                int gc0 = GC.CollectionCount(0);
                // v28 : allocations managées, estimées par image : hausse du tas géré entre deux images (les ramasse-miettes
                // retirent de la mémoire ; le compteur ProfilerRecorder n'est pas disponible dans ce build).
                long memPrev = GC.GetTotalMemory(false);
                var frames = new List<float>();
                double sim = 0;
                long allocSum = 0, frameAlloc = 0;
                int n = 0;
                float span = 0f;
                long last = System.Diagnostics.Stopwatch.GetTimestamp();
                while (span < 6.0f)
                {
                    float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.001f, 0.05f);
                    long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                    long fm0 = GC.GetTotalMemory(false);
                    _boot.Frame(dt, new PlayInput());
                    frameAlloc += Math.Max(0L, GC.GetTotalMemory(false) - fm0);
                    sim += System.Diagnostics.Stopwatch.GetTimestamp() - t0;
                    yield return null;
                    long now = System.Diagnostics.Stopwatch.GetTimestamp();
                    float ms = (now - last) * 1000f / System.Diagnostics.Stopwatch.Frequency;
                    last = now;
                    if (n > 0)
                    {
                        frames.Add(ms);
                        long memNow = GC.GetTotalMemory(false);
                        if (memNow > memPrev) allocSum += memNow - memPrev;
                        memPrev = memNow;
                    }
                    span += ms / 1000f;
                    n++;
                }
                int gc = GC.CollectionCount(0) - gc0;
                rec.Dispose();
                double freq = System.Diagnostics.Stopwatch.Frequency;
                double simMs = sim * 1000.0 / freq / n;
                double cloth = GliderTiming.Cloth * 1000.0 / freq / n, pilot = GliderTiming.Pilot * 1000.0 / freq / n, lines = GliderTiming.Lines * 1000.0 / freq / n;
                ZeroTiming();
                frames.Sort();
                double mean = 0;
                foreach (var m in frames) mean += m;
                mean /= Math.Max(1, frames.Count);
                float p95 = frames[Mathf.Min(frames.Count - 1, Mathf.FloorToInt(frames.Count * 0.95f))];
                int full = 0, ai = 0;
                var run = _boot.Competitions != null ? _boot.Competitions.Run : null;
                if (run != null)
                    foreach (var e in run.Entrants)
                    {
                        if (e.IsPlayer || e.Ai == null) continue;
                        ai++;
                        if (e.Ai.IsFull) full++;
                    }
                // v28 : part de la manche (physique des IA comprise) et des vues des IA, par image, dans la mesure.
                double ctrlMs = ChMickair.Game.Competition.CompetitionTiming.Sim * 1000.0 / freq / Math.Max(1, n);
                double viewsMs = ChMickair.Game.Competition.CompetitionTiming.Views * 1000.0 / freq / Math.Max(1, n);
                double kb = 1024.0 * Math.Max(1, n);
                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                    "[Ch'Mickair] BancJeu {0} | IA : physique de la manche {1:F3} ms, vues des IA {2:F3} ms (par image, {3} images) | allocations par image : jeu (Frame) {4:F1} Ko, dont manche {5:F1} Ko, dont vues des IA {6:F1} Ko ; hors Frame (voiles, rendu) {7:F1} Ko",
                    Situation, ctrlMs, viewsMs, n, frameAlloc / kb, ChMickair.Game.Competition.CompetitionTiming.SimAlloc / kb,
                    ChMickair.Game.Competition.CompetitionTiming.ViewsAlloc / kb, allocSum / kb - frameAlloc / kb));
                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                    "[Ch'Mickair] BancJeu {0} | allocations hors Frame par image : forêt (rendu) {1:F1} Ko, voiles (LateUpdate, toutes les voiles) {2:F1} Ko, dont tissu {3:F1} Ko, pilote {4:F1} Ko, suspentes {5:F1} Ko, synchro {6:F1} Ko, avant rafraîchissement {7:F1} Ko",
                    Situation, ChMickair.Game.Competition.CompetitionTiming.ForestAlloc / kb, ChMickair.Game.Competition.CompetitionTiming.WingAlloc / kb,
                    GliderTiming.AllocCloth / kb, GliderTiming.AllocPilot / kb, GliderTiming.AllocLines / kb, GliderTiming.AllocSync / kb, GliderTiming.AllocPre / kb));
                int views = FindObjectsByType<ChMickair.Game.Glider.ParagliderView>(FindObjectsInactive.Exclude).Length;
                int renderers = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude).Length;
                string situation = Situation == "defi" ? "défi" : "compétition";
                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                    "[Ch'Mickair] BancJeu {0} | épreuve : image {1:F2} ms ({2:F1} IPS, p95 {3:F2} ms) | jeu et HUD (CPU) {4:F3} ms | voiles (tissu {11:F3} ms, pilote {12:F3} ms, suspentes {13:F3} ms) | allocations {5:F1} Ko/image | ramasse-miettes {6} en 6 s | IA {7} (pleines {8}) | voiles dessinées {9} | rendus {10}",
                    situation, mean, 1000.0 / mean, p95, simMs, allocSum / 1024.0 / Math.Max(1, frames.Count), gc, ai, full, views, renderers, cloth, pilot, lines));
            }

            IEnumerator Variants()
            {
                bool glider = Situation == "decollage" || Situation == "vol";
                var variants = new List<(string name, Action<bool> set)>
                {
                    ("reference", off => { }),
                    ("sans terrain", off => SetTerrain(!off)),
                    ("sans forêt", off => SetForest(!off)),
                    ("sans villages", off => SetRoot("Villages", !off)),
                    ("sans ciel et nuages", off => SetSky(!off)),
                    ("sans HUD", off => SetCanvases(!off)),
                };
                if (glider) variants.Add(("sans voile", off => SetWing(!off)));
                foreach (var v in variants)
                {
                    RestoreAll();
                    v.set(true);
                    yield return Measure(v.name, v.name == "reference", glider);
                }
                RestoreAll();
            }

            IEnumerator Measure(string name, bool first, bool glider)
            {
                // Une seconde pour que le nouvel état s'installe, puis trois secondes mesurées.
                yield return Run(1.0f, new PlayInput());
                var frames = new List<float>();
                double sim = 0;
                ZeroTiming();
                float span = 0f;
                int n = 0;
                long last = System.Diagnostics.Stopwatch.GetTimestamp();
                while (span < 3.0f)
                {
                    float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.001f, 0.05f);
                    long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                    _boot.Frame(dt, new PlayInput());
                    sim += System.Diagnostics.Stopwatch.GetTimestamp() - t0;
                    yield return null;
                    long now = System.Diagnostics.Stopwatch.GetTimestamp();
                    float ms = (now - last) * 1000f / System.Diagnostics.Stopwatch.Frequency;
                    last = now;
                    if (n > 0) frames.Add(ms);   // la première image après le changement est écartée
                    span += ms / 1000f;
                    n++;
                }
                double freq = System.Diagnostics.Stopwatch.Frequency;
                double simMs = sim * 1000.0 / freq / n;
                double cloth = GliderTiming.Cloth * 1000.0 / freq / n;
                double pilot = GliderTiming.Pilot * 1000.0 / freq / n;
                double lines = GliderTiming.Lines * 1000.0 / freq / n;
                ZeroTiming();
                frames.Sort();
                double mean = 0;
                foreach (var m in frames) mean += m;
                mean /= Math.Max(1, frames.Count);
                float p95 = frames[Mathf.Min(frames.Count - 1, Mathf.FloorToInt(frames.Count * 0.95f))];
                string voile = glider
                    ? string.Format(CultureInfo.InvariantCulture, " | voile : tissu {0:F3} ms, pilote {1:F3} ms, suspentes {2:F3} ms", cloth, pilot, lines)
                    : "";
                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                    "[Ch'Mickair] BancJeu {0} | {1} : image {2:F2} ms ({3:F1} IPS, p95 {4:F2} ms) | jeu et HUD (CPU) {5:F3} ms{6}",
                    Situation, name, mean, 1000.0 / mean, p95, simMs, voile));
            }

            static void ZeroTiming()
            {
                GliderTiming.Cloth = 0;
                GliderTiming.Pilot = 0;
                GliderTiming.Lines = 0;
            }

            void RestoreAll()
            {
                foreach (var g in _off) if (g != null) g.SetActive(true);
                foreach (var b in _offBehaviours) if (b != null) b.enabled = true;
                _off.Clear();
                _offBehaviours.Clear();
            }

            void SetTerrain(bool on)
            {
                foreach (var t in FindObjectsByType<Terrain>(FindObjectsInactive.Exclude))
                {
                    if (on) continue;
                    _off.Add(t.gameObject);
                    t.gameObject.SetActive(false);
                }
            }

            void SetForest(bool on)
            {
                var f = FindAnyObjectByType<ForestStreamer>();
                if (f == null || on) return;
                _offBehaviours.Add(f);
                f.enabled = false;
            }

            void SetRoot(string name, bool on)
            {
                var g = GameObject.Find(name);
                if (g == null || on) return;
                _off.Add(g);
                g.SetActive(false);
            }

            void SetSky(bool on)
            {
                foreach (var n in new[] { "Ciel (SkySystem)", "CielChMickair", "NuagesVolumetriques", "CielPostTraitement" })
                    SetRoot(n, on);
            }

            void SetCanvases(bool on)
            {
                if (on) return;
                foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude))
                {
                    _off.Add(c.gameObject);
                    c.gameObject.SetActive(false);
                }
            }

            void SetWing(bool on)
            {
                var w = _boot.Wing;
                if (w == null || on) return;
                _off.Add(w.gameObject);
                w.gameObject.SetActive(false);
            }
        }
    }
}
