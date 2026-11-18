using ChMickair.Game.Missions;
using ChMickair.Game.UI;
using ChMickair.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Affichage des compétitions (jalons 6 et 16) : un canevas à part, comme celui des missions (les menus le recouvrent).
//  - Classement (haut à droite à pied, à gauche en vol) : titre, horloge (compte à rebours, manche, temps), six premières
//    lignes (rang, nom, valeur). En précision, c'est le tableau des scores : chaque posé y entre avec sa distance (cm ou m).
//  - Consigne de fin (sous le classement) : « F : avance rapide · G : jusqu'à l'approche finale », une fois le joueur posé.
//  - Résultat (centre) : rang du joueur, score, pièces, vainqueur, jusqu'à l'arrêt de la manche.
namespace ChMickair.Game.Competition
{
    public sealed class CompetitionHud
    {
        const int Rows = 6;
        static readonly Color Good = new Color(0.6f, 1f, 0.7f, 1f);
        static readonly Color Bad = new Color(1f, 0.6f, 0.5f, 1f);
        static readonly Color Mine = new Color(0.55f, 0.9f, 1f, 1f);

        readonly GameObject _go;
        readonly RectTransform _panel, _result;
        readonly TextMeshProUGUI _title, _clock, _resultTitle, _resultLine, _resultWinner, _resultNote, _hint;
        readonly TextMeshProUGUI[] _rows = new TextMeshProUGUI[Rows];
        readonly Image _resultBg;
        bool _glider;

        public CompetitionHud()
        {
            _go = new GameObject("CompetitionCanvas");
            var canvas = _go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 9;
            var scaler = _go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
            scaler.matchWidthOrHeight = 0.5f;
            Transform r = _go.transform;

            var top = new Vector2(1f, 1f);
            _panel = UiKit.Panel(r, "Classement", top, top, new Vector2(-18f, -50f), new Vector2(440f, 124f + 24f * Rows), 0.85f).rectTransform;
            _title = UiKit.Label(_panel, "Titre", "", 19f, UiKit.Gold, TextAlignmentOptions.MidlineLeft, UiKit.TopLeft, UiKit.TopLeft, new Vector2(16f, -12f), new Vector2(408f, 26f), true);
            _clock = UiKit.Label(_panel, "Horloge", "", 15f, UiKit.Muted, TextAlignmentOptions.MidlineLeft, UiKit.TopLeft, UiKit.TopLeft, new Vector2(16f, -40f), new Vector2(408f, 22f), true);
            for (int i = 0; i < Rows; i++)
                _rows[i] = UiKit.Label(_panel, "Ligne" + (i + 1), "", 16f, UiKit.Soft, TextAlignmentOptions.MidlineLeft, UiKit.TopLeft, UiKit.TopLeft,
                                       new Vector2(16f, -70f - 24f * i), new Vector2(408f, 22f), true);
            _hint = UiKit.Label(_panel, "Consigne", "", 14f, new Color(1f, 0.9f, 0.6f), TextAlignmentOptions.MidlineLeft, UiKit.TopLeft, UiKit.TopLeft,
                                new Vector2(16f, -78f - 24f * Rows), new Vector2(408f, 22f), true);

            var mid = new Vector2(0.5f, 0.5f);
            _result = UiKit.Panel(r, "Resultat", mid, mid, new Vector2(0f, 190f), new Vector2(620f, 146f), 0.9f).rectTransform;
            _resultBg = _result.GetComponent<Image>();
            _resultTitle = UiKit.Label(_result, "Titre", "", 26f, UiKit.Gold, TextAlignmentOptions.Center, UiKit.TopLeft, UiKit.TopLeft, new Vector2(10f, -12f), new Vector2(600f, 36f), true);
            _resultLine = UiKit.Label(_result, "Detail", "", 17f, UiKit.Soft, TextAlignmentOptions.Center, UiKit.TopLeft, UiKit.TopLeft, new Vector2(10f, -54f), new Vector2(600f, 28f), true);
            _resultWinner = UiKit.Label(_result, "Vainqueur", "", 16f, UiKit.Muted, TextAlignmentOptions.Center, UiKit.TopLeft, UiKit.TopLeft, new Vector2(10f, -84f), new Vector2(600f, 26f), true);
            _resultNote = UiKit.Label(_result, "Recompense", "", 15f, UiKit.Soft, TextAlignmentOptions.Center, UiKit.TopLeft, UiKit.TopLeft, new Vector2(10f, -112f), new Vector2(600f, 24f), true);

            _go.SetActive(false);
        }

        /// <summary>Canevas des compétitions (le guidage s'y ajoute).</summary>
        public Transform Canvas => _go.transform;

        /// <summary>Affiche ou masque l'ensemble (sous les menus : masqué).</summary>
        public void Show(bool on)
        {
            if (_go.activeSelf != on) _go.SetActive(on);
        }

        public void Hide() => _go.SetActive(false);

        /// <summary>Place le classement : à droite à pied, à gauche en vol (les instruments du vol occupent la droite).</summary>
        void Place(bool glider)
        {
            if (glider == _glider) return;
            _glider = glider;
            var a = glider ? new Vector2(0f, 1f) : new Vector2(1f, 1f);
            _panel.anchorMin = _panel.anchorMax = a;
            _panel.pivot = a;
            _panel.anchoredPosition = new Vector2(glider ? 18f : -18f, glider ? -190f : -50f);
        }

