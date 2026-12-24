using ChMickair.Game.UI.Kit;
using System;
using ChMickair.Game.Missions;
using ChMickair.Game.UI;
using ChMickair.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Affichage des compétitions (jalons 6 et 16) : un canevas à part, comme celui des missions (les menus le recouvrent).
//  - Classement (haut à droite à pied, à gauche en vol) : titre, horloge (compte à rebours, manche, temps), six premières
//    lignes (rang, nom, valeur). En précision, c'est le tableau des scores : chaque posé y entre avec sa distance (cm ou m).
//    Lot 1 : en vol, classement compact (trois lignes, haut à gauche, sous les messages) et repliable (bouton − / +).
//  - Consigne de fin (sous le classement) : « F : avance rapide · G : jusqu'à l'approche finale », une fois le joueur posé.
//  - Résultat (centre) : rang du joueur, score, pièces, vainqueur, jusqu'à l'arrêt de la manche.
namespace ChMickair.Game.Competition
{
    public sealed class CompetitionHud
    {
        const int Rows = 6;
        /// <summary>Lignes visibles en vol (lot 1) : le classement tient haut à gauche, sans couvrir la voile.</summary>
        const int CompactRows = 3;
        static readonly Color Good = new Color(0.6f, 1f, 0.7f, 1f);
        static readonly Color Bad = new Color(1f, 0.6f, 0.5f, 1f);
        static readonly Color Mine = new Color(0.55f, 0.9f, 1f, 1f);

        readonly GameObject _go;
        readonly RectTransform _panel, _result, _out;
        readonly TextMeshProUGUI _title, _clock, _resultTitle, _resultLine, _resultWinner, _resultNote, _hint;
        readonly TextMeshProUGUI _outTitle, _outReason, _outRank, _outNote;
        readonly TextMeshProUGUI[] _rows = new TextMeshProUGUI[Rows];
        readonly Image _resultBg;
        readonly Button _foldBtn;
        /// <summary>Tableaux du classement de fin (lot 8) : fin de manche du joueur, et fin de compétition.</summary>
        readonly StandingTable _outTable, _resTable;
        bool _folded;
        bool _glider;
        /// <summary>Cadence des textes et du classement (v27) : 8 fois par seconde, pas à chaque image.</summary>
        const float RefreshS = 0.125f;
        float _refreshLeftS;
        CompetitionRun _lastRun;
        RunPhase _lastPhase;
        int _lastRound;
        readonly System.Collections.Generic.List<Standing> _standings = new System.Collections.Generic.List<Standing>(8);

        public CompetitionHud()
        {
            _go = new GameObject("CompetitionCanvas");
            var canvas = _go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 9;
            var scaler = _go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = UiTheme.RefSize;
            scaler.matchWidthOrHeight = 0.5f;
            Transform r = _go.transform;

            // v32 : en haut à gauche, à pied comme en vol (voir Place).
            var top = new Vector2(0f, 1f);
            _panel = UiKit.Panel(r, "Classement", top, top, new Vector2(18f, -50f), new Vector2(440f, 124f + 24f * Rows), 0.85f).rectTransform;
            _title = UiKit.Label(_panel, "Titre", "", 19f, UiKit.Gold, TextAlignmentOptions.MidlineLeft, UiKit.TopLeft, UiKit.TopLeft, new Vector2(16f, -12f), new Vector2(360f, 26f), true);
            _title.overflowMode = TextOverflowModes.Ellipsis;
            _clock = UiKit.Label(_panel, "Horloge", "", 15f, UiKit.Muted, TextAlignmentOptions.MidlineLeft, UiKit.TopLeft, UiKit.TopLeft, new Vector2(16f, -40f), new Vector2(408f, 22f), true);
            for (int i = 0; i < Rows; i++)
                _rows[i] = UiKit.Label(_panel, "Ligne" + (i + 1), "", 16f, UiKit.Soft, TextAlignmentOptions.MidlineLeft, UiKit.TopLeft, UiKit.TopLeft,
                                       new Vector2(16f, -70f - 24f * i), new Vector2(408f, 22f), true);
            _hint = UiKit.Label(_panel, "Consigne", "", 14f, new Color(1f, 0.9f, 0.6f), TextAlignmentOptions.MidlineLeft, UiKit.TopLeft,
                                UiKit.TopLeft, new Vector2(16f, -78f - 24f * Rows), new Vector2(408f, 22f), true);
            // Repli (lot 1) : − réduit le classement à son titre et à l'horloge ; + le déplie.
            _foldBtn = UiKit.Button(_panel, "−", 18f, UiKit.TopLeft, UiKit.TopLeft, new Vector2(0f, 0f), new Vector2(34f, 30f), () => { _folded = !_folded; Relayout(); });
            _foldBtn.GetComponentInChildren<TextMeshProUGUI>().text = "−";
            _foldBtn.GetComponent<RectTransform>().anchorMin = _foldBtn.GetComponent<RectTransform>().anchorMax = new Vector2(1f, 1f);
            _foldBtn.GetComponent<RectTransform>().pivot = new Vector2(1f, 1f);
            _foldBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-10f, -10f);

