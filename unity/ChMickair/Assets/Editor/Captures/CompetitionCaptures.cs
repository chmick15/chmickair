using System.IO;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.Competition;
using ChMickair.Game.Missions;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Game.World;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures des compétitions (jalon 6) : l'onglet « Missions » (section Compétitions, fiche de la course), le départ en
// l'air avec les voiles des IA (compte à rebours), le classement en vol, le résultat de la course, puis une précision
// (départ et résultat). Progression d'essai (PlayerInventory.UseForTests : rien n'est écrit dans la sauvegarde).
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.CompetitionCaptures.Run -captureDir <dossier absolu>
// (avec GPU, sans --nographics). Images 1600×900 : v15_compet_*.png.
namespace ChMickair.EditorTools
{
    public static class CompetitionCaptures
    {
        const float Dt = 1f / 30f;
        const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;

        public static void Run()
        {
            int w = ArgInt("-captureW", 1600), h = ArgInt("-captureH", 900);
            string dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/competitions"));
            Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null)
            {
                Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee.");
                return;
            }
            var inv = new Inventory();
            PlayerInventory.UseForTests(inv);
            var progress = new MissionProgress(inv.Flags);
            progress.PassLesson("gonflage");
            progress.PassLesson("decollage");
            progress.PassLesson("virages");
            progress.GrantLicence("decollage");
            progress.GrantLicence("cross");
            progress.GrantLicence("siv");
            boot.EnsureInit();
            var cam = boot.Cam;
            var hud = boot.Hud;
            var cc = boot.Competitions;
            int oldView = GameSettings.ViewMode(true);
            GameSettings.SetViewMode(true, 1);   // vue de poursuite
            var race = CompetitionCatalog.Find("course_alpages");
            var series = CompetitionCatalog.Find("precision_serie");
            Debug.Log("[Ch'Mickair] Captures des compétitions → " + dir + " (" + w + "×" + h + ")");

            // 1. Bâtiment des compétitions et son organisateur (Hélène), vue de trois quarts.
            var hallPos = boot.Npcs.Positions[ChMickair.Sim.Npcs.Organiser];
            // Côté de l'organisatrice (la façade, l'enseigne et le personnage sont de ce côté) : la caméra est en face.
            var hall = Conv.ToUnity(boot.Layout.Buildings.Find(b => b.Group == ChMickair.Sim.Npcs.Organiser).Pos);
            var toNpc = Conv.ToUnity(hallPos) - hall;
            toNpc.y = 0f;
            toNpc = toNpc.normalized;
            var camPos = hall + toNpc * 22f + Vector3.up * 5f;
            cam.transform.SetPositionAndRotation(camPos, Quaternion.LookRotation(hall + Vector3.up * 4f - camPos));
            Shot(cam, dir, "v16_compet_batiment", w, h);

            // 2. Menu : onglet Missions, section Compétitions, fiche de la course longue.
            hud.OpenMenu(MainMenu.Tab.Missions);
            Frames(boot, 0.6f);
            var menu = Field<MainMenu>(hud, "_menu");
            Select(menu.Missions, CompetitionCatalog.Find("course_longue"));
            Frames(boot, 0.4f);
            Shot(cam, dir, "v16_compet_menu", w, h);
            hud.CloseOverlays();

            // 3. Départ de la course des Alpages (inscription déposée) : compte à rebours, voiles des IA.
            Register(inv, race);
            cc.Start(race, AiLevel.Expert);
            Frames(boot, 1.0f);
            Overview(cam, cc);
            Shot(cam, dir, "v16_compet_depart", w, h);

            // 4. En vol : classement, guidage vers la prochaine balise (flèche, distance, altitude requise).
            Frames(boot, 25f);
            Overview(cam, cc);
            Shot(cam, dir, "v16_compet_vol_guidage", w, h);
            cc.Stop(null);

            // 5. Précision en série (3 manches) : le joueur se pose, le tableau des scores se remplit ; les IA finissent.
            Register(inv, series);
            cc.Start(series, AiLevel.Expert);
            Frames(boot, 1.0f);
            DriveUntil(boot, cc, () => cc.CanFastForward, 300f, false);
            Frames(boot, 2f);
            Overview(cam, cc);
            Shot(cam, dir, "v16_compet_precision_tableau", w, h);
            cc.RequestFastForward(true);
            DriveUntil(boot, cc, () => !cc.FastRunning, 120f, false);
            Frames(boot, 0.5f);
            OverviewTarget(cam, cc);
            Shot(cam, dir, "v16_compet_precision_approche", w, h);

