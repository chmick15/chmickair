using System;
using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Game.World;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;
using SN = System.Numerics;

// Captures v33 (V33-BUS) : porte du bus magique et de la navette (quatre côtés, fermée et ouverte), conduite à vitesse
// normale et en turbo (HUD), montée de pente. Usage :
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V33BusCaptures.Portes -captureDir <dossier>
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V33BusCaptures.Conduite -captureDir <dossier>
namespace ChMickair.EditorTools
{
    public static class V33BusCaptures
    {
        const float Dt = 1f / 60f;
        const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;
        static string _dir;
        static int _w, _h;

        /// <summary>Le bus magique posé près de Port-Thermique, vu des quatre côtés, porte fermée puis ouverte ; puis la
        /// navette (même modèle, porte avant) fermée et ouverte.</summary>
        public static void Portes()
        {
            Setup(out var boot, out var game);
            var cam = boot.Cam;
            var w = boot.Walker;
            var magic = Field<MagicBus>(game, "_magic");
            var visual = Field<HikeFlyMinibus>(game, "_magicVisual");
            var shuttle = Field<HikeFlyMinibus>(game, "_minibus");
            var stop = boot.Shuttle.Stops["port_thermique"].Pos;

            // Le joueur au quai : le bus apparaît à côté ; puis le joueur s'écarte de 25 m (pas dans le cadre).
            w.Teleport(SimMath.XZ(stop));
            Frames(boot, 0.5f);
            game.EnterSecretCode("bus_magique");
            Frames(boot, 0.5f);
            var at = magic.Pos;
            w.Teleport(at + new SN.Vector2(25f, 0f));
            Frames(boot, 0.8f);
            var root = Root(visual);
            Debug.Log("[Ch'Mickair] V33 porte : bus magique en " + at + " cap " + magic.Heading + " ; racine " + (root != null ? root.position.ToString("0.00") : "null"));

            visual.DoorOpen = 0f;
            Frames(boot, 0.2f);
            View(cam, root, new Vector3(8.5f, 1.8f, 0f), new Vector3(0f, 1.3f, 0f), 40f);
            Shot(cam, "p1_bus_droite_ferme");
            View(cam, root, new Vector3(3.8f, 1.6f, 4.2f), new Vector3(1.0f, 1.4f, 1.2f), 40f);
            Shot(cam, "p2_bus_porte_avant_droite_ferme");
            View(cam, root, new Vector3(-8.5f, 1.8f, 0f), new Vector3(0f, 1.3f, 0f), 40f);
            Shot(cam, "p3_bus_gauche_ferme");
            View(cam, root, new Vector3(0f, 1.6f, 8.5f), new Vector3(0f, 1.2f, 0f), 40f);
            Shot(cam, "p4_bus_avant_ferme");
            View(cam, root, new Vector3(0f, 1.6f, -8.5f), new Vector3(0f, 1.2f, 0f), 40f);
            Shot(cam, "p5_bus_arriere_ferme");
            View(cam, root, new Vector3(6f, 3f, 6f), new Vector3(0f, 1.2f, 0f), 40f);
            Shot(cam, "p6_bus_trois_quarts_avant");

            visual.DoorOpen = 1f;
            Frames(boot, 0.8f);
            View(cam, root, new Vector3(8.5f, 1.8f, 0f), new Vector3(0f, 1.3f, 0f), 40f);
            Shot(cam, "q1_bus_droite_ouverte");
            View(cam, root, new Vector3(3.8f, 1.6f, 4.2f), new Vector3(1.0f, 1.4f, 1.2f), 40f);
            Shot(cam, "q2_bus_porte_avant_droite_ouverte");
            View(cam, root, new Vector3(2.6f, 1.2f, 0.6f), new Vector3(1.0f, 1.2f, 1.2f), 60f);
            Shot(cam, "q3_bus_porte_ouverte_interieur");
            View(cam, root, new Vector3(0f, 1.6f, 8.5f), new Vector3(0f, 1.2f, 0f), 40f);
            Shot(cam, "q4_bus_avant_ouverte");
            visual.DoorOpen = 0f;

            // La navette : même porte, côté droit, fermée puis ouverte. Le bus magique est masqué pour cette série.
            var shuttleRoot = Root(shuttle);
            var sp = at + new SN.Vector2(-12f, 0f);
            root.gameObject.SetActive(false);
            shuttle.DoorOpen = 0f;
            for (int k = 0; k < 2; k++)
            {
                shuttle.DoorOpen = k;
                shuttle.Render(true, new SN.Vector3(sp.X, w.Ground(sp), sp.Y), new SN.Vector3(sp.X, w.Ground(sp), sp.Y), magic.Heading, 1f, 0f, 0.5f);
                shuttleRoot = Root(shuttle);
                string tag = k == 0 ? "r" : "s";
                string state = k == 0 ? "fermee" : "ouverte";
                View(cam, shuttleRoot, new Vector3(8.5f, 1.8f, 0f), new Vector3(0f, 1.3f, 0f), 40f);
                Shot(cam, tag + "1_navette_droite_" + state);
                View(cam, shuttleRoot, new Vector3(3.8f, 1.6f, 4.2f), new Vector3(1.0f, 1.4f, 1.2f), 40f);
                Shot(cam, tag + "2_navette_porte_avant_droite_" + state);
                View(cam, shuttleRoot, new Vector3(0f, 1.6f, 8.5f), new Vector3(0f, 1.2f, 0f), 40f);
                Shot(cam, tag + "3_navette_avant_" + state);
            }
            shuttle.DoorOpen = 0f;
            Debug.Log("[Ch'Mickair] Captures porte v33 terminées → " + _dir);
        }