            var mid = new Vector2(0.5f, 0.5f);
            // Fin de compétition (lot 8) : titre, détail, vainqueur, tableau du classement, note.
            _result = UiKit.Panel(r, "Resultat", mid, mid, new Vector2(0f, 0f), new Vector2(620f, 340f), 0.9f).rectTransform;
            _resultBg = _result.GetComponent<Image>();
            _resultTitle = UiKit.Label(_result, "Titre", "", 26f, UiKit.Gold, TextAlignmentOptions.Center, UiKit.TopLeft, UiKit.TopLeft, new Vector2(10f, -12f), new Vector2(600f, 36f), true);
            _resultLine = UiKit.Label(_result, "Detail", "", 17f, UiKit.Soft, TextAlignmentOptions.Center, UiKit.TopLeft, UiKit.TopLeft, new Vector2(10f, -50f), new Vector2(600f, 28f), true);
            _resultWinner = UiKit.Label(_result, "Vainqueur", "", 16f, UiKit.Muted, TextAlignmentOptions.Center, UiKit.TopLeft, UiKit.TopLeft, new Vector2(10f, -80f), new Vector2(600f, 26f), true);
            _resTable = new StandingTable(_result, -106f, 600f);
            _resultNote = UiKit.Label(_result, "Recompense", "", 15f, UiKit.Soft, TextAlignmentOptions.Center, UiKit.TopLeft, UiKit.TopLeft, new Vector2(10f, -306f), new Vector2(600f, 24f), true);

            // v29 : fin de manche du joueur (posé, accident) pendant que les IA finissent : un seul écran, au centre, avec la
            // raison, le classement provisoire (lot 8 : tableau) et les trois choix. Il remplace le guidage et les messages.
            _out = UiKit.Panel(r, "FinJoueur", mid, mid, new Vector2(0f, 0f), new Vector2(640f, 394f), 0.94f).rectTransform;
            _out.GetComponent<Image>().color = new Color(0.07f, 0.09f, 0.1f, 0.95f);
            _outTitle = UiKit.Label(_out, "Titre", "", 26f, UiKit.Gold, TextAlignmentOptions.Center, UiKit.TopLeft, UiKit.TopLeft, new Vector2(10f, -12f), new Vector2(620f, 36f), true);
            _outReason = UiKit.Label(_out, "Raison", "", 18f, UiKit.Soft, TextAlignmentOptions.Center, UiKit.TopLeft, UiKit.TopLeft, new Vector2(10f, -50f), new Vector2(620f, 28f), true);
            _outRank = UiKit.Label(_out, "Classement", "", 17f, Mine, TextAlignmentOptions.Center, UiKit.TopLeft, UiKit.TopLeft, new Vector2(10f, -78f), new Vector2(620f, 26f), true);
            _outTable = new StandingTable(_out, -106f, 600f);
            _outNote = UiKit.Label(_out, "Note", "", 15f, UiKit.Muted, TextAlignmentOptions.Center, UiKit.TopLeft, UiKit.TopLeft, new Vector2(10f, -306f), new Vector2(620f, 24f), true);
            var choice = new Vector2(0f, 1f);
            UiKit.Button(_out, Loc.Get("CP_OUT_WATCH"), 15f, choice, choice, new Vector2(16f, -340f), new Vector2(200f, 46f), () => FastForward?.Invoke());
            UiKit.Button(_out, Loc.Get("CP_OUT_RESTART"), 15f, choice, choice, new Vector2(220f, -340f), new Vector2(200f, 46f), () => Restart?.Invoke());
            UiKit.Button(_out, Loc.Get("CP_OUT_QUIT"), 15f, choice, choice, new Vector2(424f, -340f), new Vector2(200f, 46f), () => Quit?.Invoke());
            _go.AddComponent<GraphicRaycaster>();   // les trois choix sont cliquables

