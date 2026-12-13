using System;
using System.Collections.Generic;

// v33 (lot V33-ENIGMES) : Aubin, ermite conteur de la vallée, pose une énigme par code secret. La réponse d'une énigme est
// le code exact (saisi dans Réglages, comme les autres codes : SecretCodes.Redeem). Ordre de difficulté croissant : une
// énigme se débloque quand la précédente est résolue (son code trouvé), et l'avant-dernière demande un brevet, la
// dernière cinq vols posés. Aubin donne l'énigme, puis un indice par visite (H2 puis H3, plus direct), sans jamais
// écrire le code. Quand un code a été trouvé (avec lui ou sans lui), il réagit et remet une petite récompense, une fois.
// Pur : aucune référence au moteur. Textes : clés V33Q_ de strings.csv ; solutions : docs/fr/solutions-enigmes.md.
//
// Sauvegarde (Inventory.Flags) : « found_<code> » (vrai une fois le code saisi, y compris d'anciennes sauvegardes via les
// drapeaux existants), « riddle_<code> » (niveau d'aide : "0" rien, "1" énigme donnée, "2" indice 2, "3" indice 3),
// « riddle_paid_<code> » (récompense remise), « riddle_met » (Aubin rencontré : il apparaît sur la carte).
// Une sauvegarde d'avant v33 n'a aucun de ces drapeaux : rien de résolu, rien donné, Aubin non rencontré.
namespace ChMickair.Sim
{
    /// <summary>Condition d'accès à une énigme, en plus de la précédente résolue.</summary>
    public enum RiddleGate { None, Licence, Flights }

    /// <summary>Une énigme : le code qui en est la réponse, sa récompense et sa condition.</summary>
    public sealed class Riddle
    {
        /// <summary>Code secret exact (forme de SecretCode.Normalize, espaces remplacés par des tirets bas).</summary>
        public readonly string Code;
        /// <summary>Suffixe des clés de texte (« R1 » … « R5 ») : V33Q_R1_Q, V33Q_R1_H2, V33Q_R1_H3, V33Q_R1_FOUND.</summary>
        public readonly string Key;
        /// <summary>Pièces remises à la première résolution (code trouvé, avec ou sans Aubin).</summary>
        public readonly int RewardCoins;
        public readonly RiddleGate Gate;
        /// <summary>Vols posés exigés (RiddleGate.Flights).</summary>
        public readonly int MinFlights;

        public Riddle(string code, string key, int reward, RiddleGate gate = RiddleGate.None, int minFlights = 0)
        {
            Code = code; Key = key; RewardCoins = reward; Gate = gate; MinFlights = minFlights;
        }

        public string TextKey(string part) => "V33Q_" + Key + "_" + part;
    }

    public static class RiddleRules
    {
        /// <summary>Identifiant d'Aubin (Npcs) et lieu de référence (POI de la région, voir Npcs.Places).</summary>
        public const string SageId = "aubin";
        /// <summary>Lieu de référence d'Aubin (POI de la région) et position (distance m, angle, comme Npcs.Places).</summary>
        public const string SagePoi = "dent_brise";
        public const float SageDistM = 220f, SageDeg = 120f;
        /// <summary>Drapeau : Aubin a été rencontré (il apparaît alors sur la carte).</summary>
        public const string MetFlag = "riddle_met";

        /// <summary>Actions du dialogue (préfixes pour les énigmes : le code suit « : »).</summary>
        public const string ActionAsk = "riddle_ask:", ActionHint = "riddle_hint:", ActionReward = "riddle_reward";
        /// <summary>« Proposer une réponse » : ouvre la saisie du code (côté jeu, HikeFlyDialog) ; pas d'effet dans la simulation.</summary>
        public const string ActionAnswer = "riddle_answer";

        /// <summary>Les cinq énigmes, de la plus simple à la plus difficile. Les codes sont ceux de SecretCodes, SecretCode,
        /// SpecialPilot (aucun code nouveau).</summary>
        public static readonly Riddle[] Chain =
        {
            new Riddle(SecretCodes.CoinsCode, "R1", 2),
            new Riddle(SecretCode.Bike, "R2", 3),
            new Riddle(SecretCodes.RainbowCode, "R3", 3),
            new Riddle(SecretCodes.BusCode, "R4", 4, RiddleGate.Licence),
            new Riddle(SpecialPilot.Code, "R5", 5, RiddleGate.Flights, 5),
        };

        /// <summary>Niveau d'aide maximal : énigme (1), indice 2 (2), indice 3 le plus direct (3).</summary>
        public const int MaxLevel = 3;

        /// <summary>Énigme d'un code, ou null (code qui n'est pas une énigme).</summary>
        public static Riddle Of(string code)
        {
            foreach (var r in Chain) if (r.Code == code) return r;
            return null;
        }

        static string FoundFlag(string code) => "found_" + code;
        static string LevelFlag(string code) => "riddle_" + code;
        static string PaidFlag(string code) => "riddle_paid_" + code;

        /// <summary>Le code a-t-il été trouvé ? Les drapeaux existants comptent (anciennes sauvegardes).</summary>
        public static bool Found(Inventory inv, string code)
        {
            if (inv.HasFlag(FoundFlag(code))) return true;
            switch (code)
            {
                case SecretCodes.CoinsCode: return inv.HasFlag(SecretCodes.CoinsFlag);
                case SecretCodes.RainbowCode: return inv.HasFlag(SecretCodes.RainbowFlag);
                case SpecialPilot.Code: return SpecialPilot.Unlocked(inv);
                case SecretCode.Bike: return inv.BikeUnlocked;
            }
            return false;
        }

