using System;
using System.IO;
using System.Linq;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Game.Shop;
using ChMickair.Game.World;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;
using SN = System.Numerics;

// Captures v33 (navette visible à l'appel et pendant le trajet, conduite du bus magique) :
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V33NavetteCaptures.Navette -captureDir <dossier>
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V33NavetteCaptures.Bus -captureDir <dossier>
// Chaque image écrit dans le journal : où est le minibus (sim), s'il est dans le cadre de la caméra, et la distance.
namespace ChMickair.EditorTools
{
    public static class V33NavetteCaptures
    {
        const float Dt = 1f / 60f;
        const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;
        static string _dir;
        static int _w, _h;

        public static void Navette()
        {
            Setup(out var boot, out var game, out var inv);
            var cam = boot.Cam;
            var bus = Field<ShuttleBus>(game, "_bus");
            int granges = StopIndex(boot, "granges");
            int saint = StopIndex(boot, "saint_aile");

            // 1. Arrêt de Granges : le minibus est garé à Saint-Aile, on le voit peu (il est loin).
            boot.Walker.Teleport(SimMath.XZ(boot.Shuttle.Stops["granges"].Pos));
            Frames(boot, 1.0f);
            Shot(cam, "a0_arret_granges_minibus_loin");
            Log(boot, game, "a0");

            // 2. On appelle la navette : elle roule jusqu'à Granges (×4 au moins). Image toutes les 8 s de jeu, puis à la porte.
            bool asked = game.DepartShuttle("granges", "saint_aile");
            Debug.Log("[Ch'Mickair] V33 appel : demandé " + asked + " ; " + game.ShuttleStatusText("granges"));
            WaitAtDoor(boot, game, cam, bus, granges, "b", 600f);
            Debug.Log("[Ch'Mickair] V33 appel : monté " + boot.Walker.IsFollowing + " ; bus à quai " + bus.IsAt(granges) + " ; saint " + saint);
        }

        /// <summary>Attend le minibus jusqu'à la montée : une image toutes les 8 s (approche), puis porte ouverte (1,8 s après
        /// son arrivée au quai) et une image à la montée. `max` : s de jeu au plus.</summary>
        static void WaitAtDoor(ValleyBootstrap boot, HikeFlyGame game, Camera cam, ShuttleBus bus, int stop, string tag, float max)
        {
            float t = 0f, nextShot = 8f, arrived = -1f;
            int shots = 0;
            bool doorShot = false;
            while (!boot.Walker.IsFollowing && t < max)
            {
                Frames(boot, 0.1f);
                t += 0.1f;
                if (bus.IsAt(stop) && arrived < 0f)
                {
                    arrived = t;
                    Log(boot, game, tag + "_quai");
                }
                if (!doorShot && arrived >= 0f && t - arrived >= 1.8f)
                {
                    Shot(cam, tag + "_porte_ouverte");
                    Log(boot, game, tag + "_porte");
                    doorShot = true;
                }
                if (t >= nextShot && shots < 14 && !bus.IsAt(stop))
                {
                    shots++;
                    Shot(cam, string.Format("{0}{1:00}_appel_t{2:000}s", tag, shots, (int)t));
                    Log(boot, game, tag + shots);
                    nextShot += 8f;
                }
            }
            Frames(boot, 0.5f);
            Shot(cam, tag + "_montee");
            Log(boot, game, tag + "_montee");
        }

        /// <summary>Trajet seul : le minibus est à Saint-Aile (quai) ; le joueur monte et on suit le trajet.</summary>
        public static void Trajet()
        {
            Setup(out var boot, out var game, out var inv);
            var cam = boot.Cam;
            boot.Walker.Teleport(SimMath.XZ(boot.Shuttle.Stops["saint_aile"].Pos));
            Frames(boot, 0.5f);
            game.DepartShuttle("saint_aile", "port_thermique");
            Frames(boot, 0.2f);
            Log(boot, game, "t0_depart");
            Shot(cam, "t0_depart_quai");
            float t = 0f;
            int k = 0;
            float[] marks = { 1f, 4f, 10f, 20f, 30f, 45f };
            // Le minibus est déjà au quai : la porte s'ouvre, puis le joueur monte (quelques secondes).
            WaitAtDoor(boot, game, cam, Field<ShuttleBus>(game, "_bus"), StopIndex(boot, "saint_aile"), "t", 30f);
            // Jusqu'à l'arrivée (pas de limite courte : le trajet dure plusieurs minutes au ×4) ; une image toutes les 90 s.
            float nextShot = 90f;
            int more = 0;
            while (boot.Walker.IsFollowing && t < 1500f)
            {
                Frames(boot, 0.5f);
                t += 0.5f;
                if (k < marks.Length && t >= marks[k])
                {
                    Log(boot, game, "t" + (k + 1) + "_" + marks[k] + "s");
                    Shot(cam, string.Format("t{0}_trajet_{1:00}s", k + 1, (int)marks[k]));
                    k++;
                }
                else if (t >= nextShot)
                {
                    more++;
                    Log(boot, game, "tm" + more);
                    Shot(cam, string.Format("tm{0:00}_trajet_{1:000}s", more, (int)t));
                    nextShot += 90f;
                }
            }
            Frames(boot, 1.5f);
            Log(boot, game, "t_arrivee");
            Shot(cam, "t_fin_arrivee");
            Debug.Log("[Ch'Mickair] V33 trajet terminé après " + t + " s ; suit " + boot.Walker.IsFollowing + " ; bus garé à l'arrêt " + Field<ShuttleBus>(game, "_bus").ParkedAt + " ; statut " + game.ShuttleStatusText("port_thermique"));
        }

