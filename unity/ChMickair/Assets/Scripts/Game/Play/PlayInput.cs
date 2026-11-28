using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

// Entrées d'une image, lues une fois par image (Input System). Séparé du jeu pour que les
// captures automatiques (éditeur) puissent fournir des entrées scriptées.
//   Clavier (libellés AZERTY ; codes Unity entre parenthèses) : ZQSD/flèches (marche), Maj (course),
//   souris (regard, sans cliquer : le curseur est verrouillé en jeu), E (décoller, parler), V (vue : 1re personne,
//   poursuite, 3e personne), Espace (plier la voile ; I plie aussi, et ouvre le sac), Entrée (arriver tout de suite pendant
//   un trajet), Échap (menu, libère le curseur).
//   v22 : K (ou Select + B, manette) monte ou descend du vélo, une fois débloqué (easter egg « bicicleta » : taper la suite
//   de lettres à pied) ; J affiche ou masque la mini-carte à pied, PageUp / PageDown la zooment (PlayHud).
//   Décollage (au sol, voile en cours de gonflage ou au-dessus de la tête) :
//     Z / Haut (W) : courir ET tirer les A : la voile monte pendant la course ;
//     S / Bas (S) : freins symétriques (temporiser, ou freiner pour faire voler la voile au décollage) ;
//     Q / D (A / D) : frein gauche / droit (corriger une voile partie de côté) ;
//     la sellette (touches physiques Q / E, codes qKey / eKey) : déplacer le poids, tourner les épaules.
//   Pilotage en vol : Q / D (A / D) ou flèches (freins, progressifs), S ou Bas (les deux), Z ou Haut
//   (accélérateur), sellette (qKey / eKey), B (oreilles), X / C (fermetures).
//   v25.5 : L recommence la leçon en cours, à son point de départ (manette : clic du stick gauche, LS) ; R reste la vitesse du
//   trajet et le secours (R tenu 1 s en vol).
//   Freins au clavier : une touche seule monte jusqu'à 60 % (virage stabilisé) ; Maj (leftShift /
//   rightShift) tenue en plus donne 100 % (BrakeFullKey, chapitre 15.12 du dossier).
//   Atterrissage : pieds posés en vol, Z / Haut = course (pas d'accélérateur).
//   Au sol, après un posé raté ou un crash : Tab (ou Y) ouvre le menu « Au sol » (remettre la voile, se relever,
//   ranger, repartir) ; flèches ou stick pour choisir, Entrée ou A pour valider, Échap ou B pour fermer.
//   Manette (v21, libellés de ControlLabels) : stick gauche (marche ; au sol, ↑ = courir et gonfler ; en vol, ←/→ = sellette),
//   A (course à pied ; valider dans les menus ; Select + A maintenu 1 s = secours), X (décoller, interagir ; maintenu = plier),
//   gâchettes (freins), RB (accélérateur), LB (oreilles), Start (menu), Y (menu « Au sol » ; maintenu 1 s = arriver tout de suite
//   pendant un trajet), B (fermer, ou revenir d'une fenêtre), stick droit cliquable (vue).
//   Raccourcis manette (v18) : Select seul = carte (M) ; Select + croix ← / → / ↓ / ↑ = GPS (N), bulletin (T), sac (I),
//   interface (H) ; Select + Y = avance rapide compétition jusqu'à la fin (F) ; Select + X = jusqu'à l'approche (G) ;
//   Select + LB / RB = fermetures (X / C). Tenir Select rend muettes les actions voisines (oreilles, accélérateur,
//   décoller, menu Au sol, annuler) : les combinaisons ne tirent pas sur les commandes de vol.
namespace ChMickair.Game.Play
{
    public struct PlayInput
    {
        public Vector2 Move;          // x = droite, y = avant (−1..1), relatif à la caméra
        public bool Run;
        public bool Look;             // bouton droit enfoncé : glisser = orbiter / regarder
        public Vector2 MouseDelta;    // pixels
        public float Scroll;          // molette
        public bool ViewPressed, InteractPressed, PackPressed, PackHeld, MenuPressed, CollapseLeft, CollapseRight;
        public bool RecentrePressed;   // v26 : F (manette : Select + stick droit) recentre la caméra de poursuite
        /// <summary>Hike &amp; Fly : I (sac), R (vitesse du trajet), Entrée (arriver tout de suite).</summary>
        public bool InventoryPressed, TravelPressed, SkipPressed;
        /// <summary>Arriver tout de suite, maintenu (v20) : Y tenu pendant un trajet (manette). Entrée reste SkipPressed.</summary>
        public bool SkipHeld;
        /// <summary>R (clavier) ou Select + A (manette) tenu : « Lancer le secours » en vol, maintenu 1 s (v19).</summary>
        public bool TravelHeld;
        /// <summary>Raccourcis manette (v18, voir l'en-tête) : carte (Select seul), GPS, bulletin, interface, avance rapide
        /// jusqu'à la fin (F) et jusqu'à l'approche (G). Le clavier garde ses touches (M, N, T, H, F, G) dans PlayHud et
        /// CompetitionController.</summary>
        public bool MapPressed, GpsPressed, BulletinPressed, HudPressed, FastEndPressed, FastApproachPressed;
        /// <summary>Menu « Au sol » (v14) : Tab / Y l'ouvre ; flèches Haut / Bas (ou croix), Entrée / A valident, Échap / B ferment.</summary>
        public bool GroundMenuPressed, MenuUpPressed, MenuDownPressed, MenuAcceptPressed, MenuCancelPressed;
        public FlightInput Flight;
        /// <summary>Vélo (v22) : K (clavier) ou Select + B (manette) monte ou descend du vélo, débloqué seulement.</summary>
        public bool BikePressed;
        /// <summary>Leçon (v25.5) : L (clavier) ou clic du stick gauche (manette) recommence la leçon en cours, à son point de départ.</summary>
        public bool RestartLessonPressed;
        /// <summary>Lettres tapées pendant l'image, en minuscules (easter egg « bicicleta », v22). Une espace compte comme
        /// un caractère qui n'est pas une lettre (« ! ») : elle coupe la suite. Vide le plus souvent.</summary>
        public string TypedLetters;
    }