        /// <summary>Appelé à chaque code reconnu (SecretCodes.Redeem) : retient qu'il a été trouvé. Sans effet pour les autres mots.</summary>
        public static void NoteFound(Inventory inv, string code)
        {
            if (Of(code) != null) inv.Flags[FoundFlag(code)] = true;
        }

        public static bool Met(Inventory inv) => inv.HasFlag(MetFlag);

        /// <summary>Niveau d'aide de l'énigme (0 à MaxLevel).</summary>
        public static int Level(Inventory inv, Riddle r)
        {
            return int.TryParse(inv.FlagString(LevelFlag(r.Code)), out int n) ? Math.Max(0, Math.Min(MaxLevel, n)) : 0;
        }

        /// <summary>Récompense de l'énigme remise ?</summary>
        public static bool Paid(Inventory inv, Riddle r) => inv.HasFlag(PaidFlag(r.Code));

        /// <summary>Index de l'énigme en cours (la première non résolue), ou -1 si toutes sont résolues.</summary>
        public static int CurrentIndex(Inventory inv)
        {
            for (int i = 0; i < Chain.Length; i++)
                if (!Found(inv, Chain[i].Code)) return i;
            return -1;
        }

        /// <summary>Index de la première récompense à remettre (code trouvé, pas encore payé), ou -1.</summary>
        public static int PendingIndex(Inventory inv)
        {
            for (int i = 0; i < Chain.Length; i++)
                if (Found(inv, Chain[i].Code) && !Paid(inv, Chain[i])) return i;
            return -1;
        }

        /// <summary>L'énigme peut-elle être posée maintenant (condition d'accès remplie) ?</summary>
        public static bool Unlocked(Inventory inv, Riddle r)
        {
            switch (r.Gate)
            {
                case RiddleGate.Licence: return new MissionProgress(inv.Flags).HasAnyLicence;
                case RiddleGate.Flights: return new MissionProgress(inv.Flags).Flights >= r.MinFlights;
            }
            return true;
        }

        /// <summary>Options du dialogue : récompense à prendre, énigme à demander, ou indice suivant.</summary>
        public static void AddOptions(List<NpcOption> o, Inventory inv)
        {
            if (PendingIndex(inv) >= 0) o.Add(new NpcOption("V33Q_OPT_REWARD", "", ActionReward));
            int k = CurrentIndex(inv);
            if (k < 0) return;
            var r = Chain[k];
            if (!Unlocked(inv, r)) return;
            if (Level(inv, r) == 0) o.Add(new NpcOption("V33Q_OPT_ASK", "", ActionAsk + r.Code));
            else
            {
                o.Add(new NpcOption("V33Q_OPT_HINT", "", ActionHint + r.Code));
                o.Add(new NpcOption("V33Q_OPT_ANSWER", "", ActionAnswer));   // l'énigme est posée : on peut proposer sa réponse
            }
        }

        /// <summary>Phrase d'accueil d'Aubin selon l'avancement (clé de texte).</summary>
        public static string Greeting(Inventory inv)
        {
            int p = PendingIndex(inv);
            if (p >= 0) return Chain[p].TextKey("FOUND");
            int k = CurrentIndex(inv);
            if (k < 0) return "V33Q_AUBIN_ALL";
            var r = Chain[k];
            if (!Unlocked(inv, r)) return r.Gate == RiddleGate.Licence ? "V33Q_AUBIN_LOCK_LICENCE" : "V33Q_AUBIN_LOCK_FLIGHTS";
            if (Level(inv, r) > 0) return "V33Q_AUBIN_WAITING";
            return k == 0 ? "V33Q_AUBIN_HELLO" : "V33Q_AUBIN_NEXT";
        }

        /// <summary>Applique une action du dialogue d'Aubin. Une action refusée ne change rien.</summary>
        public static NpcResult Apply(string action, Inventory inv)
        {
            inv.Flags[MetFlag] = true;
            if (action == ActionReward)
            {
                int total = 0;
                for (int i = 0; i < Chain.Length; i++)
                {
                    var r = Chain[i];
                    if (!Found(inv, r.Code) || Paid(inv, r)) continue;
                    inv.Flags[PaidFlag(r.Code)] = true;
                    total += r.RewardCoins;
                }
                if (total == 0) return new NpcResult(false, "", "");
                inv.Add("coin", total);
                return new NpcResult(true, "V33Q_REWARD_DONE", total.ToString());
            }
            if (action.StartsWith(ActionAsk, StringComparison.Ordinal))
            {
                var r = Current(inv, action.Substring(ActionAsk.Length));
                if (r == null || Level(inv, r) != 0) return new NpcResult(false, "", "");
                inv.Flags[LevelFlag(r.Code)] = "1";
                return new NpcResult(true, r.TextKey("Q"), "");
            }
            if (action == ActionAnswer) return new NpcResult(false, "", "");   // ouvert par l'interface (HikeFlyDialog)
            if (action.StartsWith(ActionHint, StringComparison.Ordinal))
            {
                var r = Current(inv, action.Substring(ActionHint.Length));
                if (r == null || Level(inv, r) == 0) return new NpcResult(false, "", "");
                int next = Math.Min(Level(inv, r) + 1, MaxLevel);
                inv.Flags[LevelFlag(r.Code)] = next.ToString(System.Globalization.CultureInfo.InvariantCulture);
                return new NpcResult(true, r.TextKey(next == 2 ? "H2" : "H3"), "");
            }
            return new NpcResult(false, "", "");
        }

        /// <summary>L'énigme demandée est-elle l'énigme en cours, et son accès est-il ouvert ?</summary>
        static Riddle Current(Inventory inv, string code)
        {
            int k = CurrentIndex(inv);
            if (k < 0 || Chain[k].Code != code || !Unlocked(inv, Chain[k])) return null;
            return Chain[k];
        }
    }
}
