using System.Collections.Generic;
using ChMickair.Game.UI;
using UnityEngine;
using UnityEngine.InputSystem;

// Sonde de l'essai en jeu simulé (v33, lot V33-COMMANDES-3) : relève, à chaque image de la lecture et avant tout autre
// script, ce que voit la manette (B, A, Start…) et l'état du clavier à l'écran. Sert à distinguer un défaut du jeu d'un
// artefact du harnais (appui et relâché traités dans la même mise à jour, image sautée…).
namespace ChMickair.EditorTools
{
    // Branchée sur InputSystem.onAfterUpdate (un script d'éditeur ne peut pas être un composant de la scène).
    public static class V33InputProbe
    {
        public static readonly List<string> Lines = new List<string>();
        public static bool Recording;
        /// <summary>Nombre d'images de la lecture vues par la sonde (Update).</summary>
        public static int Frames;

        static bool _hooked;
        public static System.Func<string> Extra;

        public static void Hook()
        {
            if (_hooked) return;
            _hooked = true;
            InputSystem.onAfterUpdate += Update;
        }

        public static void Unhook()
        {
            if (!_hooked) return;
            _hooked = false;
            InputSystem.onAfterUpdate -= Update;
        }

        static void Update()
        {
            Frames++;
            if (!Recording) return;
            var pad = Gamepad.current;
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            string s = $"maj {UnityEngine.InputSystem.LowLevel.InputState.currentUpdateType} image {Time.frameCount}";
            if (pad != null)
                s += $" A={B(pad.buttonSouth)} B={B(pad.buttonEast)} X={B(pad.buttonWest)} Start={B(pad.startButton)} croix={pad.dpad.ReadValue()}";
            if (kb != null) s += $" clavier.any={(kb.anyKey.wasPressedThisFrame ? "↓" : kb.anyKey.isPressed ? "=" : ".")} alt={kb.leftAltKey.isPressed} ctrl={kb.leftCtrlKey.isPressed}";
            if (mouse != null) s += $" molette={mouse.scroll.ReadValue().y:F2} clic={B(mouse.leftButton)}";
            s += $" VK={VirtualKeyboard.Open} champ={UiKit.FocusedField()?.name ?? "-"}" + (Extra != null ? " " + Extra() : "");
            Lines.Add(s);
        }

        static string B(UnityEngine.InputSystem.Controls.ButtonControl b)
            => b.wasPressedThisFrame ? "↓" : b.wasReleasedThisFrame ? "↑" : b.isPressed ? "=" : ".";
    }
}