        /// <summary>Conduite : le bus sur le chemin à Port-Thermique. Vitesse normale (8 s de gaz), puis turbo (Maj tenu, 8 s),
        /// puis une montée de pente au turbo. Images avec le HUD (vitesse).</summary>
        public static void Conduite()
        {
            Setup(out var boot, out var game);
            var cam = boot.Cam;
            var w = boot.Walker;
            var magic = Field<MagicBus>(game, "_magic");
            var visual = Field<HikeFlyMinibus>(game, "_magicVisual");
            var stop = boot.Shuttle.Stops["port_thermique"].Pos;
            var road = boot.Shuttle.Route("port_thermique", "saint_aile");
            _follow = 0;
            // Le chemin sert de guide : le joueur (ici, la capture) tient le volant ; la direction suit le tracé.
            var a = road[0];
            var b = road[1];
            float hRoad = Mathf.Atan2(b.X - a.X, -(b.Z - a.Z));
            var right = new SN.Vector2(Mathf.Cos(hRoad), Mathf.Sin(hRoad));
            w.Teleport(SimMath.XZ(b) - right * 3.5f);
            w.Heading = hRoad;
            Frames(boot, 0.5f);
            game.EnterSecretCode("bus_magique");
            Frames(boot, 0.5f);
            Frames(boot, Dt, new PlayInput { BikePressed = true });
            Frames(boot, 0.3f);
            Debug.Log("[Ch'Mickair] V33 conduite : au volant " + magic.Driven);

            // 1. Vitesse normale : 8 s de gaz, en suivant le chemin.
            var root = Root(visual);
            Follow(boot, magic, road, 8f, 1f, false, "normal");
            ChaseShot(cam, root, "c1_route_normale_8s");

            // 2. Turbo : Maj tenu (Run) pendant 8 s ; la montée est progressive (1,5 s).
            Follow(boot, magic, road, 8f, 1f, true, "turbo");
            ChaseShot(cam, root, "c2_turbo_8s");
            Follow(boot, magic, road, 3f, 1f, true, "turbo_fin");
            ChaseShot(cam, root, "c3_turbo_11s");

            // 3. Relâcher le turbo : le bus revient à 50 km/h.
            Follow(boot, magic, road, 6f, 1f, false, "relache");
            ChaseShot(cam, root, "c4_relache_50kmh");

            // 4. Pente : le bus est posé en montée (cap vers le haut), turbo tenu 8 s.
            if (FindSlope(boot, SimMath.XZ(stop), out var at, out var up))
            {
                w.Teleport(at);
                w.Heading = Mathf.Atan2(up.X, -up.Y);
                Frames(boot, 0.5f);
                game.EnterSecretCode("bus_magique");
                Frames(boot, 0.5f);
                Frames(boot, Dt, new PlayInput { BikePressed = true });
                Frames(boot, 0.3f);
                float y0 = w.Ground(magic.Pos);
                var fw0 = magic.Dir;
                Debug.Log(string.Format("[Ch'Mickair] V33 pente debug : joueur {0} cap joueur {1:0.000} ; bus {2} cap {3:0.000} dir {4} ; up {5} ; pente bus {6:0.000} ; pente joueur {7:0.000}",
                    at, w.Heading, magic.Pos, magic.Heading, fw0, up,
                    (w.Ground(magic.Pos + fw0) - w.Ground(magic.Pos - fw0)) / 2f, (w.Ground(at + up) - w.Ground(at - up)) / 2f));
                root = Root(visual);
                Drive(boot, magic, 8f, new PlayInput { Move = new Vector2(0f, 1f), Run = true }, "pente_turbo");
                Debug.Log(string.Format("[Ch'Mickair] V33 pente turbo : dénivelé {0:0.0} m en 8 s, vitesse {1:0.0} km/h", w.Ground(magic.Pos) - y0, magic.Speed * 3.6f));
                ChaseShot(cam, root, "d1_montee_pente_turbo");
            }
            else Debug.LogWarning("[Ch'Mickair] V33 : aucune pente trouvée près de Port-Thermique.");
            Debug.Log("[Ch'Mickair] Captures conduite v33 terminées → " + _dir);
        }

