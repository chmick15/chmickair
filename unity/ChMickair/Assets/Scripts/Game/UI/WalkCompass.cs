using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Boussole à pied (v26) : le cap du randonneur, comme la boussole des instruments en vol (disque N-E-S-O qui tourne, repère
// fixe en haut, « CAP 045° »). Visible à pied quand le GPS de poignet est emporté (« position et cap »). Bas à gauche, à côté
// de la boussole du vent (VentBoussole, à 24 px du bord) : entre le vent et l'invite du centre, sans recouvrir l'aide.
namespace ChMickair.Game.UI
{
    public sealed class WalkCompass
    {
        const float BlockW = 160f, BlockH = 150f, Disk = 96f;
        static readonly Vector2 Corner = new Vector2(240f, 70f);
        static readonly Vector2 Centre = new Vector2(0.5f, 0.5f);

        RectTransform _block, _rose;
        TextMeshProUGUI _heading;
        bool _built;
        string _lastHeading = "";

        /// <summary>Cadre de la boussole (contrôle des chevauchements, PlayHud).</summary>
        public RectTransform Block => _block;

        public void Build(Transform parent)
        {
            if (_built) return;
            _built = true;
            _block = UiKit.Obj(parent, "Cap", Vector2.zero, Vector2.zero, Corner, new Vector2(BlockW, BlockH));
            _heading = UiKit.Backed(_block, "CapTexte", "", 15f, UiKit.Soft, TextAlignmentOptions.Center, Centre, Centre, new Vector2(0f, 62f), new Vector2(BlockW - 8f, 22f), true);
            _heading.textWrappingMode = TextWrappingModes.NoWrap;
            var disk = UiKit.Obj(_block, "Disque", Centre, Centre, new Vector2(0f, -10f), new Vector2(Disk, Disk));
            UiKit.Box(disk, "Anneau", new Color(UiKit.Cyan.r, UiKit.Cyan.g, UiKit.Cyan.b, 0.8f), Centre, Centre, Vector2.zero, new Vector2(Disk, Disk), UiKit.RingOf(0.04f)).raycastTarget = false;
            UiKit.Box(disk, "Fond", new Color(0.02f, 0.05f, 0.07f, 0.35f), Centre, Centre, Vector2.zero, new Vector2(Disk - 8f, Disk - 8f), UiKit.Circle).raycastTarget = false;
            _rose = UiKit.Obj(disk, "Rose", Centre, Centre, Vector2.zero, new Vector2(Disk, Disk));
            string[] names = { "N", "E", "S", "O" };
            for (int k = 0; k < 4; k++)
            {
                float a = k * 90f * Mathf.Deg2Rad;
                var t = UiKit.Label(_rose, "Point" + names[k], names[k], 15f, UiKit.Cyan, TextAlignmentOptions.Center, Centre, Centre,
                                    new Vector2(Mathf.Sin(a) * 30f, Mathf.Cos(a) * 30f), new Vector2(22f, 20f), false);
                t.fontStyle = FontStyles.Bold;
            }
            // Repère fixe du randonneur : triangle en haut du disque (le cap est en haut).
            UiKit.Label(_block, "Repere", UiKit.Symbol("▲"), 16f, UiKit.Gold, TextAlignmentOptions.Center, Centre, Centre,
                        new Vector2(0f, 44f), new Vector2(24f, 20f), true).raycastTarget = false;
            _block.gameObject.SetActive(false);
        }

        /// <summary>Affiche la boussole (`on`) au cap `headingDeg` (0 à 360, 0 = nord). Le disque tourne, le nord se lit.</summary>
        public void Set(bool on, float headingDeg)
        {
            if (_block == null) return;
            if (_block.gameObject.activeSelf != on) _block.gameObject.SetActive(on);
            if (!on) return;
            _rose.localRotation = Quaternion.Euler(0f, 0f, headingDeg);
            string text = Loc.Get("FH_HEADING").ToUpperInvariant() + " " + Mathf.RoundToInt(headingDeg % 360f).ToString("000") + "°";
            if (text != _lastHeading)
            {
                _lastHeading = text;
                UiKit.SetText(_heading, text);
            }
        }
    }
}
