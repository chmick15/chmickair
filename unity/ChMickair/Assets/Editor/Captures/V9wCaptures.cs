using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Game.Sky;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SN = System.Numerics;

// Contrôle v9w (gare du téléphérique, navette sur fort relief, contacts du randonneur) :
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V9wCaptures.Run -captureDir <dossier>
namespace ChMickair.EditorTools
{
    public static class V9wCaptures
    {
        const int W = 1600, H = 900;
        const float Dt = 1f / 60f;

        public static void Run()
        {
            string dir = Arg("-captureDir") ?? "Captures/v9w";
            Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = Object.FindAnyObjectByType<ValleyBootstrap>();
            boot.EnsureInit();
            var game = HikeFlyGame.Install(boot, null);
            var cam = boot.Cam;
            game.Inv.Add("cable_pass");
            game.Inv.Add("coin", 30);
            SkyRig.ApplyEditorState(boot.Region, 14f, 1f, SkyQuality.High);
            Frames(boot, 0.5f, new PlayInput());

            var cable = boot.Cable;
            var fwd = SimMath.SafeNormalize(new SN.Vector2(cable.DirAt(0f).X, cable.DirAt(0f).Z));
            var side = new SN.Vector2(-fwd.Y, fwd.X);
            var centre = SimMath.XZ(cable.Bottom);

            // 1. Gare : grand panneau et façade côté quai (vue depuis le quai).
            SetView(boot, ValleyBootstrap.ViewMode.Orbit);
            PlaceFacing(boot, centre + fwd * 7f + side * 3f, centre - fwd * 12f);
            SetField(boot, "_dist", 13f);
            Frames(boot, 0.5f, new PlayInput());
            Shot(cam, dir, "v9w_gare_panneau");

            PlaceFacing(boot, centre + fwd * 6f + side * 2f, centre - fwd * 9f);
            SetField(boot, "_dist", 5f);
            SetField(boot, "_pitch", 14f);   // vers le haut : le panneau est au-dessus du toit de la gare
            Frames(boot, 0.5f, new PlayInput());
            Shot(cam, dir, "v9w_gare_panneau_pres");

            // 2. Flèches au sol, à l'extérieur de la rampe.
            PlaceFacing(boot, centre + fwd * 36f, centre + fwd * 8f);
            SetField(boot, "_dist", 9f);
            Frames(boot, 0.5f, new PlayInput());
            Shot(cam, dir, "v9w_gare_fleches");

            // 3. Entrée sur le quai, zone d'embarquement, attente.
            PlaceFacing(boot, centre + fwd * 17f + side * 0.6f, centre);
            SetField(boot, "_dist", 6f);
            var walk = new PlayInput { Move = new Vector2(0f, 1f) };
            int guard = 0;
            while (SN.Vector2.Distance(SimMath.XZ(boot.Walker.Position), centre) > 4f && guard++ < 4000) Frames(boot, Dt, walk);
            Frames(boot, 0.5f, new PlayInput());
            Shot(cam, dir, "v9w_gare_sas");
            Frames(boot, Dt, new PlayInput { InteractPressed = true });
            Frames(boot, 1.0f, new PlayInput());
            Shot(cam, dir, "v9w_gare_attente");
            guard = 0;
            while (cable.Phase != CablePhase.Docking && guard++ < 60 * 120) Frames(boot, Dt, new PlayInput());
            Frames(boot, 2.5f, new PlayInput());
            Shot(cam, dir, "v9w_gare_cabine_approche");

            // 4. Embarquement en étapes : arrêt, portes, marche vers la cabine, portes qui se referment, départ.
            guard = 0;
            while (cable.Phase != CablePhase.Boarding && guard++ < 60 * 120) Frames(boot, Dt, new PlayInput());
            Frames(boot, 0.4f, new PlayInput());
            Shot(cam, dir, "v9w_embarquement_1_arret");
            Frames(boot, 1.6f, new PlayInput());
            Shot(cam, dir, "v9w_embarquement_2_marche");
            guard = 0;
            while (cable.Phase == CablePhase.Boarding && guard++ < 60 * 30) Frames(boot, Dt, new PlayInput());
            Frames(boot, 0.8f, new PlayInput());
            Shot(cam, dir, "v9w_embarquement_3_a_bord");
            Frames(boot, 4f, new PlayInput());
            Shot(cam, dir, "v9w_embarquement_4_depart");

            // 5. Trajet accéléré (×16), puis arrivée : arrêt à la gare amont, débarquement.
            Frames(boot, Dt, new PlayInput { TravelPressed = true });
            Frames(boot, Dt, new PlayInput { TravelPressed = true });
            guard = 0;
            while (cable.Phase != CablePhase.Arriving && guard++ < 60 * 400) Frames(boot, Dt, new PlayInput());
            Frames(boot, 1.5f, new PlayInput());
            Shot(cam, dir, "v9w_arrivee_approche");
            guard = 0;
            while (cable.Phase != CablePhase.Alighting && guard++ < 60 * 200) Frames(boot, Dt, new PlayInput());
            Frames(boot, 1.6f, new PlayInput());
            Shot(cam, dir, "v9w_arrivee_debarquement");
            guard = 0;
            while (cable.Phase != CablePhase.Idle && guard++ < 60 * 30) Frames(boot, Dt, new PlayInput());
            Frames(boot, 1f, new PlayInput());
            Shot(cam, dir, "v9w_arrivee_quai");
            Debug.Log($"[Ch'Mickair] Arrivée : phase {cable.Phase}, randonneur {boot.Walker.Position}, quai {cable.BoardPoint(false)}");

            // 6. Marche sur le quai d'arrivée (vitesse normale) : on quitte le quai vers le sentier.
            Frames(boot, 0.5f, new PlayInput());

            // 7. Navette sur fort relief : le trajet le plus accidenté entre deux arrêts, vu de plusieurs angles.
            RoughRide(boot, game, cam, dir);

            // 8. Randonneur contre un tronc (forêt) puis contre un mur de chalet.
            TreeContact(boot, cam, dir);
            WallContact(boot, cam, dir);
            Debug.Log("[Ch'Mickair] Captures v9w terminées.");
        }

