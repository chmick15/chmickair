using System.Collections.Generic;

namespace ChMickair.Sim
{
    /// <summary>Actions du menu « Au sol » (Game/Play/GroundActions.cs) : se relever, remettre la voile, repartir, ranger.</summary>
    public enum GroundAction { StandUp, Righting, Relaunch, Pack, Rescue }

    /// <summary>Une ligne du menu « Au sol » : l'action, et si elle est possible à cet instant (sinon elle est grisée).</summary>
    public readonly struct GroundItem
    {
        public readonly GroundAction Action;
        public readonly bool Enabled;
        public GroundItem(GroundAction action, bool enabled) { Action = action; Enabled = enabled; }
    }

    /// <summary>Menu « Au sol » (v14) : lignes et règles selon l'état du parapente. Pure (aucune interface).</summary>
    public static class GroundMenu
    {
        /// <summary>Lignes du menu, dans l'ordre des étapes : se relever (crash), remettre la voile, repartir, ranger.
        /// Vide si la voile est rangée ou en cours de pliage / étalage, ou si le pilote n'est pas au sol (vol, arbre).</summary>
        public static List<GroundItem> Items(Paraglider pg)
        {
            var list = new List<GroundItem>();
            if (pg.Stowage != Paraglider.WingStowage.Spread) return list;
            var st = pg.CurrentState;
            bool inflatingNotRaised = st == Paraglider.State.Inflating && pg.InflationAngle < 0.05f;
            // Secours posé (v19) : à remballer avant tout le reste (v20 : première ligne du menu), puis repartir ou ranger.
            if (st == Paraglider.State.Landed && pg.Rescue.Used)
                list.Add(new GroundItem(GroundAction.Rescue, pg.CanRepackRescue));
            // v26 : « Se relever » n'est plus une ligne du menu : le pilote se relève seul (Paraglider.CrashAutoStandS).
            if (pg.CanopyNeedsRighting || pg.RightingProgress > 0f)
                list.Add(new GroundItem(GroundAction.Righting, pg.CanopyNeedsRighting && pg.RightingProgress <= 0f));
            if (st == Paraglider.State.Landed)
                list.Add(new GroundItem(GroundAction.Relaunch, pg.CanRelaunchFromLanded));
            // Après un crash ou un posé raté, le pilote est couché : on le relève avant de plier la voile.
            if (st == Paraglider.State.Landed || st == Paraglider.State.Aborted || inflatingNotRaised)
                list.Add(new GroundItem(GroundAction.Pack, pg.CanFold));
            return list;
        }

        /// <summary>Le menu s'ouvre seul quand une action est à faire : voile à redresser (après un crash ou un posé), ou secours
        /// posé à remballer. Rien ne s'ouvre pendant la chute et le relevé automatiques (v26).</summary>
        public static bool AutoOpens(Paraglider pg)
            => (pg.CanopyNeedsRighting && (pg.CurrentState == Paraglider.State.Crashed || pg.CurrentState == Paraglider.State.Landed))
               || (pg.CurrentState == Paraglider.State.Landed && pg.Rescue.Used);

        /// <summary>Indice de la ligne recommandée : la première possible, dans l'ordre (secours, remise, repartir, ranger) ; -1 si aucune.</summary>
        public static int Recommended(List<GroundItem> items)
        {
            for (int i = 0; i < items.Count; i++) if (items[i].Enabled) return i;
            return -1;
        }

        /// <summary>UNE seule ligne d'explication pour tout le menu : la raison de la première ligne grisée (jamais répétée par
        /// bouton). Null si toutes les lignes sont possibles.</summary>
        public static string SingleReasonKey(Paraglider pg, List<GroundItem> items)
        {
            for (int i = 0; i < items.Count; i++) if (!items[i].Enabled) return WhyKey(pg, items[i].Action);
            return null;
        }

        /// <summary>Clé i18n de la raison affichée sous une ligne grisée (ce qui manque pour la faire).</summary>
        public static string WhyKey(Paraglider pg, GroundAction a)
        {
            switch (a)
            {
                case GroundAction.Righting: return "GA_WHY_BUSY";
                case GroundAction.Pack: return pg.Rescue.Used ? "GA_WHY_RESCUE_FIRST" : "GA_WHY_PACK";
                case GroundAction.Rescue: return "GA_WHY_RESCUE_NONE";
                default:
                    // Relancer (StandUp n'a plus de ligne dans le menu depuis v26 : le pilote se relève seul).
                    if (pg.Rescue.Used) return "GA_WHY_RESCUE_FIRST";
                    if (pg.CanopyNeedsRighting) return "GA_WHY_RELAUNCH";
                    if (pg.RightingProgress > 0f) return "GA_WHY_BUSY";
                    if (pg.RelaunchVerdict == LaunchVerdict.Downwind) return "GA_WHY_RELAUNCH_BACK";
                    return "GA_WHY_RELAUNCH_WIND";
            }
        }
    }

