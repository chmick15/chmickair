using System;
using System.Collections.Generic;
using System.Numerics;

// Les personnages de la vallée et ce qu'on peut faire avec eux.
//  - Lucie, Mickair Shop (Saint-Aile) : bâtons, crampons, forfait téléphérique (le reste est à la boutique de vol libre).
//  - Marcel, berger (alpage des Alpages) : quête de la cloche perdue.
//  - Anna, gardienne du refuge (sentier de la Brise) : échanges, renseignements.
//  - Théo, vendeur de la boutique de vol libre (Saint-Aile) : voiles, vestes, casques, gants (ShopCatalog).
//  - v26 — missions : Matylde (ex-Mathilde, hameau du Crêt) confie un colis à Ramón (décollage de la Crête du Lac) ; Gaspard
//    (hameau des Prés) perd son gant au couloir du Speedfly ; Elena (décollage du Cumulus) demande une photo aérienne
//    du Pic du Cumulus (survol détecté par HikeFlyGame, drapeau « overfly_cumulus »).
//  - v26 — conseils : Ramón donne le vent du jour au décollage, les pièges du site et la meilleure heure.
//  - v26 — services : Bruno (décollage acro) loue des bâtons (2 pièces, 1 rendue au retour).
//  - v28 — Chus (Speedfly) : défi, vol de précision Speedfly → pente-école ; Nieves (hameau des Tuiles) : barres
//    énergétiques et panier pour Odile, puis lettre rapportée (chaîne Nieves → Odile → Nieves) ; Odile (pente-école des
//    Prés) : bague perdue sur le sentier ; Sylvain (Grand Décollage du Cross) : survol du Mont Venturi (photo).
//  - v30 — six nouveaux personnages : Chusín (Saint-Aile) donne le hike & fly vers la crête du Soaring, Elias (Alpages) et
//    Adan (Cumulus) donnent un défi (durée de vol, aller-retour : mécanique « défi de PNJ », Npcs.Challenges) ; Julia (Venturi) raconte
//    l'histoire de la vallée ; Flavie (Port-Thermique) donne des conseils de site ; Lima (atterrissage du Lac) échange un
//    objet de collection contre une barre ou une gourde.
//  - v33 — fusions : Sylvain (doublon d'Elena) disparaît, son survol du Venturi passe à Elena ; les bâtons de Bruno passent à
//    Lucie (qui loue et vend) ; Bruno devient conseiller de décollage (cobra) ; les conseils du lac et des vents passent à
//    Ramón ; Flavie devient secouriste du lac. Odile se tient à l'atterrissage des Prés (chaîne Nieves → Odile < 1 h 30).
//    Gaspard offre des gants en cuir (équipement) pour son gant. HasOpenQuest : le repère « quête à faire » (Game).
//  - v33 (lot V33-ENIGMES) — Aubin, ermite conteur, hors des sentiers (RiddleRules) : une énigme par code secret, indices
//    par visite, récompense quand le code est trouvé. Apparaît sur la carte une fois rencontré.
// Chaque interaction propose des « options » (texte + action) ; l'action
// modifie l'inventaire et renvoie un message. Logique pure, testable.
namespace ChMickair.Sim
{
    /// <summary>Option de dialogue : clé de texte, argument, action à appliquer.</summary>
    public sealed class NpcOption
    {
        public string Key, Arg, Action;
        public NpcOption(string key, string arg, string action) { Key = key; Arg = arg; Action = action; }
    }

    /// <summary>Résultat d'une action : réussite, clé du message, argument.</summary>
    public readonly struct NpcResult
    {
        public readonly bool Ok;
        public readonly string MessageKey, Arg;
        public NpcResult(bool ok, string key, string arg) { Ok = ok; MessageKey = key; Arg = arg; }
    }

    public sealed class Npcs
    {
        public const float TalkRadius = 4f;
        /// <summary>Distance minimale (m) entre un personnage et un sentier.</summary>
        public const float TrailClearM = 5f;
        public static readonly string[] Shop = { "poles", "crampons", "cable_pass" };

