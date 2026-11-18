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
using SN = System.Numerics;

// Captures v24 (vélo) : posé avec le pilote à côté (invite « monter »), loin (invite « faire venir »), apparition (l'ancien
// vélo disparaît), montée d'une pente à environ 20 %, Maj (pédalage fort) sur le plat. Vitesses journalisées ([v24 bike]).
// Une exécution par lot ; sortie : -captureDir. Sans sauvegarde écrite (inventaire d'essai).
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V24BikeCaptures.Run -captureDir <dossier>
namespace ChMickair.EditorTools
{
    public static class V24BikeCaptures
    {
        const float Dt = 1f / 60f;

        public static void Run()
        {
            string dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/captures/jeu"));
            Directory.CreateDirectory(dir);
            GameSettings.SetLanguage(0);
            GameSettings.SetTextScaleIndex(0);
            Scenario(dir);
            Debug.Log("[Ch'Mickair] captures v24 (vélo) écrites : " + dir);
        }

        static void Scenario(string dir)
        {
            var inv = new Inventory { Coins = 40, Mode = InventoryMode.Simple, PilotSex = PilotSex.Woman, PilotName = "Anaïs" };
            inv.UnlockBike();
            PlayerInventory.UseForTests(inv);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee."); return; }
            boot.EnsureInit();
            HikeFlyGame.Install(boot, null);
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 0.8f);
            boot.ApplyEquipment(inv);
            Frames(boot, 0.6f);
            var w = boot.Walker;

            // 1. K loin du vélo (aucun vélo encore) : il est là, à côté du pilote.
            Press(boot);
            Frames(boot, 0.5f);
            Log("fait venir (premier vélo)", w);
            Shot(boot.Cam, dir, "v24_velo_fait_venir");

            // 2. K à portée : on monte, on roule dix secondes sur le sentier, puis on descend : le vélo reste posé là.
            Press(boot);
            Frames(boot, 0.2f);
            Log("monté", w);
            Walk(boot, new Vector2(0f, 1f), 10f);
            Log("roulé 10 s", w);
            Press(boot);
            Frames(boot, 0.4f);
            var parkedAt = new SN.Vector2(w.Position.X, w.Position.Z);
            Log("descendu, posé à " + parkedAt.X.ToString("0.0") + ", " + parkedAt.Y.ToString("0.0"), w);

            // 3. Pied à terre à côté du vélo : on s'écarte de deux mètres (invite « K : monter sur le vélo »).
            Walk(boot, new Vector2(1f, 0f), 1.4f);
            Frames(boot, 0.4f);
            Shot(boot.Cam, dir, "v24_velo_pose_a_cote");

            // 4. Loin du vélo posé : on marche six mètres de plus (invite « K : faire venir ton vélo »).
            Walk(boot, new Vector2(0f, 1f), 5f);
            Frames(boot, 0.4f);
            Log("loin du vélo posé", w);
            LookAt(boot, parkedAt, -35f);
            Shot(boot.Cam, dir, "v24_velo_pose_loin_invite_faire_venir");

            // 5. Autre endroit, à une trentaine de mètres : l'ancien vélo reste là-bas.
            var far = RingPoint(boot, parkedAt, 9f);
            w.Teleport(far, Bearing(far, parkedAt));
            Frames(boot, 0.8f);
            Log("à une dizaine de mètres, l'ancien vélo est resté en place", w);
            LookAt(boot, parkedAt);
            Shot(boot.Cam, dir, "v24_velo_avant_apparition");

            // 6. K : le vélo fait son apparition à côté du pilote, l'ancien disparaît.
            Press(boot);
            Frames(boot, 1.5f);   // la phrase du vélo s'affiche entière
            Log("apparu à côté (l'ancien a disparu)", w);
            LookAt(boot, parkedAt);
            Shot(boot.Cam, dir, "v24_velo_apparu_ancien_disparu");

