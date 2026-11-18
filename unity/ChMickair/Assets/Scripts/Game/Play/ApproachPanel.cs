using ChMickair.Game.UI;
using ChMickair.Sim;
using ChMickair.Sim.Hud;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Indicateur d'approche (v17, Lot 2) : panneau compact à gauche, à mi-hauteur, visible à partir de 15 m (« préparation »),
// puis sous 3 m : vert (bon posé), orange (une limite proche), rouge (une limite franchie, avec le conseil). Les valeurs
// (descente, dérive, vitesse) sont celles du bon posé de Paraglider. Le jugement vient d'ApproachAdvisor (Sim/Flight).
// Mode « alertes seulement » (interface immersion) : rien sauf le rouge.
namespace ChMickair.Game.Play
{
    public sealed class ApproachPanel
    {
        static readonly Color Prep = new Color(0.85f, 0.9f, 0.95f, 0.95f);   // couleurs d'état : UiKit.StatusColor (daltonien, v20)
        static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;

        RectTransform _root;
        Image _mark;
        TextMeshProUGUI _title, _values, _advice;
        string _lastTitle = "", _lastValues = "", _lastAdvice = "";
        Color _lastColor;

        public bool Visible => _root != null && _root.gameObject.activeSelf;

        /// <summary>Cadre du panneau (contrôle des chevauchements, PlayHud).</summary>
        public RectTransform Root => _root;

        public void Build(Transform parent)
        {
            _root = UiKit.Panel(parent, "Approche", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(330f, 128f), 0.86f).rectTransform;
            _mark = UiKit.Box(_root, "Repere", Prep, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(10f, -12f), new Vector2(14f, 14f), UiKit.Circle);
            _mark.raycastTarget = false;
            _title = UiKit.Label(_root, "Titre", "", 17f, Prep, TextAlignmentOptions.MidlineLeft, new Vector2(0f, 1f), new Vector2(0f, 1f),
                                 new Vector2(32f, -10f), new Vector2(290f, 24f), true);
            _values = UiKit.Label(_root, "Valeurs", "", 14f, UiKit.Soft, TextAlignmentOptions.MidlineLeft, new Vector2(0f, 1f), new Vector2(0f, 1f),
                                  new Vector2(12f, -40f), new Vector2(308f, 22f), true);
            _values.textWrappingMode = TextWrappingModes.Normal;
            _advice = UiKit.Paragraph(_root, "Conseil", 16f, Color.white, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -68f), 306f);
            _root.gameObject.SetActive(false);
        }

        /// <summary>Masque le panneau (v21) : à pied, en vol secours ou hors vol, il n'y a pas d'approche à juger.</summary>
        public void Hide()
        {
            if (_root != null && _root.gameObject.activeSelf) _root.gameObject.SetActive(false);
        }

        /// <summary>Met à jour le panneau : `alertsOnly` (immersion) ne montre que le rouge. Textes écrits seulement s'ils changent.</summary>
        public void Set(ApproachReading r, bool alertsOnly)
        {
            if (_root == null) return;
            bool show = r.Level != ApproachLevel.Hidden && (!alertsOnly || r.Level == ApproachLevel.Bad);
            if (_root.gameObject.activeSelf != show) _root.gameObject.SetActive(show);
            if (!show) return;

            Color c = r.Level == ApproachLevel.Good ? UiKit.StatusColor(AccessRules.Status.Good) : r.Level == ApproachLevel.Near ? UiKit.StatusColor(AccessRules.Status.Near)
                    : r.Level == ApproachLevel.Bad ? UiKit.StatusColor(AccessRules.Status.Bad) : Prep;
            // Libellé et forme doublent la couleur (v20) : ● OK, ▲ Attention, ■ Danger.
            string status = StatusSymbol(r.Level) + " " + Loc.Get(StatusKey(r));
            SetIfChanged(_title, ref _lastTitle, Loc.Get("APP_TITLE") + "  ·  " + status);
            _mark.sprite = r.Level == ApproachLevel.Bad ? UiKit.Pixel : UiKit.Circle;
            // v21 : « Descente 3,1 m/s (max 2,5) · dérive 1,4 km/h (max 7,2) ». La dérive suit l'unité du réglage ; son maximum
            // (2 m/s) n'en répète pas le nom.
            SetIfChanged(_values, ref _lastValues, Loc.F("APP_VALUES", Num(r.DescentMs), ChMickair.Game.UI.GameSettings.SpeedText(r.LateralMs, 1),
                                ChMickair.Game.UI.GameSettings.SpeedNumber(2f, 1)));
            string adv = r.Level == ApproachLevel.Prep ? "" : AdviceKey(r.Advice) is string k ? Loc.Get(k) : "";
            SetIfChanged(_advice, ref _lastAdvice, adv);
            if (_lastColor != c)
            {
                _lastColor = c;
                _title.color = c;
                _mark.color = c;
            }
        }

        static string Num(float v) => UiKit.Dec(v, 1);

        static string StatusKey(ApproachReading r)
        {
            switch (r.Level)
            {
                case ApproachLevel.Good: return "APP_GOOD";
                case ApproachLevel.Near: return "APP_NEAR";
                case ApproachLevel.Bad: return r.Issue == ApproachIssue.Closed ? "APP_CLOSED" : "APP_BAD";
                default: return "APP_PREP";
            }
        }

        /// <summary>Forme de l'état (v20) : ● bon, ▲ limite proche, ■ hors limites. Lisible sans la couleur.</summary>
        static string StatusSymbol(ApproachLevel l)
        {
            switch (l)
            {
                case ApproachLevel.Good: return "●";
                case ApproachLevel.Near: return "▲";
                case ApproachLevel.Bad: return "■";
                default: return "";
            }
        }

        static string AdviceKey(ApproachAdvice a)
        {
            switch (a)
            {
                case ApproachAdvice.Release: return "APP_ADV_RELEASE";
                case ApproachAdvice.Flare: return "APP_ADV_FLARE";
                case ApproachAdvice.Wind: return "APP_ADV_WIND";
                case ApproachAdvice.Brake: return "APP_ADV_BRAKE";
                case ApproachAdvice.FullBrake: return "APP_ADV_FULL";
            }
            return null;
        }

        static void SetIfChanged(TMP_Text t, ref string last, string now)
        {
            if (t == null || last == now) return;
            last = now;
            t.text = now;
        }
    }
}
