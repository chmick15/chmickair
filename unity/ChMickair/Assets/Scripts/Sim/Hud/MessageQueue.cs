using System;
using System.Collections.Generic;

// File unique des messages de l'écran de jeu (v18, lot A) : accueil, toasts, événements de vol et crash passent par
// ici, une seule ligne à l'écran. Pure (aucun UnityEngine) : testée hors Unity (sim-tests, MessageQueueTests).
//   - Priorité : une catégorie plus haute interrompt la courante (qui reprend ensuite, avec le temps qui lui reste) ;
//     à égalité, premier arrivé, premier servi.
//   - v27 : aucun message n'est perdu tant que la file n'est pas pleine. Un message en attente attend son tour (pas de
//     péremption) et s'affiche pendant sa durée entière. Quand la file est pleine, on abandonne le plus ancien des
//     messages les moins prioritaires, jamais une alerte ; s'il n'y en a pas de moins prioritaire, c'est le nouveau.
//   - v27 : durée d'affichage = ReadingTime (au moins la durée demandée, 0,35 s par mot, 6 s pour une alerte).
//   - Pas de doublon : un texte déjà affiché ou en attente n'est pas ajouté une seconde fois.
//   - Clear(kind) retire les messages d'une catégorie (un « Crash » ne reste pas affiché quand on revole).
//   - Tag (v26) : étiquette libre (icône d'un objet ramassé, par exemple), recopiée quand le message reprend.
//   - v27 : style d'affichage (MessageStyles) : info dorée, alerte rouge-orange, objectif (début de mission ou de leçon).
namespace ChMickair.Sim
{
    /// <summary>Catégorie d'un message, par priorité croissante. Objective (v27) : début de mission, leçon ou compétition.
    /// Crash : alerte (chute, arbre, échec), jamais abandonnée quand la file déborde.</summary>
    public enum MessageKind { Welcome = 0, Toast = 1, Event = 2, Objective = 3, Crash = 4 }

    /// <summary>Portée d'un message (V34, retour client « conseils de sol en vol ») : un message qui porte une invite d'action à pied
    /// (« E : étaler la voile ») n'est vrai qu'à pied. Any : toujours valable (défaut). OnFoot : seulement à pied. InFlight :
    /// seulement en mode parapente (voile au sol, gonflage, vol).</summary>
    public enum MessageScope { Any = 0, OnFoot = 1, InFlight = 2 }

    /// <summary>Style d'affichage de la ligne du haut (v27) : information dorée, alerte rouge-orange, objectif cyan.</summary>
    public enum MessageStyle { Info, Alert, Objective }

    public static class MessageStyles
    {
        /// <summary>Style selon la catégorie : Crash = alerte, Objective = objectif, le reste = information.</summary>
        public static MessageStyle Of(MessageKind kind)
        {
            if (kind == MessageKind.Crash) return MessageStyle.Alert;
            if (kind == MessageKind.Objective) return MessageStyle.Objective;
            return MessageStyle.Info;
        }
    }

    /// <summary>Durée de lecture (v27) : un message reste à l'écran au moins le temps de le lire.</summary>
    public static class ReadingTime
    {
        /// <summary>Secondes par mot (lecture posée).</summary>
        public const float SecondsPerWord = 0.35f;
        /// <summary>Durée minimale d'une alerte (s).</summary>
        public const float AlertMinS = 6f;

        /// <summary>Nombre de mots (séquences séparées par des espaces).</summary>
        public static int WordCount(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            int n = 0;
            bool inWord = false;
            foreach (char c in text)
            {
                bool space = char.IsWhiteSpace(c);
                if (!space && !inWord) n++;
                inWord = !space;
            }
            return n;
        }

        /// <summary>Durée (s) : le maximum de la durée demandée, de 0,35 s par mot et, pour une alerte, de 6 s.</summary>
        public static float Seconds(string text, float baseS, bool alert)
        {
            float s = System.Math.Max(baseS, WordCount(text) * SecondsPerWord);
            if (alert) s = System.Math.Max(s, AlertMinS);
            return s;
        }
    }

    public sealed class MessageQueue
    {
        /// <summary>Nombre maximal de messages en attente (les moins prioritaires, puis les plus anciens, sont abandonnés).</summary>
        public const int MaxQueued = 6;

        public sealed class Item
        {
            public string Text = "";
            public MessageKind Kind;
            /// <summary>Durée d'affichage totale (s) : sert au fondu.</summary>
            public float Total;
            /// <summary>Temps d'affichage restant (s).</summary>
            public float Left;
            /// <summary>Étiquette libre du message (v26) : sert à l'affichage (icône), sans effet sur la file.</summary>
            public int Tag;
            /// <summary>Portée (V34) : hors de son contexte, le message est retiré, jamais affiché ni ressuscité.</summary>
            public MessageScope Scope;
        }

        /// <summary>Contexte courant (V34) : Any tant que l'interface ne l'a pas dit. Un message hors portée est refusé à la pose.</summary>
        public MessageScope Context { get; private set; } = MessageScope.Any;

        static bool InScope(MessageScope scope, MessageScope ctx) => scope == MessageScope.Any || ctx == MessageScope.Any || scope == ctx;