        /// <summary>id, lieu de référence, distance, angle.</summary>
        public static readonly (string Id, string Poi, float Dist, float Deg)[] Places =
        {
            ("lucie", "saint_aile", 18f, 200f),
            ("marcel", "deco_alpages", 60f, 180f),
            ("anna", "deco_brise", 70f, 200f),
            ("vendeur", "saint_aile", 22f, 110f),
            // Julien, moniteur de l'école (v16) : devant l'école, sur terrain plat, près de l'atterrissage du Soaring
            // (150 m, à l'est) et de la Crête du Soaring (300 m). Sa maison est l'école (Building.Group = "moniteur").
            (School.MonitorId, "atterro_soaring", 150f, 110f),
            // Organisateur des compétitions (jalon 16) : abri = bâtiment des compétitions (WorldLayout, plus grand).
            (Organiser, "saint_aile", 60f, 330f),
            // Nouveaux personnages (v26) : missions, conseils et location, près des nouveaux sites.
            ("mathilde", "deco_crete_lac", 300f, 100f),
            ("ramon", "deco_crete_lac", 45f, 200f),
            ("gaspard", "deco_ecole", 200f, 250f),
            ("elena", "deco_cumulus", 60f, 120f),
            ("bruno", "deco_acro", 45f, 250f),
            // Nouveaux personnages (v28) : défi de vol, chaîne de livraisons à pied, bague perdue, survol du Venturi.
            ("chus", "deco_speedfly", 40f, 300f),
            ("nieves", "atterro_cross", 230f, 120f),
            // v33 : Odile à l'atterrissage des Prés (60 m, côté Nieves) : la chaîne Nieves → Odile → Nieves tient en moins de 1 h 30.
            ("odile", "atterro_ecole", 60f, 325f),
            // Nouveaux personnages (v30) : défis (Chusín, Elias, Adan), récits (Julia), conseils (Flavie), échanges (Lima).
            ("chusin", "saint_aile", 60f, 200f),
            ("elias", "deco_alpages", 90f, 250f),
            ("adan", "deco_cumulus", 90f, 300f),
            ("julia", "deco_mont_venturi", 130f, 40f),
            ("flavie", "port_thermique", 60f, 60f),
            ("lima", "atterro_crete_lac", 60f, 200f),
            // v33 (lot V33-REFUGE) : gardien du refuge du Cumulus, sur la terrasse (6 m à l'est du lieu).
            (RefugeRules.GuardianId, RefugeRules.PoiId, 10f, 90f),
            // v33 (lot V33-ENIGMES) : Aubin, ermite conteur, à l'écart des sentiers (forêt), à moins de 45 min de marche d'un
            // point d'accès (tests : V33EnigmesTests).
            (RiddleRules.SageId, RiddleRules.SagePoi, RiddleRules.SageDistM, RiddleRules.SageDeg),
        };

        /// <summary>Identifiant de l'organisateur des compétitions (abri agrandi : « COMPÉTITIONS · VOL LIBRE »).</summary>
        public const string Organiser = "organisateur";

        /// <summary>Vendeurs (boutique de vol libre) : Théo à Saint-Aile.</summary>
        public static readonly string[] Vendors = { "vendeur" };

        public readonly RegionData Region;
        /// <summary>id → position (au sol).</summary>
        public readonly Dictionary<string, Vector3> Positions = new Dictionary<string, Vector3>();
        /// <summary>Ids dans l'ordre de l'original (parcours déterministe).</summary>
        public readonly List<string> Ids = new List<string>();

        static readonly Vector2[] SpreadOffsets =
        {
            new Vector2(8, 0), new Vector2(-8, 0), new Vector2(0, 8), new Vector2(0, -8),
            new Vector2(0, 8.5f) + new Vector2(0, 5.5f),
        };

        public Npcs(RegionData region)
        {
            Region = region;
            foreach (var spot in Places)
            {
                var p = region.Poi(spot.Poi);
                float a = spot.Deg * SimMath.Deg2Rad;
                var xz = new Vector2(p.X, p.Z) + new Vector2(MathF.Sin(a), -MathF.Cos(a)) * spot.Dist;
                // Le gardien reste près de son refuge (sur une pente, un replat lointain le ferait changer de lieu).
                xz = FlatSpot(xz, spot.Id == RefugeRules.GuardianId ? 2f : 120f);
                Positions[spot.Id] = new Vector3(xz.X, region.Hf.HeightAt(xz.X, xz.Y), xz.Y);
                Ids.Add(spot.Id);
            }
        }

        /// <summary>Cherche, près de `xz`, l'endroit le plus plat (sur ~10 m autour : la place
        /// du chalet), hors de l'eau. Un chalet se construit sur un replat !</summary>
        public Vector2 FlatSpot(Vector2 xz, float radius)
        {
            var best = xz;
            float bestScore = float.PositiveInfinity;
            const float step = 10f;
            for (float x = -radius; x <= radius; x += step)
            {
                for (float z = -radius; z <= radius; z += step)
                {
                    var q = xz + new Vector2(x, z);
                    float h = Region.Hf.HeightAt(q.X, q.Y);
                    // Jamais sur un sentier : la bande du sentier, rendue au relief d'origine (ADR-029), est la plus plate.
                    if (h > Region.LakeLevel + 2f && Region.TrailDistance(q.X, q.Y, TrailClearM) >= TrailClearM)
                    {
                        float spread = 0f;
                        foreach (var o in SpreadOffsets)
                            spread = MathF.Max(spread, MathF.Abs(Region.Hf.HeightAt(q.X + o.X, q.Y + o.Y) - h));
                        float score = spread + new Vector2(x, z).Length() * 0.01f;
                        if (score < bestScore)
                        {
                            bestScore = score;
                            best = q;
                        }
                    }
                }
            }
            return best;
        }

        public string Nearest(Vector3 pos)
        {
            foreach (var id in Ids)
                if (Vector3.Distance(Positions[id], pos) <= TalkRadius) return id;
            return "";
        }

