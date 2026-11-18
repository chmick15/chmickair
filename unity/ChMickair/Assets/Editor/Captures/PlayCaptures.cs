using System.IO;
using ChMickair.Game;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SN = System.Numerics;

// Test de bout en bout du jeu (sans mode Play) : la scène est chargée, puis le même `Frame` que
// le jeu reçoit des entrées scriptées. Scénario :
//   A. à pied : 3e personne (tablette GPS visible), 1re personne, poursuite, gros plan des mains ;
//   B. décollage officiel des Alpages : étalage, gonflage, vol (1re personne, refus de pliage en vol,
//      poursuite, 3e personne libre, virage, 30 s), atterrissage, pliage (arrêté, posé), retour à pied ;
//   C. décollage LIBRE hors site officiel (un point où le terrain et le vent le permettent) : étalage, vol en poursuite ;
//   D. menu Échap.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.PlayCaptures.Run -captureDir <dossier>
// (sans --nographics : il faut le GPU pour rendre). Images 1600×900. Les captures « cam_* » sont celles du retour client.
namespace ChMickair.EditorTools
{
    public static class PlayCaptures
    {
        const int W = 1600, H = 900;
        const float Dt = 1f / 60f;

        public static void Run()
        {
            string dir = Arg("-captureDir") ?? "Captures/jeu";
            Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            var boot = Object.FindAnyObjectByType<ValleyBootstrap>();
            if (boot == null)
            {
                Debug.LogError("[Ch'Mickair] Pas de ValleyBootstrap dans la scène Vallee.");
                return;
            }
            boot.EnsureInit();
            var cam = boot.Cam;
            // Vues de départ fixées (la vue est mémorisée par mode dans les préférences de l'éditeur) :
            // à pied 3e personne (2), en vol 1re personne (0).
            GameSettings.SetViewMode(false, 2);
            GameSettings.SetViewMode(true, 0);
            Debug.Log("[Ch'Mickair] Captures du jeu → " + dir);

            // A. À pied (voile rangée : pas de tablette GPS), 1re personne, poursuite (V cycle), gros plan.
            Frames(boot, 1.0f, new PlayInput());
            Frames(boot, 4.0f, new PlayInput { Move = new Vector2(0f, 1f) });
            Shot(cam, dir, "cam_marche_3e_sans_tablette");
            Frames(boot, Dt, new PlayInput { ViewPressed = true });                 // 3e → 1re personne
            Frames(boot, 1.5f, new PlayInput { Move = new Vector2(0f, 1f) });
            Shot(cam, dir, "cam_marche_1re_personne");
            Frames(boot, Dt, new PlayInput { ViewPressed = true });                 // 1re → poursuite
            Frames(boot, 2.5f, new PlayInput { Move = new Vector2(0f, 1f) });
            Shot(cam, dir, "cam_marche_poursuite");
            Frames(boot, Dt, new PlayInput { ViewPressed = true });                 // poursuite → 3e personne (mémorisée)
            Frames(boot, 0.5f, new PlayInput { Scroll = 250f });                    // molette : gros plan (2 m)
            Shot(cam, dir, "cam_marche_mains_gros_plan");
            Frames(boot, 0.5f, new PlayInput { Scroll = -250f });

            // B1. Décollage officiel des Alpages : on s'y pose, puis E (étalage).
            boot.TeleportTo(boot.Region.Poi("deco_alpages"));
            Frames(boot, 1.0f, new PlayInput());
            Shot(cam, dir, "2_au_decollage");
            Frames(boot, Dt, new PlayInput { InteractPressed = true });
            // Étalage à 30 % (texte et barre), puis voile étalée et prête (message « Z/Haut pour gonfler », tablette visible).
            float et = 0f;
            while (boot.Parapente.Stowage == Paraglider.WingStowage.Spreading && boot.Parapente.FoldProgress > 0.70f && et < 20f)
            {
                Frames(boot, Dt, new PlayInput());
                et += Dt;
            }
            Shot(cam, dir, "v4_etalage_30");
            et = 0f;
            while (boot.Parapente.Stowage == Paraglider.WingStowage.Spreading && et < 20f)
            {
                Frames(boot, Dt, new PlayInput());
                et += Dt;
            }
            Frames(boot, 1.0f, new PlayInput());
            GameSettings.SetViewMode(true, 2);                                  // 3e personne : pilote, voile étalée et tablette
            Frames(boot, 1.0f, new PlayInput());
            if (boot.Wing != null)
            {
                // Contrôle numérique sur le vrai relief : hauteur de chaque sommet de la voile au-dessus du sol (m).
                var verts = boot.Wing.Wing.GetComponent<MeshFilter>().sharedMesh.vertices;
                float lo = float.MaxValue, hi = float.MinValue;
                foreach (var p in verts)
                {
                    var w = boot.Wing.Wing.transform.TransformPoint(p);
                    float h = w.y - boot.Region.GroundAt(w.x, -w.z);
                    lo = Mathf.Min(lo, h);
                    hi = Mathf.Max(hi, h);
                }
                Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "[Ch'Mickair] Voile étalée sur le relief de la vallée : hauteur au-dessus du sol de {0:F3} m à {1:F3} m (sommets)", lo, hi));
            }
            Shot(cam, dir, "v4_voile_etalee_pilote_tablette");
            GameSettings.SetViewMode(true, 0);
            Frames(boot, 6.0f, new PlayInput());