        /// <summary>Change le contexte (à pied / en vol). À chaque changement, les messages d'une autre portée sont retirés
        /// (courant et en attente), qu'une fenêtre ait figé leur minuteur ou non ; les Any (alertes, objectifs) restent.</summary>
        public void SetContext(MessageScope ctx)
        {
            if (ctx == Context) return;
            Context = ctx;
            ClearWhere(q => !InScope(q.Scope, ctx));
        }

        /// <summary>Retire les messages d'une portée donnée (courant et en attente).</summary>
        public void ClearScope(MessageScope scope) => ClearWhere(q => q.Scope == scope);

        /// <summary>Téléportation ou changement de lieu (V34) : retire les messages éphémères (accueil, toasts, événements) ; les alertes
        /// (Crash) et les objectifs de mission ou de leçon restent.</summary>
        public void ClearTransient() => ClearWhere(q => q.Kind == MessageKind.Welcome || q.Kind == MessageKind.Toast || q.Kind == MessageKind.Event);

        void ClearWhere(Predicate<Item> match)
        {
            if (Current != null && match(Current)) Current = null;
            _queue.RemoveAll(match);
            if (Current == null && _queue.Count > 0)
            {
                Current = _queue[0];
                _queue.RemoveAt(0);
            }
        }

        readonly List<Item> _queue = new List<Item>();

        /// <summary>Message affiché maintenant (null : rien).</summary>
        public Item Current { get; private set; }
        /// <summary>Nombre de messages en attente.</summary>
        public int Pending => _queue.Count;
        /// <summary>Texte affiché (vide : rien).</summary>
        public string Text => Current != null ? Current.Text : "";

        /// <summary>Ajoute un message (affiché tout de suite si la file est vide ou s'il est plus prioritaire). La durée
        /// demandée est allongée selon ReadingTime (v27) : un long message ou une alerte reste lisible.</summary>
        public void Post(string text, float seconds, MessageKind kind, int tag = 0, MessageScope scope = MessageScope.Any)
        {
            if (string.IsNullOrEmpty(text) || seconds <= 0f) return;
            if (!InScope(scope, Context)) return;   // V34 : une invite de marche n'est pas posée en vol (ni l'inverse)
            if (Current != null && Current.Text == text) return;
            foreach (var q in _queue) if (q.Text == text) return;
            seconds = ReadingTime.Seconds(text, seconds, kind == MessageKind.Crash);
            var item = new Item { Text = text, Kind = kind, Total = seconds, Left = seconds, Tag = tag, Scope = scope };
            if (Current == null) { Current = item; return; }
            if (kind > Current.Kind)
            {
                // Le message courant reprend après celui-ci, avec le temps qui lui reste (v27 : il n'est plus abandonné).
                if (Current.Left > 0f)
                    Insert(new Item { Text = Current.Text, Kind = Current.Kind, Total = Current.Total, Left = Current.Left, Tag = Current.Tag, Scope = Current.Scope });
                Current = item;
                return;
            }
            Insert(item);
        }

        /// <summary>Fait avancer le temps (chaque image) : le message courant expire, le suivant de la file prend sa place
        /// et s'affiche sur toute sa durée (v27 : les messages en attente ne vieillissent plus).</summary>
        public void Tick(float dt)
        {
            if (Current != null)
            {
                Current.Left -= dt;
                if (Current.Left <= 0f) Current = null;
            }
            if (Current == null && _queue.Count > 0)
            {
                Current = _queue[0];
                _queue.RemoveAt(0);
            }
        }

        /// <summary>Retire les messages d'une catégorie (courant et en attente) ; le suivant de la file passe.</summary>
        public void Clear(MessageKind kind)
        {
            if (Current != null && Current.Kind == kind) Current = null;
            _queue.RemoveAll(q => q.Kind == kind);
            if (Current == null && _queue.Count > 0)
            {
                Current = _queue[0];
                _queue.RemoveAt(0);
            }
        }

        /// <summary>Vide tout (changement de scène, captures).</summary>
        public void ClearAll()
        {
            Current = null;
            _queue.Clear();
        }

        // Insère après les messages de même catégorie ou plus prioritaires (FIFO par catégorie). Borne : MaxQueued.
        void Insert(Item item)
        {
            if (_queue.Count >= MaxQueued && !MakeRoom(item)) return;   // file pleine et rien de moins important : le nouveau cède
            int at = _queue.Count;
            for (int i = 0; i < _queue.Count; i++)
                if (_queue[i].Kind < item.Kind) { at = i; break; }
            _queue.Insert(at, item);
        }

        // File pleine : retire le plus ancien des messages non-alertes de catégorie égale ou inférieure à celle du nouveau
        // (le moins prioritaire d'abord). Une alerte n'est jamais retirée. Faux si aucun candidat.
        bool MakeRoom(Item incoming)
        {
            int victim = -1;
            for (int i = 0; i < _queue.Count; i++)
            {
                var q = _queue[i];
                if (q.Kind == MessageKind.Crash || q.Kind > incoming.Kind) continue;
                // La file est rangée par priorité puis par ancienneté : le premier de la catégorie la plus basse est le plus ancien.
                if (victim < 0 || q.Kind < _queue[victim].Kind) victim = i;
            }
            if (victim < 0) return false;
            _queue.RemoveAt(victim);
            return true;
        }
    }
}
