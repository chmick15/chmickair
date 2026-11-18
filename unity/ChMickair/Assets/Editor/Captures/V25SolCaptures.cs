using System;
using System.IO;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Game.Glider;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;
using SN = System.Numerics;

// Captures v25 « au sol » : sellette visible pendant l'étalage, la course et le posé (3 modèles), voile « tuée » restée au
// sol puis rangée, vélo fait venir à plus de 50 m, et ses logs [v25 sol] / [v25 vélo].
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V25SolCaptures.Run -captureDir <dossier>
// Sans sauvegarde écrite (progression d'essai dans le cache temporaire).
namespace ChMickair.EditorTools
{
    public static class V25SolCaptures
    {
        const float Dt = 1f / 60f;
        static readonly string[] Harnesses = { "harness_std_gris", "harness_airbag_orange", "harness_cocoon_gris" };
        static string _dir;

        public static void Run()
        {
            _dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/v25_sol"));
            Directory.CreateDirectory(_dir);
            GameSettings.SetLanguage(0);
            GameSettings.SetTextScaleIndex(0);
            Debug.Log("[Ch'Mickair] [v25 sol] début, dossier " + _dir);
            Try("velo", Velo);
            Try("sol", Sol);
            Try("posee", () => { var boot = Open(NewInventory(Harnesses[0]), out _); GameSettings.SetViewMode(true, 2); Posee(boot, boot.Parapente); });
            GameSettings.SetViewMode(true, 1);
            GameSettings.SetViewMode(false, 0);
            Debug.Log("[Ch'Mickair] [v25 sol] captures écrites : " + _dir);
        }

        static void Try(string name, Action a)
        {
            try { a(); }
            catch (Exception e) { Debug.LogError("[Ch'Mickair] [v25 sol] " + name + " : " + e); }
        }

        static Inventory NewInventory(string harness)
        {
            var inv = new Inventory { Coins = 40, Mode = InventoryMode.Simple, PilotSex = PilotSex.Woman, PilotName = "Anaïs" };
            inv.UnlockBike();
            inv.Equip(harness);
            PlayerInventory.UseForTests(inv);
            return inv;
        }

