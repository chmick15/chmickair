using System;
using System.IO;
using ChMickair.Game;
using ChMickair.Game.Competition;
using ChMickair.Game.Missions;
using ChMickair.Game.Play;
using ChMickair.Game.UI;
using ChMickair.Game.World;
using ChMickair.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;

// Captures v32 : fins de manche des compétitions, avec graphismes (pas de -nographics). Une issue par lancement
// (chaque manche doit partir d'un parapente posé : TeleportTo est refusé en vol) :
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.V32CompCaptures.Run -v32Scenario <nom> -captureDir <dossier absolu>
//   arrivee  : précision à Saint-Aile (posé de précision) : écran du joueur hors manche, puis classement de fin ;
//   accident : course des Alpages (départ commun en l'air) ; après le signal, le joueur est remis à 3 m et tient les
//              freins à fond (décrochage au sol) : écran du joueur hors manche, puis classement de fin ;
//   abandon  : course hike & fly « Montée au Soaring » (départ à pied à Saint-Aile) : départ à pied, puis abandon.
// Progression d'essai (PlayerInventory.UseForTests) : rien n'est écrit dans la sauvegarde.
// Sorties (1600 × 900) dans -captureDir : v32_comp_<scénario>_… (voir les noms ci-dessous).
namespace ChMickair.EditorTools
{
    public static class V32CompCaptures
    {
        const float Dt = 1f / 60f;
        static string _dir;
        static int _w, _h;
        static ValleyBootstrap _boot;
        static CompetitionController _cc;

        public static void Run()
        {
            _w = ArgInt("-captureW", 1600);
            _h = ArgInt("-captureH", 900);
            _dir = Arg("-captureDir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/v32_comp"));
            Directory.CreateDirectory(_dir);
            string scenario = Arg("-v32Scenario") ?? "arrivee";
            EditorSceneManager.OpenScene("Assets/Scenes/Vallee.unity");
            _boot = UnityEngine.Object.FindAnyObjectByType<ValleyBootstrap>();
            if (_boot == null)
            {
                Debug.LogError("[Ch'Mickair] [v32 comp] pas de ValleyBootstrap dans la scène Vallee.");
                return;
            }
            var inv = new Inventory { Coins = 40, PilotName = "Anaïs" };
            PlayerInventory.UseForTests(inv);
            var mp = new MissionProgress(inv.Flags);
            mp.PassLesson("gonflage");
            mp.PassLesson("decollage");
            mp.PassLesson("virages");
            foreach (var l in new[] { "decollage", "cross", "siv" }) mp.GrantLicence(l);
            var cp = new CompetitionProgress(inv.Flags);
            cp.MarkMet();
            foreach (var id in new[] { "course_alpages", "precision_soaring", "montee_soaring" }) cp.Register(id);

            _boot.EnsureInit();
            _boot.ApplyEquipment(inv);
            _cc = _boot.Competitions;
            _boot.Hud.CloseOverlays();
            GameSettings.SetViewMode(true, 1);   // poursuite
            Frames(0.6f);

            switch (scenario)
            {
                case "arrivee": Arrival(); break;
                case "accident": Accident(); break;
                case "abandon": Abandon(); break;
                default: Debug.LogError("[Ch'Mickair] [v32 comp] scénario inconnu : " + scenario); break;
            }
            _boot.Hud.CloseOverlays();
            PlayerInventory.UseForTests(new Inventory());
            Debug.Log("[Ch'Mickair] [v32 comp] scénario " + scenario + " terminé → " + _dir);
        }

        /// <summary>Posé de précision (Saint-Aile) : le joueur est placé à 420 m de la cible, cap sur elle, puis se pose.</summary>
        static void Arrival()
        {
            var prec = CompetitionCatalog.Find("precision_soaring");
            _cc.Start(prec, AiLevel.Expert);
            Debug.Log("[Ch'Mickair] [v32 comp] arrivée : manche active=" + _cc.Active);
            var pcourse = CompetitionCatalog.Build(prec, _boot.Region);
            var lp = _boot.Region.Poi(prec.Launch);
            var back = System.Numerics.Vector3.Normalize(new System.Numerics.Vector3(lp.X - pcourse.TargetX, 0f, lp.Z - pcourse.TargetZ));
            float tgY = _boot.Region.GroundAt(pcourse.TargetX, pcourse.TargetZ);
            var start = new System.Numerics.Vector3(pcourse.TargetX + back.X * 420f, tgY + 60f, pcourse.TargetZ + back.Z * 420f);
            float head = ChMickair.Sim.AiPilot.Bearing(start.X, start.Z, pcourse.TargetX, pcourse.TargetZ);
            _boot.StartFlightAt(start, head);
            Frames(0.5f);
            bool shotOut = false;
            for (float t = 0f; t < 900f && _cc.Active && !_cc.Finished; t += 0.2f)
            {
                var input = new PlayInput();
                input.Flight.BrakesBothKey = _boot.Parapente.HeightAboveGround() < 3f;
                if (_cc.CanFastForward && !_cc.FastRunning) _cc.RequestFastForward(false);
                _boot.Frame(0.2f, input);
                if (!shotOut && _cc.PlayerOut) { Frames(1.0f); Shot("v32_comp_arrivee_fin_joueur"); shotOut = true; }
            }
            Frames(0.5f);
            Shot("v32_comp_arrivee_classement");
            Debug.Log("[Ch'Mickair] [v32 comp] arrivée : résultat visible=" + _cc.ResultVisible + ", fini=" + _cc.Finished
                      + ", rang=" + _cc.ClassedRank() + ", raison « " + _cc.OutReasonLine() + " »");
            _cc.Stop(null);
        }