        public static void Bus()
        {
            Setup(out var boot, out var game, out var inv);
            var cam = boot.Cam;
            var magic = Field<MagicBus>(game, "_magic");
            var w = boot.Walker;

            // 1. Sur le chemin, au quai de Port-Thermique : le bus magique apparaît à côté (code secret), K monte.
            var stop = boot.Shuttle.Stops["port_thermique"].Pos;
            var road = boot.Shuttle.Route("port_thermique", "saint_aile");
            // Le bus est posé sur le chemin, à une quarantaine de mètres de l'arrêt (l'abri et les bancs sont à côté du quai).
            var a = road[0];
            var b = road[1];
            for (int i = 1; i < road.Count; i++)
            {
                a = road[i - 1];
                b = road[i];
                if (SN.Vector3.Distance(road[i], stop) >= 40f) break;
            }
            // Le joueur se tient à 3,5 m à gauche du chemin : le bus apparaît à sa droite, sur le chemin.
            float hRoad = Mathf.Atan2(b.X - a.X, -(b.Z - a.Z));
            var right = new SN.Vector2(Mathf.Cos(hRoad), Mathf.Sin(hRoad));
            var bp = SimMath.XZ(b);
            w.Teleport(bp - right * 3.5f);
            w.Heading = hRoad;
            Frames(boot, 0.5f);
            game.EnterSecretCode("bus_magique");
            Frames(boot, 0.5f);
            Shot(cam, "e0_bus_pose_a_cote");
            Frames(boot, Dt, new PlayInput { BikePressed = true });
            Frames(boot, 0.3f);
            Debug.Log("[Ch'Mickair] V33 bus : au volant " + magic.Driven + " en " + magic.Pos);
            Shot(cam, "e1_au_volant_arret");

            // 2. Sur le chemin : accélérer 6 s (vitesse de croisière attendue sur chemin : 14 m/s).
            Drive(boot, game, magic, 6f, new PlayInput { Move = new Vector2(0f, 1f) }, "f_avance_route");
            Shot(cam, "f1_avance_route_6s");
            // 3. Virage à droite puis à gauche, toujours en avançant (2 s chacun).
            Drive(boot, game, magic, 2f, new PlayInput { Move = new Vector2(1f, 1f) }, "g_virage_droite");
            Shot(cam, "g1_virage_droite");
            Drive(boot, game, magic, 2f, new PlayInput { Move = new Vector2(-1f, 1f) }, "g_virage_gauche");
            Shot(cam, "g2_virage_gauche");
            // 4. Freiner (S) jusqu'à l'arrêt, puis relâcher : le bus tient en place (ou roule à peine).
            DriveUntilStopped(boot, game, magic, new Vector2(0f, -1f), "h_freine");
            Drive(boot, game, magic, 1f, new PlayInput(), "h_arret");
            Shot(cam, "h1_arrete");
            // 5. K à l'arrêt : le joueur descend, le bus reste là.
            Frames(boot, Dt, new PlayInput { BikePressed = true });
            Frames(boot, 0.3f);
            Debug.Log("[Ch'Mickair] V33 bus : descendu " + !magic.Driven + " ; bus " + magic.Pos + " ; joueur " + SimMath.XZ(w.Position));
            Shot(cam, "i1_descendu");

            // 6. Pente : un point en pente modérée à ~150 m, cap vers le haut ; le joueur y met le bus (K), puis monte.
            if (FindSlope(boot, SimMath.XZ(stop), out var at, out var up))
            {
                w.Teleport(at);
                w.Heading = Mathf.Atan2(up.X, -up.Y);
                Frames(boot, 0.5f);
                game.EnterSecretCode("bus_magique");
                Frames(boot, 0.5f);
                {
                    var sp = magic.Pos;
                    var fw = magic.Dir;
                    var st1 = sp + fw * 0.00015f;
                    Debug.Log(string.Format("[Ch'Mickair] V33 sonde sol : hauteur {0:0.00} ; lac {1:0.00} ; pas 0,15 mm : collide {2} ; pas 0,5 m : collide {3} ; chevauche {4}",
                        boot.Walker.Ground(sp), boot.Region.LakeLevel, boot.Walker.Collide(sp, st1) - sp, boot.Walker.Collide(sp, sp + fw * 0.5f) - sp,
                        BusFootprint.Fits(boot.Walker, sp, magic.Heading)));
                }
                Debug.Log(string.Format("[Ch'Mickair] V33 pente : bus posé en {0} (joueur {1}), contact {2}, pente lue {3:0.00}", magic.Pos, at, magic.Hit,
                    (w.Ground(magic.Pos + magic.Dir) - w.Ground(magic.Pos - magic.Dir)) / 2f));
                Frames(boot, Dt, new PlayInput { BikePressed = true });
                Frames(boot, 0.3f);
                Debug.Log("[Ch'Mickair] V33 pente : au volant " + magic.Driven + " en " + at + " cap vers le haut " + up);
                float y0 = w.Ground(magic.Pos);
                Drive(boot, game, magic, 8f, new PlayInput { Move = new Vector2(0f, 1f) }, "j_monte_pente");
                Debug.Log(string.Format("[Ch'Mickair] V33 pente : dénivelé monté {0:0.0} m en 8 s", w.Ground(magic.Pos) - y0));
                Shot(cam, "j1_monte_pente");
                // 7. Freiner, puis reculer (la pente descend) 6 s, puis relâcher.
                DriveUntilStopped(boot, game, magic, new Vector2(0f, -1f), "k_freine_pente");
                Drive(boot, game, magic, 6f, new PlayInput { Move = new Vector2(0f, -1f) }, "k_recule_pente");
                Shot(cam, "k1_recule_pente");
                Drive(boot, game, magic, 8f, new PlayInput(), "k_roue_libre");
                Debug.Log(string.Format("[Ch'Mickair] V33 pente : arrêté {0}, vitesse {1:0.00} m/s", magic.Speed <= MagicBus.StopSpeedMs, magic.Speed));
                Frames(boot, Dt, new PlayInput { BikePressed = true });
                Frames(boot, 0.3f);
                Debug.Log("[Ch'Mickair] V33 pente : descendu " + !magic.Driven);
                Shot(cam, "l1_descendu_pente");
            }
            else Debug.LogWarning("[Ch'Mickair] V33 : aucune pente modérée trouvée près de Port-Thermique.");
            Debug.Log("[Ch'Mickair] Captures bus v33 terminées → " + _dir);
        }

