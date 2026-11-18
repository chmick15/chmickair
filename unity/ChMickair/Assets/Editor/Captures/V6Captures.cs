using System.IO;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.UI;
using ChMickair.Game.Play;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SN = System.Numerics;

// Captures des retours client v6 (voile et caméra pendant l'étalage / le pliage, 3e personne qui se recale,
// navette détaillée et suspendue au relief) :
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V6Captures.Run -captureDir <dossier>
// Scénario scripté par le même Frame que le jeu ; sans sauvegarde (savePath null).
namespace ChMickair.EditorTools
{
    public static class V6Captures
    {
        const int W = 1600, H = 900;
        const float Dt = 1f / 60f;

        public static void Run()
        {
            string dir = Arg("-captureDir") ?? "Captures/v6";
            Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null)
            {
                Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee.");
                return;
            }
            boot.EnsureInit();
            var game = HikeFlyGame.Install(boot, null);
            var cam = boot.Cam;
            var region = boot.Region;
            GameSettings.SetViewMode(true, 1);    // en vol / voile : poursuite
            GameSettings.SetViewMode(false, 2);   // à pied : 3e personne
            Frames(boot, 0.5f, new PlayInput());

            // A. Étalage en poursuite : au décollage, puis voile étalée, étalée à moitié, prête, pliage.
            boot.TeleportTo(region.Poi("deco_alpages"));
            Frames(boot, 1.0f, new PlayInput());
            Frames(boot, Dt, new PlayInput { InteractPressed = true });
            float t = 0f;
            while (boot.Parapente.Stowage == Paraglider.WingStowage.Spreading && boot.Parapente.FoldProgress > 0.85f && t < 20f)
            {
                Frames(boot, Dt, new PlayInput());
                t += Dt;
            }
            Frames(boot, 0.3f, new PlayInput());
            Shot(cam, dir, "v6_a_etalage_debut");
            t = 0f;
            while (boot.Parapente.Stowage == Paraglider.WingStowage.Spreading && boot.Parapente.FoldProgress > 0.5f && t < 20f)
            {
                Frames(boot, Dt, new PlayInput());
                t += Dt;
            }
            Frames(boot, 0.3f, new PlayInput());
            Shot(cam, dir, "v6_a_etalage_mi");
            t = 0f;
            while (boot.Parapente.Stowage == Paraglider.WingStowage.Spreading && t < 20f)
            {
                Frames(boot, Dt, new PlayInput());
                t += Dt;
            }
            Frames(boot, 1.0f, new PlayInput());
            Shot(cam, dir, "v6_a_etalee");
            // Pliage (Espace) : la caméra doit rester sur la voile et le pilote.
            Frames(boot, Dt, new PlayInput { PackPressed = true });
            Frames(boot, 2.0f, new PlayInput());
            Shot(cam, dir, "v6_a_pliage_debut");
            t = 0f;
            while (boot.Parapente.Stowage == Paraglider.WingStowage.Folding && boot.Parapente.FoldProgress < 0.45f && t < 30f)
            {
                Frames(boot, Dt, new PlayInput { PackHeld = true });
                t += Dt;
            }
            Shot(cam, dir, "v6_a_pliage_mi");
            t = 0f;
            while (boot.Parapente.Stowage == Paraglider.WingStowage.Folding && boot.Parapente.FoldProgress < 0.85f && t < 30f)
            {
                Frames(boot, Dt, new PlayInput { PackHeld = true });
                t += Dt;
            }
            Shot(cam, dir, "v6_a_pliage_fin");
            t = 0f;
            while (boot.CurrentMode == ValleyBootstrap.PlayMode.Glider && t < 60f)
            {
                Frames(boot, 0.5f, new PlayInput { PackHeld = true });
                t += 0.5f;
            }
            Frames(boot, 1.0f, new PlayInput());
            Shot(cam, dir, "v6_a_range_a_pied");

            // B. Marche en 3e personne : la souris tourne la caméra, puis on lâche la souris en marchant.
            var start = region.Poi("saint_aile");
            Place(boot, new SN.Vector2(start.X, start.Z), new SN.Vector2(start.X, start.Z) + new SN.Vector2(0f, -1f));
            Frames(boot, 1.0f, new PlayInput());
            Frames(boot, 0.25f, new PlayInput { Look = true, MouseDelta = new Vector2(30f, 0f) });
            Frames(boot, 0.3f, new PlayInput());
            Shot(cam, dir, "v6_b_souris_tournee");
            Frames(boot, 0.6f, new PlayInput { Move = new Vector2(0f, 1f) });
            Shot(cam, dir, "v6_b_marche_souris_lachee_0_6s");
            Frames(boot, 0.9f, new PlayInput { Move = new Vector2(0f, 1f) });
            Shot(cam, dir, "v6_b_marche_1_5s");
            Frames(boot, 1.5f, new PlayInput { Move = new Vector2(0f, 1f) });
            Shot(cam, dir, "v6_b_marche_3s");
            Frames(boot, 2.5f, new PlayInput { Move = new Vector2(0f, 1f) });
            Shot(cam, dir, "v6_b_marche_5_5s");

