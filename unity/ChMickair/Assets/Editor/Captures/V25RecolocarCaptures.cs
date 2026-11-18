using System;
using System.IO;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;
using SN = System.Numerics;

// Captures v25 « Voile à replacer » : le PARCOURS DU JOUEUR, dans la Vallée, sur une pente ≥ 30° vers 2800-3050 m.
// Le pilote décolle (vol court), la voile tombe dessous dessus (à remettre), puis les entrées réelles du clavier passent
// par ValleyBootstrap.Frame : Z / Haut (W) pour se relever ; S (freins, 60 %) maintenu pour remettre la voile ; Z / Haut
// (W) tenu pour gonfler et décoller, en temporisant au frein (S) quand la voile monte trop vite (comme au décollage libre).
// Le vent est imposé au banc : nul, ou de travers (3 m/s, perpendiculaire à la ligne de plus grande pente).
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V25RecolocarCaptures.Run -captureDir <dossier> -captureLang fr
//   (une langue par processus : fr ou es ; les deux vents s'enchaînent dans le même processus)
// Images 1600×900 : v25_sol_recolocar_<lang>_<vent>_{1_avant,2_etape2,3_apres,4_gonflage,5_decolle}.png
// Logs : [Ch'Mickair] [v25 recolocar] ; toute étape qui ne se produit pas est signalée (ERROR), sans sortie en échec silencieux.
namespace ChMickair.EditorTools
{
    public static class V25RecolocarCaptures
    {
        const float Dt = 1f / 60f;
        const float WindMs = 3f;
        static string _dir, _lang;

        public static void Run()
        {
            _dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/v25_recolocar"));
            _lang = Arg("-captureLang") ?? "fr";
            Directory.CreateDirectory(_dir);
            GameSettings.SetLanguage(_lang == "es" ? 2 : 0);
            GameSettings.SetTextScaleIndex(0);
            Debug.Log("[Ch'Mickair] [v25 recolocar] début, langue " + _lang + ", dossier " + _dir);
            foreach (var wind in new[] { "nul", "travers" })
            {
                try { Scenario(wind); }
                catch (Exception e) { Debug.LogError("[Ch'Mickair] [v25 recolocar] " + wind + " : " + e); }
            }
            GameSettings.SetViewMode(false, 0);
            Debug.Log("[Ch'Mickair] [v25 recolocar] captures écrites : " + _dir);
        }

        static void Scenario(string wind)
        {
            string tag = "v25_sol_recolocar_" + _lang + "_" + wind;
            var inv = new Inventory { Coins = 40, Mode = InventoryMode.Simple, PilotSex = PilotSex.Woman, PilotName = "Anaïs" };
            inv.Equip("harness_std_gris");
            PlayerInventory.UseForTests(inv);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) throw new InvalidOperationException("Pas de ValleyBootstrap dans la scène Vallee.");
            boot.EnsureInit();
            HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_v25_recolocar.json"));
            boot.ApplyEquipment(inv);
            Frames(boot, 0.5f);

            // Pente ≥ 30° vers 2800-3050 m, ligne de plus grande pente pour le cap du pilote.
            var hf = boot.Region.Hf;
            var site = FindSteepHigh(boot, out var down);
            var cross = new SN.Vector2(-down.Y, down.X);
            var windVec = wind == "nul" ? SN.Vector3.Zero : new SN.Vector3(cross.X * WindMs, 0f, cross.Y * WindMs);
            float headingDeg = MathF.Atan2(down.X, -down.Y) * Mathf.Rad2Deg;
            Debug.Log("[Ch'Mickair] [v25 recolocar] " + tag + " : site " + site.X.ToString("0") + ", " + site.Y.ToString("0")
                      + " à " + hf.HeightAt(site.X, site.Y).ToString("0") + " m, pente " + (Mathf.Atan(hf.Gradient(site.X, site.Y).Length()) * Mathf.Rad2Deg).ToString("0") + "°, vent " + windVec);