        /// <summary>Cherche près de `near` (≤ 1,5 km) un point en pente grimpable (0,15 à 0,35 ; le bus monte jusqu'à ~0,45) :
        /// position et cap vers le haut (unitaire).</summary>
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
                    if (g < 0.15f || g > 0.35f) continue;
                    if (!w.CanStandAt(p)) continue;
                    // Dégagé à 3 et 6 m (le bus, posé à côté du joueur, ne doit toucher ni arbre ni rocher).
                    bool clear = true;
                    foreach (float rr in new[] { 1.5f, 3f, 4.5f, 6f })
                        for (int q = 0; q < 8 && clear; q++)
                        {
                            float aa = q * Mathf.PI / 4f;
                            clear = w.CanStandAt(p + new SN.Vector2(Mathf.Cos(aa) * rr, Mathf.Sin(aa) * rr));
                        }
                    // Le bus apparaît à 3,5 m à droite du joueur, cap en montée : il doit y tenir et pouvoir avancer de 2 m.
                    var upDir = new SN.Vector2(gx / g, gz / g);
                    var rightDir = new SN.Vector2(-upDir.Y, upDir.X);
                    // Pente vue par le bus (±1 m dans le sens du cap) : doit être grimpable.
                    float gBus = (w.Ground(p + upDir) - w.Ground(p - upDir)) / 2f;
                    if (gBus < 0.12f || gBus > 0.3f) continue;
                    var spot = p + rightDir * 3.5f;
                    float heading = Mathf.Atan2(upDir.X, -upDir.Y);
                    clear &= BusFootprint.Fits(w, spot, heading);
                    clear &= (BusFootprint.Move(w, spot, spot + upDir * 2f, upDir) - spot).Length() > 1.9f;
                    clear &= (BusFootprint.Move(w, spot, spot + upDir * 0.05f, upDir) - spot).Length() > 0.045f;
                    if (!clear) continue;
                    at = p;
                    up = new SN.Vector2(gx / g, gz / g);
                    return true;
                }
            at = SN.Vector2.Zero;
            up = SN.Vector2.Zero;
            return false;
        }

        /// <summary>Commande `move` jusqu'à l'arrêt (vitesse sous 0,5 m/s), 8 s au plus.</summary>
        static void DriveUntilStopped(ValleyBootstrap boot, HikeFlyGame game, MagicBus magic, Vector2 move, string tag)
        {
            float t = 0f;
            while (magic.Speed > MagicBus.StopSpeedMs && t < 8f)
            {
                boot.Frame(Dt, new PlayInput { Move = move });
                t += Dt;
            }
            Debug.Log(string.Format("[Ch'Mickair] V33 {0} : arrêt après {1:0.00} s, vitesse {2:0.00} m/s, cap {3:0.00}, pos {4}, contact {5}",
                tag, t, magic.SignedSpeed, magic.Heading, magic.Pos, magic.Hit));
        }

        /// <summary>Conduit `seconds` secondes avec la commande `input` (répétée), en journalisant la vitesse et la position.</summary>
        static void Drive(ValleyBootstrap boot, HikeFlyGame game, MagicBus magic, float seconds, PlayInput input, string tag)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++)
            {
                boot.Frame(Dt, input);
                if (i % 60 == 59)
                    Debug.Log(string.Format("[Ch'Mickair] V33 {0} t={1:0.0}s : vitesse {2:0.0} m/s, cap {3:0.00}, pos {4}, sur le chemin {5}, contact {6}",
                        tag, (i + 1) * Dt, magic.SignedSpeed, magic.Heading, magic.Pos, boot.Walker.Trails.IsOnTrail(magic.Pos.X, magic.Pos.Y), magic.Hit));
            }
        }

        static void Setup(out ValleyBootstrap boot, out HikeFlyGame game, out Inventory inv)
        {
            _w = ArgInt("-captureW", 1280);
            _h = ArgInt("-captureH", 720);
            _dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/v33_navette"));
            Directory.CreateDirectory(_dir);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) throw new Exception("Pas de ValleyBootstrap dans la scène Vallee.");
            inv = TestInventory();
            PlayerInventory.UseForTests(inv);
            boot.EnsureInit();
            game = HikeFlyGame.Install(boot, Path.Combine(Application.temporaryCachePath, "progress_v33.json"));
            inv.Mode = InventoryMode.Backpack;
            boot.ApplyEquipment(inv);
        }

        static void Log(ValleyBootstrap boot, HikeFlyGame game, string tag)
        {
            var bus = Field<ShuttleBus>(game, "_bus");
            var st = bus.State();
            var up = Conv.ToUnity(st.Pos);
            var cam = boot.Cam;
            var vp = cam.WorldToViewportPoint(up + Vector3.up * 1.2f);
            bool inView = vp.z > 0f && vp.x > 0f && vp.x < 1f && vp.y > 0f && vp.y < 1f;
            Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "[Ch'Mickair] V33 {0} : bus stop {1} moving {2} pos {3} vitesse {4:0.0} m/s ; dans le cadre {5} (vp {6:0.00},{7:0.00}, z {8:0.0}) ; distance caméra {9:0.0} m ; joueur {10} ; suit {11} ; invite « {12} »",
                tag, st.Stop, bus.Moving, st.Pos, st.Speed, inView, vp.x, vp.y, vp.z, Vector3.Distance(cam.transform.position, up),
                SimMath.XZ(boot.Walker.Position), boot.Walker.IsFollowing, game.Prompt()));
        }

        static int StopIndex(ValleyBootstrap boot, string id) => boot.Shuttle.StopList.FindIndex(s => s.Id == id);

        static T Field<T>(object o, string name) where T : class
            => o?.GetType().GetField(name, Priv)?.GetValue(o) as T;

        static Inventory TestInventory()
        {
            var inv = new Inventory { Coins = 40, Mode = InventoryMode.Backpack };
            var rescue = ShopCatalog.Of(ShopSlot.Rescue).First(a => a.Id != ShopCatalog.DefaultRescue).Id;
            string[] items = { "wing_niko_ecole_m_origine", "harness_light_gris", "jacket_alpin_rouge", "helmet_pro_bleu", "gloves_cuir_noir", rescue };
            foreach (var id in items) inv.Articles.Add(id);
            inv.Equip("wing_niko_ecole_m_origine");
            inv.Equip("harness_light_gris");
            inv.Equip("jacket_alpin_rouge");
            inv.Equip("helmet_pro_bleu");
            inv.Equip(rescue);
            return inv;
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