    public static class PlayInputReader
    {
        /// <summary>Vrai si Select a servi de touche de combinaison pendant son appui (sinon, un appui seul ouvre la carte).</summary>
        static bool _selectCombo;

        /// <summary>Touches de lettres (A à Z) pour la détection de la suite « bicicleta » (v22).</summary>
        static readonly Key[] LetterKeys = BuildLetterKeys();

        static Key[] BuildLetterKeys()
        {
            var keys = new Key[26];
            for (int i = 0; i < 26; i++) keys[i] = (Key)System.Enum.Parse(typeof(Key), ((char)('A' + i)).ToString());
            return keys;
        }

        public static PlayInput Read()
        {
            var p = new PlayInput();
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var pad = Gamepad.current;
            // Dernier périphérique utilisé : les aides affichent des libellés manette tant que la manette sert (v18).
            if (pad != null && PadTouched(pad)) Loc.SetPadMode(true);
            else if (kb != null && kb.anyKey.wasPressedThisFrame) Loc.SetPadMode(false);
            // v25.3 : pendant la saisie d'un texte (code secret, nom du pilote), le clavier ne commande plus le jeu :
            // seule Échap passe (elle ferme le menu). Lettres, flèches, Espace et Entrée restent au champ.
            bool typing = UiKit.TextEntry;
            if (kb != null && typing)
            {
                p.MenuPressed = kb.escapeKey.wasPressedThisFrame;
                p.MenuCancelPressed = p.MenuPressed;
            }
            else if (kb != null)
            {
                bool left = kb.aKey.isPressed || kb.leftArrowKey.isPressed;
                bool right = kb.dKey.isPressed || kb.rightArrowKey.isPressed;
                bool back = kb.sKey.isPressed || kb.downArrowKey.isPressed;
                bool fwd = kb.wKey.isPressed || kb.upArrowKey.isPressed;
                if (fwd) p.Move.y += 1f;
                if (back) p.Move.y -= 1f;
                if (right) p.Move.x += 1f;
                if (left) p.Move.x -= 1f;
                p.Run = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                p.ViewPressed = kb.vKey.wasPressedThisFrame;
                p.RecentrePressed = kb.fKey.wasPressedThisFrame;
                p.InteractPressed = kb.eKey.wasPressedThisFrame;
                p.PackPressed = kb.spaceKey.wasPressedThisFrame || kb.iKey.wasPressedThisFrame;
                p.PackHeld = kb.spaceKey.isPressed || kb.iKey.isPressed;
                p.MenuPressed = kb.escapeKey.wasPressedThisFrame;
                p.CollapseLeft = kb.xKey.wasPressedThisFrame;
                p.CollapseRight = kb.cKey.wasPressedThisFrame;
                p.InventoryPressed = kb.iKey.wasPressedThisFrame;
                p.TravelPressed = kb.rKey.wasPressedThisFrame;
                p.TravelHeld = kb.rKey.isPressed;
                p.SkipPressed = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
                p.GroundMenuPressed = kb.tabKey.wasPressedThisFrame;
                p.MenuUpPressed = kb.upArrowKey.wasPressedThisFrame;
                p.MenuDownPressed = kb.downArrowKey.wasPressedThisFrame;
                p.MenuAcceptPressed = p.SkipPressed;
                p.MenuCancelPressed = p.MenuPressed;
                p.Flight.BrakeLeftKey = left;
                p.Flight.BrakeRightKey = right;
                p.Flight.BrakesBothKey = back;
                p.Flight.BrakeFullKey = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                p.Flight.SpeedbarKey = fwd;
                p.Flight.BigEarsKey = kb.bKey.isPressed;
                p.Flight.ShiftLeft = kb.qKey.isPressed ? 1f : 0f;
                p.Flight.ShiftRight = kb.eKey.isPressed ? 1f : 0f;
                p.Flight.MoveForward = fwd ? 1f : 0f;
                p.BikePressed = kb.kKey.wasPressedThisFrame;
                p.RestartLessonPressed = kb.lKey.wasPressedThisFrame;
                var letters = new System.Text.StringBuilder();
                foreach (var key in LetterKeys)
                    if (kb[key].wasPressedThisFrame) letters.Append(char.ToLowerInvariant((char)('a' + (int)key - (int)Key.A)));
                if (kb.spaceKey.wasPressedThisFrame) letters.Append('!');
                p.TypedLetters = letters.ToString();
            }
            if (mouse != null)
            {
                // Regard sans clic : curseur verrouillé (en jeu, sans menu) ; le bouton droit reste un repli.
                p.Look = mouse.rightButton.isPressed || Cursor.lockState == CursorLockMode.Locked;
                p.MouseDelta = mouse.delta.ReadValue();
                p.Scroll = mouse.scroll.ReadValue().y;
            }
            if (pad != null)
            {
                // Select tenu : c'est une touche de combinaison (v18). Les actions voisines se taisent pendant qu'il est tenu.
                bool sel = pad.selectButton.isPressed;
                var s = pad.leftStick.ReadValue();
                p.Move += s;
                p.Move = Vector2.ClampMagnitude(p.Move, 1f);
                p.Run |= pad.buttonSouth.isPressed;
                if (!sel && pad.buttonWest.wasPressedThisFrame) p.InteractPressed = true;
                p.TravelHeld |= sel && pad.buttonSouth.isPressed;
                if (!sel && pad.rightStickButton.wasPressedThisFrame) p.ViewPressed = true;
                if (pad.startButton.wasPressedThisFrame) p.MenuPressed = true;
                if (!sel && pad.buttonNorth.wasPressedThisFrame) p.GroundMenuPressed = true;
                if (!sel && pad.dpad.up.wasPressedThisFrame) p.MenuUpPressed = true;
                if (!sel && pad.dpad.down.wasPressedThisFrame) p.MenuDownPressed = true;
                if (!sel && pad.buttonSouth.wasPressedThisFrame) p.MenuAcceptPressed = true;
                // v20 : A ne sert qu'à courir et valider. « Arriver tout de suite » = Y maintenu 1 s pendant un trajet
                // (HoldKey dans HikeFlyGame). X maintenu = Espace (plier vite).
                if (!sel && pad.buttonNorth.isPressed) p.SkipHeld = true;
                if (!sel && pad.buttonWest.isPressed) p.PackHeld = true;
                if (!sel && pad.buttonEast.wasPressedThisFrame) p.MenuCancelPressed = true;
                if (!sel && pad.leftStickButton.wasPressedThisFrame) p.RestartLessonPressed = true;   // v25.5 : recommencer la leçon (LS)
                ReadPadCombos(pad, ref p);
                var r = pad.rightStick.ReadValue();
                // Stick droit : regard à vitesse constante (≈ 720 px/s), indépendant des images par seconde (v20).
                p.MouseDelta += r * (720f * Mathf.Min(Time.deltaTime, 0.1f));
                if (r.sqrMagnitude > 0.01f) p.Look = true;
                p.Flight.BrakeLeftAxis = pad.leftTrigger.ReadValue();
                p.Flight.BrakeRightAxis = pad.rightTrigger.ReadValue();
                p.Flight.SpeedbarKey |= !sel && pad.rightShoulder.isPressed;
                p.Flight.BigEarsKey |= !sel && pad.leftShoulder.isPressed;
                p.Flight.ShiftLeft = Mathf.Max(p.Flight.ShiftLeft, Mathf.Max(0f, -s.x));
                p.Flight.ShiftRight = Mathf.Max(p.Flight.ShiftRight, Mathf.Max(0f, s.x));
                p.Flight.MoveForward = Mathf.Max(p.Flight.MoveForward, Mathf.Max(0f, s.y));
            }
            return p;
        }

