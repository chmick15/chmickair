using System;
using System.Collections.Generic;
using System.Globalization;
using ChMickair.Game.UI;
using ChMickair.Game.UI.Kit;
using ChMickair.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// HUD de la manche en ligne (chantier 3, étape 6 ; docs/fr/regles-disciplines-en-ligne.md § 2.4 à § 2.6) : un canevas à part,
// comme celui des compétitions. Palette 60 / 30 / 10 (UiTheme), textes par Loc (fr, en, es), tailles par UiTheme.Size (100, 125,
// 150 % : chaque libellé a sa place réservée et se réduit au besoin, jamais tronqué).
//   - en manche : panneau haut gauche — épreuve, manche, compte à rebours ou chrono, valeurs de la discipline, classement ;
//   - fin de manche : tableau (rang, pseudo, score, points) et « Manche suivante » (hôte) / « Attendre l'hôte » ;
//   - fin de partie : classement final, « Récompenses gelées en ligne », « Rejouer » (hôte) / « Quitter ».
namespace ChMickair.Game.Net
{
    public sealed class OnlineHudView
    {
        const int Rows = 6;
        static readonly Vector2 Top = UiKit.TopLeft;

        readonly GameObject _go;
        readonly RectTransform _panel, _result;
        readonly TextMeshProUGUI _title, _clock, _l1, _l2, _l3, _notice;
        readonly TextMeshProUGUI[] _rows = new TextMeshProUGUI[Rows];
        readonly TextMeshProUGUI _rTitle, _rRound, _rTable, _rFrozen;
        readonly Button _rNext, _rReplay, _rLeave;
        readonly TextMeshProUGUI _rNextText, _rReplayText, _rLeaveText;
        readonly List<Standing> _standings = new List<Standing>(8);
        float _noticeLeftS;
        float _refreshLeftS;

        public Action NextRound, Replay, Leave;

        public OnlineHudView()
        {
            _go = new GameObject("OnlineCanvas");
            var canvas = _go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 9;
            var scaler = _go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = UiTheme.RefSize;
            scaler.matchWidthOrHeight = 0.5f;
            _go.AddComponent<GraphicRaycaster>();
            Transform r = _go.transform;

            float bodyH = 26f, capH = 24f;
            _panel = UiKit.Panel(r, "Manche", Top, Top, new Vector2(18f, -50f), new Vector2(460f, 238f + 26f * Rows), 0.85f).rectTransform;
            _title = UiKit.Label(_panel, "Titre", "", UiTheme.Size(TextSize.Heading), UiTheme.Accent, TextAlignmentOptions.MidlineLeft, Top, Top, new Vector2(16f, -10f), new Vector2(428f, 30f));
            UiKit.Shrinkable(_title, 0.6f);
            _clock = UiKit.Label(_panel, "Horloge", "", UiTheme.Size(TextSize.Body), UiTheme.TextSecondary, TextAlignmentOptions.MidlineLeft, Top, Top, new Vector2(16f, -42f), new Vector2(428f, bodyH));
            UiKit.Shrinkable(_clock, 0.7f);
            _l1 = UiKit.Label(_panel, "Valeur1", "", UiTheme.Size(TextSize.Body), UiTheme.TextPrimary, TextAlignmentOptions.MidlineLeft, Top, Top, new Vector2(16f, -72f), new Vector2(428f, bodyH));
            _l2 = UiKit.Label(_panel, "Valeur2", "", UiTheme.Size(TextSize.Body), UiTheme.TextPrimary, TextAlignmentOptions.MidlineLeft, Top, Top, new Vector2(16f, -100f), new Vector2(428f, bodyH));
            _l3 = UiKit.Label(_panel, "Valeur3", "", UiTheme.Size(TextSize.Caption), UiTheme.TextMuted, TextAlignmentOptions.MidlineLeft, Top, Top, new Vector2(16f, -128f), new Vector2(428f, capH));
            foreach (var l in new[] { _l1, _l2, _l3 }) UiKit.Shrinkable(l, 0.7f);
            for (int i = 0; i < Rows; i++)
            {
                _rows[i] = UiKit.Label(_panel, "Rang" + (i + 1), "", UiTheme.Size(TextSize.Caption), UiTheme.TextSecondary, TextAlignmentOptions.MidlineLeft, Top, Top,
                                       new Vector2(16f, -160f - 26f * i), new Vector2(428f, capH));
                UiKit.Shrinkable(_rows[i], 0.7f);
            }
            _notice = UiKit.Label(_panel, "Avis", "", UiTheme.Size(TextSize.Caption), UiTheme.StateWarning, TextAlignmentOptions.MidlineLeft, Top, Top,
                                  new Vector2(16f, -168f - 26f * Rows), new Vector2(428f, capH));
            UiKit.Shrinkable(_notice, 0.7f);

            var mid = new Vector2(0.5f, 0.5f);
            _result = UiKit.Panel(r, "Resultat", mid, mid, Vector2.zero, new Vector2(700f, 470f), 0.94f).rectTransform;
            _rTitle = UiKit.Label(_result, "Titre", "", UiTheme.Size(TextSize.Title), UiTheme.Accent, TextAlignmentOptions.Center, Top, Top, new Vector2(10f, -14f), new Vector2(680f, 40f));
            UiKit.Shrinkable(_rTitle, 0.6f);
            _rRound = UiKit.Label(_result, "Manche", "", UiTheme.Size(TextSize.Body), UiTheme.TextSecondary, TextAlignmentOptions.Center, Top, Top, new Vector2(10f, -58f), new Vector2(680f, 28f));
            UiKit.Shrinkable(_rRound, 0.7f);
            _rTable = UiKit.Paragraph(_result, "Tableau", UiTheme.Size(TextSize.Body), UiTheme.TextPrimary, Top, Top, new Vector2(40f, -96f), 620f);
            _rFrozen = UiKit.Label(_result, "Gele", "", UiTheme.Size(TextSize.Caption), UiTheme.StateWarning, TextAlignmentOptions.Center, Top, Top, new Vector2(10f, -334f), new Vector2(680f, 26f));
            UiKit.Shrinkable(_rFrozen, 0.7f);
            _rNext = UiKit.PrimaryButton(_result, "", UiTheme.Size(TextSize.Body), Top, Top, new Vector2(40f, -380f), new Vector2(300f, 52f), () => NextRound?.Invoke());
            _rReplay = UiKit.PrimaryButton(_result, "", UiTheme.Size(TextSize.Body), Top, Top, new Vector2(40f, -380f), new Vector2(300f, 52f), () => Replay?.Invoke());
            _rLeave = UiKit.Button(_result, "", UiTheme.Size(TextSize.Body), Top, Top, new Vector2(360f, -380f), new Vector2(300f, 52f), () => Leave?.Invoke());
            Widgets.Style(_rLeave, Role.Normal);
            _rNextText = _rNext.GetComponentInChildren<TextMeshProUGUI>();
            _rReplayText = _rReplay.GetComponentInChildren<TextMeshProUGUI>();
            _rLeaveText = _rLeave.GetComponentInChildren<TextMeshProUGUI>();
            foreach (var t in new[] { _rNextText, _rReplayText, _rLeaveText }) UiKit.Shrinkable(t, 0.7f);
            _go.SetActive(false);
        }

