using System.Collections.Generic;
using System.Globalization;
using ChMickair.Game.UI;
using ChMickair.Sim;
using TMPro;
using UnityEngine;
using SN = System.Numerics;

// Arrêt de la navette : destinations triées par distance, avec altitude et distance à vol d'oiseau.
// Choisir une destination paie le trajet (2 pièces) et lance le minibus.
namespace ChMickair.Game.HikeFly
{
    public sealed class HikeFlyShuttleMenu
    {
        readonly HikeFlyGame _game;
        readonly RectTransform _panel;
        readonly TextMeshProUGUI _title, _text;
        readonly RectTransform _options;
        string _from = "";

        public HikeFlyShuttleMenu(HikeFlyGame game, HikeFlyUi ui)
        {
            _game = game;
            _panel = ui.Panel("Navette", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 62f), 660f, 10f, 22);   // au-dessus de la ligne d'aide
            _title = HikeFlyUi.Text(_panel, "", 20f, new Color(1f, 0.85f, 0.2f));
            _text = HikeFlyUi.Paragraph(_panel, "", 16f, UiKit.Soft);
            _options = HikeFlyUi.Column(_panel, "Destinations", 6f);
            _panel.gameObject.SetActive(false);
        }

        /// <summary>Panneau de la fenêtre (v23 : garde du focus clavier dans HikeFlyGame).</summary>
        public RectTransform Panel => _panel;

        public void SetVisible(bool on) => _panel.gameObject.SetActive(on);

        /// <summary>Focus clavier / manette sur la première destination (la fenêtre doit être ouverte).</summary>
        public void FocusFirst() => HikeFlyUi.FocusFirst(_options);

        public void Open(string stopId)
        {
            _from = stopId;
            _text.text = "";
            Refresh();
        }

        public void Refresh()
        {
            if (_from == "") return;
            var shuttle = _game.Boot.Shuttle;
            var origin = shuttle.Stops[_from];
            _title.text = Loc.Get("SHUTTLE_TITLE") + " · " + Loc.PlaceName(origin.Id, origin.Name);
            if (_text.text == "") _text.text = Loc.F("SHUTTLE_TEXT", _game.ShuttleFareText());
            HikeFlyUi.Clear(_options);
            var list = new List<ShuttleStop>();
            foreach (var s in shuttle.StopList)
                if (s.Id != _from) list.Add(s);
            list.Sort((a, b) => SN.Vector3.Distance(a.Pos, origin.Pos).CompareTo(SN.Vector3.Distance(b.Pos, origin.Pos)));
            foreach (var s in list)
            {
                float dist = SN.Vector3.Distance(s.Pos, origin.Pos);
                // v25 : altitude de l'arrêt et distance à vol d'oiseau, libellées ; virgule décimale selon la langue (1,9 km).
                string label = Loc.PlaceName(s.Id, s.Name) + "  ·  " + Loc.F("SHUTTLE_ALT", Mathf.RoundToInt(s.Pos.Y).ToString(CultureInfo.InvariantCulture))
                    + "  ·  " + Loc.F("SHUTTLE_CROW", UiKit.Km(dist));
                string to = s.Id;
                HikeFlyUi.MakeButton(_options, label, () => Go(to), 16f, 34f, TextAlignmentOptions.MidlineLeft);
            }
            HikeFlyUi.MakeButton(_options, Loc.Get("NPC_BYE"), () => _game.CloseWindow(), 16f, 34f, TextAlignmentOptions.MidlineLeft);
            if (_panel.gameObject.activeInHierarchy) HikeFlyUi.FocusFirst(_options);
        }

        void Go(string to)
        {
            if (!_game.DepartShuttle(_from, to))
                _text.text = Loc.F("NPC_NO_MONEY", ChMickair.Sim.Shuttle.Price.ToString(CultureInfo.InvariantCulture));
        }
    }
}
