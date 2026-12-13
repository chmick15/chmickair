using TMPro;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

// Champ de saisie du kit (v33-2) : comme TMP_InputField, mais la validation (A sur le champ) et la navigation (croix,
// stick) ne le ferment pas ni ne le quittent pendant que le clavier à l'écran (VirtualKeyboard) le tient. Un clic sur une
// touche du clavier ne termine pas la saisie non plus. Hors de ces cas, le comportement est celui de TMP.
namespace ChMickair.Game.UI
{
    public class KitInputField : TMP_InputField
    {
        public override void OnSubmit(BaseEventData eventData)
        {
            if (VirtualKeyboard.SwallowsSubmit(this))
            {
                eventData?.Use();
                return;
            }
            base.OnSubmit(eventData);
        }

        /// <summary>v33-3 : B (manette) est l'action « Annuler » du module d'interface : TMP_InputField quittait alors la
        /// saisie (et rétablissait le texte) avant que le clavier à l'écran ne lise B = Effacer ; le B suivant fermait le
        /// menu. Pendant le clavier à l'écran, B appartient au clavier. Échap (clavier réel) garde l'effet de TMP.</summary>
        public override void OnCancel(BaseEventData eventData)
        {
            var kb = Keyboard.current;
            bool escape = kb != null && kb.escapeKey.wasPressedThisFrame;
            if (VirtualKeyboard.Owns(this) && !escape)
            {
                eventData?.Use();
                return;
            }
            base.OnCancel(eventData);
        }

        public override void OnMove(AxisEventData eventData)
        {
            if (VirtualKeyboard.Owns(this))
            {
                eventData?.Use();
                return;
            }
            base.OnMove(eventData);
        }

        public override void OnDeselect(BaseEventData eventData)
        {
            // Clic sur le panneau du clavier : le système retire la sélection (le panneau n'est pas un champ) ; la saisie reste.
            if (VirtualKeyboard.Owns(this) && VirtualKeyboard.PointerOverPanel()) return;
            base.OnDeselect(eventData);
        }
    }
}
