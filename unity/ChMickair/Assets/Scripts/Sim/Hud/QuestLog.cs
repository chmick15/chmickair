using System.Collections.Generic;

// Carnet des quêtes des personnages (lot V33-LISIBILITE) : la liste « Personnages » de l'onglet Défis. Chaque quête lit son
// drapeau dans l'inventaire (Npcs.*Quest) et en tire un état commun (ItemStatuses.OfQuestFlag) : à faire, en cours, faite,
// ou verrouillée (la lettre de Nieves attend le panier). Logique pure, testée hors Unity (sim-tests, QuestLogTests).
namespace ChMickair.Sim.Hud
{
    /// <summary>Une quête de personnage : identifiant, personnage, drapeau, clé du nom, pièces (0 : objet ou service).</summary>
    public sealed class QuestEntry
    {
        public string Id, Npc, Flag, NameKey;
        public int Coins;
        /// <summary>Drapeau qui doit valoir "done" pour que la quête s'ouvre ("" : toujours ouverte).</summary>
        public string Requires = "";
    }

    public static class QuestLog
    {
        static QuestEntry Q(string id, string npc, string flag, int coins = 0, string requires = "")
            => new QuestEntry { Id = id, Npc = npc, Flag = flag, NameKey = "V33L_Q_" + id.ToUpperInvariant(), Coins = coins, Requires = requires };

        /// <summary>Les quêtes, dans l'ordre de la vallée (Alpages, hameaux, décollages, puis les défis de personnages).</summary>
        public static List<QuestEntry> All()
        {
            var l = new List<QuestEntry>
            {
                Q("bell", "marcel", "bell_quest"),
                Q("parcel", "mathilde", "parcel_quest"),
                Q("glove", "gaspard", "glove_quest"),
                Q("photo", "elena", "photo_quest"),
                Q("venturi", "elena", "venturi_quest"),
                Q("chus", "chus", "chus_quest"),
                Q("basket", "nieves", "basket_quest"),
                Q("letter", "nieves", "letter_quest", 0, "basket_quest"),
                Q("ring", "odile", "ring_quest"),
            };
            foreach (var c in Npcs.Challenges) l.Add(Q(c.Npc, c.Npc, c.Npc + "_quest", c.Coins));
            return l;
        }

        /// <summary>État d'une quête pour cet inventaire.</summary>
        public static ItemStatus StatusOf(QuestEntry q, Inventory inv)
        {
            bool open = q.Requires == "" || inv.FlagString(q.Requires) == "done";
            return ItemStatuses.OfQuestFlag(inv.FlagString(q.Flag), open);
        }
    }
}