            // C. Navette : départ de Saint-Aile (vue de près à l'arrêt, puis en roulant, puis sur une pente).
            game.Inv.Add("coin", 10);
            var stop = boot.Shuttle.Stops["saint_aile"].Pos;
            Place(boot, new SN.Vector2(stop.X, stop.Z) + new SN.Vector2(1.5f, 1.5f), new SN.Vector2(stop.X, stop.Z));
            Frames(boot, 0.5f, new PlayInput());
            string steepest = "port_thermique";
            float bestGrade = -1f;
            foreach (var id in boot.Shuttle.Stops.Keys)
            {
                if (id == "saint_aile") continue;
                float g = MaxGrade(boot, boot.Shuttle.Route("saint_aile", id));
                if (g > bestGrade) { bestGrade = g; steepest = id; }
            }
            Debug.Log($"[Ch'Mickair] Trajet le plus pentu : {steepest} (pente max {bestGrade:0.000}).");
            game.DepartShuttle("saint_aile", steepest);
            Frames(boot, Dt, new PlayInput());
            var bus = GameObject.Find("Minibus");
            if (bus == null) Debug.LogError("[Ch'Mickair] Minibus introuvable.");
            else
            {
                CloseUp(cam, bus.transform, new Vector3(-6.5f, 2.2f, -5.5f), new Vector3(0f, 1.2f, 0f));
                Shot(cam, dir, "v6_c_navette_arret_pres");
                CloseUp(cam, bus.transform, new Vector3(6.0f, 1.2f, 2.0f), new Vector3(0f, 1.3f, 0f));
                Shot(cam, dir, "v6_c_navette_arret_cote");
            }
            Frames(boot, 2.0f, new PlayInput());
            if (bus != null)
            {
                CloseUp(cam, bus.transform, new Vector3(-5.5f, 1.8f, -4.0f), new Vector3(0f, 1.2f, 0f));
                Shot(cam, dir, "v6_c_navette_roule_pres");
            }
            // Recherche d'un passage en pente (le relief sous le minibus penche nettement).
            float s = 0f;
            while (s < 120f && Steepness(boot) < 0.6f * bestGrade)
            {
                Frames(boot, Dt, new PlayInput());
                s += Dt;
            }
            Debug.Log($"[Ch'Mickair] Pente sous la navette : {Steepness(boot):0.000} après {s:0.0} s.");
            ReportContacts(bus);
            if (bus != null)
            {
                bus = GameObject.Find("Minibus");
                CloseUp(cam, bus.transform, new Vector3(-7.0f, 2.5f, 1.0f), new Vector3(0f, 1.2f, 0f));
                Shot(cam, dir, "v6_c_navette_pente_cote");
                CloseUp(cam, bus.transform, new Vector3(4.0f, 2.2f, -6.5f), new Vector3(0f, 1.2f, 0f));
                Shot(cam, dir, "v6_c_navette_pente_arriere");
                CloseUp(cam, bus.transform, new Vector3(-3.0f, 6.0f, -9.0f), new Vector3(0f, 0.8f, 0f));
                Shot(cam, dir, "v6_c_navette_pente_haut");
            }
            if (bus != null)
            {
                bus = GameObject.Find("Minibus");
                ReportContacts(bus);
            }
            Frames(boot, Dt, new PlayInput());
            Debug.Log("[Ch'Mickair] Captures v6 terminées → " + dir);
        }

        /// <summary>Pente maximale (|dh/ds|) le long d'un itinéraire.</summary>
        static float MaxGrade(ValleyBootstrap boot, System.Collections.Generic.List<SN.Vector3> path)
        {
            float best = 0f;
            for (int i = 1; i < path.Count; i++)
            {
                float d = SN.Vector2.Distance(new SN.Vector2(path[i].X, path[i].Z), new SN.Vector2(path[i - 1].X, path[i - 1].Z));
                if (d < 1f) continue;
                float h0 = boot.Region.Hf.HeightAt(path[i - 1].X, path[i - 1].Z);
                float h1 = boot.Region.Hf.HeightAt(path[i].X, path[i].Z);
                best = Mathf.Max(best, Mathf.Abs(h1 - h0) / d);
            }
            return best;
        }

