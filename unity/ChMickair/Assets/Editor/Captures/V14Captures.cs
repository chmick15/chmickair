using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SN = System.Numerics;

// Captures v14 : carte (pilote, PNJ, légende), GPS, maisons et enseignes, gares du téléphérique (sol plat, entrée
// et sortie). Rendu réel, scène Vallee, sans sauvegarde :
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V14Captures.Run -captureDir <dossier>
namespace ChMickair.EditorTools
{
    public static class V14Captures
    {
        const int W = 1600, H = 900;
        const float Dt = 1f / 60f;

        public static void Run()
        {
            string dir = Arg("-captureDir") ?? "Captures/jeu";
            Directory.CreateDirectory(dir);
            PlayerInventory.UseForTests(new Inventory());
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null)
            {
                Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee.");
                return;
            }
            boot.EnsureInit();
            HikeFlyGame.Install(boot, null);
            var cam = boot.Cam;
            var region = boot.Region;
            Frames(boot, 0.5f, new PlayInput());
            boot.Hud.Message("", 0.1f);

            // 1. Carte (M) : le pilote à Saint-Aile (flèche), les personnages, les maisons, la gare, la légende.
            var saint = region.Poi("saint_aile");
            Place(boot, new SN.Vector2(saint.X, saint.Z) + new SN.Vector2(4f, -7f), new SN.Vector2(saint.X, saint.Z));
            Frames(boot, 0.5f, new PlayInput());
            boot.Hud.ShowMap();
            Frames(boot, 0.5f, new PlayInput());
            Shot(cam, dir, "v14_carte_1_pilote_pnj_legende");
            boot.Hud.CloseOverlays();
            Frames(boot, 0.5f, new PlayInput());

            // 2. GPS (N) : vue locale orientée, mêmes repères nommés.
            Shot(cam, dir, "v14_carte_2_gps_pnj");

            // 3. Maisons et enseignes, vues de devant (à 5 m de la façade, caméra rapprochée).
            foreach (var b in boot.Layout.Buildings)
            {
                if (b.Kind != BuildingKind.Hut) continue;
                string name = b.Group == "vendeur" ? "boutique_theo" : b.Group == "anna" ? "refuge_anna" : "maison_" + b.Group;
                var hut = new SN.Vector2(b.Pos.X, b.Pos.Z);
                var npc = boot.Npcs.Positions[b.Group];
                var u = SN.Vector2.Normalize(new SN.Vector2(npc.X, npc.Z) - hut);
                var v = new SN.Vector2(-u.Y, u.X);   // côté : on ne se place pas devant le PNJ, qui masquerait l'enseigne
                SetField(boot, "_dist", 2.6f);
                Place(boot, hut + u * 5f + v * 4.5f, hut);
                Frames(boot, 1.0f, new PlayInput());
                Shot(cam, dir, "v14_" + name + "_enseigne");
            }

            // 4. Gare aval : entrée et quai, du côté de la rampe (flèches au sol et panneau).
            SetField(boot, "_dist", 9f);
            var fwdUp = Unit(boot.Cable.DirAt(0f));
            var fwdDown = -Unit(boot.Cable.DirAt(boot.Cable.Length));
            var bottom = new SN.Vector2(boot.Cable.Bottom.X, boot.Cable.Bottom.Z);
            var top = new SN.Vector2(boot.Cable.Top.X, boot.Cable.Top.Z);
            Place(boot, bottom + fwdUp * 26f, bottom);
            Frames(boot, 1.0f, new PlayInput());
            Shot(cam, dir, "v14_teleph_1_gare_aval_entree");
            Place(boot, bottom + fwdUp * 7f, bottom);
            Frames(boot, 1.0f, new PlayInput());
            Shot(cam, dir, "v14_teleph_2_quai_aval");

            // 5. Gare d'arrivée : sortie (panneau « SORTIE », flèches vers la rampe), sol plat autour.
            Place(boot, top + fwdDown * 26f, top);
            Frames(boot, 1.0f, new PlayInput());
            Shot(cam, dir, "v14_teleph_3_gare_arrivee_sortie");
            SetField(boot, "_dist", 28f);
            Place(boot, top + fwdDown * 40f, top);
            Frames(boot, 1.0f, new PlayInput());
            Shot(cam, dir, "v14_teleph_4_gare_arrivee_sol_plat");
            Debug.Log("[Ch'Mickair] Captures v14 écrites dans " + Path.GetFullPath(dir));
        }

        static SN.Vector2 Unit(SN.Vector3 v)
        {
            var d = new SN.Vector2(v.X, v.Z);
            return d.Length() < 1e-6f ? new SN.Vector2(1f, 0f) : SN.Vector2.Normalize(d);
        }

        /// <summary>Pose le randonneur en `from`, face à `to` (cap de la marche et de la caméra).</summary>
        static void Place(ValleyBootstrap boot, SN.Vector2 from, SN.Vector2 to)
        {
            var d = SN.Vector2.Normalize(to - from);
            float heading = Mathf.Atan2(d.X, -d.Y);
            boot.Walker.Teleport(from, heading);
            boot.Walker.StopRoute();
            SetField(boot, "_yaw", heading * Mathf.Rad2Deg);
            SetField(boot, "_pitch", -12f);
            SetField(boot, "_prevPos", boot.Walker.Position);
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
            // Interface et scène composées par HudCapture (caméra d'interface à l'origine : texte exact).
            var tex = HudCapture.Frame(cam, W, H);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            Debug.Log("[Ch'Mickair] capture " + name);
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
