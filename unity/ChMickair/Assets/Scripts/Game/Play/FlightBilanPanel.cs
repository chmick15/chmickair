using System.Collections.Generic;
using ChMickair.Game.UI;
using ChMickair.Game.UI.Kit;
using ChMickair.Sim;
using ChMickair.Sim.Hud;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Bilan de vol libre (chantier 11) : panneau posé après le posé (ou la chute), au centre, dans la zone MessageZones.Bilan
// (entre la pile du haut et les zones du bas : aucun recouvrement avec un message). Il reste jusqu'à « Continuer »
// (Entrée, Échap, B ou clic), ou jusqu'au prochain décollage. Grille de 8 px, espacements 8 / 16 / 32, tailles du thème.
namespace ChMickair.Game.Play
{
    public sealed class FlightBilanPanel
    {
        const float W = MessageZones.BilanWidth, Pad = 16f, Row = 32f;
        const float LabelW = 232f, ValueW = 144f, RewardW = 272f, Gap = 8f;
        const int Rows = 5;

        readonly GameObject _go;
        readonly TextMeshProUGUI _title, _total, _note;
        readonly TextMeshProUGUI[] _label = new TextMeshProUGUI[Rows], _value = new TextMeshProUGUI[Rows], _reward = new TextMeshProUGUI[Rows];
        TextMeshProUGUI _continue;
        FlightBilan _bilan;
        List<MilestoneKind> _records = new List<MilestoneKind>();

        public bool Shown => _go.activeSelf;

        public FlightBilanPanel()
        {
            _go = new GameObject("FlightBilanCanvas");
            var canvas = _go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 8;   // sous le canevas des missions (9) et des menus
            var scaler = _go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = UiTheme.RefSize;
            scaler.matchWidthOrHeight = 0.5f;
            _go.AddComponent<GraphicRaycaster>();
            var box = MessageZones.Bilan();
            var tl = UiKit.TopLeft;
            // Cadre posé en haut à gauche du canevas de référence : x et y sont ceux de la boîte de zone.
            var root = (RectTransform)Widgets.Panel(_go.transform, "Bilan", tl, tl, new Vector2(box.X, -box.Y), new Vector2(W, MessageZones.BilanHeight),
                                                    Tone.Success).transform;
            float x0 = Pad + UiTheme.AccentBar;
            _title = Widgets.Text(root, "Titre", "", TextSize.Heading, tl, tl, new Vector2(x0, -Pad), new Vector2(W - x0 - Pad, Row),
                                  TextAlignmentOptions.MidlineLeft, UiTheme.Accent);
            float y = Pad + Row + Gap;
            for (int i = 0; i < Rows; i++)
            {
                _label[i] = Cell(root, "Mesure" + i, x0, y, LabelW, UiTheme.TextSecondary, TextAlignmentOptions.MidlineLeft);
                _value[i] = Cell(root, "Valeur" + i, x0 + LabelW + Gap, y, ValueW, UiTheme.TextPrimary, TextAlignmentOptions.MidlineRight);
                _reward[i] = Cell(root, "Palier" + i, x0 + LabelW + Gap + ValueW + Gap, y, RewardW, UiTheme.TextMuted, TextAlignmentOptions.MidlineLeft);
                y += Row;
            }
            y += Gap;
            UiKit.Box(root, "Filet", UiTheme.Rule, tl, tl, new Vector2(x0, -(y - Gap)), new Vector2(W - x0 - Pad, 1f), UiKit.Pixel);
            _total = Widgets.Text(root, "Total", "", TextSize.Heading, tl, tl, new Vector2(x0, -y), new Vector2(W - x0 - Pad, Row),
                                  TextAlignmentOptions.MidlineLeft, UiTheme.Accent);
            y += Row;
            _note = Widgets.Text(root, "Note", "", TextSize.Caption, tl, tl, new Vector2(x0, -y), new Vector2(W - x0 - Pad, Row),
                                 TextAlignmentOptions.MidlineLeft, UiTheme.TextMuted);
            UiKit.Shrinkable(_note, 0.8f);
            y += Row + Pad;
            float bw = 320f;
            var btn = Widgets.Button(root, "", Role.Primary, tl, tl, new Vector2(W - Pad - bw, -y), new Vector2(bw, UiTheme.TargetMin), Dismiss);
            _continue = btn.GetComponentInChildren<TextMeshProUGUI>();
            UiKit.Shrinkable(_continue, 0.8f);
            _go.SetActive(false);
        }

        static TextMeshProUGUI Cell(Transform parent, string name, float x, float y, float w, Color c, TextAlignmentOptions a)
        {
            var t = Widgets.Text(parent, name, "", TextSize.Body, UiKit.TopLeft, UiKit.TopLeft, new Vector2(x, -y), new Vector2(w, Row), a, c);
            UiKit.Shrinkable(t, 0.8f);
            return t;
        }

        public void Dismiss() { _go.SetActive(false); }

        public void Hide() { _go.SetActive(false); }

        /// <summary>Affiche le masquage sous un menu ou une fenêtre (un seul panneau à la fois).</summary>
        public void SetVisible(bool on) { if (_bilan != null) _go.SetActive(on); }

