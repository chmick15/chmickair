using System.IO;
using System.Linq;
using System.Reflection;
using ChMickair.Game;
using ChMickair.Game.HikeFly;
using ChMickair.Game.Play;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SN = System.Numerics;

// Captures v33 « refuge et télésièges » (lot V33-REFUGE), avec graphismes :
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V33RefugeCaptures.Run -captureDir <dossier>
// Gares aval (près et loin), montée assise, gare amont, refuge (extérieur), dialogue du gardien le soir et le matin, matin
// après la nuit. Même état de départ que les autres captures : inventaire propre, journée à 10 h, pas de sauvegarde.
namespace ChMickair.EditorTools
{
    public static class V33RefugeCaptures
    {
        const int W = 1600, H = 900;
        const float Dt = 1f / 60f;

        public static void Run()
        {
            string dir = Arg("-captureDir") ?? "Captures/v33_refuge";
            Directory.CreateDirectory(dir);
            var inv = new ChMickair.Sim.Inventory();
            inv.Coins = 30;
            PlayerInventory.UseForTests(inv);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null)
            {
                Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee.");
                return;
            }
            boot.EnsureInit();
            var game = HikeFlyGame.Install(boot, null);
            boot.Weather.SetClockHour(10f);
            var cam = boot.Cam;
            Frames(boot, 0.5f, new PlayInput());
            boot.Hud.Message("", 0.1f);

            // 1. Gares aval des télésièges : près (6 m, face à la gare) et loin (la ligne, 30 m en arrière).
            foreach (var line in boot.Lifts.Lines.Where(l => l.Spec.Chair))
            {
                var from = SimMath.XZ(line.Bottom);
                var toward = SN.Vector2.Normalize(SimMath.XZ(line.Top) - from);
                Place(boot, from - toward * 12f, from);
                Frames(boot, 1.5f, new PlayInput());
                Shot(cam, dir, "v33_refuge_gare_aval_" + line.Spec.Id + "_pres");
                Place(boot, from - toward * 30f, from + toward * 20f);
                Frames(boot, 1.5f, new PlayInput());
                Shot(cam, dir, "v33_refuge_gare_aval_" + line.Spec.Id + "_loin");
            }

            // 2. Montée assise (télésiège du Venturi) : on monte, on prend le prix, puis on regarde la montée.
            var venturi = boot.Lifts.Lines.First(l => l.Spec.Id == ChairliftCatalog.VenturiId);
            Place(boot, SimMath.XZ(venturi.Bottom) - SN.Vector2.Normalize(SimMath.XZ(venturi.Top) - SimMath.XZ(venturi.Bottom)) * 4f,
                  SimMath.XZ(venturi.Bottom));
            Frames(boot, 0.5f, new PlayInput());
            if (venturi.Charge(inv))
            {
                boot.Lifts.Board(venturi, true);
                int guard = 0;
                while (!boot.Lifts.Riding && guard++ < 60 * 120) Frames(boot, Dt, new PlayInput());
                // Première personne, une fois la cabine hors de la gare (sièges au-dessus des pylônes).
                Frames(boot, 30f, new PlayInput());
                Shot(cam, dir, "v33_refuge_siege_montee");
                // Vue extérieure : la ligne au milieu de sa portée, vue de côté, 45 m au large et 12 m au-dessus.
                var mid = venturi.PointAt(venturi.Length * 0.5f);
                var midU = Conv.ToUnity(mid);
                var side = Vector3.Cross(Vector3.up, Conv.ToUnity(venturi.DirAt(venturi.Length * 0.5f)).normalized);
                cam.transform.SetPositionAndRotation(midU + side * 45f + Vector3.up * 12f, Quaternion.LookRotation(midU - (midU + side * 45f + Vector3.up * 12f) + Vector3.up * 6f));
                Shot(cam, dir, "v33_refuge_siege_exterieur");
                // Siège de près, pilote assis (pieds pendants) : caméra à 3,5 m, côté, à hauteur de siège.
                var pilotU = Conv.ToUnity(boot.Walker.Position);
                cam.transform.SetPositionAndRotation(pilotU + new Vector3(3.5f, 1.0f, 0.6f), Quaternion.LookRotation(pilotU + Vector3.up * 0.6f - (pilotU + new Vector3(3.5f, 1.0f, 0.6f))));
                Shot(cam, dir, "v33_refuge_siege_pilote");
                // Pylône de télésiège : le premier, vu du sol à 9 m, tête et balanciers dans le cadre.
                var pylTopSim = venturi.Path[1];
                var pylTop = Conv.ToUnity(pylTopSim);
                var pyl = new Vector3(pylTop.x, boot.Region.Hf.HeightAt(pylTopSim.X, pylTopSim.Z), pylTop.z);   // pied au sol, tête sur le câble
                cam.transform.SetPositionAndRotation(pyl + new Vector3(9f, 2.5f, -4f), Quaternion.LookRotation(pylTop - (pyl + new Vector3(9f, 2.5f, -4f))));
                Shot(cam, dir, "v33_refuge_pylone");
                // Arrivée : on passe la montée (Entrée), puis la gare amont.
                Frames(boot, 0.1f, new PlayInput { SkipPressed = true });
                Frames(boot, 2f, new PlayInput());
            }
            Debug.Log("[Ch'Mickair] Arrivée télésiège : phase " + boot.Lifts.Phase + ", pièces " + inv.Coins);

