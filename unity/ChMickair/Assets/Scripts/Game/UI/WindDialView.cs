using System;
using ChMickair.Sim.Hud;
using TMPro;
using ChMickair.Game.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

// Vent sur l'instrument de cap (lot 2, UI-2) : un cadran N-E-S-O, une flèche « d'où vient le vent », la vitesse et,
// à pied, la ligne « CAP 045° » (WalkCompass, fusionnée dans ce même cadran). Même style que le cadran de vol (lot 1) :
// panneau sombre du kit, couleurs et tailles de UiTheme. En vol, le cadran tourne avec le cap ; à pied, le nord est en haut.
// Interface immersion : seule la petite flèche reste. Calculs purs dans ChMickair.Sim.Hud.WindDial (testés hors Unity).
namespace ChMickair.Game.UI
{
    public sealed class WindDialView
    {
        const float BlockW = 200f, LegendW = 240f, BlockH = 176f, CompactW = 44f, Disk = 96f, RimFull = 40f, RimCompact = 14f;
        static readonly Vector2 Corner = new Vector2(24f, 70f);   // coin bas gauche : libre à pied et en vol (le GPS est à droite)
        static readonly Vector2 Centre = new Vector2(0.5f, 0.5f);
        static readonly Color Gold = UiTheme.Accent, Soft = UiTheme.TextSecondary, Muted = UiTheme.TextMuted, Cyan = UiTheme.ToneObjective;

        RectTransform _block, _disk, _rose, _arrowRt;
        TextMeshProUGUI _title, _speed, _sub, _arrow;
        bool _built, _compact = true;
        float _lastHeading = float.NaN;

        /// <summary>Construit le bloc (coin bas gauche) sous `parent`, une seule fois. Le nom « VentBoussole » est repris
        /// par WalkCompass (ligne du cap à pied).</summary>
        public void Build(Transform parent)
        {
            if (_built) return;
            _built = true;
            _block = UiKit.Obj(parent, "VentBoussole", Vector2.zero, Vector2.zero, Corner, new Vector2(BlockW, BlockH));
            _title = Widgets.Text(_block, "Titre", "", TextSize.Caption, Centre, Centre, new Vector2(-18f, 78f), new Vector2(96f, 20f),
                                  TextAlignmentOptions.Center, Gold);
            _disk = UiKit.Obj(_block, "Disque", Centre, Centre, new Vector2(0f, 22f), new Vector2(Disk, Disk));
            UiKit.Box(_disk, "Anneau", new Color(Cyan.r, Cyan.g, Cyan.b, 0.8f), Centre, Centre, Vector2.zero, new Vector2(Disk, Disk), UiKit.Circle).raycastTarget = false;   // disque plein, le fond sombre le creuse en anneau
            UiKit.Box(_disk, "Fond", UiTheme.Panel, Centre, Centre, Vector2.zero, new Vector2(Disk - 8f, Disk - 8f), UiKit.Circle).raycastTarget = false;
            _rose = UiKit.Obj(_disk, "Rose", Centre, Centre, Vector2.zero, new Vector2(Disk, Disk));
            string[] names = { "N", "E", "S", "O" };
            for (int k = 0; k < 4; k++)
            {
                float a = k * 90f * Mathf.Deg2Rad;
                var t = Widgets.Text(_rose, "Point" + names[k], names[k], TextSize.Caption, Centre, Centre,
                                     new Vector2(Mathf.Sin(a) * 30f, Mathf.Cos(a) * 30f), new Vector2(22f, 20f), TextAlignmentOptions.Center, Cyan);
                t.fontStyle = FontStyles.Bold;
            }
            // Flèche : frère du disque (visible aussi en immersion, où le disque se masque). Pointe vers l'extérieur.
            _arrowRt = UiKit.Obj(_block, "Fleche", Centre, Centre, new Vector2(0f, 22f), new Vector2(30f, 30f));
            _arrow = UiKit.Label(_arrowRt, "Pointe", UiKit.Symbol("▲"), UiTheme.Size(TextSize.Body), Gold, TextAlignmentOptions.Center, Centre, Centre,
                                 Vector2.zero, new Vector2(30f, 28f), true);
            // Légendes sur fond sombre translucide : vitesse (corps) et précision (légende), une ligne chacune, réduites au besoin.
            _speed = UiKit.Backed(_block, "Vitesse", "", UiTheme.Size(TextSize.Body), Soft, TextAlignmentOptions.Center, Centre, Centre,
                                  new Vector2(0f, -48f), new Vector2(LegendW, 24f), true);
            _sub = UiKit.Backed(_block, "Precision", "", UiTheme.Size(TextSize.Caption), Muted, TextAlignmentOptions.Center, Centre, Centre,
                                new Vector2(0f, -73f), new Vector2(LegendW, 20f), true);
            foreach (var t in new[] { _speed, _sub })
            {
                t.textWrappingMode = TextWrappingModes.NoWrap;
                t.overflowMode = TextOverflowModes.Ellipsis;
                UiKit.Shrinkable(t, 0.7f);
            }
            _block.gameObject.SetActive(false);
        }