        public void Show(FlightBilan b, List<MilestoneKind> records)
        {
            _bilan = b;
            _records = records ?? new List<MilestoneKind>();
            var s = b.Summary;
            UiKit.SetText(_continue, Loc.Get("RL_CONTINUE"));
            UiKit.SetText(_title, Loc.Get(s.Crashed ? "RL_TITLE_CRASH" : "RL_TITLE") + (_records.Count > 0 ? "  ·  " + Loc.Get("RL_RECORD") : ""));
            Row5(0, MilestoneKind.Lift, "RL_ROW_LIFT", "+" + Meters(s.GainM), FlightRewardValues.LiftTiersM, s.GainM, TierText(FlightRewardValues.LiftTiersM, s.GainM, MilestoneKind.Lift));
            Row5(1, MilestoneKind.Duration, "RL_ROW_DURATION", Time(s.DurationS), FlightRewardValues.DurationTiersS, s.DurationS, TierText(FlightRewardValues.DurationTiersS, s.DurationS, MilestoneKind.Duration));
            Row5(2, MilestoneKind.Relief, "RL_ROW_RELIEF", Time(s.ReliefS), FlightRewardValues.ReliefTiersS, s.ReliefS, TierText(FlightRewardValues.ReliefTiersS, s.ReliefS, MilestoneKind.Relief));
            Row5(3, MilestoneKind.Distance, "RL_ROW_DISTANCE", Dist(s.DistanceM), FlightRewardValues.DistanceTiersM, s.DistanceM, TierText(FlightRewardValues.DistanceTiersM, s.DistanceM, MilestoneKind.Distance));
            // Thermiques : bonus unique.
            UiKit.SetText(_label[4], Loc.Get("RL_ROW_THERMALS"));
            UiKit.SetText(_value[4], TextFormat.Plural(s.Thermals, Loc.Get, "RL_THERMAL_ONE", "RL_THERMAL_MANY"));
            _value[4].color = _records.Contains(MilestoneKind.Thermals) ? UiTheme.Accent : UiTheme.TextPrimary;
            bool got = s.Thermals >= FlightRewardValues.ThermalBonusCount;
            string r4 = got && !(s.Crashed && !FlightBilans.PaysOnCrash(MilestoneKind.Thermals))
                ? Loc.F("RL_BONUS", Coins(FlightRewardValues.ThermalBonusCoins))
                : s.Crashed ? Loc.Get("RL_UNPAID_CRASH") : Loc.F("RL_NEXT_THERMALS", FlightRewardValues.ThermalBonusCount);
            Style(_reward[4], r4, got && !s.Crashed);
            UiKit.SetText(_total, b.Coins > 0 ? Loc.F("RL_TOTAL", Coins(b.Coins)) : Loc.Get("RL_TOTAL_NONE"));
            string note = b.CapReached ? Loc.F("RL_CAP", Coins(FlightRewardValues.CapCoins))
                        : s.Crashed ? Loc.Get("RL_CRASH_NOTE") : "";
            UiKit.SetText(_note, note);
            _go.SetActive(true);
        }

        void Row5(int i, MilestoneKind kind, string labelKey, string value, float[] tiers, float v, string reward)
        {
            UiKit.SetText(_label[i], Loc.Get(labelKey));
            UiKit.SetText(_value[i], value);
            _value[i].color = _records.Contains(kind) ? UiTheme.Accent : UiTheme.TextPrimary;   // record battu : valeur en doré
            int n = FlightBilans.TiersReached(tiers, v);
            bool paid = n > 0 && !(_bilan.Summary.Crashed && !FlightBilans.PaysOnCrash(kind));
            Style(_reward[i], reward, paid);
        }

        static void Style(TextMeshProUGUI t, string text, bool good)
        {
            UiKit.SetText(t, text);
            t.color = good ? UiTheme.ToneSuccess : UiTheme.TextMuted;
        }


        string TierText(float[] tiers, float v, MilestoneKind kind)
        {
            int n = FlightBilans.TiersReached(tiers, v);
            bool crashSkip = _bilan.Summary.Crashed && !FlightBilans.PaysOnCrash(kind);
            if (crashSkip && n > 0) return Loc.Get("RL_UNPAID_CRASH");
            if (n > 0)
            {
                int c = 0;
                for (int t = 0; t < n; t++) c += FlightRewardValues.TierCoins[t];
                return Loc.F("RL_TIER", n, Coins(c));
            }
            return Loc.F("RL_NEXT", Target(kind, tiers[0]));
        }

        static string Target(MilestoneKind kind, float v)
        {
            switch (kind)
            {
                case MilestoneKind.Lift: return Meters(v);
                case MilestoneKind.Distance: return Dist(v);
                default: return Time(v);
            }
        }

        /// <summary>« 45 s », « 5 min », « 22 min 10 s » (unités identiques dans les trois langues).</summary>
        static string Time(float s)
        {
            int t = Mathf.RoundToInt(s);
            if (t < 60) return t + " s";
            int m = t / 60, r = t % 60;
            return r == 0 ? m + " min" : m + " min " + r + " s";
        }

        static string Meters(float m) => Mathf.RoundToInt(m).ToString("N0", System.Globalization.CultureInfo.InvariantCulture).Replace(",", "\u00a0") + " m";

        static string Dist(float m) => m >= 1000f ? UiKit.Dec(m / 1000f, 1) + " km" : Mathf.RoundToInt(m) + " m";

        static string Coins(int n) => TextFormat.Coins(n, Loc.Get);
    }
}