            // 3. Gares amont : la sortie de la gare (près), et le refuge vu du bas du Cumulus.
            foreach (var line in boot.Lifts.Lines.Where(l => l.Spec.Chair))
            {
                var at = SimMath.XZ(line.Top);
                var toward = SN.Vector2.Normalize(SimMath.XZ(line.Bottom) - at);
                Place(boot, at + toward * 12f, at);
                Frames(boot, 1.5f, new PlayInput());
                Shot(cam, dir, "v33_refuge_gare_amont_" + line.Spec.Id);
            }

            // 3bis. Refuge vu de l'aval : on descend la pente depuis le refuge (le soubassement doit toucher le sol partout).
            var refugeP = boot.Region.PoiPosition(RefugeRules.PoiId);
            var centre = new SN.Vector2(refugeP.X, refugeP.Z - 8f);
            var hf = boot.Region.Hf;
            var grad = new SN.Vector2(hf.HeightAt(centre.X + 4f, centre.Y) - hf.HeightAt(centre.X - 4f, centre.Y),
                                      hf.HeightAt(centre.X, centre.Y + 4f) - hf.HeightAt(centre.X, centre.Y - 4f));
            var down = grad.Length() > 1e-4f ? SN.Vector2.Normalize(-grad) : new SN.Vector2(0f, -1f);
            Place(boot, centre + down * 17f, centre);
            Frames(boot, 1.5f, new PlayInput());
            Shot(cam, dir, "v33_refuge_aval");

            // 4. Refuge, de l'extérieur (terrasse en face, à 16 m).
            var refuge = boot.Region.PoiPosition(RefugeRules.PoiId);
            var rc = new SN.Vector2(refuge.X, refuge.Z);
            Place(boot, rc + new SN.Vector2(-6f, -22f), rc);
            Frames(boot, 1.5f, new PlayInput());
            Shot(cam, dir, "v33_refuge_exterieur");

            // 5. Dialogue du gardien : le soir (nuit proposée), puis le matin (petit déjeuner proposé).
            var gardien = boot.Npcs.Positions[RefugeRules.GuardianId];
            var gc = new SN.Vector2(gardien.X, gardien.Z);
            Place(boot, gc + SN.Vector2.Normalize(new SN.Vector2(-1f, 0.3f)) * 2.5f, gc);
            boot.Weather.SetClockHour(18f);
            Frames(boot, 0.5f, new PlayInput { InteractPressed = true });
            Frames(boot, 1.5f, new PlayInput());
            Shot(cam, dir, "v33_refuge_dialogue_soir");
            game.CloseWindow();
            Frames(boot, 0.5f, new PlayInput());

            // 6. Nuit payée (6 pièces) : l'heure passe à 7 h, l'énergie est rechargée ; puis le matin devant le refuge.
            var night = game.Apply("refuge_night");
            Debug.Log("[Ch'Mickair] Nuit : " + (night.Ok ? "ok" : "refusée") + ", heure " + boot.Weather.Hour() + ", pièces " + inv.Coins);
            Frames(boot, 1.5f, new PlayInput());
            Shot(cam, dir, "v33_refuge_matin");
            boot.Weather.SetClockHour(8f);
            Frames(boot, 0.5f, new PlayInput { InteractPressed = true });
            Frames(boot, 1.5f, new PlayInput());
            Shot(cam, dir, "v33_refuge_dialogue_matin");
            Debug.Log("[Ch'Mickair] v33 captures refuge : " + dir);
        }