        /// <summary>Options proposées selon l'avancement.</summary>
        public List<NpcOption> Options(string npc, Inventory inv, float hour = 12f)
        {
            var o = new List<NpcOption>();
            switch (npc)
            {
                case RefugeRules.GuardianId:
                    // v33 : services du refuge (nuit, petit déjeuner) selon l'heure ; GameHikeFly les exécute (énergie, horloge).
                    foreach (var (key, action) in RefugeRules.GuardianOptions(hour))
                        o.Add(new NpcOption(key, "", action));
                    break;
                case "lucie":
                    foreach (var g in Shop)
                        if (!inv.HasGear(g)) o.Add(new NpcOption("NPC_BUY", g, "buy:" + g));
                    o.Add(new NpcOption("NPC_BUY_WATER", "", "buy_water"));
                    // v33 : location de bâtons (ex-Bruno) : seulement si l'on n'a pas déjà ses bâtons (achetés ou loués).
                    if (!inv.HasGear("poles")) o.Add(new NpcOption("NPC_BRUNO_RENT", "", "rent_poles"));
                    else if (PolesRented(inv)) o.Add(new NpcOption("NPC_BRUNO_RETURN", "", "return_poles"));
                    break;
                case "marcel":
                {
                    string q = inv.FlagString("bell_quest");
                    if (q == "") o.Add(new NpcOption("NPC_MARCEL_ACCEPT", "", "bell_accept"));
                    else if (q == "active" && inv.Count("bell") > 0) o.Add(new NpcOption("NPC_MARCEL_SHOW", "", "bell_done"));
                    break;
                }
                case "anna":
                    // Batterie : une seule récompense (v17) ; ensuite l'option disparaît.
                    if (inv.Count("battery") > 0 && !inv.HasFlag("battery_paid")) o.Add(new NpcOption("NPC_ANNA_BATTERY", "", "give_battery"));
                    if (inv.Count("cord") > 0 && !inv.HasFlag("corniche_hint")) o.Add(new NpcOption("NPC_ANNA_CORD", "", "give_cord"));
                    o.Add(new NpcOption("NPC_BUY_WATER", "", "buy_water"));
                    break;
                case "vendeur":
                    o.Add(new NpcOption("SHOP_OPEN", "", ShopAction));
                    break;
                case "mathilde":
                    if (ParcelQuest(inv) == "") o.Add(new NpcOption("NPC_MATHILDE_TAKE", "", "parcel_take"));
                    break;
                case "ramon":
                    o.Add(new NpcOption("NPC_RAMON_WIND", "", "advice_wind"));
                    o.Add(new NpcOption("NPC_RAMON_TRAPS", "", "advice_traps"));
                    o.Add(new NpcOption("NPC_RAMON_HOUR", "", "advice_hour"));
                    // v33 : conseils du lac et des vents du col (ex-Flavie).
                    o.Add(new NpcOption("NPC_FLAVIE_ADVICE_LAKE", "", "advice_lake"));
                    o.Add(new NpcOption("NPC_FLAVIE_ADVICE_VENTS", "", "advice_vents"));
                    if (inv.Count("parcel") > 0) o.Add(new NpcOption("NPC_RAMON_PARCEL", "", "parcel_give"));
                    break;
                case "gaspard":
                    if (GloveQuest(inv) == "") o.Add(new NpcOption("NPC_GASPARD_ACCEPT", "", "glove_accept"));
                    else if (GloveQuest(inv) == "active" && inv.Count("lost_glove") > 0) o.Add(new NpcOption("NPC_GASPARD_SHOW", "", "glove_done"));
                    break;
                case "elena":
                    // v33 : deux sommets (Cumulus, Venturi) ; le survol du Venturi était celui de Sylvain.
                    if (PhotoQuest(inv) == "") o.Add(new NpcOption("NPC_ELENA_ACCEPT", "", "photo_accept"));
                    else if (PhotoQuest(inv) == "active" && inv.HasFlag(OverflyFlag)) o.Add(new NpcOption("NPC_ELENA_SHOW", "", "photo_done"));
                    if (VenturiQuest(inv) == "") o.Add(new NpcOption("V33P_ELENA_VENTURI_ACCEPT", "", "venturi_accept"));
                    else if (VenturiQuest(inv) == "active" && inv.HasFlag(VenturiOverflyFlag)) o.Add(new NpcOption("V33P_ELENA_VENTURI_SHOW", "", "venturi_done"));
                    break;
                case "bruno":
                    // v33 : conseiller de décollage (la location est passée à Lucie).
                    o.Add(new NpcOption("V33P_BRUNO_TECH", "", "tech_cobra"));
                    break;
                case "chus":
                    if (ChusQuest(inv) == "") o.Add(new NpcOption("NPC_CHUS_ACCEPT", "", "chus_accept"));
                    else if (ChusQuest(inv) == "active" && new MissionProgress(inv.Flags).MissionDone(ChusMission))
                        o.Add(new NpcOption("NPC_CHUS_SHOW", "", "chus_done"));
                    break;
                case "nieves":
                    if (BasketQuest(inv) == "") o.Add(new NpcOption("NPC_NIEVES_BASKET", "", "basket_take"));
                    if (LetterQuest(inv) == "carry" && inv.Count("letter") > 0) o.Add(new NpcOption("NPC_NIEVES_LETTER_GIVE", "", "letter_give"));
                    o.Add(new NpcOption("NPC_NIEVES_BAR", "", "buy_bar"));
                    break;
                case "odile":
                    if (BasketQuest(inv) == "carry" && inv.Count("basket") > 0) o.Add(new NpcOption("NPC_ODILE_BASKET_GIVE", "", "basket_give"));
                    if (RingQuest(inv) == "") o.Add(new NpcOption("NPC_ODILE_RING_ACCEPT", "", "ring_accept"));
                    else if (RingQuest(inv) == "active" && inv.Count("lost_ring") > 0) o.Add(new NpcOption("NPC_ODILE_RING_SHOW", "", "ring_done"));
                    break;
                case "chusin":
                case "elias":
                case "adan":
                    ChallengeOptions(npc, inv, o);
                    break;
                case "julia":
                    o.Add(new NpcOption("NPC_JULIA_LORE_VALLEY", "", "lore_valley"));
                    o.Add(new NpcOption("NPC_JULIA_LORE_SECRET", "", "lore_secret"));
                    break;
                case "flavie":
                    // v33 : secouriste du lac (les conseils de site sont passés à Ramón).
                    o.Add(new NpcOption("V33P_FLAVIE_RESCUE", "", "rescue_tips"));
                    break;
                case RiddleRules.SageId:
                    // v33 : énigmes des codes secrets (récompense, énigme à demander, indice suivant).
                    RiddleRules.AddOptions(o, inv);
                    break;
                case "lima":
                    if (inv.Count("postcard") > 0) o.Add(new NpcOption("NPC_LIMA_TRADE_POSTCARD", "", "trade_postcard"));
                    if (inv.Count("quartz") > 0) o.Add(new NpcOption("NPC_LIMA_TRADE_QUARTZ", "", "trade_quartz"));
                    break;
                case Organiser:
                    o.Add(new NpcOption("NPC_COMP_LIST", "", "comp_list"));
                    o.Add(new NpcOption("NPC_COMP_RESULTS", "", "comp_results"));
                    foreach (var d in CompetitionCatalog.All())
                        if (!new CompetitionProgress(inv.Flags).Registered(d.Id))
                            o.Add(new NpcOption("CP_REG_" + d.Id.ToUpperInvariant(), "", "comp_reg:" + d.Id));
                    break;
            }
            return o;
        }