    /// <summary>Étapes pour sortir d'un crash ou d'un posé à l'envers (v12, ordre du retour client v14) : 1. se relever (après
    /// un crash), 2. remettre la voile (si elle est à l'envers ou de travers), 3. repartir ou ranger (pilote debout). Le guide ne
    /// montre que les étapes utiles à l'état courant, et reste affiché jusqu'au départ ou au rangement de la voile.</summary>
    public sealed class RecoveryGuide
    {
        /// <summary>Entrées lues sur le parapente à chaque image (Paraglider).</summary>
        public struct Input
        {
            public Paraglider.State State;
            /// <summary>Voile étalée (ni pliée, ni en pliage).</summary>
            public bool Spread;
            public bool CanopyNeedsRighting;
            /// <summary>Voile posée et fermée (information, non utilisée par les étapes).</summary>
            public bool CanopyDown;
            public float RightingProgress;
        }

        bool _crashSeen, _needsSeen, _righted;

        /// <summary>Vrai tant que la situation de remise / relevé dure.</summary>
        public bool Active { get; private set; }
        /// <summary>Étape courante (1 à 3), 0 hors situation.</summary>
        public int Current { get; private set; }
        /// <summary>Étape 1 : se relever (après un crash).</summary>
        public bool Show1 { get; private set; }
        /// <summary>Étape 2 : remettre la voile (après un crash ou un posé, voile à l'envers ou de travers).</summary>
        public bool Show2 { get; private set; }
        /// <summary>Étape 3 : repartir ou ranger, une fois le pilote debout.</summary>
        public bool Show3 { get; private set; }
        public bool Done1 { get; private set; }
        public bool Done2 { get; private set; }

        /// <summary>Mise à jour (chaque image). La situation démarre sur un crash, ou sur un posé dont la voile est à remettre.</summary>
        public void Update(Input s)
        {
            bool crashed = s.State == Paraglider.State.Crashed;
            bool landed = s.State == Paraglider.State.Landed;
            if (!s.Spread || !(crashed || landed))
            {
                Active = false;
                _crashSeen = false;
                _needsSeen = false;
                _righted = false;
                Show1 = Show2 = Show3 = Done1 = Done2 = false;
                Current = 0;
                return;
            }
            if (!Active && (crashed || (landed && s.CanopyNeedsRighting))) Active = true;
            if (!Active) { Current = 0; return; }
            if (crashed) _crashSeen = true;
            if (s.CanopyNeedsRighting) _needsSeen = true;
            // La remise commencée (frein tenu, ou menu) compte même si la voile n'est pas encore tout à fait remise.
            if (s.RightingProgress > 0f) _righted = true;

            // Étape 1 : relever le pilote couché ; cochée une fois debout.
            Show1 = _crashSeen;
            Done1 = !crashed;
            // Étape 2 : voile à remettre ; cochée une fois la voile à l'endroit et la remise finie.
            Show2 = _needsSeen || _righted;
            Done2 = !s.CanopyNeedsRighting && s.RightingProgress <= 0f;
            // Étape 3 : repartir ou ranger, une fois le pilote debout.
            Show3 = landed;

            // Étape courante : la première non faite (1, puis 2, puis 3).
            Current = Show1 && !Done1 ? 1 : (Show2 && !Done2 ? 2 : 3);
        }
    }

    /// <summary>Haut (W) au sol, après un posé ou un crash : relève le pilote couché, ou repart (v27). Une intention claire est
    /// exigée : Haut ne compte qu'après SettleS depuis le posé (courir juste après un posé relançait la voile), et une fois
    /// ce délai passé, il doit être tenu HoldS d'un trait. Pure : Update renvoie vrai une seule fois, quand l'action doit être
    /// tentée ; il faut relâcher Haut pour réarmer (une action refusée ne se répète pas tant que Haut reste enfoncé).</summary>
    public sealed class GetUpGate
    {
        /// <summary>Délai (s) après le posé ou le crash avant que Haut puisse relever ou relancer.</summary>
        public const float SettleS = 1.5f;
        /// <summary>Durée (s) pendant laquelle Haut doit rester tenu, une fois le délai passé.</summary>
        public const float HoldS = 0.5f;

        float _settledS, _heldS;
        bool _fired;

        /// <summary>Un pas. `onGround` : pilote posé ou couché (sinon, le délai recommence). `upHeld` : Haut tenu.</summary>
        public bool Update(float dt, bool onGround, bool upHeld)
        {
            if (!onGround)
            {
                _settledS = 0f;
                _heldS = 0f;
                _fired = false;
                return false;
            }
            _settledS += dt;
            if (!upHeld)
            {
                _heldS = 0f;
                _fired = false;
                return false;
            }
            if (_fired || _settledS < SettleS) return false;
            _heldS += dt;
            if (_heldS < HoldS) return false;
            _fired = true;
            _heldS = 0f;
            return true;
        }
    }
}
