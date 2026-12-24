using System.Globalization;
using ChMickair.Game.Missions;
using ChMickair.Game.UI;
using ChMickair.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Guidage vers la prochaine balise, ou le posé cible (jalon 16), en haut de l'écran, sous les messages :
//  - ligne 1 : flèche relative au cap (haut = droit devant), numéro de la balise, distance, dénivelé ;
//  - ligne 2 : altitude à laquelle il faut arriver au point (finesse actuelle), et si c'est atteignable ;
//  - bandeau de validation : « Balise validée ! » pendant 2,5 s (le bip est joué par le contrôleur).
// Même information que le GPS (le repère du GPS suit la balise), en plus lisible de loin.
namespace ChMickair.Game.Competition
{
    public sealed class GateGuide
    {
        static readonly Color Good = new Color(0.6f, 1f, 0.7f, 1f);
        static readonly Color Bad = new Color(1f, 0.6f, 0.5f, 1f);
        static readonly Color Next = new Color(0.35f, 1f, 0.95f, 1f);
        static readonly Color Final = new Color(1f, 0.85f, 0.4f, 1f);
        const float FlashS = 2.5f;

        /// <summary>Données du point visé, lues par le contrôleur à chaque image.</summary>
        public struct Aim
        {
            public bool Active;
            /// <summary>Position (x, z) de la simulation, altitude du sol au point.</summary>
            public float X, Z, GroundM;
            /// <summary>Numéro et total des balises (0 pour un posé) ; vrai pour l'arrivée ou la cible.</summary>
            public int Index, Count;
            public bool IsFinal;
        }

        readonly RectTransform _panel;
        readonly TextMeshProUGUI _line1, _line2, _flash;
        readonly OverlayGraphic _arrow;
        float _flashLeftS;
        /// <summary>Cadence des textes du guidage (v27) : 8 fois par seconde.</summary>
        const float TextRefreshS = 0.125f;
        float _textLeftS;

        public GateGuide(Transform canvas)
        {
            var top = new Vector2(0.5f, 1f);
            // v25 : sous la ligne d'aide (son bas est à -152 px) : le bandeau de balise ne la touche plus.
            _panel = UiKit.Panel(canvas, "Guidage", top, top, new Vector2(0f, -164f), new Vector2(600f, 74f), 0.85f).rectTransform;
            _arrow = NewArrow(_panel);
            _line1 = UiKit.Label(_panel, "Ligne1", "", 19f, Color.white, TextAlignmentOptions.MidlineLeft, UiKit.TopLeft, UiKit.TopLeft,
                                 new Vector2(64f, -10f), new Vector2(520f, 26f), true);
            _line2 = UiKit.Label(_panel, "Ligne2", "", 15f, UiKit.Soft, TextAlignmentOptions.MidlineLeft, UiKit.TopLeft, UiKit.TopLeft,
                                 new Vector2(64f, -40f), new Vector2(520f, 22f), true);
            _flash = UiKit.Label(_panel, "Validation", "", 22f, Good, TextAlignmentOptions.Center, UiKit.TopLeft, UiKit.TopLeft,
                                 new Vector2(0f, 0f), new Vector2(600f, 74f), true);
            _flash.gameObject.SetActive(false);
            _panel.gameObject.SetActive(false);
        }

        static OverlayGraphic NewArrow(Transform parent)
        {
            var go = new GameObject("Fleche", typeof(RectTransform), typeof(CanvasRenderer), typeof(OverlayGraphic));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;
            var g = go.GetComponent<OverlayGraphic>();
            g.raycastTarget = false;
            return g;
        }

        /// <summary>Un bandeau « Balise validée ! » (ou autre) pendant FlashS secondes.</summary>
        public void Flash(string text, Color color)
        {
            UiKit.SetText(_flash, text);
            _flash.color = color;
            _flashLeftS = FlashS;
        }

        public void Hide() => _panel.gameObject.SetActive(false);

        /// <summary>Panneau affiché (null sinon) : l'interface de vol l'empile sous l'aide, au-dessus de l'état de la voile (24/12/2026).</summary>
        public RectTransform ShownPanel => _panel != null && _panel.gameObject.activeInHierarchy ? _panel : null;