            // B2. Gonflage : Haut (W) maintenu, on court.
            var run = new PlayInput { Flight = new FlightInput { MoveForward = 1f, SpeedbarKey = true } };
            Frames(boot, 2.0f, run);
            Shot(cam, dir, "4_gonflage_au_sol");
            float t = 0f;
            while (boot.Parapente.CurrentState != Paraglider.State.Flying && t < 40f)
            {
                Frames(boot, 0.5f, run);
                t += 0.5f;
            }
            Debug.Log($"[Ch'Mickair] Après gonflage : état {boot.Parapente.CurrentState}, t = {t:0.0} s, alt. sol {boot.Parapente.HeightAboveGround():0.0} m");

            // B3. Vol : 1re personne, refus de pliage en vol (Espace), poursuite, 3e personne libre, virage à gauche, 30 s.
            Frames(boot, 4.0f, new PlayInput());
            Shot(cam, dir, "cam_vol_1re_personne");
            Frames(boot, Dt, new PlayInput { PackPressed = true });                 // Espace en vol : refusé, avec message
            Frames(boot, 0.6f, new PlayInput());
            Shot(cam, dir, "cam_refus_pliage_en_vol");
            Frames(boot, Dt, new PlayInput { ViewPressed = true });                 // 1re → poursuite
            Frames(boot, 2.0f, new PlayInput());
            Shot(cam, dir, "cam_vol_poursuite");
            Frames(boot, Dt, new PlayInput { ViewPressed = true });                 // poursuite → 3e personne
            Frames(boot, 1.5f, new PlayInput());
            Shot(cam, dir, "cam_vol_3e_personne");
            Frames(boot, Dt, new PlayInput { ViewPressed = true });                 // 3e → 1re personne (mémorisée)
            Frames(boot, 2.0f, new PlayInput { Flight = new FlightInput { BrakeLeftKey = true } });
            Shot(cam, dir, "7_virage_gauche_1re_personne");
            Frames(boot, 22f, new PlayInput());
            Shot(cam, dir, "8_vol_30_s");
            Debug.Log($"[Ch'Mickair] Vol 30 s : état {boot.Parapente.CurrentState}, alt. sol {boot.Parapente.HeightAboveGround():0} m, vario {boot.Parapente.Vario:0.00} m/s, vitesse air {boot.Parapente.Airspeed * 3.6f:0} km/h");

            // B4. Atterrissage : pilotage automatique (S à l'approche du sol) jusqu'à « posé ».
            float landT = 0f;
            while (boot.Parapente.CurrentState == Paraglider.State.Flying && landT < 900f)
            {
                bool flare = boot.Parapente.HeightAboveGround() < 12f;
                Frames(boot, 1.0f, new PlayInput { Flight = new FlightInput { BrakesBothKey = flare } });
                landT += 1f;
            }
            Debug.Log($"[Ch'Mickair] Atterrissage : état {boot.Parapente.CurrentState} après {landT:0} s de vol supplémentaires");
            Frames(boot, 1.5f, new PlayInput());
            Shot(cam, dir, "9_pose_au_sol");

