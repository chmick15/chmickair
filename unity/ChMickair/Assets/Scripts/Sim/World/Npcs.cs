using System;
using System.Collections.Generic;
using System.Numerics;

// Les personnages de la vallée et ce qu'on peut faire avec eux.
//  - Lucie, Mickair Shop (Saint-Aile) : bâtons, crampons, forfait téléphérique (le reste est à la boutique de vol libre).
//  - Marcel, berger (alpage des Alpages) : quête de la cloche perdue.
//  - Anna, gardienne du refuge (sentier de la Brise) : échanges, renseignements.
//  - Théo, vendeur de la boutique de vol libre (Saint-Aile) : voiles, vestes, casques, gants (ShopCatalog).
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
                xz = FlatSpot(xz, 120f);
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
        public List<NpcOption> Options(string npc, Inventory inv)
        {
            var o = new List<NpcOption>();
            switch (npc)
            {
                case "lucie":
                    foreach (var g in Shop)
                        if (!inv.HasGear(g)) o.Add(new NpcOption("NPC_BUY", g, "buy:" + g));
                    o.Add(new NpcOption("NPC_BUY_WATER", "", "buy_water"));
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
                case "lucie": return "NPC_LUCIE_HELLO";
                case "marcel":
                {
                    string q = inv.FlagString("bell_quest");
                    if (q == "done") return "NPC_MARCEL_THANKS";
                    if (q == "active") return "NPC_MARCEL_WAITING";
                    return "NPC_MARCEL_HELLO";
                }
                case "anna": return "NPC_ANNA_HELLO";
                case "vendeur": return ShopGreeting(inv);
                case Organiser: return "COMP_HELLO";
            }
            return "";
        }

        /// <summary>Applique une action. `discovered` = ids des décollages secrets révélés.</summary>
        public NpcResult Apply(string action, Inventory inv, ISet<string> discovered)
        {
            if (action.StartsWith("buy:", StringComparison.Ordinal))
            {
                string g = action.Substring(4);
                int price = ItemCatalog.Get(g).Price ?? 0;
                if (inv.HasGear(g)) return new NpcResult(false, "NPC_ALREADY", g);
                if (!inv.Spend(price)) return new NpcResult(false, "NPC_NO_MONEY", price.ToString());
                inv.Add(g);
                return new NpcResult(true, "NPC_BOUGHT", g);
            }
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
                    return new NpcResult(true, "NPC_MARCEL_QUEST", "");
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
            }
            return new NpcResult(false, "", "");
        }
    }
}