        static ValleyBootstrap Open(Inventory inv, out HikeFlyGame game)
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) throw new InvalidOperationException("Pas de ValleyBootstrap dans la scène Vallee.");
            boot.EnsureInit();
            game = HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_v25_sol.json"));
            boot.ApplyEquipment(inv);
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 0.8f);
            return boot;
        }

        // ------------------------------------------------------------------ vélo à plus de 50 m

        static void Velo()
        {
            // Sans vélo jamais débloqué : K ne fait rien.
            var inv0 = new Inventory { Coins = 40, Mode = InventoryMode.Simple, PilotSex = PilotSex.Woman, PilotName = "Anaïs" };
            PlayerInventory.UseForTests(inv0);
            var boot0 = Open(inv0, out _);
            Press(boot0);
            Frames(boot0, 0.4f);
            Debug.Log("[Ch'Mickair] [v25 vélo] jamais débloqué, K : " + Describe(boot0) + " ; invite « " + boot0.PromptText() + " »");

            // Code secret « bicicleta » (Réglages) : un vélo apparaît à côté du pilote.
            var inv = NewInventory(Harnesses[0]);
            inv.Flags.Remove("bicicleta");
            var boot = Open(inv, out var game);
            GameSettings.SetViewMode(false, 2);
            var w = boot.Walker;
            var r = game.EnterSecretCode("bicicleta");
            Frames(boot, 0.6f);
            Debug.Log("[Ch'Mickair] [v25 vélo] code secret : " + r + " ; " + Describe(boot));
            Shot(boot.Cam, "v25_sol_velo_code_1_apparu_a_cote");

            // Le pilote s'éloigne de plus de 50 m : plus d'invite K, et K ne fait rien (un message dit où le vélo est resté).
            var far = RingPoint(boot, new SN.Vector2(w.Position.X, w.Position.Z), 60f);
            w.Teleport(far, 0f);
            Frames(boot, 0.8f);
            Debug.Log("[Ch'Mickair] [v25 vélo] loin (60 m) : " + Describe(boot) + " ; invite « " + boot.PromptText() + " »");
            Shot(boot.Cam, "v25_sol_velo_loin_sans_invite");
            Press(boot);
            Frames(boot, 0.6f);
            Debug.Log("[Ch'Mickair] [v25 vélo] après K loin : " + Describe(boot) + " ; invite « " + boot.PromptText() + " »");
            Shot(boot.Cam, "v25_sol_velo_loin_k_message");

            // Code secret une seconde fois : le vélo neuf apparaît à côté du pilote, l'ancien disparaît.
            var r2 = game.EnterSecretCode("bicicleta");
            Frames(boot, 0.6f);
            Debug.Log("[Ch'Mickair] [v25 vélo] code à nouveau : " + r2 + " ; " + Describe(boot));
            Shot(boot.Cam, "v25_sol_velo_code_2_neuf_ancien_disparu");
        }

        // ------------------------------------------------------------------ sellette au sol, voile tuée, rangement

        static void Sol()
        {
            for (int i = 0; i < Harnesses.Length; i++)
            {
                var inv = NewInventory(Harnesses[i]);
                var boot = Open(inv, out _);
                GameSettings.SetViewMode(true, 2);
                string key = Harnesses[i].Split('_')[1];
                var pg = boot.Parapente;

                // Étalage (E au décollage) : la voile sort du sac, le pilote s'agenouille.
                boot.Frame(Dt, new PlayInput { InteractPressed = true });
                Frames(boot, 2.5f);
                Shot(boot.Cam, "v25_sol_" + key + "_1_etalage");
                float t = 0f;
                while (pg.Stowage != Paraglider.WingStowage.Spread && t < 20f) { Frames(boot, 0.5f); t += 0.5f; }
                Frames(boot, 0.5f);
                Debug.Log("[Ch'Mickair] [v25 sol] " + key + " étalée : état " + pg.CurrentState + ", " + Describe(boot));
                Shot(boot.Cam, "v25_sol_" + key + "_2_etalee");

                if (i > 0) { CloseOnPilot(boot.Cam, 2.8f, 60f, 0.9f); Shot(boot.Cam, "v25_sol_" + key + "_2b_etalee_pres"); }

                // Gonflage (Haut tenu) puis course : la sellette est vue debout, pendant la course.
                for (int n = 0; n < 60; n++) boot.Frame(Dt, new PlayInput { Flight = new FlightInput { MoveForward = 1f }, Run = true });
                Shot(boot.Cam, "v25_sol_" + key + "_3_gonflage");
                for (int n = 0; n < 90; n++) boot.Frame(Dt, new PlayInput { Flight = new FlightInput { MoveForward = 1f }, Run = true });
                Debug.Log("[Ch'Mickair] [v25 sol] " + key + " course : état " + pg.CurrentState + ", gonflage " + pg.InflationAngle.ToString("0.00"));
                Shot(boot.Cam, "v25_sol_" + key + "_4_course");

                if (i == 0) { GonflageRate(boot, pg); }
            }
        }

        /// <summary>Gonflage raté : on gonfle puis on lâche tout ; la voile retombe sur place. Espace la range (le rangement part
        /// de la voile posée, au sol).</summary>
        static void GonflageRate(ValleyBootstrap boot, Paraglider pg)
        {
            for (int n = 0; n < 90; n++) boot.Frame(Dt, new PlayInput { Flight = new FlightInput { MoveForward = 1f }, Run = true });
            Debug.Log("[Ch'Mickair] [v25 sol] gonflage raté, lâché : état " + pg.CurrentState + ", gonflage " + pg.InflationAngle.ToString("0.00"));
            for (int s = 1; s <= 6; s++)
            {
                Frames(boot, 1f);
                Debug.Log("[Ch'Mickair] [v25 sol] raté +" + s + " s : état " + pg.CurrentState + ", gonflage " + pg.InflationAngle.ToString("0.00")
                          + ", affalée " + pg.CollapsedFraction.ToString("0.00") + ", " + pg.Stowage + ", fold " + pg.CanFold);
            }
            Shot(boot.Cam, "v25_sol_rate_1_lachee");
            RangeAndShoot(boot, pg, "rate");
        }

        /// <summary>Atterrissage (vol court), puis freins tenus pour affaler la voile (« tuer »), puis rangement.</summary>
        static void Posee(ValleyBootstrap boot, Paraglider pg)
        {
            boot.StartFlightForBench(14f, 0f);
            float t = 0f;
            while (pg.CurrentState != Paraglider.State.Landed && pg.CurrentState != Paraglider.State.Crashed && t < 90f)
            {
                Frames(boot, 0.5f); t += 0.5f;
            }
            Frames(boot, 2f);
            Debug.Log("[Ch'Mickair] [v25 sol] posé/crash après " + t.ToString("0.0") + " s : état " + pg.CurrentState
                      + ", affalée " + pg.CollapsedFraction.ToString("0.00") + ", couché " + pg.PilotAtRest + ", fold " + pg.CanFold);
            Shot(boot.Cam, "v25_sol_pose_1_au_sol");
            for (int n = 0; n < 240; n++) boot.Frame(Dt, new PlayInput { Flight = new FlightInput { BrakesBothKey = true, BrakeFullKey = true } });
            Debug.Log("[Ch'Mickair] [v25 sol] freins tenus : état " + pg.CurrentState + ", affalée " + pg.CollapsedFraction.ToString("0.00")
                      + ", couché " + pg.PilotAtRest + ", relever " + pg.CanStandUp);
            Shot(boot.Cam, "v25_sol_pose_2_freins");
            Frames(boot, 2f);
            Debug.Log("[Ch'Mickair] [v25 sol] après freins : état " + pg.CurrentState + ", relever " + pg.CanStandUp + ", fold " + pg.CanFold);
            Shot(boot.Cam, "v25_sol_pose_3_apres_freins");
            RangeAndShoot(boot, pg, "pose");
        }

        static void RangeAndShoot(ValleyBootstrap boot, Paraglider pg, string tag)
        {
            // Espace : une pression suffit ; s'il faut d'abord relever le pilote, on relève (Haut) puis on range.
            float s = 0f;
            while (pg.Stowage != Paraglider.WingStowage.Folding && s < 12f)
            {
                if (pg.CurrentState == Paraglider.State.Crashed && pg.CanStandUp) boot.Frame(Dt, new PlayInput { Flight = new FlightInput { MoveForward = 1f } });
                else boot.Frame(Dt, new PlayInput { PackPressed = true });
                s += Dt;
            }
            Frames(boot, 3f);
            Shot(boot.Cam, "v25_sol_" + tag + "_3_rangement");
            float p = 0f;
            while (pg.Stowage != Paraglider.WingStowage.Packed && p < 60f) { Frames(boot, 0.5f); p += 0.5f; }
            Debug.Log("[Ch'Mickair] [v25 sol] " + tag + " : " + pg.Stowage + " après " + p.ToString("0.0") + " s, " + Describe(boot));
            Frames(boot, 1f);
            Shot(boot.Cam, "v25_sol_" + tag + "_4_rangee");
        }

        // ------------------------------------------------------------------ recolocation sur pente forte enneigée (v25)

        const float SimDt = 1f / 120f;

        /// <summary>Vent uniforme (comme GroundCaptures.SteadyWind).</summary>
        sealed class SteadyWindV25 : Atmosphere
        {
            readonly SN.Vector3 _wind;
            public SteadyWindV25(SN.Vector3 wind) { _wind = wind; }
            public override SN.Vector3 WindAt(SN.Vector3 worldPos, float timeS) => _wind;
        }

        /// <summary>Recolocation sur pente forte (≥ 30°) au-dessus de 2800 m, sur le relief réel de la Vallée : crash forcé,
        /// voile en tas, remise (étape 2 à mi-course), relevé, gonflage ; puis une voile tuée restée au sol et rangée.</summary>
        static void Recolocation(ValleyBootstrap boot)
        {
            var hf = boot.Region.Hf;
            var site = FindSteepHigh(boot);
            Debug.Log("[Ch'Mickair] [v25 recolocar] site " + site.X.ToString("0") + ", " + site.Y.ToString("0") + " à " + hf.HeightAt(site.X, site.Y).ToString("0") + " m");
            string[] langs = { "fr", "es" };
            string[] winds = { "nul", "travers" };
            foreach (var lang in langs)
            {
                GameSettings.SetLanguage(lang == "es" ? 2 : 0);
                foreach (var wind in winds)
                {
                    var windVec = wind == "nul" ? new SN.Vector3(0f, 0f, 0f) : new SN.Vector3(3f, 0f, 0f);
                    string tag = "v25_sol_recolocar_" + lang + "_" + wind;
                    try { RecolocateOnce(boot, site, windVec, tag); }
                    catch (Exception e) { Debug.LogError("[Ch'Mickair] [v25 recolocar] " + tag + " : " + e); }
                }
            }
            GameSettings.SetLanguage(0);
            try { Affalee(boot, site); }
            catch (Exception e) { Debug.LogError("[Ch'Mickair] [v25 tuée] : " + e); }
        }

        static void RecolocateOnce(ValleyBootstrap boot, SN.Vector2 site, SN.Vector3 wind, string tag)
        {
            var hf = boot.Region.Hf;
            var pg = Crash(boot, site, wind);
            var view = ParagliderView.Create(null, pg);
            view.GroundHeight = (x, z) => boot.Region.GroundAt(x, -z);
            Draw(view);
            Debug.Log("[Ch'Mickair] [v25 recolocar] " + tag + " crash : état " + pg.CurrentState + ", haut " + pg.CanopyUpDot().ToString("0.00"));
            Snap(boot, tag + "_1_avant", pg, view);

            bool stage2 = false;
            for (int i = 0; i < 20 * 120; i++)
            {
                pg.CmdBrakeLeft = pg.CmdBrakeRight = (pg.CanopyNeedsRighting || pg.RightingProgress > 0f) ? 0.6f : 0f;
                pg.Step(SimDt);
                if (i % 2 == 0) Draw(view);
                if (!stage2 && pg.RightingProgress >= 0.6f)
                {
                    stage2 = true;
                    Snap(boot, tag + "_2_etape2", pg, view);
                }
            }
            pg.CmdBrakeLeft = pg.CmdBrakeRight = 0f;
            Debug.Log("[Ch'Mickair] [v25 recolocar] " + tag + " après remise : haut " + pg.CanopyUpDot().ToString("0.00")
                      + ", face au vent " + pg.CanopyFacingWind + ", à remettre " + pg.CanopyNeedsRighting);
            boot.Hud.Message(PlayTexts.Get(pg.CanopyNeedsRighting ? "EVENT_CANOPY_WRONG_WAY" : "EVENT_CANOPY_RIGHTED"), 6f);
            Run(pg, view, 1f, 0f);
            Snap(boot, tag + "_3_apres", pg, view);

            // Relevé puis gonflage (W : course et tirage des A).
            for (int i = 0; i < 40 * 120 && pg.CurrentState != Paraglider.State.Landed; i++)
            {
                if (pg.CanStandUp) pg.StandUp();
                pg.Step(SimDt);
                if (i % 2 == 0) Draw(view);
            }
            if (pg.CanRelaunchFromLanded)
            {
                var feet = pg.PilotWorldPosition();
                pg.RelaunchFromLanded(new SN.Vector3(feet.X, feet.Y - 1f, feet.Z), pg.HeadingDeg * Mathf.Deg2Rad);
                pg.RunInput = 1f;
                pg.RaiseInput = 1f;
                for (int i = 0; i < 2 * 120; i++) { pg.Step(SimDt); if (i % 2 == 0) Draw(view); }
                Snap(boot, tag + "_4_gonflage", pg, view);
                Debug.Log("[Ch'Mickair] [v25 recolocar] " + tag + " gonflage : état " + pg.CurrentState + ", angle " + pg.InflationAngle.ToString("0.00"));
            }
            else Debug.Log("[Ch'Mickair] [v25 recolocar] " + tag + " : repartir impossible (" + pg.CurrentState + ")");
            UnityEngine.Object.DestroyImmediate(view.gameObject);
        }

        /// <summary>Voile tuée (freins à fond sur la voile posée en pente), relevé, puis rangement (Espace).</summary>
        static void Affalee(ValleyBootstrap boot, SN.Vector2 site)
        {
            var pg = Crash(boot, site, new SN.Vector3(0f, 0f, 0f));
            var view = ParagliderView.Create(null, pg);
            view.GroundHeight = (x, z) => boot.Region.GroundAt(x, -z);
            Draw(view);
            Run(pg, view, 8f, 1f);
            Debug.Log("[Ch'Mickair] [v25 tuée] affalée " + pg.CollapsedFraction.ToString("0.00") + ", état " + pg.CurrentState + ", relever " + pg.CanStandUp);
            Snap(boot, "v25_sol_tuee_1_affalee", pg, view);
            for (int i = 0; i < 40 * 120 && pg.CurrentState != Paraglider.State.Landed; i++)
            {
                if (pg.CanStandUp) pg.StandUp();
                pg.Step(SimDt);
                if (i % 2 == 0) Draw(view);
            }
            Run(pg, view, 1f, 0f);
            Snap(boot, "v25_sol_tuee_2_posee", pg, view);
            Debug.Log("[Ch'Mickair] [v25 tuée] posée : état " + pg.CurrentState + ", rangement possible " + pg.CanFold);
            if (pg.StartFolding())
            {
                for (int i = 0; i < 60 * 120 && pg.Stowage != Paraglider.WingStowage.Packed; i++)
                {
                    pg.Step(SimDt);
                    if (i % 2 == 0) Draw(view);
                    if (i == 30 * 120) Snap(boot, "v25_sol_tuee_3_rangement", pg, view);
                }
                Debug.Log("[Ch'Mickair] [v25 tuée] rangée : " + pg.Stowage);
                Snap(boot, "v25_sol_tuee_4_rangee", pg, view);
            }
            UnityEngine.Object.DestroyImmediate(view.gameObject);
        }

        /// <summary>Point de pente ≥ 30° au-dessus de 2800 m (grille de 40 m, hors bord, hors lac).</summary>
        static SN.Vector2 FindSteepHigh(ValleyBootstrap boot)
        {
            var hf = boot.Region.Hf;
            for (float z = hf.OriginZ + 200f; z < hf.OriginZ + hf.SizeM - 200f; z += 40f)
                for (float x = hf.OriginX + 200f; x < hf.OriginX + hf.SizeM - 200f; x += 40f)
                {
                    if (!hf.Contains(x, z, 200f)) continue;
                    float h = hf.HeightAt(x, z);
                    if (h < 2800f || h < boot.Region.LakeLevel + 5f) continue;
                    if (hf.Gradient(x, z).Length() < 0.577f) continue;
                    return new SN.Vector2(x, z);
                }
            throw new InvalidOperationException("[v25 recolocar] aucune pente ≥ 30° au-dessus de 2800 m");
        }

        /// <summary>Voile crashée sur la pente (même scénario que CrashCanopyTests : vol de 2 s, chute verticale à 7 m/s).</summary>
        static Paraglider Crash(ValleyBootstrap boot, SN.Vector2 site, SN.Vector3 wind)
        {
            var hf = boot.Region.Hf;
            var pg = new Paraglider(WingSpec.BiosS(), hf, new SteadyWindV25(wind));
            pg.StartInFlight(new SN.Vector3(site.X, hf.HeightAt(site.X, site.Y) + 30f, site.Y), 0f);
            for (int i = 0; i < 2 * 120; i++) pg.Step(SimDt);
            var feet = pg.PilotWorldPosition();
            float dy = hf.HeightAt(feet.X, feet.Z) + 1.5f - feet.Y;
            pg.Pilot.Position += new SN.Vector3(0f, dy, 0f);
            pg.Canopy.Position += new SN.Vector3(0f, dy, 0f);
            pg.Pilot.Velocity = new SN.Vector3(0f, -7f, 0f);
            pg.Canopy.Velocity = pg.Pilot.Velocity;
            for (int i = 0; i < 10 * 120 && pg.CurrentState != Paraglider.State.Crashed; i++) pg.Step(SimDt);
            return pg;
        }

        static void Run(Paraglider pg, ParagliderView view, float seconds, float brake)
        {
            int n = Mathf.RoundToInt(seconds / SimDt);
            for (int i = 0; i < n; i++)
            {
                pg.CmdBrakeLeft = pg.CmdBrakeRight = brake;
                pg.Step(SimDt);
                if (view != null && i % 2 == 0) Draw(view);
            }
        }

        static void Draw(ParagliderView v)
        {
            v.StepTime = 2f * SimDt;
            v.SyncFromSim();
            v.Refresh();
        }

        /// <summary>Vue de trois quarts arrière sur le pilote et la voile (le pilote au centre, la voile visible à terre).</summary>
        static void Snap(ValleyBootstrap boot, string name, Paraglider pg, ParagliderView view)
        {
            var pil = Conv.ToUnity(pg.PilotWorldPosition());
            var can = Conv.ToUnity(pg.CanopyWorldPosition());
            var mid = (pil + can) * 0.5f + Vector3.up * 0.5f;
            var cam = mid + new Vector3(-14f, 9f, 16f);
            boot.Cam.transform.SetPositionAndRotation(cam, Quaternion.LookRotation(mid - cam));
            Shot(boot.Cam, name);
        }

        // ------------------------------------------------------------------ aides de scène

        static void Press(ValleyBootstrap boot) => boot.Frame(Dt, new PlayInput { BikePressed = true });

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        static string Describe(ValleyBootstrap boot)
        {
            var w = boot.Walker;
            var bike = UnityEngine.Object.FindAnyObjectByType<BikeView>();
            string b = bike == null ? "(pas de vélo)" : bike.gameObject.activeSelf
                ? "vélo actif en " + bike.transform.position.ToString("F1") : "vélo éteint";
            return "marcheur (" + w.Position.X.ToString("0.0") + ", " + w.Position.Z.ToString("0.0") + "), " + b;
        }

        static void CloseOnPilot(Camera cam, float dist, float yaw, float height)
        {
            var p = Vector3.zero;
            var pilot = UnityEngine.Object.FindAnyObjectByType<PilotRig>();
            if (pilot == null) { Debug.LogError("[Ch'Mickair] [v25 sol] aucun pilote pour le gros plan."); return; }
            p = pilot.transform.position + Vector3.up * height;
            var offset = pilot.transform.rotation * (Quaternion.Euler(-4f, yaw, 0f) * Vector3.forward * dist);
            cam.transform.position = p + offset;
            cam.transform.LookAt(p);
        }

        /// <summary>Point praticable à `radius` m de `center` (seize caps, puis un repli à 45 m).</summary>
        static SN.Vector2 RingPoint(ValleyBootstrap boot, SN.Vector2 center, float radius)
        {
            for (int r = 0; r < 2; r++)
                for (int k = 0; k < 16; k++)
                {
                    float a = k * Mathf.PI / 8f;
                    var q = center + new SN.Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (radius + r * 15f);
                    if (boot.Walker.CanStandAt(q)) return q;
                }
            throw new InvalidOperationException("[v25 vélo] aucun point praticable à " + radius + " m");
        }

        static void Shot(Camera cam, string name)
        {
            var tex = HudCapture.Frame(cam, 1600, 900);
            File.WriteAllBytes(Path.Combine(_dir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log("[Ch'Mickair] capture " + name);
        }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