            // 7. Montée : pente d'environ 20 %, le cap face à la pente. Monter (K) puis pousser sur la pente.
            SN.Vector2 up; var slope = SteepTrailPoint(boot, 0.18f, 0.22f, out up);
            Teleport(boot, slope, up);
            Frames(boot, 0.8f);
            Press(boot);            // K loin du vélo : il vient à côté du pilote
            Frames(boot, 0.2f);
            Press(boot);            // K à portée : on monte
            Frames(boot, 0.2f);
            Log("sur le vélo, pied sur la pente", w);
            Walk(boot, new Vector2(0f, 1f), 4f);
            Log("montée à 20 % (pente " + boot.Region.Hf.Gradient(slope.X, slope.Y).Length().ToString("0.00") + ")", w);
            SideShot(boot, dir, "v24_velo_montee_20_pour_cent", 90f);

            // 8. Maj tenue sur le plat : pédalage fort (28 km/h attendus).
            SN.Vector2 trailDir;
            var flat = FlatTrailStart(boot, 0.02f, out trailDir);
            Teleport(boot, flat, trailDir);
            Frames(boot, 0.6f);
            Walk(boot, new Vector2(0f, 1f), 2f);
            Log("roule sans Maj sur le plat, sur le sentier (18 km/h attendus)", w);
            Walk(boot, new Vector2(0f, 1f), 2f, run: true);
            Log("Maj tenue sur le plat, sur le sentier (28 km/h attendus)", w);
            SideShot(boot, dir, "v24_velo_maj_accelere", 90f);
        }

        // ------------------------------------------------------------------ aides de scène

        /// <summary>Un appui sur K (Select + B à la manette) : monter, descendre, faire venir le vélo selon la situation.</summary>
        static void Press(ValleyBootstrap boot)
        {
            boot.Frame(Dt, new PlayInput { BikePressed = true });
        }