        /// <summary>Met à jour (chaque image). (`px`, `pz`) = pilote (repère de la simulation), `headingDeg` = cap (0 = nord,
        /// sens horaire), `glide` = finesse actuelle (NaN si montée), `altM` = altitude du pilote (m), `flying` = en vol.</summary>
        public void Update(Aim aim, float px, float pz, float headingDeg, float glide, float altM, bool flying, float dt, bool show)
        {
            bool on = show && aim.Active;
            _panel.gameObject.SetActive(on || _flashLeftS > 0f);
            if (_flashLeftS > 0f)
            {
                _flashLeftS -= dt;
                _flash.gameObject.SetActive(true);
                if (_flashLeftS <= 0f) _flash.gameObject.SetActive(false);
            }
            _line1.gameObject.SetActive(_flashLeftS <= 0f);   // le bandeau « Balise validée ! » prend la place des deux lignes (il s'écrivait dessus)
            _line2.gameObject.SetActive(_flashLeftS <= 0f);
            if (!on) { _arrow.Begin(); _arrow.End(); _textLeftS = 0f; return; }
            _panel.gameObject.SetActive(true);

            float dx = aim.X - px, dz = aim.Z - pz;
            float horiz = Mathf.Sqrt(dx * dx + dz * dz);
            float bearing = Waypoint.BearingDeg(dx, dz);
            float rel = Waypoint.RelativeDeg(bearing, headingDeg) * Mathf.Deg2Rad;
            float dh = aim.GroundM - altM;
            var c = new Vector2(34f, 27f);
            var d = new Vector2(Mathf.Sin(rel), Mathf.Cos(rel));
            var side = new Vector2(-d.y, d.x);
            _arrow.Begin();
            _arrow.Triangle(c + d * 14f, c - d * 8f + side * 8f, c - d * 8f - side * 8f, aim.IsFinal ? Final : Next);
            _arrow.End();

            // v27 : les textes ne sont recomposés que 8 fois par seconde (la flèche reste à chaque image) ; le premier
            // passage après l'affichage les écrit tout de suite.
            _textLeftS -= dt;
            if (_textLeftS > 0f) return;
            _textLeftS = TextRefreshS;
            WriteText(aim, horiz, dh, altM, glide, flying);
        }

        /// <summary>Textes des deux lignes : nom de la balise, distance, dénivelé, altitude requise (finesse), atteignable ou non.</summary>
        void WriteText(Aim aim, float horiz, float dh, float altM, float glide, bool flying)
        {
            string name = aim.IsFinal && aim.Count == 0 ? Loc.Get("CP_GATE_TARGET")
                        : aim.IsFinal ? Loc.Get("CP_GATE_FINISH")
                        : MissionText.F("CP_GATE_NEXT", aim.Index, aim.Count);
            string dist = UiKit.Km(horiz);
            string up = (dh >= 0f ? Loc.Get("ELEV_UP") : Loc.Get("ELEV_DOWN")) + " " + Mathf.Round(Mathf.Abs(dh)).ToString("0", CultureInfo.InvariantCulture) + " m";
            UiKit.SetText(_line1, name + "  ·  " + dist + "  ·  " + up);
            _line1.color = aim.IsFinal ? Final : Color.white;

            // Altitude requise : hauteur du point plus distance / finesse (finesse 8 si elle n'est pas connue, montée sinon).
            float g = float.IsNaN(glide) || float.IsInfinity(glide) ? 8f : glide;
            float needM = aim.GroundM + horiz / Mathf.Max(g, 0.5f);
            if (!flying)
            {
                UiKit.SetText(_line2, Loc.F("CP_GUIDE_NEED", Mathf.RoundToInt(needM), Mathf.RoundToInt(altM)));
                _line2.color = UiKit.Soft;
                return;
            }
            bool ok = altM >= needM;
            UiKit.SetText(_line2, Loc.F("CP_GUIDE_NEED", Mathf.RoundToInt(needM), Mathf.RoundToInt(altM)) + "   " +
                                  Loc.Get(ok ? "CP_GUIDE_OK" : "CP_GUIDE_LOW"));
            _line2.color = ok ? Good : Bad;
        }
    }
}