        static void RoughRide(ValleyBootstrap boot, HikeFlyGame game, Camera cam, string dir)
        {
            var sh = boot.Shuttle;
            string bestFrom = null, bestTo = null;
            float best = 0f;
            // Trajet le plus raide : pente maximale le long du chemin (le minibus roule sur un relief accidenté).
            foreach (var a in sh.StopList)
                foreach (var b in sh.StopList)
                {
                    if (a == b) continue;
                    var route = sh.Route(a.Id, b.Id);
                    float steep = 0f;
                    for (int i = 0; i < route.Count; i += 2)
                        steep = Mathf.Max(steep, boot.Region.Hf.Gradient(route[i].X, route[i].Z).Length());
                    if (steep > best) { best = steep; bestFrom = a.Id; bestTo = b.Id; }
                }
            float best2 = best;
            Debug.Log($"[Ch'Mickair] Trajet le plus raide : {bestFrom} → {bestTo} (pente max {best2:0.00})");
            var s = sh.Stops[bestFrom];
            PlaceAt(boot, SimMath.XZ(s.Pos) + new SN.Vector2(0f, 3f), 0f);
            game.DepartShuttle(bestFrom, bestTo);
            float[] times = { 6f, 14f, 22f, 30f };
            float[] yaws = { 90f, -90f, 0f, 180f };
            int k = 0;
            float t = 0f;
            int guard = 0;
            while (boot.Walker.IsFollowing && guard++ < 60 * 400)
            {
                Frames(boot, Dt, new PlayInput());
                t += Dt;
                if (k < times.Length && t >= times[k])
                {
                    SetView(boot, ValleyBootstrap.ViewMode.Orbit);
                    SetField(boot, "_dist", 11f);
                    SetField(boot, "_yaw", yaws[k]);
                    SetField(boot, "_pitch", 10f);
                    Frames(boot, Dt, new PlayInput());
                    Shot(cam, dir, "v9w_navette_" + (k + 1) + "_fort_relief");
                    k++;
                }
            }
            Debug.Log($"[Ch'Mickair] Navette : {k} vues, arrivée {boot.Walker.Position}");
        }