        /// <summary>Marche (ou roule) dans la direction `dir` (repère de la caméra, Move) pendant `seconds`.</summary>
        static void Walk(ValleyBootstrap boot, Vector2 dir, float seconds, bool run = false)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput { Move = dir, Run = run });
        }

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        /// <summary>Place le randonneur en `p`, cap `heading` (simulation), et aligne la caméra derrière lui (Move avant = cap).</summary>
        static void Teleport(ValleyBootstrap boot, SN.Vector2 p, SN.Vector2 dir)
        {
            float heading = Mathf.Atan2(dir.X, -dir.Y);
            boot.Walker.Teleport(p, heading);
            SetYaw(boot, heading * Mathf.Rad2Deg);
        }

        static void Teleport(ValleyBootstrap boot, SN.Vector2 p, float heading)
        {
            boot.Walker.Teleport(p, heading);
            SetYaw(boot, heading * Mathf.Rad2Deg);
        }

        /// <summary>Angle de la caméra (orbite) : le yaw privé de ValleyBootstrap, réglé pour que « avant » suive le cap.</summary>
        static void SetYaw(ValleyBootstrap boot, float deg)
        {
            var f = typeof(ValleyBootstrap).GetField("_yaw", BindingFlags.NonPublic | BindingFlags.Instance);
            if (f != null) f.SetValue(boot, deg);
        }

        /// <summary>Cap (rad, simulation) de `from` vers `to`.</summary>
        static float Bearing(SN.Vector2 from, SN.Vector2 to)
        {
            var d = to - from;
            return Mathf.Atan2(d.X, -d.Y);
        }

        /// <summary>Caméra derrière le randonneur, tournée vers `target` (le vélo posé reste visible au loin). Un coup de souris
        /// sans clic (MouseDelta, Look faux) garde la caméra en place : pas de recentrage pendant la capture.</summary>
        static void LookAt(ValleyBootstrap boot, SN.Vector2 target, float offsetDeg = 0f)
        {
            var p = new SN.Vector2(boot.Walker.Position.X, boot.Walker.Position.Z);
            SetYaw(boot, Bearing(p, target) * Mathf.Rad2Deg + offsetDeg);
            boot.Frame(Dt, new PlayInput { MouseDelta = new Vector2(0.6f, 0f) });
        }

        /// <summary>Vue de côté : la caméra tourne de `offsetDeg` par rapport au cap, le vélo se voit entier.</summary>
        static void SideShot(ValleyBootstrap boot, string dir, string name, float offsetDeg)
        {
            SetYaw(boot, boot.Walker.Heading * Mathf.Rad2Deg + offsetDeg);
            boot.Frame(Dt, new PlayInput { MouseDelta = new Vector2(0.6f, 0f) });
            Shot(boot.Cam, dir, name);
        }

        /// <summary>Point praticable à `radius` m de `center` (le premier des seize caps qui convient). Pas de repli sur `center` :
        /// sinon le randonneur serait sur le vélo.</summary>
        static SN.Vector2 RingPoint(ValleyBootstrap boot, SN.Vector2 center, float radius)
        {
            for (int k = 0; k < 16; k++)
            {
                float a = k * Mathf.PI / 8f;
                var q = center + new SN.Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                if (boot.Walker.CanStandAt(q)) return q;
            }
            throw new System.InvalidOperationException("[v24 bike] aucun point praticable à " + radius + " m du vélo");
        }

        /// <summary>Premier point du réseau de sentiers à `minM`..`maxM` de `from`.</summary>
        static SN.Vector2 FarTrailPoint(ValleyBootstrap boot, SN.Vector2 from, float minM, float maxM)
        {
            foreach (var t in boot.Region.Trails)
                foreach (var p in t.Points)
                {
                    float d = SN.Vector2.Distance(p, from);
                    if (d >= minM && d <= maxM && boot.Region.Hf.HeightAt(p.X, p.Y) > boot.Region.LakeLevel + 1f) return p;
                }
            return from;
        }

        /// <summary>Point de sentier dont la pente (|grad|) est dans [lo, hi] ; `up` reçoit la direction de la montée.</summary>
        static SN.Vector2 SteepTrailPoint(ValleyBootstrap boot, float lo, float hi, out SN.Vector2 up)
        {
            foreach (var t in boot.Region.Trails)
                foreach (var p in t.Points)
                {
                    var g = boot.Region.Hf.Gradient(p.X, p.Y);
                    float s = g.Length();
                    if (s < lo || s > hi || !boot.Region.Hf.Contains(p.X, p.Y, 80f)) continue;
                    if (boot.Region.Hf.HeightAt(p.X, p.Y) < boot.Region.LakeLevel + 5f) continue;
                    up = g / s;
                    return p;
                }
            up = new SN.Vector2(0f, -1f);
            return new SN.Vector2(boot.Region.Hf.OriginX + boot.Region.Hf.SizeM * 0.5f, boot.Region.Hf.OriginZ + boot.Region.Hf.SizeM * 0.5f);
        }

        /// <summary>Point de sentier presque plat (|grad| ≤ `max`), sur le sentier (IsOnTrail), et le cap unitaire du tronçon
        /// suivant (`dir`) : on roule le long du sentier, à 18 km/h ou 28 km/h, sans sortir du sentier.</summary>
        static SN.Vector2 FlatTrailStart(ValleyBootstrap boot, float max, out SN.Vector2 dir)
        {
            foreach (var t in boot.Region.Trails)
                for (int i = 0; i + 1 < t.Points.Length; i++)
                {
                    var p = t.Points[i];
                    var q = t.Points[i + 1];
                    if (SN.Vector2.Distance(p, q) < 20f) continue;
                    if (boot.Region.Hf.Gradient(p.X, p.Y).Length() > max) continue;
                    if (!boot.Region.Hf.Contains(p.X, p.Y, 80f)) continue;
                    if (boot.Region.Hf.HeightAt(p.X, p.Y) < boot.Region.LakeLevel + 5f) continue;
                    if (!boot.Walker.Trails.IsOnTrail(p.X, p.Y)) continue;
                    dir = SN.Vector2.Normalize(q - p);
                    return p;
                }
            dir = new SN.Vector2(0f, -1f);
            return new SN.Vector2(boot.Walker.Position.X, boot.Walker.Position.Z);
        }

        static void Log(string what, Walker w)
        {
            Debug.Log("[Ch'Mickair] [v24 bike] " + what + " : riding " + w.Riding + ", poussé " + w.Pushing
                      + ", vitesse " + (w.Speed * 3.6f).ToString("0.0") + " km/h, énergie " + w.Energy.ToString("0.00")
                      + ", bloqué " + w.Blocked);
        }

        static void Shot(Camera cam, string dir, string name)
        {
            var tex = HudCapture.Frame(cam, 1600, 900);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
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