            // Vol court depuis le site, cap sur la pente, puis chute : la voile tombe dessous dessus.
            boot.Walker.Teleport(site, 0f);
            boot.StartFlightForBench(30f, headingDeg);
            var pg = boot.Parapente;
            pg.Atmosphere = new UniformWindAtmosphere(windVec);
            Frames(boot, 2f, pg, windVec);
            var feet = pg.PilotWorldPosition();
            float dy = pg.Hf.HeightAt(feet.X, feet.Z) + 1.5f - feet.Y;
            pg.Pilot.Position += new SN.Vector3(0f, dy, 0f);
            pg.Canopy.Position += new SN.Vector3(0f, dy, 0f);
            pg.Pilot.Velocity = new SN.Vector3(0f, -7f, 0f);
            pg.Canopy.Velocity = pg.Pilot.Velocity;
            Until(boot, pg, windVec, () => pg.CurrentState == Paraglider.State.Crashed, 20f, "crash");
            Until(boot, pg, windVec, () => pg.CanopyRestingOnGround && pg.PilotAtRest, 25f, "posé couché");
            if (pg.CanopyRestingOnGround)
            {
                // Dessous dessus, retournée autour de l'envergure : à remettre.
                pg.Canopy.Orientation = SN.Quaternion.Normalize(pg.Canopy.Orientation * SN.Quaternion.CreateFromAxisAngle(SN.Vector3.UnitX, MathF.PI));
            }
            else Debug.LogError("[Ch'Mickair] [v25 recolocar] " + tag + " : voile pas posée au sol après le crash");
            Frames(boot, 2f, pg, windVec);

            // Étape 1 : Haut (W) pour se relever (une pression), puis pilote debout.
            Until(boot, pg, windVec, () => pg.CanStandUp, 10f, "relevé possible");
            Press(boot, pg, windVec, up: true);
            Until(boot, pg, windVec, () => pg.CurrentState == Paraglider.State.Landed, 20f, "relevé");
            Frames(boot, 1.5f, pg, windVec);
            Debug.Log("[Ch'Mickair] [v25 recolocar] " + tag + " avant remise : état " + pg.CurrentState + ", à remettre " + pg.CanopyNeedsRighting
                      + ", face au vent " + pg.CanopyFacingWind + ", haut " + pg.CanopyUpDot().ToString("0.00"));
            Snap(boot, pg, tag + "_1_avant");

            // Étape 2 : frein (S) maintenu 60 % jusqu'à ce que la voile soit remise et étalée.
            bool righting = false;
            float t = 0f;
            while (t < 30f)
            {
                bool done = righting && pg.CanopyLaidFlat && !pg.CanopyNeedsRighting && pg.RightingProgress <= 0f;
                if (done) break;
                if (pg.RightingProgress > 0f) righting = true;
                Frame(boot, pg, windVec, new PlayInput { Flight = new FlightInput { BrakesBothKey = true } });
                t += Dt;
            }
            if (!(righting && pg.CanopyLaidFlat && !pg.CanopyNeedsRighting))
                Debug.LogError("[Ch'Mickair] [v25 recolocar] " + tag + " : la voile n'est pas remise après 30 s (" + pg.CurrentState + ")");
            Snap(boot, pg, tag + "_2_etape2");
            Debug.Log("[Ch'Mickair] [v25 recolocar] " + tag + " remise : état " + pg.CurrentState + ", hauteur max " + MaxCanopyHeight(pg).ToString("0.00") + " m, à plat " + pg.CanopyLaidFlat);

            // Frein relâché : la voile reste à plat, le pilote la regarde.
            Frames(boot, 2f, pg, windVec);
            Snap(boot, pg, tag + "_3_apres");
            Debug.Log("[Ch'Mickair] [v25 recolocar] " + tag + " après : hauteur max " + MaxCanopyHeight(pg).ToString("0.00") + " m, debout " + pg.PilotState.Standing);

            // Étape 3 : Haut (W) tenu pour gonfler ; frein (S) de temporisation quand la voile monte trop vite.
            bool shot4 = false;
            t = 0f;
            while (t < 40f && pg.CurrentState != Paraglider.State.Flying)
            {
                bool inflating = pg.CurrentState == Paraglider.State.Inflating || pg.CurrentState == Paraglider.State.Ground;
                bool temper = pg.CurrentState == Paraglider.State.Inflating && pg.InflationRate > 0.8f;
                Frame(boot, pg, windVec, new PlayInput
                {
                    Run = inflating,
                    Flight = new FlightInput { MoveForward = inflating || pg.CurrentState == Paraglider.State.Landed ? 1f : 0f, BrakesBothKey = temper },
                });
                if (!shot4 && pg.CurrentState != Paraglider.State.Landed && pg.InflationAngle >= 0.6f)
                {
                    Snap(boot, pg, tag + "_4_gonflage");
                    shot4 = true;
                }
                t += Dt;
            }
            if (!shot4) Debug.LogError("[Ch'Mickair] [v25 recolocar] " + tag + " : pas de gonflage (" + pg.CurrentState + ")");
            if (pg.CurrentState == Paraglider.State.Flying)
            {
                Frames(boot, 1.5f, pg, windVec);
                Snap(boot, pg, tag + "_5_decolle");
                Debug.Log("[Ch'Mickair] [v25 recolocar] " + tag + " : décollé à " + t.ToString("0.0") + " s, hauteur " + pg.HeightAboveGround().ToString("0.0") + " m");
            }
            else Debug.LogError("[Ch'Mickair] [v25 recolocar] " + tag + " : pas de décollage après " + t.ToString("0") + " s (" + pg.CurrentState + ")");
            Frames(boot, 0.5f, pg, windVec);
        }