        /// <summary>Action d'une option « ouvrir la boutique » (ouverte par l'interface, pas par Apply).</summary>
        public const string ShopAction = "shop";

        /// <summary>Accueil du vendeur selon le niveau du pilote (ShopCatalog.Level) : l'école d'abord.</summary>
        public static string ShopGreeting(Inventory inv) => "SHOP_HELLO_" + ShopCatalog.Level(inv);

        /// <summary>Phrase d'accueil (clé de texte) selon l'avancement.</summary>
        public string Greeting(string npc, Inventory inv)
        {
            switch (npc)
            {
                case "lucie": return "V33P_LUCIE_HELLO";
                case "marcel":
                {
                    string q = inv.FlagString("bell_quest");
                    if (q == "done") return "NPC_MARCEL_THANKS";
                    if (q == "active") return "NPC_MARCEL_WAITING";
                    return "V33P_MARCEL_HELLO";
                }
                case "anna": return "NPC_ANNA_HELLO";
                case "mathilde":
                {
                    string q = ParcelQuest(inv);
                    return q == "done" ? "NPC_MATHILDE_THANKS" : q == "carry" ? "NPC_MATHILDE_WAITING" : "NPC_MATHILDE_HELLO";
                }
                case "ramon": return "NPC_RAMON_HELLO";
                case "gaspard":
                {
                    string q = GloveQuest(inv);
                    return q == "done" ? "NPC_GASPARD_THANKS" : q == "active" ? "NPC_GASPARD_WAITING" : "V33P_GASPARD_HELLO";
                }
                case "elena": return ElenaGreeting(inv);
                case "bruno": return "V33P_BRUNO_HELLO";
                case "chus":
                {
                    string q = ChusQuest(inv);
                    return q == "done" ? "NPC_CHUS_THANKS" : q == "active" ? "NPC_CHUS_WAITING" : "NPC_CHUS_HELLO";
                }
                case "nieves":
                {
                    if (LetterQuest(inv) == "done") return "NPC_NIEVES_THANKS";
                    if (LetterQuest(inv) == "carry") return "NPC_NIEVES_LETTER_WAIT";
                    return BasketQuest(inv) == "carry" ? "NPC_NIEVES_WAITING" : "NPC_NIEVES_HELLO";
                }
                case "odile":
                {
                    if (RingQuest(inv) == "done") return "NPC_ODILE_THANKS";
                    if (RingQuest(inv) == "active") return "NPC_ODILE_RING_WAIT";
                    return "NPC_ODILE_HELLO";
                }
                case "chusin":
                case "elias":
                case "adan":
                    return ChallengeGreeting(npc, inv);
                case "julia": return "NPC_JULIA_HELLO";
                case "flavie": return "V33P_FLAVIE_HELLO";
                case "lima": return "NPC_LIMA_HELLO";
                case RiddleRules.SageId: return RiddleRules.Greeting(inv);
                case "vendeur": return ShopGreeting(inv);
                case Organiser: return "V33P_ORG_HELLO";
                case RefugeRules.GuardianId: return "V33R_GUARDIAN_HELLO";
            }
            return "";
        }

