using System;
using System.Collections.Generic;

// File unique des messages de l'écran de jeu (v18, lot A) : accueil, toasts, événements de vol et crash passent par
// ici, une seule ligne à l'écran. Pure (aucun UnityEngine) : testée hors Unity (sim-tests, MessageQueueTests).
//   - Priorité : une catégorie plus haute interrompt la courante (qui reprend ensuite, avec le temps qui lui reste) ;
//     à égalité, premier arrivé, premier servi.
//   - Un message en attente plus de QueueWaitS secondes est périmé (il ne s'affiche plus, trop tard pour être utile).
//   - Pas de doublon : un texte déjà affiché ou en attente n'est pas ajouté une seconde fois.
//   - Clear(kind) retire les messages d'une catégorie (un « Crash » ne reste pas affiché quand on revole).
//   - Tag (v26) : étiquette libre (icône d'un objet ramassé, par exemple), recopiée quand le message reprend.
namespace ChMickair.Sim
{
    /// <summary>Catégorie d'un message, par priorité croissante.</summary>
    public enum MessageKind { Welcome = 0, Toast = 1, Event = 2, Crash = 3 }

    public sealed class MessageQueue
    {
        /// <summary>Nombre maximal de messages en attente (les moins prioritaires, puis les plus anciens, sont abandonnés).</summary>
        public const int MaxQueued = 6;
        /// <summary>Durée (s) pendant laquelle un message en attente reste valable.</summary>
        public const float QueueWaitS = 8f;

        public sealed class Item
        {
            public string Text = "";
            public MessageKind Kind;
            /// <summary>Durée d'affichage totale (s) : sert au fondu.</summary>
            public float Total;
            /// <summary>Temps d'affichage restant (s).</summary>
            public float Left;
            /// <summary>Temps d'attente restant (s), pour un message en file.</summary>
            public float Wait;
            /// <summary>Étiquette libre du message (v26) : sert à l'affichage (icône), sans effet sur la file.</summary>
            public int Tag;
        }

        readonly List<Item> _queue = new List<Item>();

        /// <summary>Message affiché maintenant (null : rien).</summary>
        public Item Current { get; private set; }
        /// <summary>Nombre de messages en attente.</summary>
        public int Pending => _queue.Count;
        /// <summary>Texte affiché (vide : rien).</summary>
        public string Text => Current != null ? Current.Text : "";

        /// <summary>Ajoute un message (affiché tout de suite si la file est vide ou s'il est plus prioritaire).</summary>
        public void Post(string text, float seconds, MessageKind kind, int tag = 0)
        {
            if (string.IsNullOrEmpty(text) || seconds <= 0f) return;
            if (Current != null && Current.Text == text) return;
            foreach (var q in _queue) if (q.Text == text) return;
            var item = new Item { Text = text, Kind = kind, Total = seconds, Left = seconds, Wait = QueueWaitS, Tag = tag };
            if (Current == null) { Current = item; return; }
            if (kind > Current.Kind)
            {
                // Le message courant reprend après celui-ci, avec le temps qui lui reste (s'il lui en reste).
                if (Current.Left > 0.5f) Insert(new Item { Text = Current.Text, Kind = Current.Kind, Total = Current.Total, Left = Current.Left, Wait = QueueWaitS, Tag = Current.Tag });
                Current = item;
                return;
            }
            Insert(item);
        }

        /// <summary>Fait avancer le temps (chaque image) : le message courant expire, les messages en attente vieillissent.</summary>
        public void Tick(float dt)
        {
            if (Current != null)
            {
                Current.Left -= dt;
                if (Current.Left <= 0f) Current = null;
            }
            for (int i = _queue.Count - 1; i >= 0; i--)
            {
                _queue[i].Wait -= dt;
                if (_queue[i].Wait <= 0f) _queue.RemoveAt(i);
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
            int at = _queue.Count;
            for (int i = 0; i < _queue.Count; i++)
                if (_queue[i].Kind < item.Kind) { at = i; break; }
            _queue.Insert(at, item);
            while (_queue.Count > MaxQueued)
            {
                // On abandonne le moins prioritaire, le plus ancien (le dernier de la file, rangée par priorité).
                _queue.RemoveAt(_queue.Count - 1);
            }
        }
    }
}