        // ------------------------------------------------------------------ entrées réelles et images

        /// <summary>Vent uniforme (air calme si nul).</summary>
        sealed class UniformWindAtmosphere : Atmosphere
        {
            readonly SN.Vector3 _wind;
            public UniformWindAtmosphere(SN.Vector3 wind) { _wind = wind; }
            public override SN.Vector3 WindAt(SN.Vector3 worldPos, float timeS) => _wind;
        }

        static void Frame(ValleyBootstrap boot, Paraglider pg, SN.Vector3 wind, PlayInput input)
        {
            pg.Atmosphere = new UniformWindAtmosphere(wind);
            boot.Frame(Dt, input);
        }

        static void Frames(ValleyBootstrap boot, float seconds, Paraglider pg = null, SN.Vector3 wind = default)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++)
            {
                if (pg != null) Frame(boot, pg, wind, new PlayInput());
                else boot.Frame(Dt, new PlayInput());
            }
        }

        /// <summary>Une image avec l'entrée « Haut (W) » (relever, puis repartir au sol) : pressée une seule fois.</summary>
        static void Press(ValleyBootstrap boot, Paraglider pg, SN.Vector3 wind, bool up)
        {
            Frame(boot, pg, wind, new PlayInput { Flight = new FlightInput { MoveForward = up ? 1f : 0f } });
            Frames(boot, 0.1f, pg, wind);
        }

        static void Until(ValleyBootstrap boot, Paraglider pg, SN.Vector3 wind, Func<bool> cond, float maxS, string what)
        {
            for (float t = 0f; t < maxS && !cond(); t += Dt) Frame(boot, pg, wind, new PlayInput());
            if (!cond()) Debug.LogError("[Ch'Mickair] [v25 recolocar] délai dépassé : " + what + " (" + pg.CurrentState + ")");
        }

        /// <summary>Vue de trois quarts arrière sur le pilote et la voile (la voile posée est visible derrière lui).</summary>
        static void Snap(ValleyBootstrap boot, Paraglider pg, string name)
        {
            var pil = Conv.ToUnity(pg.PilotWorldPosition());
            var can = Conv.ToUnity(pg.CanopyWorldPosition());
            var mid = (pil + can) * 0.5f + Vector3.up * 0.8f;
            var cam = mid + new Vector3(-13f, 8f, 15f);
            boot.Cam.transform.SetPositionAndRotation(cam, Quaternion.LookRotation(mid - cam));
            var tex = HudCapture.Frame(boot.Cam, 1600, 900);
            File.WriteAllBytes(Path.Combine(_dir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log("[Ch'Mickair] capture " + name);
        }

        // ------------------------------------------------------------------ site

        /// <summary>Point de pente ≥ 30° entre 2800 et 3050 m (grille de 40 m, hors bord, hors lac) et la ligne de plus grande
        /// pente vers le bas (unitaire, x/z).</summary>
        static SN.Vector2 FindSteepHigh(ValleyBootstrap boot, out SN.Vector2 down)
        {
            var hf = boot.Region.Hf;
            for (float z = hf.OriginZ + 200f; z < hf.OriginZ + hf.SizeM - 200f; z += 40f)
                for (float x = hf.OriginX + 200f; x < hf.OriginX + hf.SizeM - 200f; x += 40f)
                {
                    if (!hf.Contains(x, z, 200f)) continue;
                    float h = hf.HeightAt(x, z);
                    if (h < 2800f || h > 3050f || h < boot.Region.LakeLevel + 5f) continue;
                    var g = hf.Gradient(x, z);
                    if (g.Length() < 0.577f) continue;
                    down = -g / g.Length();
                    return new SN.Vector2(x, z);
                }
            throw new InvalidOperationException("[v25 recolocar] aucune pente ≥ 30° entre 2800 et 3050 m");
        }

        static float MaxCanopyHeight(Paraglider pg)
        {
            float max = float.MinValue;
            for (int k = 0; k < Paraglider.Panels; k++)
            {
                foreach (var p in new[] { pg.LeadingEdge[k], pg.TrailingEdge[k], pg.PanelPos[k] })
                {
                    var w = pg.ToWorld(pg.Canopy.ToWorld(p));
                    max = Math.Max(max, w.Y - pg.Hf.HeightAt(w.X, w.Z));
                }
            }
            return max;
        }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
