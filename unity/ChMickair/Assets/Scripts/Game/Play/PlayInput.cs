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
//     v29 : P (manette : Select + clic du stick gauche) choisit le décollage en cobra, AVANT d'étaler la voile (à pied,
//     voile rangée) : il n'est choisi que si le vent vient de ton dos (18 à 30 km/h). Au sol, un frein tiré d'un côté lève l'aile.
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
        /// <summary>v27 : X (manette) pressé : plie la voile au sol. Le clavier ne plie plus avec E (sellette) : Espace / I.</summary>
        public bool PadInteractPressed;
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
        /// <summary>Cobra (v29) : P (clavier) ou Select + clic du stick gauche (manette) choisit ou annule le décollage en cobra, à pied.</summary>
        public bool CobraPressed;
        /// <summary>Appareil photo (v32, défis photo) : O au clavier ; Select + Start à la manette (v33).</summary>
        public bool PhotoPressed;
        /// <summary>v33 : regard sans souris, −1..1 (x droite, y haut) : stick droit, et clavier (pavé 2 4 6 8, ou Alt + flèches).
        /// La vitesse (px/s) est appliquée par l'adaptateur de vue, avec la sensibilité du stick (Réglages).</summary>
        public Vector2 LookRate;
        /// <summary>v33 : Ctrl (molette = zoom caméra) et Alt (molette = plafond de l'accélérateur, flèches = regard).</summary>
        public bool CtrlHeld, AltHeld;
    }

    public static class PlayInputReader
    {
        /// <summary>Vrai si Select a servi de touche de combinaison pendant son appui (sinon, un appui seul ouvre la carte).</summary>
        static bool _selectCombo;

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
                // v33 : Alt tenu, les flèches servent au regard (Alt + flèches) et ne pilotent plus (marche, freins, accélérateur).
                bool alt = kb.leftAltKey.isPressed || kb.rightAltKey.isPressed;
                bool arrows = !alt;
                bool left = kb.aKey.isPressed || (arrows && kb.leftArrowKey.isPressed);
                bool right = kb.dKey.isPressed || (arrows && kb.rightArrowKey.isPressed);
                bool back = kb.sKey.isPressed || (arrows && kb.downArrowKey.isPressed);
                bool fwd = kb.wKey.isPressed || (arrows && kb.upArrowKey.isPressed);
                p.AltHeld = alt;
                p.CtrlHeld = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
                p.LookRate = KeyLookRate(kb);   // v33 : regard au clavier (pavé 2 4 6 8, Alt + flèches)
                if (fwd) p.Move.y += 1f;
                if (back) p.Move.y -= 1f;
                if (right) p.Move.x += 1f;
                if (left) p.Move.x -= 1f;
                p.Run = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                p.ViewPressed = kb.vKey.wasPressedThisFrame;
                p.RecentrePressed = kb.fKey.wasPressedThisFrame;
                p.InteractPressed = kb.eKey.wasPressedThisFrame;
                // v33 : I n'plie plus la voile : I = sac seulement (InventoryPressed). Plier = Espace.
                p.PackPressed = kb.spaceKey.wasPressedThisFrame;
                p.PackHeld = kb.spaceKey.isPressed;
                p.MenuPressed = kb.escapeKey.wasPressedThisFrame;
                p.CollapseLeft = kb.xKey.wasPressedThisFrame;
                p.CollapseRight = kb.cKey.wasPressedThisFrame;
                p.InventoryPressed = kb.iKey.wasPressedThisFrame;
                bool recette = (p.CtrlHeld || kb.leftCommandKey.isPressed || kb.rightCommandKey.isPressed) && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);   // Ctrl/Cmd+Maj+R / P = recette
                p.TravelPressed = kb.rKey.wasPressedThisFrame && !recette;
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
                p.CobraPressed = kb.pKey.wasPressedThisFrame && !recette;
                p.PhotoPressed = kb.oKey.wasPressedThisFrame;   // v32 : appareil photo (défis photo)
                // v33 : avance rapide jusqu'à la fin = Y (manette : Select + Y) ; jusqu'à l'approche = G (Select + X). F ne fait que recentrer.
                p.FastEndPressed = kb.yKey.wasPressedThisFrame;
                p.FastApproachPressed = kb.gKey.wasPressedThisFrame;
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
                if (!sel && pad.buttonWest.wasPressedThisFrame) { p.InteractPressed = true; p.PadInteractPressed = true; }
                p.TravelHeld |= sel && pad.buttonSouth.isPressed;
                if (!sel && pad.rightStickButton.wasPressedThisFrame) p.ViewPressed = true;
                if (!sel && pad.startButton.wasPressedThisFrame) p.MenuPressed = true;   // v33 : Select + Start = photo, pas le menu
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
                var r = pad.rightStick.ReadValue();   // v33 : lu plus bas, dans LookRate
                // Stick droit : v33, en −1..1 (LookRate) ; l'adaptateur de vue applique la vitesse et la sensibilité du stick.
                p.LookRate = Vector2.ClampMagnitude(p.LookRate + r, 1f);
                if (r.sqrMagnitude > 0.01f) p.Look = true;
                p.Flight.BrakeLeftAxis = pad.leftTrigger.ReadValue();
                p.Flight.BrakeRightAxis = pad.rightTrigger.ReadValue();
                p.Flight.SpeedbarKey |= !sel && pad.rightShoulder.isPressed;
                p.Flight.BigEarsKey |= !sel && pad.leftShoulder.isPressed;
                p.Flight.ShiftLeft = Mathf.Max(p.Flight.ShiftLeft, Mathf.Max(0f, -s.x));
                p.Flight.ShiftRight = Mathf.Max(p.Flight.ShiftRight, Mathf.Max(0f, s.x));
                p.Flight.MoveForward = Mathf.Max(p.Flight.MoveForward, Mathf.Max(0f, s.y));
            }
            if (p.LookRate.sqrMagnitude > 0.01f) p.Look = true;   // v33 : le clavier regarde aussi (pavé, Alt + flèches)
            // Liste déroulante ouverte : Échap (ou B) ferme la liste, pas le menu.
            if ((p.MenuPressed || p.MenuCancelPressed) && UiKit.Picker.ConsumeCancel()) p.MenuPressed = p.MenuCancelPressed = false;
            if (VirtualKeyboard.Busy) Silence(kb, ref p);   // v33-3 : et l'image où il se ferme (Start = Valider, pas le menu)
            return p;
        }

        /// <summary>v33-2 : clavier à l'écran ouvert (saisie à la manette) : la manette tape au clavier (A, B, X, Start) et ne
        /// commande plus le jeu. Échap garde son effet (menu).</summary>
        static void Silence(Keyboard kb, ref PlayInput p)
        {
            bool escape = kb != null && kb.escapeKey.wasPressedThisFrame;
            p.Move = Vector2.zero;
            p.LookRate = Vector2.zero;
            p.Look = false;
            p.Run = false;
            p.ViewPressed = p.InteractPressed = p.PackPressed = p.PackHeld = p.CollapseLeft = p.CollapseRight = false;
            p.PadInteractPressed = p.RecentrePressed = p.InventoryPressed = p.TravelPressed = p.TravelHeld = false;
            p.MapPressed = p.GpsPressed = p.BulletinPressed = p.HudPressed = p.FastEndPressed = p.FastApproachPressed = false;
            p.GroundMenuPressed = p.MenuUpPressed = p.MenuDownPressed = p.MenuAcceptPressed = false;
            p.SkipPressed = p.SkipHeld = p.BikePressed = p.RestartLessonPressed = p.CobraPressed = p.PhotoPressed = false;
            p.MenuPressed = escape;
            p.MenuCancelPressed = escape;
        }

        /// <summary>v33 : regard au clavier, −1..1 (x droite, y haut) : pavé numérique 8 2 4 6, et Alt + flèches (portables sans
        /// pavé). Partagé par le lecteur d'entrées et la vue à la première personne (qui lit les touches elle-même).</summary>
        public static Vector2 KeyLookRate(Keyboard kb)
        {
            if (kb == null) return Vector2.zero;
            bool alt = kb.leftAltKey.isPressed || kb.rightAltKey.isPressed;
            var look = LookKeys.Axis(kb.numpad8Key.isPressed || (alt && kb.upArrowKey.isPressed),
                                     kb.numpad2Key.isPressed || (alt && kb.downArrowKey.isPressed),
                                     kb.numpad4Key.isPressed || (alt && kb.leftArrowKey.isPressed),
                                     kb.numpad6Key.isPressed || (alt && kb.rightArrowKey.isPressed));
            return new Vector2(look.X, look.Y);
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
                if (pad.leftStickButton.wasPressedThisFrame) { p.CobraPressed = true; any = true; }   // v29 : Select + LS : cobra
                if (pad.rightStickButton.wasPressedThisFrame) { p.RecentrePressed = true; any = true; }   // v26 : Select + stick droit recentre
                if (pad.startButton.wasPressedThisFrame) { p.PhotoPressed = true; any = true; }   // v33 : Select + Start = appareil photo (O)
                if (pad.leftShoulder.wasPressedThisFrame) { p.CollapseLeft = true; any = true; }
                if (pad.rightShoulder.wasPressedThisFrame) { p.CollapseRight = true; any = true; }
                if (pad.buttonSouth.wasPressedThisFrame) { p.TravelPressed = true; any = true; }
                if (any) _selectCombo = true;
            }
            if (pad.selectButton.wasReleasedThisFrame && !_selectCombo) p.MapPressed = true;
        }

        /// <summary>Vrai si la manette a fait une action cette image (bouton, croix, stick, gâchette) : dernier périphérique.</summary>
        public static bool PadTouched(Gamepad pad)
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