            Relayout();
            _go.SetActive(false);
        }

        /// <summary>Lot 1 : affiche les lignes du classement selon le mode (en vol : trois, à pied : six), replié ou non.</summary>
        void Relayout()
        {
            int n = _glider ? CompactRows : Rows;
            for (int i = 0; i < Rows; i++) _rows[i].gameObject.SetActive(!_folded && i < n);
            _hint.gameObject.SetActive(!_folded);
            _hint.rectTransform.anchoredPosition = new Vector2(16f, -78f - 24f * n);
            _panel.sizeDelta = new Vector2(440f, _folded ? 66f : 104f + 24f * n);
            var label = _foldBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (label != null) label.text = _folded ? "+" : "−";
        }

        /// <summary>Choix de l'écran de fin du joueur (câblés par le contrôleur) : avance rapide (F), recommencer, quitter.</summary>
        public Action FastForward, Restart, Quit;

        /// <summary>Canevas des compétitions (le guidage s'y ajoute).</summary>
        public Transform Canvas => _go.transform;

        /// <summary>Affiche ou masque l'ensemble (sous les menus : masqué).</summary>
        public void Show(bool on)
        {
            if (_go.activeSelf != on) _go.SetActive(on);
            UiKit.SnapTree(_panel);
        }

        public void Hide() => _go.SetActive(false);

        /// <summary>Place le classement à gauche, en haut, à pied comme en vol. v32 : à pied, il était à droite, sur la carte et sous
        /// le message de départ ; la droite porte le GPS et la carte.</summary>
        void Place(bool glider)
        {
            if (glider == _glider) return;
            _glider = glider;
            var a = new Vector2(0f, 1f);
            _panel.anchorMin = _panel.anchorMax = a;
            _panel.pivot = a;
            _panel.anchoredPosition = new Vector2(18f, glider ? -120f : -50f);
            Relayout();
        }

        /// <summary>Met à jour les textes. `glider` = le joueur vole. v27 : classement et textes 8 fois par seconde (et à chaque
        /// changement de manche, de phase ou de compétition) : le classement n'est plus recalculé à chaque image, et un texte
        /// n'est réassigné que si sa valeur a changé (UiKit.SetText). Le bandeau de résultat suit la même cadence.</summary>
        public void Update(CompetitionController ctl, bool glider, float dt)
        {
            var run = ctl.Run;
            if (run == null) return;
            Place(glider);
            _refreshLeftS -= dt;
            if (run != _lastRun || run.Phase != _lastPhase || run.Round != _lastRound || _refreshLeftS <= 0f)
            {
                _refreshLeftS = RefreshS;
                _lastRun = run;
                _lastPhase = run.Phase;
                _lastRound = run.Round;
                Refresh(ctl, run);
            }
            if (!ctl.ResultVisible && _result.gameObject.activeSelf) _result.gameObject.SetActive(false);
            if (_out.gameObject.activeSelf != ctl.PlayerOut) _out.gameObject.SetActive(ctl.PlayerOut);
        }