        // --- Missions et services de v26 (drapeaux de l'inventaire) --------------------------------------------------------

        /// <summary>Drapeau posé par HikeFlyGame quand le pilote survole le Pic du Cumulus (≤ 150 m, 60 m au-dessus).</summary>
        public const string OverflyFlag = "overfly_cumulus";

        /// <summary>Colis de Matylde : "" (pas encore confié), "carry" (à remettre à Ramón), "done".</summary>
        public static string ParcelQuest(Inventory inv) => inv.FlagString("parcel_quest");
        /// <summary>Gant de Gaspard : "", "active" (à retrouver), "done".</summary>
        public static string GloveQuest(Inventory inv) => inv.FlagString("glove_quest");
        /// <summary>Photo d'Elena : "", "active" (survoler le Cumulus), "done".</summary>
        public static string PhotoQuest(Inventory inv) => inv.FlagString("photo_quest");
        /// <summary>Bâtons loués à Bruno (et non achetés) : à rendre pour 1 pièce.</summary>
        public static bool PolesRented(Inventory inv) => inv.FlagString("poles_rent") == "rented";

        // --- Personnages de v28 (drapeaux de l'inventaire ; un drapeau absent vaut "", donc les anciennes sauvegardes restent valides)

        /// <summary>Survol du Mont Venturi (Sylvain) : même règle que le Cumulus (HikeFlyGame.FlightStep).</summary>
        public const string VenturiOverflyFlag = "overfly_venturi";
        /// <summary>Sommets à survoler pour une photo : (lieu, drapeau posé par HikeFlyGame.FlightStep).</summary>
        public static readonly (string Poi, string Flag)[] Overflights =
        {
            ("pic_cumulus", OverflyFlag),
            ("mont_venturi", VenturiOverflyFlag),
        };
        /// <summary>Vol de précision de Chus (mission du catalogue) : à réussir pour toucher la récompense du défi.</summary>
        public const string ChusMission = "precision_ecole";
        /// <summary>Quête de Chus : "", "active", "done".</summary>
        public static string ChusQuest(Inventory inv) => inv.FlagString("chus_quest");
        /// <summary>Panier de Nieves pour Odile : "", "carry" (à porter), "done".</summary>
        public static string BasketQuest(Inventory inv) => inv.FlagString("basket_quest");
        /// <summary>Lettre d'Odile pour Nieves (chaîne) : "", "carry", "done".</summary>
        public static string LetterQuest(Inventory inv) => inv.FlagString("letter_quest");
        /// <summary>Bague perdue d'Odile, sur le sentier : "", "active" (à retrouver), "done".</summary>
        public static string RingQuest(Inventory inv) => inv.FlagString("ring_quest");
        /// <summary>Photo du Venturi de Sylvain : "", "active" (survoler le Venturi), "done".</summary>
        public static string VenturiQuest(Inventory inv) => inv.FlagString("venturi_quest");

        /// <summary>Modèle des gants offerts par Gaspard (boutique : ShopSlot.Gloves, cuir).</summary>
        public const string GaspardGloveModel = "gloves_cuir";

        /// <summary>Accueil d'Elena selon ses deux photos (Cumulus, Venturi) : demandée, en cours, ou faite.</summary>
        public static string ElenaGreeting(Inventory inv)
        {
            string p = PhotoQuest(inv), v = VenturiQuest(inv);
            if (p == "done" && v == "done") return "NPC_ELENA_THANKS";
            if (p == "active" && v == "active") return "V33P_ELENA_WAITING_BOTH";
            if (p == "active") return "NPC_ELENA_WAITING";
            if (v == "active") return "V33P_ELENA_VENTURI_WAITING";
            if (p == "done") return "V33P_ELENA_HELLO_VENTURI";
            if (v == "done") return "V33P_ELENA_HELLO_CUMULUS";
            return "V33P_ELENA_HELLO";
        }

        // --- Repère « quête à faire » (v33) ---------------------------------------------------------------------------------

        /// <summary>Actions qui concernent une mission ou un défi (accepter, remettre, montrer) : c'est ce que le repère signale.</summary>
        public static bool IsQuestAction(string action)
        {
            if (action == null) return false;
            if (action.StartsWith(AcceptPrefix, StringComparison.Ordinal) || action.StartsWith(DonePrefix, StringComparison.Ordinal)) return true;
            // v33 : une énigme à poser ou une récompense à prendre (Aubin) ; un indice en cours n'est pas une quête.
            if (action.StartsWith(RiddleRules.ActionAsk, StringComparison.Ordinal) || action == RiddleRules.ActionReward) return true;
            switch (action)
            {
                case "parcel_take": case "parcel_give":
                case "bell_accept": case "bell_done":
                case "glove_accept": case "glove_done":
                case "photo_accept": case "photo_done":
                case "venturi_accept": case "venturi_done":
                case "chus_accept": case "chus_done":
                case "basket_take": case "basket_give": case "letter_give":
                case "ring_accept": case "ring_done":
                    return true;
            }
            return false;
        }