            // B5. Rangement : seulement posé ET arrêté. Si la voile est dans un arbre, on attend qu'il s'en dégage.
            float freeT = 0f;
            while (boot.Parapente.CurrentState != Paraglider.State.Landed && freeT < 20f)
            {
                Frames(boot, 0.5f, new PlayInput());
                freeT += 0.5f;
            }
            // Espace (une pression suffit ; on la répète tant que le pliage ne démarre pas).
            float startT = 0f;
            while (boot.Parapente.Stowage != Paraglider.WingStowage.Folding && startT < 5f)
            {
                Frames(boot, Dt, new PlayInput { PackPressed = true });
                startT += Dt;
            }
            // Pliage à 70 % (sans accélérer) : texte et barre.
            float pt = 0f;
            while (boot.Parapente.Stowage == Paraglider.WingStowage.Folding && boot.Parapente.FoldProgress < 0.70f && pt < 30f)
            {
                Frames(boot, Dt, new PlayInput());
                pt += Dt;
            }
            Shot(cam, dir, "v4_pliage_70");
            Frames(boot, 2.0f, new PlayInput { PackHeld = true });
            Shot(cam, dir, "cam_rangement_progressif_1");
            Frames(boot, 5.0f, new PlayInput { PackHeld = true });
            Shot(cam, dir, "cam_rangement_progressif_2");
            float packT = 0f;
            while (boot.CurrentMode == ValleyBootstrap.PlayMode.Glider && packT < 80f)
            {
                Frames(boot, 0.5f, new PlayInput { PackHeld = true });
                packT += 0.5f;
            }
            Frames(boot, 1.5f, new PlayInput());
            Shot(cam, dir, "cam_retour_a_pied_sans_tablette");
            Debug.Log($"[Ch'Mickair] Rangement : mode {boot.CurrentMode} après {packT:0.0} s");

            // C1. Refus : un point encombré (forêt, rochers…) : E ne lance rien et le message dit pourquoi.
            if (boot.CurrentMode == ValleyBootstrap.PlayMode.Hike && TeleportToSpot(boot, LaunchVerdict.Encumbered, out _))
            {
                Debug.Log($"[Ch'Mickair] Refus : invite « {boot.PromptText()} » (vide attendu), verdict {boot.FreeLaunchVerdict}");
                Frames(boot, Dt, new PlayInput { InteractPressed = true });
                Frames(boot, 0.6f, new PlayInput());
                Shot(cam, dir, "cam_refus_decollage_foret");
            }

            // C2. Décollage libre : un point hors site officiel où le terrain et le vent le permettent.
            // Le vent varie : on réessaie toutes les 2 s (jusqu'à 60 s) depuis le décollage des Alpages.
            bool freeSpot = false;
            float spotHeading = 0f;
            if (boot.CurrentMode == ValleyBootstrap.PlayMode.Hike)
            {
                boot.TeleportTo(boot.Region.Poi("deco_alpages"));
                for (int tries = 0; tries < 30 && !freeSpot; tries++)
                {
                    freeSpot = TeleportToSpot(boot, LaunchVerdict.Ok, out spotHeading);
                    if (!freeSpot) Frames(boot, 2.0f, new PlayInput());
                }
            }
            if (freeSpot)
            {
                GameSettings.SetViewMode(true, 0);                                  // 1re personne pour l'étalage (la voile est visible)
                Shot(cam, dir, "cam_invite_decollage_libre");                       // « E : étaler la voile (décollage libre) »
                Debug.Log($"[Ch'Mickair] Décollage libre : invite « {boot.PromptText()} », verdict {boot.FreeLaunchVerdict}, cap {spotHeading * Mathf.Rad2Deg:0}°");
                Frames(boot, Dt, new PlayInput { InteractPressed = true });          // E hors site officiel
                Debug.Log($"[Ch'Mickair] Après E : mode {boot.CurrentMode}, voile {boot.Parapente.Stowage}, état {boot.Parapente.CurrentState}");
                Frames(boot, 1.5f, new PlayInput());
                Shot(cam, dir, "cam_etalage_progressif_1");
                Frames(boot, 3.0f, new PlayInput());
                Shot(cam, dir, "cam_etalage_progressif_2");
                Frames(boot, 5.0f, new PlayInput());
                Shot(cam, dir, "cam_etalage_hors_zone");
                GameSettings.SetViewMode(true, 1);                                  // poursuite pour le vol
                float fl = 0f;
                while (boot.CurrentMode == ValleyBootstrap.PlayMode.Glider && boot.Parapente.CurrentState != Paraglider.State.Flying && fl < 40f)
                {
                    Frames(boot, 0.5f, run);
                    fl += 0.5f;
                }
                Frames(boot, 6.0f, new PlayInput());
                Shot(cam, dir, "cam_vol_poursuite_libre");
                Debug.Log($"[Ch'Mickair] Décollage libre : mode {boot.CurrentMode}, état {boot.Parapente.CurrentState}, alt. sol {boot.Parapente.HeightAboveGround():0} m");
            }
            else
            {
                Debug.LogWarning("[Ch'Mickair] Pas de point de décollage libre trouvé : étape C ignorée.");
            }

