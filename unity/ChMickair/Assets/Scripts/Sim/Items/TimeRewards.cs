using System;
using System.Collections.Generic;

// Récompenses de temps (v26) : le pilote gagne des pièces après avoir marché, roulé à vélo ou volé un certain temps.
// Pur : aucune référence au moteur. Le temps compté est le temps de jeu actif (pas les menus, pas les trajets : navette,
// téléphérique, téléportation), lu par ValleyBootstrap à chaque image.
//
// Barème (par bloc de 5 minutes d'activité) et plafonds (par heure de jeu active) :
//   - marche (à pied, en mouvement) : 2 pièces / 5 min, plafond 12 pièces par heure ;
//   - vélo (monté, en mouvement)     : 1 pièce / 5 min,  plafond 6 pièces par heure ;
//   - vol (voile en vol)             : 3 pièces / 5 min, plafond 18 pièces par heure.
// « Heure de jeu active » : une fenêtre de 3 600 s de temps compté (toutes activités confondues) ; les plafonds repartent à zéro
// à chaque fenêtre. Le temps restant d'un bloc (moins de 5 min) est gardé : il se complète à la prochaine session.
// Persisté dans les drapeaux de la progression (clés « rw_… », réels) : temps cumulés par activité et pièces gagnées.
namespace ChMickair.Sim
{
    /// <summary>Activité récompensée au temps.</summary>
    public enum RewardActivity { Walk = 0, Bike = 1, Fly = 2 }

    /// <summary>Résultat d'un pas : nombre de blocs de 5 min complétés et pièces versées (0 si plafond atteint).</summary>
    public readonly struct RewardPayout
    {
        public readonly int Blocks;
        public readonly int Coins;
        /// <summary>Vrai une seule fois par heure de jeu active et par activité : le plafond de pièces vient d'être atteint
        /// (le joueur est prévenu une fois, pas à chaque bloc).</summary>
        public readonly bool CapReached;
        public RewardPayout(int blocks, int coins, bool capReached = false) { Blocks = blocks; Coins = coins; CapReached = capReached; }
        /// <summary>Vrai si un bloc a été complété (même sans pièce, plafond atteint).</summary>
        public bool Any => Blocks > 0;
    }

    public static class TimeRewardRules
    {
        /// <summary>Durée d'un bloc (s) : 5 minutes.</summary>
        public const double BlockS = 300.0;
        /// <summary>Durée d'une heure de jeu active (s) : fenêtre des plafonds.</summary>
        public const double WindowS = 3600.0;
        /// <summary>Pièces par bloc de 5 minutes, par activité (marche, vélo, vol).</summary>
        public static int CoinsPerBlock(RewardActivity a) => a == RewardActivity.Walk ? 2 : a == RewardActivity.Bike ? 1 : 3;
        /// <summary>Plafond de pièces par heure de jeu active, par activité.</summary>
        public static int CoinsPerHour(RewardActivity a) => a == RewardActivity.Walk ? 12 : a == RewardActivity.Bike ? 6 : 18;
        /// <summary>Clé de l'activité dans la progression (rw_walk_s, rw_walk_acc, rw_walk_hour…).</summary>
        public static string Key(RewardActivity a) => a == RewardActivity.Walk ? "walk" : a == RewardActivity.Bike ? "bike" : "fly";
        /// <summary>Minutes d'un nombre de blocs (texte du toast : « 5 min », « 10 min »…).</summary>
        public static int Minutes(int blocks) => (int)(blocks * BlockS / 60.0);
        /// <summary>Pas maximal compté d'un coup (s), comme SimClock.MaxFrameDelta : une image qui se fige ne rapporte pas des
        /// minutes d'un coup (un dt de 1 800 s ne doit pas remplir un plafond).</summary>
        public const double MaxTickS = 0.25;
        /// <summary>Temps à compter pour un pas réel de `dt` s : borné à MaxTickS (un dt négatif ou non fini reste invalide).</summary>
        public static double ClampTickS(double dt) => dt > MaxTickS ? MaxTickS : dt;
    }

