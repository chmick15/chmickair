using System.Collections.Generic;
using System.Globalization;
using ChMickair.Game.UI;
using ChMickair.Game.UI.Kit;
using ChMickair.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using SN = System.Numerics;

// Arrêt de la navette : destinations triées par distance, en cartes du kit (lot UI-9) : icône, nom, altitude et distance
// à vol d'oiseau, prix et temps d'arrivée estimé à la vitesse du minibus. Choisir une destination paie le trajet (2 pièces)
// et lance le minibus. Navigation clavier et manette inchangée (premier bouton, Entrée, Échap).
namespace ChMickair.Game.HikeFly
{
    public sealed class HikeFlyShuttleMenu
    {
        const float CardH = 48f, CardGap = 8f, CardW = 624f;   // onze cartes tiennent sous le titre à 1280 × 720

        readonly HikeFlyGame _game;
        readonly RectTransform _panel;
        readonly TextMeshProUGUI _title, _text;
        readonly RectTransform _options;
        string _from = "";
        string _intro = "", _status = "", _notice = "";

        public HikeFlyShuttleMenu(HikeFlyGame game, HikeFlyUi ui)
        {
            _game = game;
            _panel = ui.Panel("Navette", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 64f), 656f, 8f, 16);   // au-dessus de la ligne d'aide
            // Le panneau est une colonne (HikeFlyUi.Panel) : titre, texte et cartes s'y mettent en page seuls.
            _title = HikeFlyUi.Text(_panel, "", UiTheme.Size(TextSize.Heading), UiTheme.Accent);
            _text = HikeFlyUi.Paragraph(_panel, "", UiTheme.Size(TextSize.Body), UiTheme.TextSecondary);
            _options = HikeFlyUi.Column(_panel, "Destinations", CardGap);
            _panel.gameObject.SetActive(false);
        }

        /// <summary>Panneau de la fenêtre (v23 : garde du focus clavier dans HikeFlyGame).</summary>
        public RectTransform Panel => _panel;

        /// <summary>Arrêt ouvert (identifiant), vide hors fenêtre.</summary>
        public string From => _from;

        /// <summary>Statut de l'arrêt (v29 : minibus à quai ou arrivée prévue), tenu à jour chaque image par HikeFlyGame.</summary>
        public void SetStatus(string status)
        {
            _status = status;
            Show();
        }

        void Show()
        {
            string text = _intro + (_status != "" ? "\n" + _status : "") + (_notice != "" ? "\n" + _notice : "");
            if (_text.text != text) _text.text = text;
        }

        public void SetVisible(bool on) => _panel.gameObject.SetActive(on);

        /// <summary>Focus clavier / manette sur la première destination (la fenêtre doit être ouverte).</summary>
        public void FocusFirst() => HikeFlyUi.FocusFirst(_options);

        public void Open(string stopId)
        {
            _from = stopId;
            _notice = "";
            _status = "";
            Refresh();
            UiKit.SnapTree(_panel);
        }

        public void Refresh()
        {
            if (_from == "") return;
            var shuttle = _game.Boot.Shuttle;
            var origin = shuttle.Stops[_from];
            _title.text = Loc.Get("SHUTTLE_TITLE") + " · " + Loc.PlaceName(origin.Id, origin.Name);
            _intro = Loc.F("SHUTTLE_TEXT", _game.ShuttleFareText());
            Show();
            HikeFlyUi.Clear(_options);
            var list = new List<ShuttleStop>();
            foreach (var s in shuttle.StopList)
                if (s.Id != _from) list.Add(s);
            list.Sort((a, b) => SN.Vector3.Distance(a.Pos, origin.Pos).CompareTo(SN.Vector3.Distance(b.Pos, origin.Pos)));
            string fare = _game.ShuttleFareText();
            foreach (var s in list)
            {
                float dist = SN.Vector3.Distance(s.Pos, origin.Pos);
                string to = s.Id;
                string sub = Loc.F("SHUTTLE_ALT", Mathf.RoundToInt(s.Pos.Y).ToString(CultureInfo.InvariantCulture)) + "  ·  "
                           + Loc.F("SHUTTLE_CROW", UiKit.Km(dist)) + "  ·  " + fare;
                var card = Widgets.ListCard(_options, Loc.PlaceName(s.Id, s.Name), sub, Loc.F("UI2_SHUTTLE_ETA", EtaMinutes(shuttle, _from, to)),
                                            IconKind.Village, UiTheme.Accent, false, UiKit.TopLeft, UiKit.TopLeft, Vector2.zero,
                                            new Vector2(CardW, CardH), () => Go(to));
                AddRow(card);
            }
            var bye = Widgets.Button(_options, Loc.Get("NPC_BYE"), Role.Ghost, UiKit.TopLeft, UiKit.TopLeft, Vector2.zero,
                                     new Vector2(CardW, UiTheme.TargetMin + 4f), () => _game.CloseWindow());
            AddRow(bye.gameObject);
            if (_panel.gameObject.activeInHierarchy) HikeFlyUi.FocusFirst(_options);
        }

        /// <summary>Hauteur fixe d'une ligne dans la colonne (le contenu de la colonne se met en page seul).</summary>
        static void AddRow(Component c) => AddRow(c.gameObject);

        static void AddRow(GameObject go)
        {
            var le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
            le.minHeight = CardH;
            le.preferredHeight = CardH;
            le.preferredWidth = CardW;
        }

        /// <summary>Temps de trajet estimé (minutes entières, au moins une) : longueur du chemin suivi par le minibus, à sa vitesse.</summary>
        static int EtaMinutes(Shuttle shuttle, string from, string to)
        {
            var route = shuttle.Route(from, to);
            if (route == null || route.Count < 2) return 1;
            float len = 0f;
            for (int i = 1; i < route.Count; i++) len += SN.Vector3.Distance(route[i - 1], route[i]);
            return Mathf.Max(1, Mathf.RoundToInt(len / Shuttle.Speed / 60f));
        }

        void Go(string to)
        {
            _notice = _game.DepartShuttle(_from, to) ? "" : Loc.F("NPC_NO_MONEY", ChMickair.Sim.Shuttle.Price.ToString(CultureInfo.InvariantCulture));
            Show();
        }
    }
}