            // D. Menu Échap.
            Frames(boot, Dt, new PlayInput { MenuPressed = true });
            Frames(boot, 0.5f, new PlayInput());
            Shot(cam, dir, "12_menu");
            Frames(boot, Dt, new PlayInput { MenuPressed = true });
            Debug.Log("[Ch'Mickair] Captures du jeu terminées.");
        }

        /// <summary>Téléporte le marcheur sur un point où le verdict DU JEU (invite et E, même relevé) vaut `want`.
        /// Cherche en spirale ; attend que le relevé se stabilise (1 s) avant de juger.</summary>
        static bool TeleportToSpot(ValleyBootstrap boot, LaunchVerdict want, out float heading)
        {
            heading = 0f;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                if (!FindSpot(boot, want, out var xz)) return false;
                boot.Walker.Teleport(xz, 0f);
                boot.Walker.StopRoute();
                Frames(boot, 1.0f, new PlayInput());
                var pos = boot.Walker.Position;
                Debug.Log($"[Ch'Mickair] Point essayé ({pos.X:0} ; {pos.Z:0}) : verdict du jeu {boot.FreeLaunchVerdict}, cap {boot.FreeLaunchHeading * Mathf.Rad2Deg:0}°");
                if (boot.FreeLaunchVerdict == want)
                {
                    heading = boot.FreeLaunchHeading;
                    return true;
                }
            }
            return false;
        }

        /// <summary>Point, en spirale autour du marcheur, dont le verdict LaunchSite est `want` (hors sites officiels pour Ok).</summary>
        static bool FindSpot(ValleyBootstrap boot, LaunchVerdict want, out SN.Vector2 xz)
        {
            var region = boot.Region;
            var start = boot.Walker.Position;
            xz = default;
            for (float r = 60f; r <= 2500f; r += 60f)
                for (int a = 0; a < 360; a += 15)
                {
                    float rad = a * Mathf.Deg2Rad;
                    var p = new SN.Vector2(start.X + r * Mathf.Cos(rad), start.Z + r * Mathf.Sin(rad));
                    if (!region.Hf.Contains(p.X, p.Y, 40f)) continue;
                    if (want == LaunchVerdict.Ok && NearTakeoff(region, p, 150f)) continue;
                    var pos = new SN.Vector3(p.X, region.GroundAt(p.X, p.Y), p.Y);
                    var wind = boot.Weather.WindAt(pos, (float)boot.Weather.TimeS);
                    if (LaunchSite.Evaluate(region.Hf, boot.Layout.Obstacles, region.LakeLevel, pos, wind, out _) == want)
                    {
                        xz = p;
                        return true;
                    }
                }
            return false;
        }

        static bool NearTakeoff(RegionData region, SN.Vector2 p, float radius)
        {
            foreach (var t in region.PoisOfType("takeoff"))
                if (SN.Vector2.Distance(new SN.Vector2(t.X, t.Z), p) < radius) return true;
            return false;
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