    /// <summary>Compteur des récompenses de temps, adossé aux drapeaux de la progression (Dictionary JSON, valeurs double).
    /// Chaque appel à Tick ajoute `dt` au temps de l'activité ; à chaque bloc de 5 min complété, les pièces (plafonnées par heure)
    /// sont renvoyées. L'appelant ajoute les pièces à l'inventaire et sauvegarde.</summary>
    public sealed class TimeRewards
    {
        readonly Dictionary<string, object> _flags;

        public TimeRewards(Dictionary<string, object> flags)
        {
            _flags = flags ?? throw new ArgumentNullException(nameof(flags));
        }

        /// <summary>Temps compté (s) pour une activité, depuis le début de la partie.</summary>
        public double TotalS(RewardActivity a) => Get("rw_" + TimeRewardRules.Key(a) + "_s");

        /// <summary>Pièces gagnées au temps, depuis le début de la partie.</summary>
        public int CoinsEarned(RewardActivity a) => (int)Get("rw_" + TimeRewardRules.Key(a) + "_coins");

        /// <summary>Pièces déjà versées pendant l'heure de jeu active (plafond).</summary>
        public int EarnedThisHour(RewardActivity a) => (int)Get("rw_" + TimeRewardRules.Key(a) + "_hour");

        /// <summary>Ajoute `dt` s d'activité `a`. Renvoie le bloc complété, s'il y en a un (sinon Blocks = 0). Le temps ne
        /// compte que si dt est positif et fini.</summary>
        public RewardPayout Tick(RewardActivity a, double dt)
        {
            if (!(dt > 0.0) || double.IsInfinity(dt)) return new RewardPayout(0, 0);
            string k = TimeRewardRules.Key(a);
            Set("rw_" + k + "_s", TotalS(a) + dt);
            double window = Get("rw_window_s");
            if (window >= TimeRewardRules.WindowS)
            {
                // Nouvelle heure de jeu active (l'heure précédente est pleine) : les plafonds repartent à zéro.
                window -= TimeRewardRules.WindowS;
                foreach (RewardActivity b in Enum.GetValues(typeof(RewardActivity)))
                {
                    Set("rw_" + TimeRewardRules.Key(b) + "_hour", 0.0);
                    Set("rw_" + TimeRewardRules.Key(b) + "_capped", 0.0);
                }
            }
            Set("rw_window_s", window + dt);
            double acc = Get("rw_" + k + "_acc") + dt;
            int blocks = 0, coins = 0;
            bool capReached = false;
            while (acc >= TimeRewardRules.BlockS)
            {
                acc -= TimeRewardRules.BlockS;
                blocks++;
                int room = Math.Max(0, TimeRewardRules.CoinsPerHour(a) - EarnedThisHour(a));
                int pay = Math.Min(TimeRewardRules.CoinsPerBlock(a), room);
                if (pay > 0)
                {
                    coins += pay;
                    Set("rw_" + k + "_hour", EarnedThisHour(a) + pay);
                    Set("rw_" + k + "_coins", CoinsEarned(a) + pay);
                    // v27 : le plafond vient d'être atteint dans cette heure : on le signale une seule fois.
                    if (EarnedThisHour(a) >= TimeRewardRules.CoinsPerHour(a) && Get("rw_" + k + "_capped") < 1.0)
                    {
                        Set("rw_" + k + "_capped", 1.0);
                        capReached = true;
                    }
                }
            }
            Set("rw_" + k + "_acc", acc);
            return new RewardPayout(blocks, coins, capReached);
        }

        double Get(string key) => _flags.TryGetValue(key, out var v) && v is double d ? d : 0.0;
        void Set(string key, double value) => _flags[key] = value;
    }
}