        /// <summary>Image de poursuite : la caméra du jeu (véhicule) à l'image, puis une vue fixe de côté pour voir la caisse.</summary>
        static void ChaseShot(Camera cam, Transform root, string name)
        {
            Shot(cam, name);
            if (root != null)
            {
                View(cam, root, new Vector3(-6f, 3.2f, -7f), new Vector3(0f, 1.4f, 0.5f), 45f);
                Shot(cam, name + "_cote");
            }
        }

        /// <summary>Suit le chemin `road` (points de la simulation) : la direction vise un point à ~15 m devant le bus.
        /// Gaz `throttle`, turbo `run`. Même entrée que le joueur (PlayInput.Move, Run).</summary>
        static void Follow(ValleyBootstrap boot, MagicBus magic, System.Collections.Generic.IList<SN.Vector3> road, float seconds, float throttle, bool run, string tag)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++)
            {
                var p = magic.Pos;
                // Point du chemin le plus proche (vers l'avant), puis un point à 15 m devant.
                int best = _follow;
                float bestD = float.MaxValue;
                for (int k = _follow; k < Mathf.Min(road.Count, _follow + 400); k++)
                {
                    float d = SN.Vector2.Distance(p, SimMath.XZ(road[k]));
                    if (d < bestD) { bestD = d; best = k; }
                }
                _follow = best;
                int t = best;
                float run15 = 0f;
                while (t + 1 < road.Count && run15 < 15f)
                {
                    run15 += SN.Vector2.Distance(SimMath.XZ(road[t]), SimMath.XZ(road[t + 1]));
                    t++;
                }
                var target = SimMath.XZ(road[t]);
                float want = Mathf.Atan2(target.X - p.X, -(target.Y - p.Y));
                float err = Mathf.Atan2(Mathf.Sin(want - magic.Heading), Mathf.Cos(want - magic.Heading));
                float steer = Mathf.Clamp(err * 2.5f, -1f, 1f);
                var input = new PlayInput { Move = new Vector2(steer, throttle), Run = run };
                boot.Frame(Dt, input);
                if (i % 60 == 59)
                    Debug.Log(string.Format("[Ch'Mickair] V33 {0} t={1:0.0}s : {2:0.0} km/h, turbo {3:0.00}, contact {4}, sur le chemin {5}, pos {6}, direction {7:0.0}°, sol {8:0.00} pente {9:0.000}",
                        tag, (i + 1) * Dt, magic.Speed * 3.6f, magic.Boost, magic.Hit, boot.Walker.Trails.IsOnTrail(magic.Pos.X, magic.Pos.Y), magic.Pos, err * Mathf.Rad2Deg,
                        boot.Walker.Ground(magic.Pos), (boot.Walker.Ground(magic.Pos + magic.Dir) - boot.Walker.Ground(magic.Pos - magic.Dir)) / 2f));
            }
        }

        static int _follow;

        static void Drive(ValleyBootstrap boot, MagicBus magic, float seconds, PlayInput input, string tag)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++)
            {
                boot.Frame(Dt, i == 0 ? input : new PlayInput { Move = input.Move, Run = input.Run });
                if (i % 60 == 59)
                    Debug.Log(string.Format("[Ch'Mickair] V33 {0} t={1:0.0}s : {2:0.0} km/h, turbo {3:0.00}, contact {4}, sur le chemin {5}, pos {6}, sol {7:0.00} pente {8:0.000}",
                        tag, (i + 1) * Dt, magic.Speed * 3.6f, magic.Boost, magic.Hit, boot.Walker.Trails.IsOnTrail(magic.Pos.X, magic.Pos.Y), magic.Pos,
                        boot.Walker.Ground(magic.Pos), (boot.Walker.Ground(magic.Pos + magic.Dir) - boot.Walker.Ground(magic.Pos - magic.Dir)) / 2f));
            }
        }

        static void View(Camera cam, Transform t, Vector3 from, Vector3 at, float fov)
        {
            cam.transform.position = t.TransformPoint(from);
            cam.transform.LookAt(t.TransformPoint(at));
            cam.fieldOfView = fov;
        }

        static Transform Root(HikeFlyMinibus m) => m == null ? null : Field<Transform>(m, "_root");

        static bool FindSlope(ValleyBootstrap boot, SN.Vector2 near, out SN.Vector2 at, out SN.Vector2 up)
        {
            var w = boot.Walker;
            for (float r = 60f; r <= 1500f; r += 30f)
                for (int k = 0; k < 24; k++)
                {
                    float a = k * Mathf.PI / 12f;
                    var p = near + new SN.Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
                    float gx = (w.Ground(new SN.Vector2(p.X + 3f, p.Y)) - w.Ground(new SN.Vector2(p.X - 3f, p.Y))) / 6f;
                    float gz = (w.Ground(new SN.Vector2(p.X, p.Y + 3f)) - w.Ground(new SN.Vector2(p.X, p.Y - 3f))) / 6f;
                    float g = Mathf.Sqrt(gx * gx + gz * gz);
                    if (g < 0.15f || g > 0.3f) continue;
                    if (!w.CanStandAt(p)) continue;
                    var upDir = new SN.Vector2(gx / g, gz / g);
                    var rightDir = new SN.Vector2(-upDir.Y, upDir.X);
                    float gBus = (w.Ground(p + upDir) - w.Ground(p - upDir)) / 2f;
                    if (gBus < 0.12f || gBus > 0.3f) continue;
                    // La pente tient sur 20 m (pas une bosse de quelques mètres) : sinon le bus cesse de monter.
                    if ((w.Ground(p + upDir * 20f) - w.Ground(p)) / 20f < 0.1f) continue;
                    var spot = p + rightDir * 3.5f;
                    float heading = Mathf.Atan2(upDir.X, -upDir.Y);
                    bool clear = BusFootprint.Fits(w, spot, heading);
                    clear &= (BusFootprint.Move(w, spot, spot + upDir * 2f, upDir) - spot).Length() > 1.9f;
                    if (!clear) continue;
                    at = p;
                    up = upDir;
                    return true;
                }
            at = SN.Vector2.Zero;
            up = SN.Vector2.Zero;
            return false;
        }

        static void Setup(out ValleyBootstrap boot, out HikeFlyGame game)
        {
            _w = ArgInt("-captureW", 1280);
            _h = ArgInt("-captureH", 720);
            _dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/v33_bus"));
            Directory.CreateDirectory(_dir);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) throw new Exception("Pas de ValleyBootstrap dans la scène Vallee.");
            var inv = new Inventory { Coins = 40, Mode = InventoryMode.Backpack };
            PlayerInventory.UseForTests(inv);
            boot.EnsureInit();
            game = HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_v33_bus.json"));
            inv.Mode = InventoryMode.Backpack;
            boot.ApplyEquipment(inv);
        }

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        static void Frames(ValleyBootstrap boot, float seconds, PlayInput input)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, i == 0 ? input : new PlayInput());
        }

        static void Shot(Camera cam, string name)
        {
            var tex = HudCapture.Frame(cam, _w, _h);
            string path = Path.Combine(_dir, name + ".png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log("[Ch'Mickair] Capture " + path);
        }

        static T Field<T>(object o, string name) where T : class
            => o?.GetType().GetField(name, Priv)?.GetValue(o) as T;

        static int ArgInt(string name, int fallback)
        {
            string s = Arg(name);
            return s != null && int.TryParse(s, out int v) ? v : fallback;
        }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++)
                if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
