using System;
using System.Collections.Generic;
using System.IO;

// Le sac du pilote et sa progression.
//
// Deux modes (réglage) :
//   Simple   — on emporte tout, le poids ne compte pas ;
//   Backpack — sac limité à MaxPackKg (matériel de vol compris) ; le poids total alourdit la marche (fatigue).
// Le poids porté = les articles équipés (voile, sellette, vêtements), les accessoires possédés, le matériel de
// marche, et les objets du sac. Les objets de collection ne pèsent rien (rangés à la maison, vitrine). Les objets
// abandonnés sur place (Dropped) restent dans la région où on les a laissés.
// Prix : un prix par modèle (ShopCatalog.PriceWith, selon ce qu'on possède : PriceOf). Vente : la moitié de ce qu'il
// coûterait à racheter (SellPriceOf) ; prix propre pour un objet (ItemDef.Sell).
// Sauvegarde : JSON (le moteur fournit le chemin, ex. Application.persistentDataPath ; dans le navigateur : stockage local).
namespace ChMickair.Sim
{
    public enum InventoryMode { Simple, Backpack }

    /// <summary>Objet abandonné sur place : identifiant, lieu (id de région) et position (x, z) dans le monde.</summary>
    public sealed class DroppedItem
    {
        public string Region = "", Id = "";
        public float X, Z;
    }

    public sealed class Inventory
    {
        /// <summary>Charge maximale du sac (mode limité), matériel de vol porté compris. Le matériel de vol le plus lourd
        /// avec la tenue de marche de départ doit rester sous cette limite − 3 kg (sinon il ne reste plus de place pour
        /// le reste) : voir sim-tests ShopLotSixTests.</summary>
        public const float MaxPackKg = 18f;
        /// <summary>Nom du fichier de sauvegarde (à placer dans le dossier de données du joueur).</summary>
        public const string SaveFileName = "progress.json";
        /// <summary>Gourde : l'eau rend 50 % d'énergie de plus.</summary>
        public const float FlaskEnergyMult = 1.5f;

        public event Action Changed;
        /// <summary>Message pour le joueur (clé de texte, argument).</summary>
        public event Action<string, string> Message;

        public enum BuyResult { Ok, Owned, NoMoney, Secret }
        public enum SellResult { Ok, NotOwned, Worn, NotSellable }

        /// <summary>v34 (multijoueur, récompenses gelées) : vrai pendant une session en ligne. Plus aucun gain ni dépense ni achat,
        /// plus aucune écriture dans progress.json (voir `CanPersist` et `OnlineEconomyGuard`) : les gains restent l'affaire du solo.</summary>
        public bool SessionReadOnly;
        /// <summary>La sauvegarde peut-elle être écrite ? Faux pendant une session en ligne.</summary>
        public bool CanPersist => !SessionReadOnly;

        public InventoryMode Mode = InventoryMode.Simple;
        /// <summary>id → nombre (utilitaires, collection).</summary>
        public Dictionary<string, int> Items = new Dictionary<string, int>();
        /// <summary>Matériel de marche possédé (bâtons, crampons, passe du téléphérique, carte du berger).</summary>
        public HashSet<string> Gear = new HashSet<string>();
        public int Coins;
        /// <summary>Articles de la boutique possédés (ids de ShopCatalog) : un exemplaire de voile, un coloris de vêtement,
        /// un accessoire. Un coloris non possédé n'apparaît ni dans l'équipement ni dans le sac.</summary>
        public HashSet<string> Articles = new HashSet<string>();
        /// <summary>Article équipé par emplacement (clé ShopCatalog.SlotKey) ; absent = article de départ.</summary>
        public Dictionary<string, string> WornItems = new Dictionary<string, string>();
        /// <summary>Objets abandonnés sur place, par région : ramassables plus tard.</summary>
        public List<DroppedItem> Dropped = new List<DroppedItem>();
        /// <summary>Progression : quêtes, sommets visités, etc. Valeurs compatibles JSON
        /// (string, bool, double, Dictionary&lt;string, object&gt;). Clés connues :
        /// "bell_quest" ("" | "active" | "done"), "corniche_hint" (bool),
        /// "taken" (clés des pièces déjà ramassées → true).</summary>
        public Dictionary<string, object> Flags = new Dictionary<string, object>();