        /// <summary>Écran de fin du joueur (v29) : raison, classement provisoire, note sur la suite de la manche.</summary>
        void RefreshOut(CompetitionController ctl, CompetitionRun run)
        {
            if (!ctl.PlayerOut) return;
            UiKit.SetText(_outTitle, Loc.Get("CP_OUT_TITLE"));
            UiKit.SetText(_outReason, ctl.OutReasonLine());
            int rank = ctl.ProvisionalRank;
            UiKit.SetText(_outRank, rank > 0 ? MissionText.F("CP_OUT_RANK", rank, run.Entrants.Count) : Loc.Get("CP_OUT_NORANK"));
            UiKit.SetText(_outNote, Loc.Get("CP_OUT_NOTE"));
            _outTable.Fill(ctl.StandingsRows());
        }

        /// <summary>Recalcule le classement (sans allocation) et réécrit les textes du tableau, de l'horloge et de la consigne.</summary>
        void Refresh(CompetitionController ctl, CompetitionRun run)
        {
            UiKit.SetText(_title, ctl.Title);
            bool counting = run.Phase == RunPhase.Countdown;
            string round = run.Rounds > 1 ? MissionText.F("CP_ROUND", run.Round, run.Rounds) + "  ·  " : "";
            UiKit.SetText(_clock, round + (counting ? MissionText.F("CP_COUNTDOWN", Mathf.CeilToInt(run.CountdownLeftS))
                                 : run.Phase == RunPhase.Finished ? Loc.Get("CP_OVER")
                                 : ctl.Def.Kind == CompetitionKind.Race ? MissionText.F("CP_CLOCK", Clock(run.RaceS))
                                 : ctl.Def.Kind == CompetitionKind.Precision ? Loc.Get("CP_PRECISION_LIVE")
                                 : MissionText.F("CP_CLOCK", Clock(run.RaceS))));

            run.RankingInto(_standings);
            for (int i = 0; i < Rows; i++)
            {
                if (i >= _standings.Count || i >= (_glider ? CompactRows : Rows)) { UiKit.SetText(_rows[i], ""); continue; }
                var s = _standings[i];
                bool me = s.Entrant.IsPlayer;
                UiKit.SetText(_rows[i], s.Rank + ".  " + s.Entrant.Name + "   " + Describe(run, s));
                _rows[i].color = me ? Mine : s.Status == StandingStatus.Dnf ? UiKit.Muted : UiKit.Soft;
            }
            UiKit.SetText(_hint, HintText(ctl));
            RefreshOut(ctl, run);

            if (!ctl.ResultVisible) { _result.gameObject.SetActive(false); return; }
            ShowResult(ctl);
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
                    if (s.Status == StandingStatus.Walking) return Loc.Get("CP_STATUS_WALKING");
                    if (s.Status == StandingStatus.Flying)
                        return MissionText.F("CP_ROW_GATE", run.ShownGates(s.Entrant), run.Course.Gates.Count) + "  " + Loc.Get("CP_STATUS_FLYING");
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

        void ShowResult(CompetitionController ctl)
        {
            _result.gameObject.SetActive(true);
            int rank = ctl.ClassedRank();
            bool ok = rank > 0;
            _resultBg.color = ok ? new Color(0.05f, 0.14f, 0.1f, 0.92f) : new Color(0.16f, 0.07f, 0.06f, 0.92f);
            UiKit.SetText(_resultTitle, Loc.Get("CP_RESULT_TITLE"));
            _resultTitle.color = ok ? Good : Bad;
            UiKit.SetText(_resultLine, ok ? ctl.ResultLine(rank) : Loc.Get("CP_RESULT_NONE"));
            var rows = ctl.StandingsRows();
            _resTable.Fill(rows);
            string winner = rows.Count > 0 ? rows[0].Name : "";
            UiKit.SetText(_resultWinner, winner == "" ? "" : MissionText.F("CP_RESULT_WINNER", winner));
            UiKit.SetText(_resultNote, ctl.SettleNote);   // pièces (ou pas) et record : une seule fois, ici
        }

        /// <summary>Tableau du classement de fin (lot 8), au style du kit : légende, en-têtes de colonnes, lignes sombres ;
        /// la ligne du joueur est en accent doré. Le joueur reste visible : au-delà des premières lignes, il prend la dernière.</summary>
        sealed class StandingTable
        {
            const int Rows = 6;
            const float RowH = 24f;
            static readonly float[] ColX = { 16f, 76f, 330f, 486f };   // rang, pilote, résultat, pièces
            static readonly float[] ColW = { 56f, 250f, 146f, 96f };
            readonly Image[] _bg = new Image[Rows];
            readonly TextMeshProUGUI[,] _cell = new TextMeshProUGUI[Rows, 4];

            public StandingTable(Transform parent, float top, float width)
            {
                UiKit.Label(parent, "TableauTitre", Loc.Get("UI3_STANDINGS"), 15f, UiKit.Muted, TextAlignmentOptions.MidlineLeft,
                            UiKit.TopLeft, UiKit.TopLeft, new Vector2(16f, top), new Vector2(width, 20f), true);
                string[] heads = { "UI3_COL_RANK", "UI3_COL_NAME", "UI3_COL_RESULT", "UI3_COL_PRIZE" };
                for (int c = 0; c < 4; c++)
                    UiKit.Label(parent, "Entete" + c, Loc.Get(heads[c]), 14f, UiKit.Muted, TextAlignmentOptions.MidlineLeft,
                                UiKit.TopLeft, UiKit.TopLeft, new Vector2(ColX[c], top - 22f), new Vector2(ColW[c], 20f), true);
                for (int r = 0; r < Rows; r++)
                {
                    float y = top - 46f - RowH * r;
                    _bg[r] = UiKit.Box(parent, "Ligne" + r + "Fond", new Color(UiKit.Gold.r, UiKit.Gold.g, UiKit.Gold.b, 0.16f),
                                       UiKit.TopLeft, UiKit.TopLeft, new Vector2(8f, y + 1f), new Vector2(width - 8f, RowH - 2f), UiKit.Rounded);
                    _bg[r].raycastTarget = false;
                    _bg[r].gameObject.SetActive(false);
                    for (int c = 0; c < 4; c++)
                    {
                        var t = UiKit.Label(parent, "Ligne" + r + "C" + c, "", 16f, UiKit.Soft, TextAlignmentOptions.MidlineLeft,
                                            UiKit.TopLeft, UiKit.TopLeft, new Vector2(ColX[c], y), new Vector2(ColW[c], 22f), true);
                        t.textWrappingMode = TextWrappingModes.NoWrap;
                        t.overflowMode = TextOverflowModes.Ellipsis;
                        _cell[r, c] = t;
                    }
                }
            }

            /// <summary>Remplit le tableau dans l'ordre du classement ; le joueur est en or. Lignes vides au-delà des rangs.</summary>
            public void Fill(System.Collections.Generic.IList<CompetitionController.StandingLine> rows)
            {
                int n = rows.Count;
                int playerAt = -1;
                for (int i = 0; i < n; i++) if (rows[i].IsPlayer) { playerAt = i; break; }
                for (int r = 0; r < Rows; r++)
                {
                    int idx = r == Rows - 1 && playerAt >= Rows ? playerAt : r;
                    bool has = idx < n;
                    _bg[r].gameObject.SetActive(has && rows[idx].IsPlayer);
                    for (int c = 0; c < 4; c++)
                    {
                        if (!has) { UiKit.SetText(_cell[r, c], ""); continue; }
                        var s = rows[idx];
                        string text = c == 0 ? (s.Rank > 0 ? s.Rank.ToString() : "—")
                                    : c == 1 ? s.Name
                                    : c == 2 ? s.Value
                                    : s.Prize > 0 ? s.Prize.ToString() : "—";
                        UiKit.SetText(_cell[r, c], text);
                        _cell[r, c].color = s.IsPlayer ? UiKit.Gold : s.Rank == 0 ? UiKit.Muted : UiKit.Soft;
                    }
                }
            }
        }
    }
}