            // 6. Fin d'épreuve : le joueur est placé à 60 m au-dessus d'un point situé à 420 m de la cible, cap sur elle ;
            // il se pose près de la cible (score fixé), les IA finissent ; résultat.
            cc.Stop(null);
            var prec = CompetitionCatalog.Find("precision_soaring");
            Register(inv, prec);
            cc.Start(prec, AiLevel.Expert);
            var pcourse = CompetitionCatalog.Build(prec, boot.Region);
            float tg = boot.Region.GroundAt(pcourse.TargetX, pcourse.TargetZ);
            var tp = new System.Numerics.Vector3(pcourse.TargetX, 0f, pcourse.TargetZ);
            var lp = boot.Region.Poi(prec.Launch);
            var back = System.Numerics.Vector3.Normalize(new System.Numerics.Vector3(lp.X - pcourse.TargetX, 0f, lp.Z - pcourse.TargetZ));
            var start = new System.Numerics.Vector3(pcourse.TargetX + back.X * 420f, tg + 60f, pcourse.TargetZ + back.Z * 420f);
            float head = ChMickair.Sim.AiPilot.Bearing(start.X, start.Z, pcourse.TargetX, pcourse.TargetZ);
            boot.StartFlightAt(start, head);
            Frames(boot, 0.5f);
            DriveUntil(boot, cc, () => cc.Finished, 900f, true);
            Frames(boot, 0.5f);
            hud.CloseOverlays();
            Shot(cam, dir, "v16_compet_fin_resultat", w, h);
            cc.Stop(null);

            GameSettings.SetViewMode(true, oldView);
            hud.CloseOverlays();
            PlayerInventory.UseForTests(new Inventory());
            Debug.Log("[Ch'Mickair] Captures des compétitions terminées.");
        }

        /// <summary>Inscription déposée (le départ la consomme).</summary>
        static void Register(Inventory inv, CompetitionDef d) => new CompetitionProgress(inv.Flags).Register(d.Id);

        /// <summary>Joue jusqu'à `done()` (ou `maxS`) : le joueur tient les freins sous 3 m ; `autoFast` : dès qu'il ne vole
        /// plus, l'avance rapide mène les IA à la fin de la manche (puis de la série).</summary>
        static void DriveUntil(ValleyBootstrap boot, CompetitionController cc, System.Func<bool> done, float maxS, bool autoFast)
        {
            // Pas de 0,2 s par image (la simulation tourne à 120 Hz à l'intérieur) : la descente se fait en moins d'images.
            const float Step = 0.2f;
            for (float t = 0f; t < maxS && cc.Active && !done(); t += Step)
            {
                if (autoFast && cc.CanFastForward && !cc.FastRunning) cc.RequestFastForward(false);
                var input = new PlayInput();
                input.Flight.BrakesBothKey = boot.Parapente.HeightAboveGround() < 3f;
                boot.Frame(Step, input);
            }
        }

        /// <summary>Plan du posé cible : la caméra regarde la cible depuis l'amont, à 60 m, pour voir le cercle et les IA.</summary>
        static void OverviewTarget(Camera cam, CompetitionController cc)
        {
            if (cc.Run == null) return;
            var c = cc.Run.Course;
            float ground = cc.Run.World.Ground(c.TargetX, c.TargetZ);
            var t = ChMickair.Game.Conv.ToUnity(new System.Numerics.Vector3(c.TargetX, ground, c.TargetZ));
            var pos = t + new Vector3(-60f, 45f, -60f);
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(t + Vector3.up * 2f - pos));
        }

        /// <summary>Plan d'ensemble : la caméra se place à côté et derrière le groupe (joueur et IA), et regarde son centre.
        /// La vue de poursuite ne montre pas les voiles latérales ; ce plan les met dans le cadre. Appelée juste avant la capture.</summary>
        static void Overview(Camera cam, CompetitionController cc)
        {
            if (cc.Run == null) return;
            var c = Vector3.zero;
            int n = 0;
            foreach (var e in cc.Run.Entrants)
            {
                c += ChMickair.Game.Conv.ToUnity(e.Position);
                n++;
            }
            if (n == 0) return;
            c /= n;
            var pos = c + new Vector3(-70f, 30f, -60f);
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(c + Vector3.up * 5f - pos));
        }

        /// <summary>Avance le jeu jusqu'à la fin de la manche ; le joueur tient les freins aux deux mains sous 3 m (arrondi).</summary>
        static void FlyUntilDone(ValleyBootstrap boot, CompetitionController cc, float maxS)
        {
            for (float t = 0f; t < maxS && cc.Active && !cc.Finished; t += Dt)
            {
                var input = new PlayInput();
                input.Flight.BrakesBothKey = boot.Parapente.HeightAboveGround() < 3f;
                boot.Frame(Dt, input);
            }
        }

        static void Select(MissionsMenu menu, object item)
        {
            var m = typeof(MissionsMenu).GetMethod("Select", Priv);
            m?.Invoke(menu, new[] { item });
        }

        static T Field<T>(object o, string name) where T : class
            => o.GetType().GetField(name, Priv)?.GetValue(o) as T;

        static void Frames(ValleyBootstrap boot, float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) boot.Frame(Dt, new PlayInput());
        }

        static void Shot(Camera cam, string dir, string name, int w, int h)
        {
            var tex = HudCapture.Frame(cam, w, h);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        static int ArgInt(string name, int fallback)
        {
            string v = Arg(name);
            return int.TryParse(v, out int n) ? n : fallback;
        }

        static string Arg(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
