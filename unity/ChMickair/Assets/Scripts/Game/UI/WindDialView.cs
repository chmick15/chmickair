using System;
using ChMickair.Sim.Hud;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Vent sur la boussole du HUD (v22) : petit disque N-E-S-O et flèche « d'où vient le vent », avec la vitesse dans l'unité
// choisie. Sans anémomètre : direction indicative (flèche pâle) et « vitesse : manche à air ». Visible à pied (avant le
// décollage) et en vol. Interface complète et réduite : disque, vitesse. Immersion : la seule petite flèche.
// Le disque tourne avec le cap en vol (cap en haut), comme la boussole des instruments ; à pied, le nord est en haut.
// Calculs purs dans ChMickair.Sim.Hud.WindDial (testés hors Unity). Tout est centré sur le bloc (ancrage bas gauche).
namespace ChMickair.Game.UI
{
    public sealed class WindDialView
    {
        const float BlockW = 200f, LegendW = 240f, BlockH = 176f, CompactW = 44f, Disk = 96f, RimFull = 40f, RimCompact = 14f;
        static readonly Vector2 Corner = new Vector2(24f, 70f);   // coin bas gauche : libre à pied et en vol (le GPS est à droite)
        static readonly Vector2 Centre = new Vector2(0.5f, 0.5f);
        static readonly Color Gold = UiKit.Gold, Soft = UiKit.Soft, Muted = UiKit.Muted, Cyan = UiKit.Cyan;

        RectTransform _block, _disk, _rose, _arrowRt;
        TextMeshProUGUI _title, _speed, _sub, _arrow;
        bool _built, _compact = true;
        float _lastHeading = float.NaN;

        /// <summary>Construit le bloc (coin bas gauche) sous `parent`, une seule fois.</summary>
        public void Build(Transform parent)
        {
            if (_built) return;
            _built = true;
            _block = UiKit.Obj(parent, "VentBoussole", Vector2.zero, Vector2.zero, Corner, new Vector2(BlockW, BlockH));
            _title = UiKit.Label(_block, "Titre", "", 14f, Gold, TextAlignmentOptions.Center, Centre, Centre, new Vector2(0f, 78f), new Vector2(BlockW, 20f), true);
            _disk = UiKit.Obj(_block, "Disque", Centre, Centre, new Vector2(0f, 22f), new Vector2(Disk, Disk));
            UiKit.Box(_disk, "Anneau", new Color(Cyan.r, Cyan.g, Cyan.b, 0.8f), Centre, Centre, Vector2.zero, new Vector2(Disk, Disk), UiKit.RingOf(0.04f)).raycastTarget = false;
            UiKit.Box(_disk, "Fond", new Color(0.02f, 0.05f, 0.07f, 0.35f), Centre, Centre, Vector2.zero, new Vector2(Disk - 8f, Disk - 8f), UiKit.Circle).raycastTarget = false;
            _rose = UiKit.Obj(_disk, "Rose", Centre, Centre, Vector2.zero, new Vector2(Disk, Disk));
            string[] names = { "N", "E", "S", "O" };
            for (int k = 0; k < 4; k++)
            {
                float a = k * 90f * Mathf.Deg2Rad;
                var t = UiKit.Label(_rose, "Point" + names[k], names[k], 15f, Cyan, TextAlignmentOptions.Center, Centre, Centre,
                                    new Vector2(Mathf.Sin(a) * 30f, Mathf.Cos(a) * 30f), new Vector2(22f, 20f), false);
                t.fontStyle = FontStyles.Bold;
            }
            // Flèche : frère du disque (visible aussi en immersion, où le disque se masque). Pointe vers l'extérieur.
            _arrowRt = UiKit.Obj(_block, "Fleche", Centre, Centre, new Vector2(0f, 22f), new Vector2(30f, 30f));
            _arrow = UiKit.Label(_arrowRt, "Pointe", UiKit.Symbol("▲"), 22f, Gold, TextAlignmentOptions.Center, Centre, Centre,
                                 Vector2.zero, new Vector2(30f, 28f), true);
            // v22 : légendes sur fond sombre translucide (contraste sur le ciel et la prairie).
            // v25 : une ligne chacune, réduites au besoin (150 %) : la légende ne se superpose plus à la précédente.
            _speed = UiKit.Backed(_block, "Vitesse", "", 16f, Soft, TextAlignmentOptions.Center, Centre, Centre, new Vector2(0f, -48f), new Vector2(LegendW, 22f), true);
            _sub = UiKit.Backed(_block, "Precision", "", 13f, Muted, TextAlignmentOptions.Center, Centre, Centre, new Vector2(0f, -72f), new Vector2(LegendW, 20f), true);
            foreach (var t in new[] { _speed, _sub })
            {
                t.textWrappingMode = TextWrappingModes.NoWrap;
                t.overflowMode = TextOverflowModes.Ellipsis;
                UiKit.Shrinkable(t, 0.6f);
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

        /// <summary>Met à jour la boussole. `fromDeg` : cap d'où vient le vent ; `headingDeg` : cap du pilote (0 à pied) ;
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