        /// <summary>Le pilote (v22) : nom (16 caractères au plus) et apparence (Homme ou Femme). Absents d'une sauvegarde
        /// d'avant la v22 : valeurs par défaut (voir PilotProfile).</summary>
        public string PilotName = PilotProfile.DefaultName;
        public PilotSex PilotSex = PilotSex.Man;

        /// <summary>Le vélo est débloqué (easter egg « bicicleta », drapeau « bicicleta » de la progression).</summary>
        public bool BikeUnlocked => Flags.TryGetValue("bicicleta", out var v) && v is bool b && b;

        public void UnlockBike()
        {
            if (BikeUnlocked) return;
            Flags["bicicleta"] = true;
            Changed?.Invoke();
        }

        // --- Temps de jeu, pièces qui reviennent, lieux payés (v25) ---------------------

        /// <summary>Temps de jeu (s) : temps simulé de la Vallée (menus et pauses exclus), trajets accélérés et passages
        /// sautés compris. Persisté : les réapparitions de pièces se comptent en temps de jeu, pas en temps réel.</summary>
        public double PlayS => FlagDouble("play_s");

        public void AddPlayTime(double seconds)
        {
            if (!(seconds > 0.0) || SessionReadOnly) return;
            Flags["play_s"] = PlayS + seconds;
        }

        /// <summary>Drapeau numérique (0 s'il est absent).</summary>
        public double FlagDouble(string key) => Flags.TryGetValue(key, out var v) && v is double d ? d : 0.0;

        /// <summary>Temps de jeu où une pièce ramassée réapparaît (clé d'apparition → temps) ; −1 = elle est revenue et attend
        /// qu'on la prenne. NaN : jamais ramassée (ou pas de drapeau).</summary>
        public double CoinBackAt(string spawnKey)
            => Flags.TryGetValue("coin_back", out var v) && v is Dictionary<string, object> d
               && d.TryGetValue(spawnKey, out var t) && t is double x ? x : double.NaN;

        public void SetCoinBackAt(string spawnKey, double at)
        {
            if (!(Flags.TryGetValue("coin_back", out var v) && v is Dictionary<string, object> d))
            {
                d = new Dictionary<string, object>();
                Flags["coin_back"] = d;
            }
            d[spawnKey] = at;
        }

        /// <summary>Temps de jeu du dernier paiement d'un lieu (trajet à pied ou à vélo) ; NaN : jamais payé.</summary>
        public double PaidAt(string placeId)
            => Flags.TryGetValue("trip_paid", out var v) && v is Dictionary<string, object> d
               && d.TryGetValue(placeId, out var t) && t is double x ? x : double.NaN;

        public void SetPaidAt(string placeId, double playS)
        {
            if (!(Flags.TryGetValue("trip_paid", out var v) && v is Dictionary<string, object> d))
            {
                d = new Dictionary<string, object>();
                Flags["trip_paid"] = d;
            }
            d[placeId] = playS;
        }

        public Inventory() { EnsureShopDefaults(); }

        public int Count(string id) => Items.TryGetValue(id, out int n) ? n : 0;

        public bool HasGear(string id) => Gear.Contains(id);

        /// <summary>Possède cet article de boutique ou cet accessoire (ou un objet de marche déjà remis en Gear).</summary>
        public bool Owns(string article) => Articles.Contains(article);

        /// <summary>Accessoire actif (possédé) : anémomètre, vario, radio, GPS, lunettes, gourde.</summary>
        public bool HasAccessory(string id) => ShopCatalog.Exists(id) && ShopCatalog.Get(id).IsAccessory && Owns(id);