        /// <summary>Captures du lot V33-SIEGE (siège ajouré, pilote assis) :
        ///   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V33RefugeCaptures.Siege -captureDir Captures/v33_siege
        /// Embarquement (on s'assoit), siège de près en montée (côté, face, 3/4 arrière, 1re personne), ligne de loin (les
        /// deux télésièges), arrivée (on se relève).</summary>
        public static void Siege()
        {
            string dir = Arg("-captureDir") ?? "Captures/v33_siege";
            Directory.CreateDirectory(dir);
            var inv = new ChMickair.Sim.Inventory();
            inv.Coins = 30;
            PlayerInventory.UseForTests(inv);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null) { Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee."); return; }
            boot.EnsureInit();
            HikeFlyGame.Install(boot, null);
            boot.Weather.SetClockHour(10f);
            var cam = boot.Cam;
            Frames(boot, 0.5f, new PlayInput());
            boot.Hud.Message("", 0.1f);

            // Lignes de loin : sièges vides, relevés, espacés régulièrement (vue de côté, 40 m au large).
            foreach (var line in boot.Lifts.Lines.Where(l => l.Spec.Chair))
            {
                float d = line.Length * 0.3f;
                var midU = Conv.ToUnity(line.PointAt(d));
                var side = Vector3.Cross(Vector3.up, Conv.ToUnity(line.DirAt(d)).normalized);
                var eye = midU + side * 190f + Vector3.up * 25f;
                cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(midU + Vector3.up * 2f - eye));
                float fov = cam.fieldOfView;
                cam.fieldOfView = 35f;
                Shot(cam, dir, "v33_siege_ligne_" + line.Spec.Id);
                cam.fieldOfView = fov;
                // Un siège vide de près (le plus proche du milieu de la vue).
                var chairs = GameObject.Find("Sièges " + line.Spec.Id);
                if (chairs != null)
                {
                    Transform best = null; float bd = float.MaxValue;
                    foreach (Transform c in chairs.transform)
                    {
                        float dd = (c.position - midU).sqrMagnitude;
                        if (dd < bd) { bd = dd; best = c; }
                    }
                    if (best != null)
                    {
                        var at = best.position + Vector3.up * 1.4f;
                        var e2 = at + best.right * 2.2f + best.forward * 2.6f + Vector3.up * 0.4f;
                        cam.transform.SetPositionAndRotation(e2, Quaternion.LookRotation(at - e2));
                        Shot(cam, dir, "v33_siege_vide_" + line.Spec.Id);
                    }
                }
            }

