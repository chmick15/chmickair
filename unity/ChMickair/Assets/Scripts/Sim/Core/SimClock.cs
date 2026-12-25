using System;

// Horloge de simulation à pas fixe (fixed timestep), indépendante du framerate.
//
// Toute la physique et la météo de Ch'Mickair avancent par « ticks » de durée
// constante DT. L'affichage, lui, tourne à la vitesse de l'écran et interpole
// entre les deux derniers états grâce à `Alpha` (0..1).
// Référence : « Fix Your Timestep! » (Glenn Fiedler).
//
// Pourquoi pas la physique du moteur ? On veut contrôler nous-mêmes
// pause, accéléré/ralenti, replays et synchro réseau — et ne dépendre d'aucun
// moteur physique externe (déterminisme).
//
// Sans nœud ni MonoBehaviour : le moteur appelle Advance(deltaRéel) une fois
// par image (en premier, avant les visuels, pour qu'ils lisent un état à jour).
namespace ChMickair.Sim
{
    public sealed class SimClock
    {
        /// <summary>Fréquence de la simulation (Hz). 120 Hz : assez fin pour une voile de
        /// parapente (modes pendulaires ~1 Hz, tangage rapide ~3-5 Hz) et léger en Web.</summary>
        public const int TickRate = 120;
        public const float DT = 1f / TickRate;
        /// <summary>Garde-fou anti « spirale de la mort » : si une frame dure trop, on ne
        /// rattrape pas plus de N ticks (le jeu ralentit au lieu de geler).</summary>
        public const int MaxStepsPerFrame = 12;
        /// <summary>Une frame plus longue que ça (onglet en arrière-plan…) est tronquée.</summary>
        public const float MaxFrameDelta = 0.25f;

        /// <summary>Émis à chaque pas de simulation. Les abonnés NE DOIVENT utiliser que `dt`
        /// (jamais le delta de frame) pour rester déterministes.</summary>
        public event Action<long, float> Ticked;

        public long Tick;
        public bool Paused;
        public float TimeScale = 1f;
        /// <summary>Facteur d'interpolation pour l'affichage (0 = état précédent, 1 = état courant).</summary>
        public float Alpha;
        /// <summary>Nombre de ticks exécutés à la dernière frame (diagnostic HUD).</summary>
        public int LastSteps;
        /// <summary>Nombre total de ticks abandonnés à cause du garde-fou (diagnostic).</summary>
        public long DroppedSteps;

        /// <summary>Tournage seulement (1 en jeu) : durée d'un pas, en part de DT. Au ralenti, chaque image filmée avance ainsi du même nombre de pas ;
        /// avec des pas entiers de 1/120 s, certaines images en recevaient un de plus et l'image sautait.</summary>
        public double StepScale = 1.0;

        // Accumulateur en double (comme le float 64 bits de GDScript).
        double _accumulator;

        /// <summary>Avance l'horloge d'une durée réelle `delta` et exécute les ticks nécessaires.
        /// Renvoie le nombre de ticks exécutés.</summary>
        public int Advance(double delta)
        {
            LastSteps = 0;
            if (Paused) return 0;
            _accumulator += Math.Min(delta, MaxFrameDelta) * TimeScale;
            double dt = StepScale / TickRate;
            float step = StepScale == 1.0 ? DT : (float)dt;
            while (_accumulator >= dt)
            {
                if (LastSteps >= MaxStepsPerFrame)
                {
                    DroppedSteps += (long)(_accumulator / dt);
                    _accumulator %= dt;
                    break;
                }
                Ticked?.Invoke(Tick, step);
                Tick++;
                _accumulator -= dt;
                LastSteps++;
            }
            Alpha = (float)(_accumulator / dt);
            return LastSteps;
        }

        /// <summary>Temps simulé écoulé (secondes), exact car dérivé du compteur entier.</summary>
        public double SimTime => Tick / (double)TickRate;

        public void Reset()
        {
            Tick = 0;
            _accumulator = 0.0;
            Alpha = 0f;
            DroppedSteps = 0;
        }
    }
}