        /// <summary>Accident : le joueur est remis à 3 m au-dessus du décollage (manche en cours) et tient les freins à fond.</summary>
        static void Accident()
        {
            var race = CompetitionCatalog.Find("course_alpages");
            LoadWithSteps(race);
            _cc.Start(race, AiLevel.Expert);
            Frames(0.5f);
            Shot("v32_comp_accident_depart");
            for (float t = 0f; t < 60f && _cc.Active && _cc.PlayerHeld; t += 0.2f) _boot.Frame(0.2f, new PlayInput());
            var lp = _boot.Region.Poi(race.Launch);
            float g = _boot.Region.GroundAt(lp.X, lp.Z);
            _boot.StartFlightAt(new System.Numerics.Vector3(lp.X, g + 3f, lp.Z), _boot.Region.Poi(race.Launch).HeadingDeg);
            Frames(0.5f);
            Debug.Log("[Ch'Mickair] [v32 comp] accident : mise à 3 m, altitude " + _boot.Parapente.Altitude().ToString("0") + " m, "
                      + "AGL " + _boot.Parapente.HeightAboveGround().ToString("0.0") + " m, phase " + _cc.Run.Phase);
            for (float t = 0f; t < 90f && _cc.Active && !_cc.PlayerOut; t += 0.2f)
            {
                var input = new PlayInput();
                input.Flight.BrakesBothKey = true;
                _boot.Frame(0.2f, input);
                if (Mathf.Abs(t % 2f) < 0.1f)
                    Debug.Log("[Ch'Mickair] [v32 comp] accident t=" + t.ToString("0.0") + " : alt " + _boot.Parapente.Altitude().ToString("0")
                              + " m, AGL " + _boot.Parapente.HeightAboveGround().ToString("0.0") + " m, état " + _boot.Parapente.CurrentState
                              + ", hors manche " + _cc.PlayerOut);
            }
            Debug.Log("[Ch'Mickair] [v32 comp] accident : joueur hors manche=" + _cc.PlayerOut + ", état=" + _boot.Parapente.CurrentState
                      + ", raison « " + _cc.OutReasonLine() + " »");
            Frames(1.0f);
            Shot("v32_comp_accident_fin_joueur");
            for (float t = 0f; t < 900f && _cc.Active && !_cc.Finished; t += 0.2f)
            {
                if (_cc.CanFastForward && !_cc.FastRunning) _cc.RequestFastForward(false);
                _boot.Frame(0.2f, new PlayInput());
            }
            Frames(0.5f);
            Shot("v32_comp_accident_classement");
            Debug.Log("[Ch'Mickair] [v32 comp] accident : résultat visible=" + _cc.ResultVisible + ", fini=" + _cc.Finished);
            _cc.Stop(null);
        }

        /// <summary>Abandon : départ à pied (course hike & fly, Saint-Aile), puis abandon avant le signal.</summary>
        static void Abandon()
        {
            var race = CompetitionCatalog.Find("montee_soaring");
            LoadWithSteps(race);
            _cc.Start(race, AiLevel.Expert);
            Frames(0.8f);
            Shot("v32_comp_depart_pied");
            Debug.Log("[Ch'Mickair] [v32 comp] départ à pied : manche active=" + _cc.Active + ", en compte à rebours=" + _cc.PlayerHeld);
            Frames(2.0f);
            _cc.Stop("CP_ABANDONED");
            Frames(0.6f);
            Shot("v32_comp_abandon");
        }

        /// <summary>Écran de chargement de l'épreuve (étapes réelles du préchargement), puis le départ.</summary>
        static void LoadWithSteps(CompetitionDef d)
        {
            LoadingVeil.Show(Loc.Get(d.NameKey), _cc.SiteLine(d), Loc.Get(CompetitionController.TipKey(d)));
            Frames(0.4f);
            Shot("v32_comp_chargement");
            foreach (var step in _cc.PrewarmSteps(d, AiLevel.Expert))
            {
                LoadingVeil.SetStatus(step.Key);
                Frames(Dt);
                step.Value();
                Frames(Dt);
            }
            LoadingVeil.Discard();
        }

        static void Frames(float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < n; i++) _boot.Frame(Dt, new PlayInput());
        }

        static void Shot(string name)
        {
            var tex = HudCapture.Frame(_boot.Cam, _w, _h);
            File.WriteAllBytes(Path.Combine(_dir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        static int ArgInt(string name, int fallback)
        {
            string v = Arg(name);
            return int.TryParse(v, out int n) ? n : fallback;
        }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