        /// <summary>Cadre du bloc (v25) : le PlayHud le compte dans le contrôle des chevauchements.</summary>
        public RectTransform Block => _block;

        /// <summary>Bord bas du bloc (v25) : monte si l'aide du bas passe sur deux lignes (zones réservées, HudLayout).</summary>
        public void SetBottom(float y)
        {
            if (_block != null) _block.anchoredPosition = new Vector2(Corner.x, y);
        }

        /// <summary>Met à jour l'instrument. `fromDeg` : cap d'où vient le vent ; `headingDeg` : cap du pilote (0 à pied) ;
        /// `speedText` : vitesse déjà écrite dans l'unité choisie ; `indicative` : sans anémomètre (direction seulement) ;
        /// `compact` : interface immersion, seule la petite flèche reste. `title` : « VENT ».</summary>
        public void Set(bool visible, bool compact, float fromDeg, float headingDeg, string speedText, bool indicative, string title)
        {
            if (_block == null) return;
            if (_block.gameObject.activeSelf != visible) _block.gameObject.SetActive(visible);
            if (!visible) return;
            if (compact != _compact)
            {
                _compact = compact;
                _block.sizeDelta = compact ? new Vector2(CompactW, CompactW) : new Vector2(BlockW, BlockH);
                _title.gameObject.SetActive(!compact);
                _speed.gameObject.SetActive(!compact);
                _sub.gameObject.SetActive(!compact);
                _disk.gameObject.SetActive(!compact);
                _lastHeading = float.NaN;
            }
            // Rose : le cap en haut en vol (comme la boussole des instruments), le nord en haut à pied.
            if (!compact && (float.IsNaN(_lastHeading) || Math.Abs(_lastHeading - headingDeg) > 0.25f))
            {
                _lastHeading = headingDeg;
                _rose.localRotation = Quaternion.Euler(0f, 0f, headingDeg);
            }
            // La flèche : sur le bord du disque, ou près du centre en immersion ; pointe dans la direction d'où vient le vent.
            float screen = WindDial.ScreenAngleDeg(fromDeg, headingDeg) * Mathf.Deg2Rad;
            float rim = compact ? RimCompact : RimFull;
            Vector2 centre = compact ? Vector2.zero : new Vector2(0f, 22f);
            _arrowRt.anchoredPosition = centre + new Vector2(Mathf.Sin(screen) * rim, Mathf.Cos(screen) * rim);
            _arrowRt.localRotation = Quaternion.Euler(0f, 0f, -WindDial.ScreenAngleDeg(fromDeg, headingDeg));
            _arrow.color = indicative ? new Color(Gold.r, Gold.g, Gold.b, 0.5f) : Gold;
            if (compact) return;
            UiKit.SetText(_title, title);
            UiKit.SetText(_speed, indicative ? Loc.Get("WIND_DIAL_SOCK") : speedText);
            UiKit.SetText(_sub, indicative ? Loc.Get("WIND_DIAL_INDICATIVE") : "");
        }
    }
}
