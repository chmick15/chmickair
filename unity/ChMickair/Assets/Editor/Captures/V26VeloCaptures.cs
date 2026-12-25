using System;
using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Game.World;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures v26 du vélo : déblocage par le code secret « bicicleta » (même voie que Réglages : le vélo apparaît à côté du pilote),
// K pour monter, puis trois segments : plat sur le sentier (5 s), montée à 15 % (5 s), montée à 30 % (poussée à la main).
// Chaque segment commence par une téléportation sur un point de la pente voulue, orienté vers le haut de la pente. Trois vues
// (caméra posée à la main après la dernière image) : de côté (pédales visibles, sur le plat), de dos en roulant (montée 15 %),
// poussée en forte pente (pilote à pied à côté du vélo). Journal [v26vélo] : monté, poussé, vitesse, pente, vélo visible.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V26VeloCaptures.Run -captureDir <dossier absolu>
namespace ChMickair.EditorTools
{
    public static class V26VeloCaptures
    {
        const float Dt = 1f / 60f;
        const int W = 1600, H = 900;
        const BindingFlags All = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
        static string _dir;

        public static void Run()
        {
            _dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/jeu"));
            Directory.CreateDirectory(_dir);
            GameSettings.SetLanguage(0);
            GameSettings.SetTextScaleIndex(0);
            var inv = new Inventory { Coins = 40, Mode = InventoryMode.Simple, PilotSex = PilotSex.Woman, PilotName = "Anaïs" };
            PlayerInventory.UseForTests(inv);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[v26vélo] pas de ValleyBootstrap dans la scène Vallee."); return; }
            boot.EnsureInit();
            var game = HikeFlyGame.Install(boot, null);
            boot.ApplyEquipment(inv);
            int oldHike = GameSettings.ViewMode(false);
            try
            {
                // -marche : contrôle de la marche à pied (jambes et bras animés), hors des captures du vélo.
                if (Arg("-marche") != null) Marche(boot); else Ride(boot, game);
            }
            catch (Exception e) { Debug.LogError("[v26vélo] " + e); }
            GameSettings.SetViewMode(false, oldHike);
            PlayerInventory.UseForTests(new Inventory());
            Debug.Log("[Ch'Mickair] captures v26 du vélo écrites : " + _dir);
        }

        static void Ride(ValleyBootstrap boot, HikeFlyGame game)
        {
            var w = boot.Walker;
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 0.8f);

            // 1. Code secret : le vélo apparaît à côté du pilote.
            var r = game.EnterSecretCode("bicicleta");
            Frames(boot, 0.5f);
            Log("code « bicicleta » " + r + ", vélo posé", w);

            // 2. K : monter (le vélo est à moins de 3 m). Au plus 3 essais.
            for (int k = 0; k < 3 && !w.Riding; k++) { Press(boot); Frames(boot, 0.4f); }
            Log("après K", w);
            if (!w.Riding) { Debug.LogError("[v26vélo] le pilote n'est pas monté sur le vélo."); return; }
            Dump(boot);

            // 3. Plat, sur le sentier : 5 s.
            var flat = Spots(w, 0f, 0.04f, true);
            if (flat.Count == 0) flat = Spots(w, 0f, 0.04f, false);
            if (!Segment(boot, flat, "plat 5 s", 5f)) return;
            DumpIk();
            // La peau du pilote n'est recalculée qu'une fois par lancement en mode batch : -pousse ne photographie que le vélo poussé.
            bool pushOnly = Arg("-pousse") != null;
            if (!pushOnly) Shot(boot, "v26_velo_de_cote", SideView);

            // 4. Montée à 15 % : 5 s, vue de dos.
            var climb = Spots(w, 0.14f, 0.16f, true, 5);
            if (climb.Count == 0) climb = Spots(w, 0.14f, 0.16f, false, 5);
            if (!Segment(boot, climb, "montée 15 % 5 s", 5f)) return;
            if (!pushOnly) Shot(boot, "v26_velo_de_dos_roulant", RearView);

            // 5. Montée à 30 % : au-delà de 25 %, le pilote pousse le vélo à la main.
            var steep = Spots(w, 0.28f, 0.34f, false);
            if (!Segment(boot, steep, "montée 30 % poussée", 2.5f)) return;
            Shot(boot, "v26_velo_pousse_forte_pente", PushView);
        }