        /// <summary>Combinaisons avec Select (v18) : Select seul, relâché sans autre touche, ouvre la carte ; Select + croix,
        /// Y, X, LB ou RB donnent les autres raccourcis (la combinaison annule la carte de cet appui).</summary>
        static void ReadPadCombos(Gamepad pad, ref PlayInput p)
        {
            if (pad.selectButton.wasPressedThisFrame) _selectCombo = false;
            if (pad.selectButton.isPressed)
            {
                bool any = false;
                if (pad.dpad.left.wasPressedThisFrame) { p.GpsPressed = true; any = true; }
                if (pad.dpad.right.wasPressedThisFrame) { p.BulletinPressed = true; any = true; }
                if (pad.dpad.down.wasPressedThisFrame) { p.InventoryPressed = true; any = true; }
                if (pad.dpad.up.wasPressedThisFrame) { p.HudPressed = true; any = true; }
                if (pad.buttonNorth.wasPressedThisFrame) { p.FastEndPressed = true; any = true; }
                if (pad.buttonWest.wasPressedThisFrame) { p.FastApproachPressed = true; any = true; }
                if (pad.buttonEast.wasPressedThisFrame) { p.BikePressed = true; any = true; }   // Select + B : vélo (v22)
                if (pad.rightStickButton.wasPressedThisFrame) { p.RecentrePressed = true; any = true; }   // v26 : Select + stick droit recentre
                if (pad.leftShoulder.wasPressedThisFrame) { p.CollapseLeft = true; any = true; }
                if (pad.rightShoulder.wasPressedThisFrame) { p.CollapseRight = true; any = true; }
                if (pad.buttonSouth.wasPressedThisFrame) { p.TravelPressed = true; any = true; }
                if (any) _selectCombo = true;
            }
            if (pad.selectButton.wasReleasedThisFrame && !_selectCombo) p.MapPressed = true;
        }