        static void TreeContact(ValleyBootstrap boot, Camera cam, string dir)
        {
            var forest = boot.Layout.Forest;
            var start = boot.Region.Poi("saint_aile");
            var s = new SN.Vector2(start.X, start.Z);
            ChMickair.Sim.TreeInstance tree = default;
            for (int cj = ForestField.CellIndex(s.Y) - 100; cj <= ForestField.CellIndex(s.Y) + 100 && tree.Height == 0f; cj++)
                for (int ci = ForestField.CellIndex(s.X) - 100; ci <= ForestField.CellIndex(s.X) + 100 && tree.Height == 0f; ci++)
                    foreach (var t in forest.Cell(ci, cj))
                        if (t.Species == TreeSpecies.Spruce && t.Height > 12f && boot.Region.Hf.Gradient(t.Pos.X, t.Pos.Z).Length() < 0.35f) { tree = t; break; }
            if (tree.Height == 0f) { Debug.LogWarning("[Ch'Mickair] Pas d'arbre trouvé pour la capture."); return; }
            var tp = new SN.Vector2(tree.Pos.X, tree.Pos.Z);
            var outDir = SimMath.SafeNormalize(new SN.Vector2(-1f, 0.4f));
            var from = tp + outDir * (tree.TrunkRadius + 3.2f);
            PlaceFacing(boot, from, tp);
            SetView(boot, ValleyBootstrap.ViewMode.Orbit);
            SetField(boot, "_dist", 5f);
            var walk = new PlayInput { Move = new Vector2(0f, 1f) };
            Frames(boot, 7f, walk);
            Frames(boot, 0.3f, new PlayInput());
            float d = SN.Vector2.Distance(SimMath.XZ(boot.Walker.Position), tp) - tree.TrunkRadius;
            Debug.Log($"[Ch'Mickair] Contact tronc : distance axe-randonneur - rayon {d:0.00} m (corps 0,3 m), bloqué : {boot.Walker.Blocked}, pente {boot.Region.Hf.Gradient(tp.X, tp.Y).Length():0.00}");
            Shot(cam, dir, "v9w_randonneur_tronc");
        }

        static void WallContact(ValleyBootstrap boot, Camera cam, string dir)
        {
            Building chalet = null;
            foreach (var b in boot.Layout.Buildings)
                if (b.Kind == BuildingKind.Chalet && boot.Region.Hf.HeightAt(b.Pos.X, b.Pos.Z) > 800f) { chalet = b; break; }
            if (chalet == null) { Debug.LogWarning("[Ch'Mickair] Pas de chalet pour la capture."); return; }
            var c = SimMath.XZ(chalet.Pos);
            var from = c + new SN.Vector2(0f, -(chalet.HalfFootprint.Y + 3.5f));
            PlaceFacing(boot, from, c);
            SetView(boot, ValleyBootstrap.ViewMode.Orbit);
            SetField(boot, "_dist", 6f);
            Frames(boot, 7f, new PlayInput { Move = new Vector2(0f, 1f) });
            Frames(boot, 0.3f, new PlayInput());
            Debug.Log($"[Ch'Mickair] Contact mur : randonneur à {SN.Vector2.Distance(SimMath.XZ(boot.Walker.Position), c) - chalet.HalfFootprint.Y:0.0} m du mur, bloqué : {boot.Walker.Blocked}");
            Shot(cam, dir, "v9w_randonneur_mur");
        }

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

        static void PlaceAt(ValleyBootstrap boot, SN.Vector2 at, float headingRad)
        {
            boot.Walker.Teleport(at, headingRad);
            boot.Walker.StopRoute();
            SetField(boot, "_prevPos", boot.Walker.Position);
        }

        static void SetView(ValleyBootstrap boot, ValleyBootstrap.ViewMode v)
        {
            for (int i = 0; i < 3 && boot.View != v; i++) Frames(boot, Dt, new PlayInput { ViewPressed = true });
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