        /// <summary>Contrôle : le randonneur marche 1,5 s sur le sentier du décollage, vu de côté (image dans -captureDir).</summary>
        static void Marche(ValleyBootstrap boot)
        {
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 0.8f);
            for (int i = 0; i < 90; i++) boot.Frame(Dt, new PlayInput { Move = new Vector2(0f, 1f) });
            var hk = HikerView.Current.transform;
            Vector3 p = hk.position + Vector3.up * 0.9f;
            boot.Cam.transform.position = p + hk.right * 3.0f + Vector3.up * 0.4f;
            boot.Cam.transform.LookAt(p);
            int.TryParse(Arg("-marche"), out int steps);
            for (int i = 0; i < 14 * steps; i++) boot.Frame(Dt, new PlayInput { Move = new Vector2(0f, 1f) });   // instant du pas
            {
                int n = steps;
                for (int i = 0; i < 1; i++) boot.Frame(Dt, new PlayInput { Move = new Vector2(0f, 1f) });
                p = hk.position + Vector3.up * 0.2f;
                boot.Cam.transform.position = p + hk.right * 2.4f + Vector3.up * 0.3f;
                boot.Cam.transform.LookAt(p);
                var tex = HudCapture.Frame(boot.Cam, W, H);
                File.WriteAllBytes(Path.Combine(_dir, "marche_controle_cote" + n + ".png"), tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
            }
            Debug.Log("[v26vélo] contrôle marche : vitesse " + boot.Walker.Speed.ToString("0.00") + " m/s");
        }

        struct Spot { public float X, Z, H; }