        public bool Visible => _go.activeSelf;
        public void Hide() => _go.SetActive(false);

        public void Notice(string text, float seconds = 6f)
        {
            _notice.text = text;
            _noticeLeftS = seconds;
        }

        /// <summary>Une image : panneau de manche ou tableau de fin selon la phase.</summary>
        public void Refresh(NetRoomClient client, float dt)
        {
            var round = client?.Round;
            bool show = round != null && round.Run != null && client.Phase != NetPhase.Offline && client.Phase != NetPhase.Lobby;
            if (!show) { _go.SetActive(false); return; }
            _go.SetActive(true);
            if (_noticeLeftS > 0f) { _noticeLeftS -= dt; if (_noticeLeftS <= 0f) _notice.text = ""; }
            _refreshLeftS -= dt;
            bool results = client.Phase == NetPhase.RoundEnd || client.Phase == NetPhase.MatchEnd;
            _panel.gameObject.SetActive(!results);
            _result.gameObject.SetActive(results);
            if (_refreshLeftS > 0f && !results) return;
            _refreshLeftS = 0.125f;
            if (results) RefreshResults(client, round); else RefreshPanel(client, round);
        }

        static string FormatTime(double s)
        {
            int m = (int)(s / 60.0);
            double rest = s - m * 60.0;
            return m.ToString(CultureInfo.InvariantCulture) + ":" + ChMickair.Sim.TextFormat.Decimal(rest, 1, Loc.Code).PadLeft(4, '0');
        }

        static string Score(CompetitionKind kind, double v)
        {
            if (double.IsNaN(v)) return "—";
            switch (kind)
            {
                case CompetitionKind.Race: return FormatTime(v);
                case CompetitionKind.Endurance: return Loc.F("NET_HUD_AIRTIME", v);
                case CompetitionKind.Altitude: return Loc.F("NET_HUD_GAIN", v);
                default: return Loc.F("NET_HUD_TARGET", v);
            }
        }

