using TMPro;
using ChMickair.Game.UI.Kit;
using UnityEngine;

// Cap à pied (lot 2, UI-2) : la boussole à pied n'est plus un instrument à part. Son cap (« CAP 045° ») est une ligne du
// cadran de vent (VentBoussole, WindDialView) : le cadran à pied a le nord en haut, le vent et le cap se lisent ensemble.
// Ce fichier garde le point d'entrée que PlayHud appelle (Build, Block, Set) ; Block est nul car rien n'est enregistré à part.
namespace ChMickair.Game.UI
{
    public sealed class WalkCompass
    {
        TextMeshProUGUI _cap;
        bool _built;
        string _last = "";

        /// <summary>Nul : la ligne du cap fait partie du cadran de vent (VentBoussole), déjà compté par lui.</summary>
        public RectTransform Block => null;

        public void Build(Transform parent)
        {
            if (_built) return;
            _built = true;
            // WindDialView.Build est appelé juste avant : son cadran existe sous le même parent.
            var block = parent.Find("VentBoussole") as RectTransform;
            if (block == null) return;
            _cap = Widgets.Text(block, "Cap", "", TextSize.Caption, new Vector2(0.5f, 0.5f), new Vector2(1f, 0.5f), new Vector2(92f, 78f),
                                new Vector2(100f, 20f), TextAlignmentOptions.Right, UiTheme.TextSecondary);
            _cap.gameObject.SetActive(false);
        }

        /// <summary>Affiche le cap (`on`) au cap `headingDeg` (0 à 360, 0 = nord), sur la ligne du cadran de vent.</summary>
        public void Set(bool on, float headingDeg)
        {
            if (_cap == null) return;
            if (_cap.gameObject.activeSelf != on) _cap.gameObject.SetActive(on);
            if (!on) return;
            string text = Loc.Get("FH_HEADING").ToUpperInvariant() + " " + Mathf.RoundToInt(headingDeg % 360f).ToString("000") + "°";
            if (text != _last)
            {
                _last = text;
                UiKit.SetText(_cap, text);
            }
        }
    }
}