        /// <summary>Vrai s'il reste quelque chose à faire avec ce personnage : une mission ou un défi à prendre, ou une
        /// remise (colis, bague, photo…) possible maintenant. Le repère de la vallée et de la carte se base sur ce test.
        /// Une mission en cours sans rien à remettre ici ne compte pas.</summary>
        public bool HasOpenQuest(string npc, Inventory inv)
        {
            foreach (var option in Options(npc, inv))
                if (IsQuestAction(option.Action)) return true;
            return false;
        }

        // --- Personnages de v30 : défis (mécanique commune), récits, conseils et échanges ----------------------------------

        /// <summary>Défis donnés par un personnage : (personnage, mission du catalogue, pièces de la récompense). Chaque
        /// défi suit le même chemin que celui de Chus : accepter (drapeau « <perso>_quest » = active), réussir la mission,
        /// revenir la montrer (récompense, drapeau « done »).</summary>
        public static readonly (string Npc, string Mission, int Coins)[] Challenges =
        {
            ("chusin", "hike_soaring", 10),
            ("elias", "duree_alpages_600", 8),
            ("adan", "aller_retour_cumulus", 12),
        };

        const string AcceptPrefix = "challenge_accept:", DonePrefix = "challenge_done:";

        /// <summary>Défi d'un personnage, ou null.</summary>
        public static (string Npc, string Mission, int Coins)? ChallengeOf(string npc)
        {
            foreach (var c in Challenges) if (c.Npc == npc) return c;
            return null;
        }

        /// <summary>État du défi d'un personnage : "", "active" ou "done".</summary>
        public static string ChallengeQuest(Inventory inv, string npc) => inv.FlagString(npc + "_quest");

        static string ChallengeKey(string npc) => "NPC_" + npc.ToUpperInvariant();

        static void ChallengeOptions(string npc, Inventory inv, List<NpcOption> o)
        {
            var c = ChallengeOf(npc);
            if (c == null) return;
            string q = ChallengeQuest(inv, npc);
            if (q == "") o.Add(new NpcOption(ChallengeKey(npc) + "_ACCEPT", "", AcceptPrefix + npc));
            else if (q == "active" && new MissionProgress(inv.Flags).MissionDone(c.Value.Mission))
                o.Add(new NpcOption(ChallengeKey(npc) + "_SHOW", "", DonePrefix + npc));
        }

        static string ChallengeGreeting(string npc, Inventory inv)
        {
            switch (ChallengeQuest(inv, npc))
            {
                case "done": return ChallengeKey(npc) + "_THANKS";
                case "active": return ChallengeKey(npc) + "_WAITING";
                default: return ChallengeKey(npc) + "_HELLO";
            }
        }

        static NpcResult ApplyChallenge(string action, Inventory inv)
        {
            if (action.StartsWith(AcceptPrefix, StringComparison.Ordinal))
            {
                string npc = action.Substring(AcceptPrefix.Length);
                if (ChallengeOf(npc) == null || ChallengeQuest(inv, npc) != "") return new NpcResult(false, "", "");
                inv.Flags[npc + "_quest"] = "active";
                return new NpcResult(true, ChallengeKey(npc) + "_QUEST", "");
            }
            string id = action.Substring(DonePrefix.Length);
            var c = ChallengeOf(id);
            if (c == null || ChallengeQuest(inv, id) != "active" || !new MissionProgress(inv.Flags).MissionDone(c.Value.Mission))
                return new NpcResult(false, "", "");
            inv.Flags[id + "_quest"] = "done";
            inv.Add("coin", c.Value.Coins);
            return new NpcResult(true, ChallengeKey(id) + "_REWARD", "");
        }

