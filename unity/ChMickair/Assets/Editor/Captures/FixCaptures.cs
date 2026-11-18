using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.Buildings;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Game.Sky;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SN = System.Numerics;

// Contrôle des corrections : nuages derrière le relief et un bâtiment, manche à air, quai et embarquement
// au téléphérique (accéléré), personnages de près.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.FixCaptures.Run -captureDir <dossier>
// Les nuages sont recherchés là où ils sont masqués (relief ou chalet) : sans masquage correct, on le voit.
namespace ChMickair.EditorTools
{
    public static class FixCaptures
    {
        const int W = 1600, H = 900;
        const float Dt = 1f / 60f;

        public static void Run()
        {
            string dir = Arg("-captureDir") ?? "Captures/fix";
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
            game.Inv.Add("cable_pass");
            var rig = SkyRig.ApplyEditorState(region, 14f, 1f, SkyQuality.High);
            var clouds = rig.CurrentWeather.Clouds();
            Debug.Log($"[Ch'Mickair] Ciel 14 h : {clouds.Count} cumulus, base {rig.CurrentWeather.ConvectionTop():0} m");
            Frames(boot, 0.5f, new PlayInput());

            // 1. Nuages masqués par le relief, puis par un chalet (vue à la première personne).
            var start = region.Poi("saint_aile");
            if (FindMasked(boot, rig, clouds, new SN.Vector2(start.X, start.Z), null, out var eye1, out var yaw1, out var pitch1))
            {
                Eye(boot, eye1, yaw1, pitch1);
                Frames(boot, 0.3f, new PlayInput());
                rig.Follow(cam.transform.position);
                Shot(cam, dir, "fix_nuages_montagne");
            }
            else Debug.LogWarning("[Ch'Mickair] Aucun nuage masqué par le relief trouvé.");
            var chalets = new System.Collections.Generic.List<Building>();
            foreach (var b in boot.Layout.Buildings)
                if (b.Kind == BuildingKind.Chalet) chalets.Add(b);
            if (FindMasked(boot, rig, clouds, null, chalets, out var eye2, out var yaw2, out var pitch2))
            {
                Eye(boot, eye2, yaw2, pitch2);
                Frames(boot, 0.3f, new PlayInput());
                rig.Follow(cam.transform.position);
                Shot(cam, dir, "fix_nuages_batiment");
            }
            else Debug.LogWarning("[Ch'Mickair] Aucun nuage masqué par un chalet trouvé.");

            // 2. Manche à air : vue de côté, le vent local est affiché.
            Windsock(boot, cam, dir, rig);

            // 3. Quai du téléphérique : rampe, quai, attente, embarquement, trajet accéléré.
            var cable = boot.Cable;
            var fwd = SimMath.SafeNormalize(new SN.Vector2(cable.DirAt(0f).X, cable.DirAt(0f).Z));
            var centre = SimMath.XZ(cable.Bottom);
            var from = centre + fwd * 17f + new SN.Vector2(-fwd.Y, fwd.X) * 0.6f;
            PlaceFacing(boot, from, centre);
            SetField(boot, "_dist", 6f);
            var walk = new PlayInput { Move = new Vector2(0f, 1f) };
            int guard = 0;
            while (SN.Vector2.Distance(SimMath.XZ(boot.Walker.Position), centre) > 12.5f && guard++ < 4000) Frames(boot, Dt, walk);
            Frames(boot, 1.0f, walk);
            Shot(cam, dir, "fix_quai_rampe");
            while (SN.Vector2.Distance(SimMath.XZ(boot.Walker.Position), centre) > 2.5f && guard++ < 8000) Frames(boot, Dt, walk);
            Frames(boot, 0.5f, new PlayInput());
            Debug.Log($"[Ch'Mickair] Sur le quai : hauteur {boot.Walker.Position.Y - cable.Bottom.Y:0.00} m au-dessus de la gare, bloqué : {boot.Walker.Blocked}");
            Shot(cam, dir, "fix_quai_sur_le_quai");

            Frames(boot, Dt, new PlayInput { InteractPressed = true });
            Frames(boot, 1.0f, new PlayInput());
            Debug.Log($"[Ch'Mickair] Après E : attente {cable.Waiting}, en cabine {cable.Riding}");
            if (cable.Waiting) Shot(cam, dir, "fix_attente_cabine");
            float t = 0f;
            while (!cable.Riding && t < 60f)
            {
                Frames(boot, Dt, new PlayInput());
                t += Dt;
            }
            Frames(boot, 2.5f, new PlayInput());
            Shot(cam, dir, "fix_telepherique_embarque");
            Frames(boot, Dt, new PlayInput { TravelPressed = true });
            Frames(boot, Dt, new PlayInput { TravelPressed = true });
            Frames(boot, 3.0f, new PlayInput());
            Debug.Log($"[Ch'Mickair] Trajet ×{cable.SpeedMult:0} : progression {cable.Progress:0} m sur {cable.Length:0} m, cabines {cable.Cabins}");
            Shot(cam, dir, "fix_telepherique_accelere");
            Frames(boot, Dt, new PlayInput { SkipPressed = true });
            Frames(boot, 0.5f, new PlayInput());

            // Diagnostic : rendus des personnages (nombre, limites, position).
            foreach (var a in Object.FindObjectsByType<ChMickair.Game.HikeFly.NpcAnchor>())
            {
                var rs = a.GetComponentsInChildren<Renderer>();
                var b = new Bounds(a.transform.position, Vector3.zero);
                foreach (var r in rs) b.Encapsulate(r.bounds);
                Debug.Log($"[Ch'Mickair] PNJ {a.Id} : {rs.Length} rendus, centre {b.center}, taille {b.size}, actif {a.gameObject.activeInHierarchy}");
            }

            // 4. Personnages de près (regard vers le joueur qui approche).
            foreach (var id in new[] { "lucie", "marcel", "anna" })
            {
                var p = boot.Npcs.Positions[id];
                var npc = new SN.Vector2(p.X, p.Z);
                // Le randonneur arrive du sud (−z sim), à 2,6 m du personnage.
                var stand = npc + new SN.Vector2(0f, -2.6f);
                PlaceFacing(boot, stand, npc);
                SetField(boot, "_dist", 1.7f);
                Frames(boot, 2.0f, new PlayInput());
                // Vue de côté, hors de l'avatar du randonneur : la caméra est posée après le dernier pas.
                var nu = Conv.ToUnity(p);
                var camPos = nu + new Vector3(-1.2f, 1.45f, 1.9f);   // devant le personnage (il regarde le joueur, au sud)
                cam.transform.SetPositionAndRotation(camPos, Quaternion.LookRotation(nu + Vector3.up * 1.45f - camPos));
                Shot(cam, dir, "fix_pnj_" + id);
            }
            Debug.Log("[Ch'Mickair] Contrôles des corrections terminés → " + Path.GetFullPath(dir));
        }