        /// <summary>Article porté à cet emplacement (le départ si rien n'est encore équipé).</summary>
        public string Worn(ShopSlot slot)
        {
            // v30 : le personnage spécial vole avec la voile Rufus, quoi qu'il y ait dans la sauvegarde pour la voile.
            if (slot == ShopSlot.Wing && SpecialPilot.Active(this)) return SpecialPilot.WingArticle;
            string key = ShopCatalog.SlotKey(slot);
            return WornItems.TryGetValue(key, out var id) && ShopCatalog.Exists(id) && ShopCatalog.SlotOf(id) == slot
                ? id : ShopCatalog.DefaultOf(slot);
        }

        /// <summary>Poids porté (kg) : articles équipés, accessoires, matériel de marche, objets du sac (sans la collection).</summary>
        public float PackKg()
        {
            float kg = 0f;
            foreach (var slot in ShopCatalog.WornSlots) kg += ShopCatalog.WeightOf(Worn(slot));
            foreach (var a in ShopCatalog.All) if (a.IsAccessory && Owns(a.Id)) kg += a.WeightKg;
            foreach (var id in Gear) kg += ItemCatalog.Weight(id);
            foreach (var kv in Items)
                if (ItemCatalog.Kind(kv.Key) != ItemKind.Collection) kg += ItemCatalog.Weight(kv.Key) * kv.Value;
            return kg;
        }

        /// <summary>Poids porté si l'article était équipé (ou emporté) en plus : avertissement avant achat. Une voile ou un
        /// vêtement remplace celui de son emplacement ; un accessoire s'ajoute.</summary>
        public float PackKgIfEquipped(string article)
        {
            float kg = PackKg();
            if (!ShopCatalog.Exists(article)) return kg;
            var a = ShopCatalog.Get(article);
            if (a.IsAccessory) return Owns(article) ? kg : kg + a.WeightKg;
            if (Owns(article) && Worn(a.Slot) == article) return kg;
            return kg - ShopCatalog.WeightOf(Worn(a.Slot)) + a.WeightKg;
        }

        /// <summary>Peut-on ajouter cet objet sans dépasser la charge maximale ? Un objet de collection ne pèse rien.</summary>
        public bool CanCarry(string id, int n = 1)
        {
            if (Mode == InventoryMode.Simple || ItemCatalog.Kind(id) == ItemKind.Collection) return true;
            return PackKg() + ItemCatalog.Weight(id) * n <= MaxPackKg + 0.001f;
        }

        /// <summary>Ajoute un objet ; renvoie false si le sac est trop lourd ou si la pièce de collection est déjà possédée.</summary>
        public bool Add(string id, int n = 1)
        {
            if (SessionReadOnly) return false;
            switch (ItemCatalog.Kind(id))
            {
                case ItemKind.Coin:
                    Coins += n;
                    break;
                case ItemKind.Gear:
                    Gear.Add(id);
                    break;
                case ItemKind.Collection:
                    if (Items.ContainsKey(id)) return false;
                    if (!CanCarry(id)) return false;
                    Items[id] = 1;
                    break;
                default:
                    if (!CanCarry(id, n)) return false;
                    Items[id] = Count(id) + n;
                    break;
            }
            Changed?.Invoke();
            return true;
        }