        /// <summary>Téléporte le randonneur (vélo monté) sur les points de `spots` (du plus proche) face à leur cap, jusqu'à
        /// en trouver un où il avance sans être bloqué (un arbre ou une clôture gênent parfois), puis roule `seconds`.</summary>
        static bool Segment(ValleyBootstrap boot, System.Collections.Generic.List<Spot> spots, string label, float seconds)
        {
            var w = boot.Walker;
            const int Probe = 18;   // 0,3 s d'essai
            for (int c = 0; c < spots.Count && c < 40; c++)
            {
                var s = spots[c];
                w.Teleport(new System.Numerics.Vector2(s.X, s.Z), s.H);
                SetField(boot, "_yaw", s.H * Mathf.Rad2Deg);   // la caméra regarde déjà dans le sens de la pente
                for (int i = 0; i < Probe; i++) boot.Frame(Dt, new PlayInput { Move = new Vector2(0f, 1f) });
                if (w.Blocked != WalkBlock.None || w.Speed < 0.2f)
                {
                    Debug.Log("[v26vélo] " + label + " : point " + c + " refusé (bloqué " + w.Blocked + ", vitesse " + w.Speed.ToString("0.00") + ")");
                    continue;
                }
                int n = Mathf.RoundToInt(seconds / Dt) - Probe;
                for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput { Move = new Vector2(0f, 1f) });
                Log(label, w);
                return true;
            }
            Debug.LogError("[v26vélo] " + label + " : aucun point utilisable parmi " + spots.Count + ".");
            return false;
        }

        /// <summary>Points où la pente (|∇h|, 1.0 = 45°) reste dans [lo ; hi] sur 30 m vers le haut (6 m en 6 m), du plus
        /// proche du pilote au plus loin (900 m au plus). `checks` : contrôles de 6 m en 6 m vers le haut (2 : 12 m ; 5 : 30 m). `trail` : sur le sentier. Cap = vers le haut de la pente (repère simulation).</summary>
        static System.Collections.Generic.List<Spot> Spots(Walker w, float lo, float hi, bool trail, int checks = 2)
        {
            var hf = w.Region.Hf;
            float cx = w.Position.X, cz = w.Position.Z;
            var found = new System.Collections.Generic.List<(float d2, Spot s)>();
            for (float x = cx - 900f; x <= cx + 900f; x += 5f)
            for (float z = cz - 900f; z <= cz + 900f; z += 5f)
            {
                var g = hf.Gradient(x, z);
                float m = Mathf.Sqrt(g.X * g.X + g.Y * g.Y);
                if (m < lo || m > hi) continue;
                float ux = g.X / m, uz = g.Y / m;
                bool ok = true;
                for (int k = 1; k <= checks && ok; k++)
                {
                    var gk = hf.Gradient(x + 6f * k * ux, z + 6f * k * uz);
                    float mk = Mathf.Sqrt(gk.X * gk.X + gk.Y * gk.Y);
                    ok = mk >= lo && mk <= hi;
                }
                if (!ok) continue;
                if (!Clear(w.Region, x, z)) continue;   // pas d'arbres à 6 m : les caméras de vue ne sont pas dans la forêt
                if (trail && !w.Trails.IsOnTrail(x, z)) continue;
                float d2 = (x - cx) * (x - cx) + (z - cz) * (z - cz);
                found.Add((d2, new Spot { X = x, Z = z, H = Mathf.Atan2(ux, -uz) }));   // Walker : Heading = atan2(dir.X, −dir.Y)
            }
            found.Sort((a, b) => a.d2.CompareTo(b.d2));
            var list = new System.Collections.Generic.List<Spot>();
            foreach (var f in found) list.Add(f.s);
            Debug.Log("[v26vélo] pentes " + (lo * 100f).ToString("0") + "–" + (hi * 100f).ToString("0") + " % (sentier " + trail + ") : "
                      + list.Count + " points");
            return list;
        }

        /// <summary>Terrain dégagé (densité de forêt < 30 % ici et à 6 m, dans huit directions) : les vues ne sont pas masquées.</summary>
        static bool Clear(RegionData r, float x, float z)
        {
            if (r.ForestDensity(x, z) > 0.3f) return false;
            for (int d = 0; d < 8; d++)
            {
                float a = d * Mathf.PI / 4f;
                if (r.ForestDensity(x + 6f * Mathf.Cos(a), z + 6f * Mathf.Sin(a)) > 0.3f) return false;
            }
            return true;
        }

        /// <summary>Journal IK (monde) : pédales visées, pieds, poignées visées, mains, selle, bassin, vélo.</summary>
        static void DumpIk()
        {
            var bike = UnityEngine.Object.FindAnyObjectByType<BikeView>();
            var hk = HikerView.Current.transform;
            Func<string, Transform> find = n => hk.Find(n);
            string Fmt(Vector3 v) => v.ToString("F2");
            Debug.Log("[v26vélo] IK : pédale G " + Fmt(bike.PedalWorld(0)) + ", pédale D " + Fmt(bike.PedalWorld(1))
                      + " ; pied G " + Fmt(find("FootL").position) + ", pied D " + Fmt(find("FootR").position)
                      + " ; poignée G " + Fmt(bike.GripWorld(0)) + ", D " + Fmt(bike.GripWorld(1))
                      + " ; main G " + Fmt(find("HandL").position) + ", D " + Fmt(find("HandR").position)
                      + " ; selle " + Fmt(bike.SeatWorld()) + " ; vélo " + Fmt(bike.transform.position) + ", avant " + Fmt(bike.transform.forward)
                      + " ; racine " + Fmt(hk.position) + ", avant racine " + Fmt(hk.forward));
            var hv = HikerView.Current;
            foreach (var name in new[] { "_thigh", "_shin", "_foot", "_upper", "_fore", "_hand" })
            {
                var arr = hv.GetType().GetField(name, All).GetValue(hv) as Transform[];
                Debug.Log("[v26vélo] champ " + name + " : " + (arr == null ? "tableau nul" : (arr[0] == null ? "G nul" : "G ok") + ", " + (arr[1] == null ? "D nul" : "D ok")));
            }
            for (int i = 0; i < 2; i++)
            {
                var target = hk.InverseTransformPoint(bike.PedalWorld(i) + Vector3.up * 0.075f);
                var hip = hk.TransformPoint(new Vector3(i == 0 ? -0.095f : 0.095f, 0.36f, 0f));
                var foot = find(i == 0 ? "FootL" : "FootR");
                Debug.Log("[v26vélo] IK " + (i == 0 ? "G" : "D") + " : cible locale " + Fmt(target) + ", pied local " + Fmt(hk.InverseTransformPoint(foot.position))
                          + ", hanche monde " + Fmt(hip) + ", distance hanche-cible " + Vector3.Distance(hip, bike.PedalWorld(i) + Vector3.up * 0.075f).ToString("0.00")
                          + ", distance hanche-pied " + Vector3.Distance(hip, foot.position).ToString("0.00"));
            }
        }

        /// <summary>Journal : position du randonneur et de la selle, et enfants de sa racine (repère du rig).</summary>
        static void Dump(ValleyBootstrap boot)
        {
            var hk = HikerView.Current.transform;
            var bike = UnityEngine.Object.FindAnyObjectByType<BikeView>();
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < hk.childCount; i++)
            {
                var c = hk.GetChild(i);
                sb.Append(c.name).Append('@').Append(c.localPosition.ToString("F2")).Append("; ");
            }
            Debug.Log("[v26vélo] racine randonneur " + hk.position.ToString("F2") + " ; selle " + bike.SeatWorld().ToString("F2")
                      + " ; enfants : " + sb);
        }

        // Vues : caméra posée après la dernière image (rien ne la remet à jour avant la capture).
        static void SideView(Transform bike, Transform hiker, Camera cam)
        {
            Vector3 right = bike.right, up = Vector3.up;
            Vector3 target = bike.position + up * 0.75f;
            cam.transform.position = bike.position + right * 2.4f + up * 0.7f;
            cam.transform.LookAt(target);
        }

        static void RearView(Transform bike, Transform hiker, Camera cam)
        {
            Vector3 fwd = bike.forward, up = Vector3.up;
            cam.transform.position = bike.position - fwd * 3.0f + up * 1.5f;
            cam.transform.LookAt(bike.position + up * 1.0f);
        }

        static void PushView(Transform bike, Transform hiker, Camera cam)
        {
            Vector3 right = bike.right, fwd = bike.forward, up = Vector3.up;
            Vector3 mid = (bike.position + hiker.position) * 0.5f + up * 0.6f;
            cam.transform.position = mid + right * 3.2f - fwd * 1.6f + up * 1.2f;
            cam.transform.LookAt(mid);
        }

        static void Shot(ValleyBootstrap boot, string name, Action<Transform, Transform, Camera> view)
        {
            var bike = UnityEngine.Object.FindAnyObjectByType<BikeView>();
            var hiker = HikerView.Current;
            if (bike == null || hiker == null) { Debug.LogError("[v26vélo] " + name + " : vélo ou randonneur absent."); return; }
            view(bike.transform, hiker.transform, boot.Cam);
            Debug.Log("[v26vélo] " + name + " : roulant " + hiker.Riding + ", poussé " + boot.Walker.Pushing + ", écart randonneur - vélo " + (hiker.transform.position - bike.transform.position).ToString("0.00")
                      + ", inclinaison " + hiker.transform.eulerAngles.ToString("0"));
            foreach (var n in new[] { "ThighL", "ShinL", "FootL", "UpperArmL", "HandL", "ThighR", "ShinR", "FootR" })
            {
                var t = hiker.transform.Find(n);
                if (t != null) Debug.Log("[v26vélo]   " + n + " " + t.localPosition.ToString("0.00"));
            }
            var tex = HudCapture.Frame(boot.Cam, W, H);
            File.WriteAllBytes(Path.Combine(_dir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log("[v26vélo] capture " + name + ".png");
        }

        static void Press(ValleyBootstrap boot) => boot.Frame(Dt, new PlayInput { BikePressed = true });

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        static void Log(string what, Walker w)
        {
            var bike = UnityEngine.Object.FindAnyObjectByType<BikeView>();
            var g = w.Region.Hf.Gradient(w.Position.X, w.Position.Z);
            float s = g.X * MathF.Sin(w.Heading) - g.Y * MathF.Cos(w.Heading);   // pente dans le sens de la marche
            Debug.Log("[v26vélo] " + what + " : monté " + w.Riding + ", poussé " + w.Pushing + ", vitesse " + w.Speed.ToString("0.00")
                      + " m/s, pente " + (s * 100f).ToString("0.0") + " %, bloqué " + w.Blocked + ", vélo visible " + (bike != null && bike.Shown));
        }

        static void SetField(object o, string field, object value) => o.GetType().GetField(field, All)?.SetValue(o, value);

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