        /// <summary>Vrai si la manette a fait une action cette image (bouton, croix, stick, gâchette) : dernier périphérique.</summary>
        static bool PadTouched(Gamepad pad)
        {
            if (pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame
                || pad.buttonNorth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame || pad.selectButton.wasPressedThisFrame
                || pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame
                || pad.leftStickButton.wasPressedThisFrame || pad.rightStickButton.wasPressedThisFrame) return true;
            if (pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame || pad.dpad.left.wasPressedThisFrame
                || pad.dpad.right.wasPressedThisFrame) return true;
            return pad.leftStick.ReadValue().sqrMagnitude > 0.25f || pad.rightStick.ReadValue().sqrMagnitude > 0.25f;
        }
    }
}

namespace ChMickair.Game.Play
{
    /// <summary>Commande maintenue 1 s (v20) : « Lancer le secours » (R, ou Select + A) et « arriver tout de suite » pendant
    /// un trajet (Entrée, ou Y maintenu). Le déclenchement se fait une fois, puis il faut relâcher pour réarmer.
    /// Pure (sans Unity) : Update renvoie vrai à l'instant du déclenchement.</summary>
    public sealed class HoldKey
    {
        public const float HoldS = 1f;
        float _held;
        bool _fired;

        /// <summary>Part de la maintenue (0..1), pour l'indication à l'écran.</summary>
        public float Progress => HoldS > 0f ? UnityEngine.Mathf.Clamp01(_held / HoldS) : 1f;

        /// <summary>Un pas : held = la touche est tenue. Vrai une seule fois, quand elle a été tenue HoldS.</summary>
        public bool Update(float dt, bool held)
        {
            if (!held)
            {
                _held = 0f;
                _fired = false;
                return false;
            }
            if (_fired) return false;
            _held += dt;
            if (_held < HoldS) return false;
            _fired = true;
            _held = 0f;
            return true;
        }
    }
}