        public bool Remove(string id, int n = 1)
        {
            if (Count(id) < n) return false;
            Items[id] = Count(id) - n;
            if (Items[id] == 0 && ItemCatalog.Kind(id) != ItemKind.Collection) Items.Remove(id);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Retire du sac un objet (utilitaire, collection ou matériel de marche) pour l'abandonner sur place.</summary>
        public bool TakeOut(string id)
        {
            if (!ItemCatalog.Exists(id)) return false;
            switch (ItemCatalog.Kind(id))
            {
                case ItemKind.Gear:
                    if (!Gear.Remove(id)) return false;
                    Changed?.Invoke();
                    return true;
                case ItemKind.Collection:
                    if (!Items.Remove(id)) return false;   // une pièce de collection se retire entièrement (on peut la retrouver)
                    Changed?.Invoke();
                    return true;
                case ItemKind.Utility:
                    return Remove(id);
                default:
                    return false;
            }
        }

        /// <summary>Utiliser un consommable (gourde, barre) : rend de l'énergie au marcheur (la gourde en rend 50 % de plus).</summary>
        public bool Use(string id, Walker walker)
        {
            var data = ItemCatalog.Get(id);
            if (data.Energy == null || Count(id) == 0) return false;
            Remove(id);
            float gain = data.Energy.Value * (HasAccessory("acc_flask") ? FlaskEnergyMult : 1f);
            walker.Energy = Math.Min(walker.Energy + gain, 1.0);
            return true;
        }

        /// <summary>Le matériel et la charge changent vraiment la marche.</summary>
        public void ApplyToWalker(Walker walker)
        {
            walker.AllowSnow = HasGear("crampons");
            walker.OffTrailFactor = ShopCatalog.Get(Worn(ShopSlot.Shoes)).Effect == ArticleEffect.Hiking
                ? 0.85f : Walker.OffTrailFactorDefault;
            walker.PackSpeedMult = HasAccessory("acc_sac") ? GearLoadout.LightPackSpeedMult : 1f;   // v28 : sac léger hike & fly
            walker.HasPoles = HasGear("poles");
            walker.ClimbDrainMult = HasGear("poles") ? 0.85f : 1f;
            walker.PackKg = Mode == InventoryMode.Backpack ? PackKg() : 8f;
        }

        // --- Boutique : articles, coloris, équipement, vente ----------------------------

        /// <summary>Prix d'achat d'un article maintenant (selon ce qu'on possède : un modèle se paie une fois, tailles et
        /// coloris compris). 0 si on le possède déjà ou s'il est inconnu.</summary>
        public int PriceOf(string article)
        {
            if (!ShopCatalog.Exists(article) || Owns(article)) return 0;
            return ShopCatalog.PriceWith(ShopCatalog.Get(article), Owns);
        }

        /// <summary>Prix de revente d'un article possédé : la moitié de ce qu'il coûterait à racheter sans lui. Revendre ne
        /// rapporte donc jamais plus que ce qu'on a payé, et acheter puis revendre fait perdre de l'argent.</summary>
        public int SellPriceOf(string article)
        {
            if (!ShopCatalog.Exists(article) || !Owns(article)) return 0;
            return ShopCatalog.PriceWith(ShopCatalog.Get(article), id => id != article && Owns(id)) / 2;
        }

        /// <summary>Achète un article (une fois) ; la couleur se choisit ensuite, sans frais.</summary>
        public BuyResult Buy(string article)
        {
            if (SessionReadOnly) return BuyResult.NoMoney;
            var a = ShopCatalog.Get(article);   // article inconnu : KeyNotFoundException, comme avant
            if (Owns(article)) return BuyResult.Owned;
            if (a.Secret) return BuyResult.Secret;   // v26 : le coloris arc-en-ciel ne s'achète pas (code secret)
            if (!Spend(PriceOf(article))) return BuyResult.NoMoney;
            Articles.Add(article);
            SecretCodes.GrantRainbowFor(this, article);   // v26 : une voile achetée après le code « arcoiris » l'a aussi
            Changed?.Invoke();
            return BuyResult.Ok;
        }

        /// <summary>Ajoute un article sans le payer (code secret, v26) et prévient le jeu.</summary>
        public void GrantArticle(string article)
        {
            if (SessionReadOnly) return;
            if (!ShopCatalog.Exists(article) || Owns(article)) return;
            Articles.Add(article);
            Changed?.Invoke();
        }

        /// <summary>Possède au moins un article de ce modèle (voile, vêtement) : un coloris ou une taille suffit.</summary>
        public bool OwnsModel(string modelKey)
        {
            foreach (var a in ShopCatalog.All) if (a.ModelKey == modelKey && Owns(a.Id)) return true;
            return false;
        }

        /// <summary>Équipe un article possédé à son emplacement (un accessoire est toujours actif : rien à faire).</summary>
        public bool Equip(string article)
        {
            if (!Owns(article)) return false;
            var slot = ShopCatalog.SlotOf(article);
            if (slot == ShopSlot.Accessory) return true;
            if (slot == ShopSlot.Wing && SpecialPilot.Active(this)) return false;   // v30 : une seule voile pour le personnage spécial
            WornItems[ShopCatalog.SlotKey(slot)] = article;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Prix de revente d'un article de boutique ou d'un objet (0 : on ne le rachète pas, ou on ne l'a pas).</summary>
        public int SellValue(string id)
        {
            if (ShopCatalog.Exists(id))
            {
                var a = ShopCatalog.Get(id);
                if (!Owns(id)) return 0;
                if (!a.IsAccessory && Worn(a.Slot) == id) return 0;
                return SellPriceOf(id);
            }
            if (!ItemCatalog.Exists(id)) return 0;
            var d = ItemCatalog.Get(id);
            if (d.Sell <= 0 || d.Kind == ItemKind.Coin) return 0;
            if (d.Kind == ItemKind.Gear) return HasGear(id) ? d.Sell : 0;
            return Count(id) > 0 ? d.Sell : 0;
        }

        /// <summary>Vend un article (une unité) ou un objet (une unité) au magasin : les pièces sont versées tout de suite.</summary>
        public SellResult Sell(string id)
        {
            if (SessionReadOnly) return SellResult.NotSellable;
            if (ShopCatalog.Exists(id))
            {
                var a = ShopCatalog.Get(id);
                if (!Owns(id)) return SellResult.NotOwned;
                if (!a.IsAccessory && Worn(a.Slot) == id) return SellResult.Worn;
                int gain = SellPriceOf(id);
                if (gain <= 0) return SellResult.NotSellable;
                Articles.Remove(id);
                Coins += gain;
                Changed?.Invoke();
                return SellResult.Ok;
            }
            if (!ItemCatalog.Exists(id)) return SellResult.NotOwned;
            var d = ItemCatalog.Get(id);
            bool held = d.Kind == ItemKind.Gear ? HasGear(id) : Count(id) > 0;
            if (!held) return SellResult.NotOwned;
            if (d.Sell <= 0 || d.Kind == ItemKind.Coin) return SellResult.NotSellable;
            if (!TakeOut(id)) return SellResult.NotOwned;
            Coins += d.Sell;
            Changed?.Invoke();
            return SellResult.Ok;
        }

        /// <summary>Matériel de départ possédé et équipé ; sans effet sur ce qui est déjà là.</summary>
        public void EnsureShopDefaults()
        {
            foreach (var slot in ShopCatalog.WornSlots)
            {
                string def = ShopCatalog.DefaultOf(slot);
                Articles.Add(def);
                if (!WornItems.ContainsKey(ShopCatalog.SlotKey(slot))) WornItems[ShopCatalog.SlotKey(slot)] = def;
            }
        }

        public bool Spend(int n)
        {
            if (SessionReadOnly) return false;
            if (Coins < n) return false;
            Coins -= n;
            Changed?.Invoke();
            return true;
        }

        public int CollectionCount()
        {
            int n = 0;
            foreach (var id in ItemCatalog.IdsOf(ItemKind.Collection))
                if (Items.ContainsKey(id)) n++;
            return n;
        }

        /// <summary>Émet un message pour le joueur (clé de texte, argument).</summary>
        public void Notify(string textKey, string arg = "") => Message?.Invoke(textKey, arg);

        // --- Drapeaux de progression (accès typés) --------------------------------------

        public string FlagString(string key) => Flags.TryGetValue(key, out var v) && v is string s ? s : "";
        public bool HasFlag(string key) => Flags.ContainsKey(key);

        /// <summary>Pièce (clé d'apparition) déjà ramassée ?</summary>
        public bool IsTaken(string spawnKey)
            => Flags.TryGetValue("taken", out var v) && v is Dictionary<string, object> d && d.ContainsKey(spawnKey);

        public void MarkTaken(string spawnKey)
        {
            if (!(Flags.TryGetValue("taken", out var v) && v is Dictionary<string, object> d))
            {
                d = new Dictionary<string, object>();
                Flags["taken"] = d;
            }
            d[spawnKey] = true;
        }

        // --- Sauvegarde -------------------------------------------------------------------

        public Dictionary<string, object> ToDict()
        {
            var items = new Dictionary<string, object>();
            foreach (var kv in Items) items[kv.Key] = kv.Value;
            var gear = new Dictionary<string, object>();
            foreach (var g in Gear) gear[g] = true;
            var articles = new Dictionary<string, object>();
            foreach (var a in Articles) articles[a] = true;
            var worn = new Dictionary<string, object>();
            foreach (var kv in WornItems) worn[kv.Key] = kv.Value;
            var dropped = new List<object>();
            foreach (var d in Dropped)
                dropped.Add(new Dictionary<string, object> { { "region", d.Region }, { "id", d.Id }, { "x", d.X }, { "z", d.Z } });
            return new Dictionary<string, object>
            {
                { "version", 3 }, { "mode", (int)Mode }, { "items", items }, { "gear", gear },
                { "coins", Coins }, { "flags", Flags },
                { "articles", articles }, { "worn", worn },
                { "dropped", dropped },
                { "pilot", new Dictionary<string, object> { { "name", PilotName }, { "sex", PilotProfile.SexKey(PilotSex) } } },
            };
        }

        /// <summary>Relit une sauvegarde (le mode n'est pas restauré : c'est un réglage). Les sauvegardes d'avant la version 3
        /// (articles par modèle, coloris choisi à part) sont converties : voir MigrateArticles.</summary>
        public void FromDict(Dictionary<string, object> d)
        {
            Items = new Dictionary<string, int>();
            if (d.TryGetValue("items", out var it) && it is Dictionary<string, object> items)
                foreach (var kv in items) Items[kv.Key] = (int)Convert.ToDouble(kv.Value);
            Gear = new HashSet<string>();
            if (d.TryGetValue("gear", out var ge) && ge is Dictionary<string, object> gear)
                foreach (var kv in gear) Gear.Add(kv.Key);
            Coins = d.TryGetValue("coins", out var c) && c is double cd ? (int)cd : 0;
            Flags = d.TryGetValue("flags", out var f) && f is Dictionary<string, object> flags
                ? flags : new Dictionary<string, object>();
            // Coloris choisi d'avant la version 3 : ancien identifiant d'article → index de coloris.
            var oldColour = new Dictionary<string, int>();
            if (d.TryGetValue("colors", out var co) && co is Dictionary<string, object> cols)
                foreach (var kv in cols) if (kv.Value is double colour) oldColour[kv.Key] = (int)colour;
            var owned = new List<string>();
            if (d.TryGetValue("articles", out var ar) && ar is Dictionary<string, object> arts)
                foreach (var kv in arts) owned.Add(kv.Key);
            var worn = new Dictionary<string, string>();
            if (d.TryGetValue("worn", out var wo) && wo is Dictionary<string, object> wornDict)
                foreach (var kv in wornDict) if (kv.Value is string sid) worn[kv.Key] = sid;
            Articles = new HashSet<string>();
            WornItems = new Dictionary<string, string>();
            MigrateArticles(owned, worn, oldColour, d);
            Dropped = new List<DroppedItem>();
            if (d.TryGetValue("dropped", out var dr) && dr is List<object> drops)
                foreach (var o in drops)
                    if (o is Dictionary<string, object> e && e.TryGetValue("id", out var did) && did is string ds && ItemCatalog.Exists(ds))
                        Dropped.Add(new DroppedItem
                        {
                            Region = e.TryGetValue("region", out var rg) && rg is string rs ? rs : "",
                            Id = ds,
                            X = e.TryGetValue("x", out var xv) && xv is double xd ? (float)xd : 0f,
                            Z = e.TryGetValue("z", out var zv) && zv is double zd ? (float)zd : 0f,
                        });
            MigrateLegacyGear(d);
            // Pilote (v22) : clé absente (sauvegarde d'avant) = valeurs par défaut.
            PilotName = PilotProfile.DefaultName;
            PilotSex = PilotSex.Man;
            if (d.TryGetValue("pilot", out var pi) && pi is Dictionary<string, object> pilot)
            {
                PilotName = PilotProfile.SanitizeName(pilot.TryGetValue("name", out var pn) ? pn as string : null);
                PilotSex = PilotProfile.ParseSex(pilot.TryGetValue("sex", out var ps) ? ps as string : null);
            }
            EnsureShopDefaults();
            Changed?.Invoke();
        }

        /// <summary>Convertit les articles d'une sauvegarde en articles de la version 3 (modèle × coloris).
        /// Voile d'avant (Bios, École, Cross, Mini) : exemplaire de la gamme avec son coloris (LegacyWingId).
        /// Vêtement d'avant (identifiant de modèle, coloris choisi à part) : tous ses coloris, puisque le coloris était libre ;
        /// porté au coloris choisi (même indice dans la palette). Les articles déjà en version 3 sont gardés tels quels.</summary>
        void MigrateArticles(List<string> owned, Dictionary<string, string> worn, Dictionary<string, int> oldColour, Dictionary<string, object> d)
        {
            foreach (var key in owned)
            {
                if (ShopCatalog.Exists(key)) { Articles.Add(key); continue; }
                var model = ClothingRange.Find(key);
                if (model != null)
                {
                    foreach (var id in ShopCatalog.ArticlesOfModel(key)) Articles.Add(id);
                    continue;
                }
                string wing = ShopCatalog.LegacyWingId(key, oldColour.TryGetValue(key, out int wc) ? wc : 0);
                if (wing != null) Articles.Add(wing);
            }
            foreach (var kv in worn)
            {
                string id = ConvertArticle(kv.Value, oldColour);
                if (id != null && ShopCatalog.Exists(id)) WornItems[kv.Key] = id;
            }
        }

        /// <summary>Article de version 3 pour un identifiant lu dans une sauvegarde (null si inconnu).</summary>
        static string ConvertArticle(string key, Dictionary<string, int> oldColour)
        {
            if (ShopCatalog.Exists(key)) return key;
            var model = ClothingRange.Find(key);
            if (model != null)
            {
                int i = oldColour.TryGetValue(key, out int c) ? c : 0;
                i = SimMath.Clamp(i, 0, model.Colours.Length - 1);
                return ShopCatalog.ArticleId(key, model.Colours[i].Key);
            }
            return ShopCatalog.LegacyWingId(key, oldColour.TryGetValue(key, out int wc) ? wc : 0);
        }

        /// <summary>Anciennes sauvegardes : la sellette légère et les chaussures de marche (matériel de Lucie) deviennent
        /// des articles de la boutique (la sellette légère portée si elle l'était, les chaussures équipées).</summary>
        void MigrateLegacyGear(Dictionary<string, object> d)
        {
            bool lightWorn = !(d.TryGetValue("light_harness_worn", out var lh) && lh is bool lw) || lw;
            if (Gear.Remove("light_harness"))
            {
                Articles.Add(ShopCatalog.ArticleId("harness_light", ClothingRange.Find("harness_light").Colours[0].Key));
                if (lightWorn) WornItems[ShopCatalog.SlotKey(ShopSlot.Harness)] = ShopCatalog.ArticleId("harness_light", "gris");
            }
            if (Gear.Remove("boots"))
            {
                Articles.Add(ShopCatalog.ArticleId("shoes_hike", "brun"));
                WornItems[ShopCatalog.SlotKey(ShopSlot.Shoes)] = ShopCatalog.ArticleId("shoes_hike", "brun");
            }
        }

        public string ToJson() => JsonWriter.Write(ToDict());

        public bool FromJson(string json)
        {
            object d;
            try { d = MiniJson.Parse(json); }
            catch (FormatException) { return false; }
            catch (IndexOutOfRangeException) { return false; }
            catch (ArgumentOutOfRangeException) { return false; }
            if (!(d is Dictionary<string, object> dict)) return false;
            FromDict(dict);
            return true;
        }

        public void Save(string path) => File.WriteAllText(path, ToJson());

        public bool LoadSaved(string path)
        {
            if (!File.Exists(path)) return false;
            return FromJson(File.ReadAllText(path));
        }
    }
}