            // Le long de la ligne du Venturi : derrière un siège, regard vers l'amont (les sièges suivants s'alignent).
            {
                var line = boot.Lifts.Lines.First(l => l.Spec.Id == ChairliftCatalog.VenturiId);
                float d = line.Length * 0.45f;
                var p0 = Conv.ToUnity(line.PointAt(d));
                var fwd = Conv.ToUnity(line.DirAt(d)).normalized;
                var side = Vector3.Cross(Vector3.up, fwd);
                var eye = p0 - fwd * 25f + side * 14f + Vector3.up * 3f;
                cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(p0 + fwd * 60f - eye));
                Shot(cam, dir, "v33_siege_ligne_enfilade");
            }
            foreach (int seats in new[] { 2, 4 })
            {
                int tri(Mesh m) => m.triangles.Length / 3;
                Debug.Log("[Ch'Mickair] Siège " + seats + " places : coussins " + tri(ChMickair.Game.Buildings.ChairliftModel.Cushions(seats))
                          + ", cadre " + tri(ChMickair.Game.Buildings.ChairliftModel.Frame(seats))
                          + ", garde-corps " + tri(ChMickair.Game.Buildings.ChairliftModel.Bar(seats))
                          + ", loin " + tri(ChMickair.Game.Buildings.ChairliftModel.Far(seats)));
            }
            foreach (var line in boot.Lifts.Lines.Where(l => l.Spec.Chair))
                Debug.Log("[Ch'Mickair] " + line.Spec.Id + " : " + line.Cabins + " sièges, espacés de " + line.Spacing.ToString("0.0") + " m");

            var venturi = boot.Lifts.Lines.First(l => l.Spec.Id == ChairliftCatalog.VenturiId);
            Place(boot, SimMath.XZ(venturi.Bottom) - SN.Vector2.Normalize(SimMath.XZ(venturi.Top) - SimMath.XZ(venturi.Bottom)) * 4f,
                  SimMath.XZ(venturi.Bottom));
            Frames(boot, 0.5f, new PlayInput());
            if (!venturi.Charge(inv)) { Debug.LogError("[Ch'Mickair] Télésiège : pas assez de pièces."); return; }
            boot.Lifts.Board(venturi, true);
            int guard = 0;
            while (boot.Lifts.Phase != CablePhase.Boarding && guard++ < 60 * 200) Frames(boot, Dt, new PlayInput());
            // Embarquement : à 80 % (le randonneur s'est retourné et s'assoit).
            Frames(boot, CableCar.BoardTime * 0.8f, new PlayInput());
            ShotSeat(boot, cam, dir, "v33_siege_embarquement", new Vector3(2.6f, 0.2f, 1.2f));
            while (!boot.Lifts.Riding && guard++ < 60 * 200) Frames(boot, Dt, new PlayInput());
            Frames(boot, 30f, new PlayInput());
            ShotSeat(boot, cam, dir, "v33_siege_cote", new Vector3(-2.6f, 0.15f, 0.25f));
            ShotSeat(boot, cam, dir, "v33_siege_face", new Vector3(-0.3f, 0.1f, 2.9f));
            ShotSeat(boot, cam, dir, "v33_siege_trois_quarts_arriere", new Vector3(-2.0f, 1.3f, -2.3f));
            ShotSeat(boot, cam, dir, "v33_siege_trois_quarts_avant", new Vector3(2.4f, 0.8f, 2.4f));
            // Première personne : la vue du joueur (sac sur les genoux, garde-corps, pente).
            var hk = ChMickair.Game.Play.HikerView.Current;
            if (hk != null)
            {
                hk.SetFirstPerson(true);
                hk.Eye(out var eyeP, out var eyeR);
                cam.transform.SetPositionAndRotation(eyeP, eyeR * Quaternion.Euler(28f, 0f, 0f));
                Shot(cam, dir, "v33_siege_premiere_personne");
                hk.SetFirstPerson(false);
            }
            // Arrivée : boucle accélérée (R, R, Maj : ×96) jusqu'à l'approche, puis débarquement à vitesse normale.
            Frames(boot, Dt, new PlayInput { TravelPressed = true });
            Frames(boot, Dt, new PlayInput { TravelPressed = true });
            guard = 0;
            while (boot.Lifts.Phase == CablePhase.Riding && guard++ < 60 * 300) Frames(boot, Dt, new PlayInput { Run = true });
            while (boot.Lifts.Phase == CablePhase.Arriving && guard++ < 60 * 300) Frames(boot, Dt, new PlayInput());
            Debug.Log("[Ch'Mickair] Siège : phase " + boot.Lifts.Phase + ", assis " + boot.Lifts.SeatedFraction);
            ShotSeat(boot, cam, dir, "v33_siege_arrivee_assis", new Vector3(-2.8f, 0.6f, 1.6f));
            Frames(boot, CableCar.AlightTime * 0.09f, new PlayInput());
            Debug.Log("[Ch'Mickair] Siège : se relève, assis " + boot.Lifts.SeatedFraction);
            ShotSeat(boot, cam, dir, "v33_siege_arrivee_releve", new Vector3(-2.8f, 0.6f, 1.6f));
            var keep = hk != null ? hk.transform.position : Vector3.zero;
            Frames(boot, CableCar.AlightTime * 0.3f, new PlayInput());
            Debug.Log("[Ch'Mickair] Siège : debout, assis " + boot.Lifts.SeatedFraction);
            if (hk != null)
            {
                var at = hk.transform.position + Vector3.up * 0.2f;
                var e = keep + new Vector3(0f, 0.6f, 0f) + (hk.transform.right * -2.8f + hk.transform.forward * 1.6f);
                cam.transform.SetPositionAndRotation(e, Quaternion.LookRotation(at - e));
                Shot(cam, dir, "v33_siege_arrivee_debout");
            }
            Debug.Log("[Ch'Mickair] v33 captures siège : " + dir);
        }

        /// <summary>Caméra placée dans le repère du siège du joueur (x à droite, y en haut, z vers l'avant), visée sur le bassin.</summary>
        static void ShotSeat(ValleyBootstrap boot, Camera cam, string dir, string name, Vector3 offset)
        {
            var hk = ChMickair.Game.Play.HikerView.Current;
            var seat = hk != null ? hk.Seat : null;
            if (seat == null)
            {
                Debug.LogError("[Ch'Mickair] " + name + " : pas de siège (phase " + boot.Lifts.Phase + ")");
                return;
            }
            var at = seat.position + Vector3.up * 0.25f;
            var eye = seat.position + seat.rotation * offset + Vector3.up * 0.25f;
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye));
            Shot(cam, dir, name);
        }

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