        void RefreshPanel(NetRoomClient client, OnlineRound round)
        {
            var d = OnlineHud.Compute(round);
            var def = round.Def;
            int arg = OnlineDisciplines.NameArg(def);
            _title.text = arg > 0 ? Loc.F(def.NameKey, arg) : Loc.Get(def.NameKey);
            string roundTxt = Loc.F("NET_ROUND_OF", round.RoundNumber, round.Config.Rounds);
            if (d.Countdown || client.Phase == NetPhase.Starting)
            {
                _clock.text = roundTxt + " · " + Loc.F("NET_START_COUNTDOWN", Mathf.CeilToInt(client.StartsInS));
                _l1.text = Loc.Get(def.BriefKey);
                _l2.text = ""; _l3.text = "";
            }
            else
            {
                _clock.text = roundTxt + " · " + FormatTime(d.ChronoS) + " · " + Loc.F("NET_HUD_TIME_LEFT", d.TimeLeftS);
                switch (d.Kind)
                {
                    case CompetitionKind.Race:
                        _l1.text = Loc.F("NET_HUD_GATE", d.Gate, d.Gates) + (d.Laps > 1 ? " · " + Loc.F("NET_HUD_LAP", d.Lap, d.Laps) : "");
                        _l2.text = Mathf.RoundToInt(d.SpeedKmh) + " km/h";
                        break;
                    case CompetitionKind.Altitude:
                        _l1.text = Loc.F("NET_HUD_GAIN", d.GainM);
                        _l2.text = Mathf.RoundToInt(d.AltitudeM) + " m";
                        break;
                    case CompetitionKind.Endurance:
                        _l1.text = Loc.F("NET_HUD_AIRTIME", d.AirTimeS);
                        _l2.text = Loc.Format("%+.1f m/s", d.VarioMs);
                        break;
                    default:
                        _l1.text = float.IsNaN(d.TargetM) ? "—" : Loc.F("NET_HUD_TARGET", d.TargetM);
                        _l2.text = Mathf.RoundToInt(d.AltitudeM) + " m";
                        break;
                }
                _l3.text = "";
            }
            round.Run.RankingInto(_standings);
            for (int i = 0; i < Rows; i++)
            {
                if (i >= _standings.Count) { _rows[i].text = ""; continue; }
                var s = _standings[i];
                bool me = s.Entrant == round.Local?.Entrant;
                string line = s.Rank + ". " + s.Entrant.Name + "   " + Score(def.Kind, s.Value);
                _rows[i].text = me ? "<b>" + line + "</b>" : line;
                _rows[i].color = me ? UiTheme.ToneObjective : UiTheme.TextSecondary;
            }
        }

        void RefreshResults(NetRoomClient client, OnlineRound round)
        {
            bool final = client.Phase == NetPhase.MatchEnd;
            var def = round.Def;
            var sb = new System.Text.StringBuilder();
            _rTitle.text = Loc.Get(final ? "NET_FINAL_STANDINGS" : "NET_STANDINGS");
            _rRound.text = Loc.F("NET_ROUND_OF", round.RoundNumber, round.Config.Rounds);
            if (final)
            {
                foreach (var r in round.Board.Final())
                    sb.Append(r.Rank).Append(". ").Append(r.Name).Append("   ").Append(r.Total).Append(' ').Append(Loc.Get("NET_POINTS")).Append('\n');
            }
            else
            {
                foreach (var r in round.Board.LastRound())
                {
                    int i = round.Board.RoundsPlayed - 1;
                    sb.Append(r.RoundRanks[i]).Append(". ").Append(r.Name).Append("   ").Append(Score(def.Kind, r.Values[i]))
                      .Append("   +").Append(r.Points[i]).Append(' ').Append(Loc.Get("NET_POINTS")).Append('\n');
                }
            }
            _rTable.text = sb.ToString();
            _rFrozen.text = final ? Loc.Get("NET_REWARDS_FROZEN") : "";
            bool host = client.IsHost;
            _rNext.gameObject.SetActive(!final);
            _rReplay.gameObject.SetActive(final && host);
            UiKit.SetInteractable(_rNext, host);
            _rNextText.text = Loc.Get(host ? "NET_NEXT_ROUND" : "NET_WAITING_HOST");
            _rReplayText.text = Loc.Get("NET_REPLAY");
            _rLeaveText.text = Loc.Get("NET_LEAVE");
            if (final && !host) _rFrozen.text = Loc.Get("NET_REWARDS_FROZEN") + " · " + Loc.Get("NET_WAITING_HOST");
        }
    }
}