        /// <summary>Met à jour les textes (chaque image). `glider` = le joueur vole.</summary>
        public void Update(CompetitionController ctl, bool glider, float dt)
        {
            var run = ctl.Run;
            if (run == null) return;
            Place(glider);
            UiKit.SetText(_title, ctl.Title);
            bool counting = run.Phase == RunPhase.Countdown;
            string round = run.Rounds > 1 ? MissionText.F("CP_ROUND", run.Round, run.Rounds) + "  ·  " : "";
            UiKit.SetText(_clock, round + (counting ? MissionText.F("CP_COUNTDOWN", Mathf.CeilToInt(run.CountdownLeftS))
                                 : run.Phase == RunPhase.Finished ? Loc.Get("CP_OVER")
                                 : ctl.Def.Kind == CompetitionKind.Race ? MissionText.F("CP_CLOCK", Clock(run.RaceS))
                                 : ctl.Def.Kind == CompetitionKind.Precision ? Loc.Get("CP_PRECISION_LIVE")
                                 : MissionText.F("CP_CLOCK", Clock(run.RaceS))));

            var standings = run.Ranking();
            for (int i = 0; i < Rows; i++)
            {
                if (i >= standings.Count) { UiKit.SetText(_rows[i], ""); continue; }
                var s = standings[i];
                bool me = s.Entrant.IsPlayer;
                UiKit.SetText(_rows[i], s.Rank + ".  " + s.Entrant.Name + "   " + Describe(run, s));
                _rows[i].color = me ? Mine : s.Status == StandingStatus.Dnf ? UiKit.Muted : UiKit.Soft;
            }
            UiKit.SetText(_hint, HintText(ctl));

            if (!ctl.ResultVisible) { _result.gameObject.SetActive(false); return; }
            ShowResult(ctl, standings);
        }

        /// <summary>Consigne du bas du classement : avance rapide (une fois posé), ou rien.</summary>
        static string HintText(CompetitionController ctl)
        {
            if (ctl.FastRunning) return Loc.Get("CP_FAST_RUNNING");
            return ctl.CanFastForward ? Loc.Get("CP_HINT_FAST") : "";
        }

        /// <summary>Valeur d'une ligne : temps d'arrivée, balise atteinte, distance au posé (cm ou m), distance ou durée.</summary>
        static string Describe(CompetitionRun run, Standing s)
        {
            switch (run.Kind)
            {
                case CompetitionKind.Race:
                    if (s.Status == StandingStatus.Finished) return Clock(s.Value);
                    if (s.Status == StandingStatus.Flying)
                        return MissionText.F("CP_ROW_GATE", s.Entrant.GatesPassed, run.Course.Gates.Count) + "  " + Loc.Get("CP_STATUS_FLYING");
                    return Loc.Get("CP_STATUS_DNF");
                case CompetitionKind.Precision:
                    if (s.Status == StandingStatus.Dnf) return Loc.Get("CP_STATUS_DNF");
                    if (s.Status == StandingStatus.Landed && run.Rounds > 1) return MissionText.F("CP_SERIES_TOTAL", Score(s.Value));
                    if (s.Status == StandingStatus.Landed) return Score(s.Value) + "  " + Loc.Get("CP_STATUS_LANDED");
                    return Score(s.Value) + "  " + Loc.Get("CP_STATUS_FLYING");
                case CompetitionKind.Distance:
                    return UiKit.Km((float)s.Value) + "  " + Loc.Get(s.Status == StandingStatus.Flying ? "CP_STATUS_FLYING" : "CP_STATUS_LANDED");
                default:
                    return Clock(s.Value) + "  " + Loc.Get(s.Status == StandingStatus.Flying ? "CP_STATUS_FLYING" : "CP_STATUS_LANDED");
            }
        }

        /// <summary>Distance au centre : en centimètres sous le mètre (pastille), en mètres sinon.</summary>
        public static string Score(double metres)
        {
            if (double.IsNaN(metres)) return "—";
            if (metres < 1.0) return MissionText.F("CP_UNIT_CM", Mathf.RoundToInt((float)metres * 100f));
            return MissionText.F("MS_UNIT_M", Mathf.RoundToInt((float)metres));
        }

        /// <summary>Temps en m:ss (ou 1:02:03 au-delà d'une heure).</summary>
        public static string Clock(double seconds)
        {
            int t = Mathf.Max(0, Mathf.RoundToInt((float)seconds));
            return t >= 3600 ? string.Format("{0}:{1:00}:{2:00}", t / 3600, t / 60 % 60, t % 60) : string.Format("{0}:{1:00}", t / 60, t % 60);
        }

        void ShowResult(CompetitionController ctl, System.Collections.Generic.List<Standing> standings)
        {
            _result.gameObject.SetActive(true);
            int rank = ctl.ClassedRank();
            bool ok = rank > 0;
            _resultBg.color = ok ? new Color(0.05f, 0.14f, 0.1f, 0.92f) : new Color(0.16f, 0.07f, 0.06f, 0.92f);
            UiKit.SetText(_resultTitle, Loc.Get("CP_RESULT_TITLE"));
            _resultTitle.color = ok ? Good : Bad;
            UiKit.SetText(_resultLine, ok ? ctl.ResultLine(rank) : Loc.Get("CP_RESULT_NONE"));
            string winner = standings.Count > 0 ? standings[0].Entrant.Name : "";
            UiKit.SetText(_resultWinner, winner == "" ? "" : MissionText.F("CP_RESULT_WINNER", winner));
            UiKit.SetText(_resultNote, ctl.SettleNote);   // pièces (ou pas) et record : une seule fois, ici
        }
    }
}