        /// <summary>Applique une action. `discovered` = ids des décollages secrets révélés.</summary>
        public NpcResult Apply(string action, Inventory inv, ISet<string> discovered)
        {
            if (action.StartsWith(AcceptPrefix, StringComparison.Ordinal) || action.StartsWith(DonePrefix, StringComparison.Ordinal))
                return ApplyChallenge(action, inv);
            // v33 : énigmes d'Aubin (demander, indice, récompense).
            if (action.StartsWith("riddle_", StringComparison.Ordinal)) return RiddleRules.Apply(action, inv);
            if (action.StartsWith("buy:", StringComparison.Ordinal))
            {
                string g = action.Substring(4);
                int price = ItemCatalog.Get(g).Price ?? 0;
                if (inv.HasGear(g)) return new NpcResult(false, "NPC_ALREADY", g);
                if (!inv.Spend(price)) return new NpcResult(false, "NPC_NO_MONEY", price.ToString());
                inv.Add(g);
                return new NpcResult(true, "NPC_BOUGHT", g);
            }
            // Services du refuge : exécutés par le jeu (énergie, horloge, sauvegarde), voir RefugeRules.
            if (action.StartsWith("refuge_", StringComparison.Ordinal)) return new NpcResult(false, "", "");
            if (action.StartsWith("comp_reg:", StringComparison.Ordinal))
            {
                var def = CompetitionCatalog.Find(action.Substring(9));
                if (def == null) return new NpcResult(false, "", "");
                if (!new MissionProgress(inv.Flags).HasLicence(def.Licence)) return new NpcResult(false, "CP_REG_NO_LICENCE", "");
                var prog = new CompetitionProgress(inv.Flags);
                if (prog.Registered(def.Id)) return new NpcResult(false, "CP_REG_ALREADY", "");
                prog.Register(def.Id);
                return new NpcResult(true, "CP_REG_OK", "");
            }
            switch (action)
            {
                case "buy_water":
                    if (!inv.CanCarry("water")) return new NpcResult(false, "NPC_BAG_FULL", "");
                    if (!inv.Spend(1)) return new NpcResult(false, "NPC_NO_MONEY", "1");
                    inv.Add("water");
                    return new NpcResult(true, "NPC_BOUGHT", "water");
                case "bell_accept":
                    inv.Flags["bell_quest"] = "active";
                    return new NpcResult(true, "V33P_MARCEL_QUEST", "");
                case "bell_done":
                    inv.Flags["bell_quest"] = "done";
                    inv.Add("coin", 10);
                    inv.Add("thermal_map");
                    discovered.Add("secret_balcon");
                    return new NpcResult(true, "NPC_MARCEL_REWARD", "");
                case "give_battery":
                    if (inv.HasFlag("battery_paid")) return new NpcResult(false, "", "");
                    inv.Remove("battery");
                    inv.Flags["battery_paid"] = true;
                    inv.Add("coin", 4);
                    return new NpcResult(true, "NPC_ANNA_THANKS_BATTERY", "");
                case "give_cord":
                    inv.Remove("cord");
                    inv.Flags["corniche_hint"] = true;
                    discovered.Add("secret_corniche");
                    return new NpcResult(true, "NPC_ANNA_THANKS_CORD", "");
                case "parcel_take":
                    if (ParcelQuest(inv) != "" || inv.Count("parcel") > 0) return new NpcResult(false, "", "");
                    if (!inv.Add("parcel")) return new NpcResult(false, "NPC_BAG_FULL", "");
                    inv.Flags["parcel_quest"] = "carry";
                    return new NpcResult(true, "NPC_MATHILDE_GIVEN", "");
                case "parcel_give":
                    if (inv.Count("parcel") == 0) return new NpcResult(false, "", "");
                    inv.Remove("parcel");
                    inv.Flags["parcel_quest"] = "done";
                    inv.Add("coin", 6);
                    return new NpcResult(true, "NPC_RAMON_THANKS_PARCEL", "");
                case "advice_wind":
                    // Le texte du vent est composé côté jeu (il dépend de la météo) : HikeFlyGame le place dans Arg.
                    return new NpcResult(true, "NPC_RAMON_WIND_TEXT", "");
                case "advice_traps":
                    return new NpcResult(true, "NPC_RAMON_TRAPS_TEXT", "");
                case "advice_hour":
                    return new NpcResult(true, "NPC_RAMON_HOUR_TEXT", "");
                case "glove_accept":
                    inv.Flags["glove_quest"] = "active";
                    return new NpcResult(true, "NPC_GASPARD_QUEST", "");
                case "glove_done":
                    if (inv.Count("lost_glove") == 0) return new NpcResult(false, "", "");
                    // Objet de collection : retiré de la liste (sinon il compterait dans la vitrine).
                    inv.Items.Remove("lost_glove");
                    inv.Flags["glove_quest"] = "done";
                    // v33 : une récompense qui sert la suite (gants en cuir, équipement de la boutique), offerts sans frais.
                    if (inv.OwnsModel(GaspardGloveModel))
                    {
                        inv.Add("coin", 10);
                        return new NpcResult(true, "V33P_GASPARD_REWARD_COINS", "");
                    }
                    inv.GrantArticle(ShopCatalog.ArticleId(GaspardGloveModel, ClothingRange.Find(GaspardGloveModel).Colours[0].Key));
                    return new NpcResult(true, "V33P_GASPARD_REWARD_GLOVES", "");
                case "photo_accept":
                    inv.Flags["photo_quest"] = "active";
                    return new NpcResult(true, "V33D_ELENA_QUEST", "");
                case "photo_done":
                    if (PhotoQuest(inv) != "active" || !inv.HasFlag(OverflyFlag)) return new NpcResult(false, "", "");
                    inv.Flags["photo_quest"] = "done";
                    inv.Add("coin", 8);
                    return new NpcResult(true, "NPC_ELENA_REWARD", "");
                case "rent_poles":
                    if (inv.HasGear("poles")) return new NpcResult(false, "", "");
                    if (!inv.Spend(2)) return new NpcResult(false, "NPC_NO_MONEY", "2");
                    inv.Add("poles");
                    inv.Flags["poles_rent"] = "rented";
                    return new NpcResult(true, "NPC_BRUNO_RENTED", "");
                case "return_poles":
                    if (!PolesRented(inv)) return new NpcResult(false, "", "");
                    inv.Gear.Remove("poles");
                    inv.Flags["poles_rent"] = "returned";
                    inv.Add("coin", 1);
                    return new NpcResult(true, "NPC_BRUNO_RETURNED", "");
                case "chus_accept":
                    if (ChusQuest(inv) != "") return new NpcResult(false, "", "");
                    inv.Flags["chus_quest"] = "active";
                    return new NpcResult(true, "NPC_CHUS_QUEST", "");
                case "chus_done":
                    if (ChusQuest(inv) != "active" || !new MissionProgress(inv.Flags).MissionDone(ChusMission)) return new NpcResult(false, "", "");
                    inv.Flags["chus_quest"] = "done";
                    inv.Add("coin", 4);
                    return new NpcResult(true, "NPC_CHUS_REWARD", "");
                case "buy_bar":
                    if (!inv.CanCarry("bar")) return new NpcResult(false, "NPC_BAG_FULL", "");
                    if (!inv.Spend(2)) return new NpcResult(false, "NPC_NO_MONEY", "2");
                    inv.Add("bar");
                    return new NpcResult(true, "NPC_BOUGHT", "bar");
                case "basket_take":
                    if (BasketQuest(inv) != "" || inv.Count("basket") > 0) return new NpcResult(false, "", "");
                    if (!inv.Add("basket")) return new NpcResult(false, "NPC_BAG_FULL", "");
                    inv.Flags["basket_quest"] = "carry";
                    return new NpcResult(true, "NPC_NIEVES_BASKET_GIVEN", "");
                case "basket_give":
                    if (BasketQuest(inv) != "carry" || inv.Count("basket") == 0) return new NpcResult(false, "", "");
                    if (!inv.CanCarry("letter")) return new NpcResult(false, "NPC_BAG_FULL", "");
                    inv.Remove("basket");
                    inv.Flags["basket_quest"] = "done";
                    inv.Add("letter");
                    inv.Flags["letter_quest"] = "carry";
                    inv.Add("coin", 6);
                    return new NpcResult(true, "NPC_ODILE_BASKET_THANKS", "");
                case "letter_give":
                    if (LetterQuest(inv) != "carry" || inv.Count("letter") == 0) return new NpcResult(false, "", "");
                    inv.Remove("letter");
                    inv.Flags["letter_quest"] = "done";
                    inv.Add("coin", 8);
                    return new NpcResult(true, "NPC_NIEVES_LETTER_THANKS", "");
                case "ring_accept":
                    if (RingQuest(inv) != "") return new NpcResult(false, "", "");
                    inv.Flags["ring_quest"] = "active";
                    return new NpcResult(true, "NPC_ODILE_RING_QUEST", "");
                case "ring_done":
                    if (RingQuest(inv) != "active" || inv.Count("lost_ring") == 0) return new NpcResult(false, "", "");
                    // Objet de collection : retiré de la liste, comme le gant de Gaspard.
                    inv.Items.Remove("lost_ring");
                    inv.Flags["ring_quest"] = "done";
                    inv.Add("coin", 7);
                    return new NpcResult(true, "NPC_ODILE_RING_REWARD", "");
                case "venturi_accept":
                    if (VenturiQuest(inv) != "") return new NpcResult(false, "", "");
                    inv.Flags["venturi_quest"] = "active";
                    return new NpcResult(true, "V33P_ELENA_VENTURI_QUEST", "");
                case "venturi_done":
                    if (VenturiQuest(inv) != "active" || !inv.HasFlag(VenturiOverflyFlag)) return new NpcResult(false, "", "");
                    inv.Flags["venturi_quest"] = "done";
                    inv.Add("coin", 8);
                    return new NpcResult(true, "V33P_ELENA_VENTURI_REWARD", "");
                // v30 : récits (Julia), conseils de site (Flavie), échanges d'objets de collection (Lima).
                // v33 : conseil de décollage (Bruno), conseils de secours (Flavie).
                case "tech_cobra": return new NpcResult(true, "V33P_BRUNO_TECH_TEXT", "");
                case "rescue_tips": return new NpcResult(true, "V33P_FLAVIE_RESCUE_TEXT", "");
                case "lore_valley": return new NpcResult(true, "NPC_JULIA_LORE_VALLEY_TEXT", "");
                case "lore_secret": return new NpcResult(true, "NPC_JULIA_LORE_SECRET_TEXT", "");
                case "advice_lake": return new NpcResult(true, "NPC_FLAVIE_ADVICE_LAKE_TEXT", "");
                case "advice_vents": return new NpcResult(true, "NPC_FLAVIE_ADVICE_VENTS_TEXT", "");
                case "trade_postcard":
                    if (inv.Count("postcard") == 0) return new NpcResult(false, "", "");
                    if (!inv.CanCarry("bar")) return new NpcResult(false, "NPC_BAG_FULL", "");
                    inv.Remove("postcard");
                    inv.Add("bar");
                    return new NpcResult(true, "NPC_LIMA_TRADED", "");
                case "trade_quartz":
                    if (inv.Count("quartz") == 0) return new NpcResult(false, "", "");
                    if (!inv.CanCarry("water")) return new NpcResult(false, "NPC_BAG_FULL", "");
                    inv.Remove("quartz");
                    inv.Add("water");
                    return new NpcResult(true, "NPC_LIMA_TRADED", "");
            }
            return new NpcResult(false, "", "");
        }
    }
}