        /// <summary>Cherche un point de vue d'où un nuage est masqué par le relief (`center`) ou par un chalet (`chalets`).</summary>
        static bool FindMasked(ValleyBootstrap boot, SkyRig rig, System.Collections.Generic.List<Cloud> clouds, SN.Vector2? center,
                               System.Collections.Generic.List<Building> chalets, out SN.Vector3 eye, out float yawDeg, out float pitchDeg)
        {
            eye = SN.Vector3.Zero;
            yawDeg = 0f;
            pitchDeg = 0f;
            var eyes = new System.Collections.Generic.List<SN.Vector3>();
            if (center.HasValue)
            {
                float g = boot.Region.GroundAt(center.Value.X, center.Value.Y);
                eyes.Add(new SN.Vector3(center.Value.X, g + 1.6f, center.Value.Y));
            }
            else
            {
                foreach (var b in chalets)
                    for (int k = 0; k < 8; k++)
                    {
                        float a = k * Mathf.PI / 4f;
                        var q = new SN.Vector2(b.Pos.X, b.Pos.Z) + new SN.Vector2(Mathf.Sin(a), Mathf.Cos(a)) * 9f;
                        float g = boot.Region.GroundAt(q.X, q.Y);
                        eyes.Add(new SN.Vector3(q.X, g + 1.6f, q.Y));
                    }
            }
            foreach (var e in eyes)
            {
                for (float yaw = 0f; yaw < 360f; yaw += 3f)
                    for (float pitch = -4f; pitch <= 12f; pitch += 2f)
                        foreach (var c in clouds)
                        {
                            float dx = c.X - e.X, dz = c.Z - e.Z;
                            float horiz = Mathf.Sqrt(dx * dx + dz * dz);
                            if (horiz < 1500f || horiz > 9000f) continue;
                            float cy = c.Base + c.Thickness * 0.4f;
                            var target = new SN.Vector3(c.X, cy, c.Z);
                            // Direction Unity du nuage : (dx, dy, −dz).
                            float cYaw = Mathf.Atan2(dx, -dz) * Mathf.Rad2Deg;
                            float cPitch = Mathf.Atan2(cy - e.Y, horiz) * Mathf.Rad2Deg;
                            if (Mathf.Abs(Mathf.DeltaAngle(yaw, cYaw)) > 10f || Mathf.Abs(pitch - cPitch) > 6f) continue;
                            if (!Occluded(boot, e, target, chalets)) continue;
                            eye = e;
                            yawDeg = yaw;
                            pitchDeg = pitch;
                            Debug.Log($"[Ch'Mickair] Nuage masqué ({(chalets != null ? "chalet" : "relief")}) : {horiz:0} m, cap {yaw:0}°, pente {pitch:0}°");
                            return true;
                        }
            }
            return false;
        }

