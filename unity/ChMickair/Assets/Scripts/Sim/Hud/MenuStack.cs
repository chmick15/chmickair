using System.Collections.Generic;

namespace ChMickair.Sim.Hud
{
    /// <summary>Menus et fenêtres plein écran (retours client 2026-12-14 : « coordonner l'apparition de tous les menus »).</summary>
    public enum MenuKind { None = 0, Pause = 1, Map = 2, Bulletin = 3, Glossary = 4, Window = 5, FlightBilan = 6, GroundMenu = 7 }

    /// <summary>Ce que fait un appui sur Échap (ou B).</summary>
    public enum EscapeResult { Ignored = 0, OpenedPause = 1, ReturnedToPrevious = 2, ClosedAll = 3 }

    /// <summary>Pile pure des menus ouverts (aucun UnityEngine, testée dans sim-tests). Règles :
    /// - jamais deux menus visibles : seul le sommet l'est ; le dessous attend ;
    /// - seuls le bulletin et le glossaire s'ouvrent PAR-DESSUS le menu pause (boutons du menu) ; tout autre menu est refusé tant
    ///   qu'un menu est ouvert (carte, sac, boutique, bilan, menu « Au sol » ne se superposent à rien) ;
    /// - Échap ferme le sommet : s'il reste un menu dessous, on y revient ; sinon le jeu reprend ; sans menu, Échap ouvre la pause ;
    /// - un seul appui par image : l'appui qui vient de fermer un panneau ne rouvre jamais la pause ;
    /// - le jeu est en pause et le curseur libre dès qu'un menu est ouvert, sauf le bilan de vol (le vol continue, curseur verrouillé).</summary>
    public sealed class MenuStack
    {
        readonly List<MenuKind> _stack = new List<MenuKind>();
        int _escapeFrame = int.MinValue;

        public int Count => _stack.Count;
        public MenuKind Top => _stack.Count == 0 ? MenuKind.None : _stack[_stack.Count - 1];
        public bool Contains(MenuKind k) => _stack.Contains(k);

        /// <summary>Menus qui peuvent s'ouvrir par-dessus la pause.</summary>
        public static bool OpensOverPause(MenuKind k) => k == MenuKind.Bulletin || k == MenuKind.Glossary;

        /// <summary>Le menu met le jeu en pause (tout sauf le bilan de vol, qui laisse le temps courir).</summary>
        public static bool PausesGame(MenuKind k) => k != MenuKind.None && k != MenuKind.FlightBilan;

        /// <summary>Un menu est visible et met le jeu en pause : curseur libre, horloge arrêtée.</summary>
        public bool Paused { get { foreach (var k in _stack) if (PausesGame(k)) return true; return false; } }

        /// <summary>Peut-on ouvrir ce menu maintenant ?</summary>
        public bool CanOpen(MenuKind k)
        {
            if (k == MenuKind.None || _stack.Contains(k)) return false;
            if (_stack.Count == 0) return true;
            return Top == MenuKind.Pause && OpensOverPause(k);
        }

        /// <summary>Ouvre un menu ; faux (rien ne change) s'il est refusé.</summary>
        public bool Open(MenuKind k)
        {
            if (!CanOpen(k)) return false;
            _stack.Add(k);
            return true;
        }

        /// <summary>Retire un menu fermé de l'extérieur (bouton, raccourci) ; ce qui était dessous redevient visible.</summary>
        public bool Remove(MenuKind k) => _stack.Remove(k);

        public void Clear() => _stack.Clear();

        /// <summary>Met la pile d'accord avec l'état réel des menus (appelée à chaque image) : retire ceux qui se sont fermés,
        /// ajoute ceux qui viennent de s'ouvrir dans l'ordre donné. Renvoie les menus refusés (à fermer par l'appelant).</summary>
        public List<MenuKind> Sync(IList<(MenuKind Kind, bool Open)> state)
        {
            var refused = new List<MenuKind>();
            foreach (var (kind, open) in state) if (!open) _stack.Remove(kind);
            foreach (var (kind, open) in state)
                if (open && !_stack.Contains(kind) && !Open(kind)) refused.Add(kind);
            return refused;
        }

        /// <summary>Un seul traitement d'Échap par image : faux si cette image en a déjà traité un (l'appui qui vient de fermer un
        /// panneau ne rouvre pas la pause). Pour les appelants qui gardent leur propre logique de fermeture.</summary>
        public bool TryConsumeEscape(int frame)
        {
            if (frame == _escapeFrame) return false;
            _escapeFrame = frame;
            return true;
        }

        /// <summary>Échap / B. `frame` : numéro d'image ; un 2e appui dans la même image qui vient de fermer quelque chose est ignoré.
        /// `canOpenPause` : faux si une autre règle du jeu interdit la pause (fenêtre du moniteur, etc.).</summary>
        public EscapeResult Escape(int frame, bool canOpenPause = true)
        {
            if (_stack.Count == 0)
            {
                if (frame == _escapeFrame || !canOpenPause) return EscapeResult.Ignored;   // l'appui qui vient de fermer ne rouvre pas
                _escapeFrame = frame;
                _stack.Add(MenuKind.Pause);
                return EscapeResult.OpenedPause;
            }
            if (frame == _escapeFrame) return EscapeResult.Ignored;
            _escapeFrame = frame;
            _stack.RemoveAt(_stack.Count - 1);
            return _stack.Count > 0 ? EscapeResult.ReturnedToPrevious : EscapeResult.ClosedAll;
        }
    }
}