        /// <summary>Contrôle de contact : écart entre chaque moyeu et le relief sous lui, plus le plus bas point de la caisse.</summary>
        static void ReportContacts(GameObject bus)
        {
            if (bus == null) return;
            var boot = Object.FindAnyObjectByType<ValleyBootstrap>();
            float worst = 0f;
            int wheels = 0;
            foreach (Transform t in bus.transform)
            {
                if (t.name != "Roue") continue;
                wheels++;
                var p = t.position;
                float gap = p.y - boot.Region.GroundAt(p.x, -p.z) - 0.36f;
                worst = Mathf.Max(worst, Mathf.Abs(gap));
            }
            float lowest = float.MaxValue;
            for (float lx = -0.85f; lx <= 0.851f; lx += 0.85f)
                for (float lz = -2.2f; lz <= 2.21f; lz += 0.55f)
                {
                    var w = bus.transform.TransformPoint(new Vector3(lx, 0.55f, lz));
                    lowest = Mathf.Min(lowest, w.y - boot.Region.GroundAt(w.x, -w.z));
                }
            // Signes : relief plus haut à l'avant (et à droite) ⇔ caisse qui pique du nez vers le haut (et roule à droite).
            var hub = new Vector3[4];
            int k = 0;
            foreach (Transform t in bus.transform)
                if (t.name == "Roue" && k < 4) hub[k++] = t.position;
            float relFront = (hub[0].y + hub[1].y) * 0.5f - (hub[2].y + hub[3].y) * 0.5f;
            float relRight = (hub[1].y + hub[3].y) * 0.5f - (hub[0].y + hub[2].y) * 0.5f;
            var e = bus.transform.eulerAngles;
            Debug.Log($"[Ch'Mickair] Navette : {wheels} roues, écart moyeu-sol max {worst:0.000} m, dessous de caisse à {lowest:0.00} m du sol, " +
                      $"tangage {(e.x > 180f ? e.x - 360f : e.x):0.0}°, roulis {(e.z > 180f ? e.z - 360f : e.z):0.0}° ; " +
                      $"relief avant-arrière {relFront:0.00} m (nez {(bus.transform.forward.y > 0 ? "haut" : "bas")}), " +
                      $"droite-gauche {relRight:0.00} m (droite {(bus.transform.right.y > 0 ? "haut" : "bas")}).");
        }

        /// <summary>Pente longitudinale (dh/dx) sous le minibus, dans le sens de la marche.</summary>
        static float Steepness(ValleyBootstrap boot)
        {
            var p = boot.Walker.Position;
            float h = boot.Walker.Heading;
            var d = new SN.Vector2(Mathf.Sin(h), -Mathf.Cos(h));
            var a = new SN.Vector2(p.X, p.Z) + d * 6f;
            var b = new SN.Vector2(p.X, p.Z) - d * 6f;
            return (boot.Region.Hf.HeightAt(a.X, a.Y) - boot.Region.Hf.HeightAt(b.X, b.Y)) / 12f;
        }

        /// <summary>Cadre le minibus : `local` dans son repère (x droite, y haut, z avant), vise `look`.</summary>
        static void CloseUp(Camera cam, Transform t, Vector3 local, Vector3 look)
        {
            var pos = t.TransformPoint(local);
            var target = t.TransformPoint(look);
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(target - pos, Vector3.up));
        }

        /// <summary>Pose le randonneur en `from`, face à `to`.</summary>
        static void Place(ValleyBootstrap boot, SN.Vector2 from, SN.Vector2 to)
        {
            var d = SN.Vector2.Normalize(to - from);
            float heading = Mathf.Atan2(d.X, -d.Y);
            boot.Walker.Teleport(from, heading);
            boot.Walker.StopRoute();
            var f = typeof(ValleyBootstrap).GetField("_yaw", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            f.SetValue(boot, heading * Mathf.Rad2Deg);
            var pf = typeof(ValleyBootstrap).GetField("_prevPos", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            pf.SetValue(boot, boot.Walker.Position);
        }

        static void Frames(ValleyBootstrap boot, float seconds, PlayInput input)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, input);
        }

        static void Shot(Camera cam, string dir, string name)
        {
            var b = Object.FindAnyObjectByType<ValleyBootstrap>();
            if (b != null)
            {
                var pg = b.Parapente;
                Debug.Log($"[Ch'Mickair] {name} : mode {b.CurrentMode}, voile {pg.Stowage} {pg.FoldProgress:0.00}, etat {pg.CurrentState}, " +
                          $"pilote {pg.PilotWorldPosition()}, voile {pg.CanopyWorldPosition()}, cap {pg.HeadingDeg:0}, " +
                          $"marcheur {b.Walker.Position}, cam {cam.transform.position}, sol {b.Region.GroundAt(cam.transform.position.x, -cam.transform.position.z):0.0}");
                var wr = b.Wing != null && b.Wing.Wing != null ? b.Wing.Wing.GetComponent<MeshRenderer>() : null;
                if (wr != null) Debug.Log($"[Ch'Mickair] {name} : voile visuelle centre {wr.bounds.center}, taille {wr.bounds.size}, ancre {b.Wing.GroundPosition}");
            }
            var tex = HudCapture.Frame(cam, W, H);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        static string Arg(string name)
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