        static bool Occluded(ValleyBootstrap boot, SN.Vector3 e, SN.Vector3 target, System.Collections.Generic.List<Building> chalets)
        {
            float dist = SN.Vector3.Distance(e, target);
            for (float s = 25f; s < dist * 0.97f; s += 15f)
            {
                var p = e + (target - e) * (s / dist);
                if (chalets == null)
                {
                    if (boot.Region.GroundAt(p.X, p.Z) > p.Y + 2f) return true;
                }
                else
                {
                    foreach (var b in chalets)
                    {
                        if (SN.Vector2.Distance(new SN.Vector2(p.X, p.Z), new SN.Vector2(b.Pos.X, b.Pos.Z)) > 5f) continue;
                        if (p.Y < b.Pos.Y + b.Height && p.Y > b.Pos.Y) return true;
                    }
                }
            }
            return false;
        }

        static void Windsock(ValleyBootstrap boot, Camera cam, string dir, SkyRig rig)
        {
            WindsockView view = null;
            foreach (var v in Object.FindObjectsByType<WindsockView>())
                if (view == null || v.name.Contains("deco_brise")) view = v;
            if (view == null)
            {
                Debug.LogWarning("[Ch'Mickair] Pas de manche à air dans la scène.");
                return;
            }
            var s = Conv.ToSim(view.transform.position);
            var wind = boot.Weather.WindAt(new SN.Vector3(s.X, s.Y + 5.5f, s.Z));
            Debug.Log($"[Ch'Mickair] Manche {view.name} : vent {new SN.Vector2(wind.X, wind.Z).Length():0.0} m/s vers {Mathf.Atan2(wind.X, -wind.Z) * Mathf.Rad2Deg:0}° (sim)");
            var at = new SN.Vector2(s.X, s.Z);
            var from = at + new SN.Vector2(-9f, -9f);
            PlaceFacing(boot, from, at);
            SetField(boot, "_dist", 9f);
            Frames(boot, 1.5f, new PlayInput());
            Shot(cam, dir, "fix_manche_vent");
            SetField(boot, "_dist", 4.5f);
        }

        // ------------------------------------------------------------------ outils

        static void Eye(ValleyBootstrap boot, SN.Vector3 eye, float yawDeg, float pitchDeg)
        {
            PlaceAt(boot, new SN.Vector2(eye.X, eye.Z), yawDeg * Mathf.Deg2Rad);
            SetView(boot, ValleyBootstrap.ViewMode.First);
            SetField(boot, "_yaw", yawDeg);
            SetField(boot, "_pitch", -pitchDeg);
            Frames(boot, Dt, new PlayInput());
        }

        static void PlaceAt(ValleyBootstrap boot, SN.Vector2 at, float headingRad)
        {
            boot.Walker.Teleport(at, headingRad);
            boot.Walker.StopRoute();
            SetField(boot, "_prevPos", boot.Walker.Position);
        }

        /// <summary>Pose le randonneur en `from`, face à `to` (cap de la marche et de la caméra).</summary>
        static void PlaceFacing(ValleyBootstrap boot, SN.Vector2 from, SN.Vector2 to)
        {
            var d = SN.Vector2.Normalize(to - from);
            float heading = Mathf.Atan2(d.X, -d.Y);
            PlaceAt(boot, from, heading);
            SetView(boot, ValleyBootstrap.ViewMode.Orbit);
            SetField(boot, "_yaw", heading * Mathf.Rad2Deg);
            SetField(boot, "_pitch", -12f);
            Frames(boot, Dt, new PlayInput());
        }

        /// <summary>Amène la vue courante à `v` en appuyant sur V (cycle 1re personne → poursuite → 3e personne).</summary>
        static void SetView(ValleyBootstrap boot, ValleyBootstrap.ViewMode v)
        {
            for (int i = 0; i < 3 && boot.View != v; i++) Frames(boot, Dt, new PlayInput { ViewPressed = true });
            Frames(boot, Dt, new PlayInput());
        }

        static void SetField(object o, string name, object value)
        {
            var f = o.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            if (f == null) Debug.LogError("[Ch'Mickair] Champ introuvable : " + name);
            else f.SetValue(o, value);
        }

        static void Frames(ValleyBootstrap boot, float seconds, PlayInput input)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, input);
        }

        static void Shot(Camera cam, string dir, string name)
        {
            var tex = HudCapture.Frame(cam, W, H);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        static string Arg(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
