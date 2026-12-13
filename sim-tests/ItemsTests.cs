using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using NUnit.Framework;

// Portage de la partie objets / inventaire / personnages de game/tests/test_hikefly.gd.
namespace ChMickair.Sim.Tests
{
    public class ItemsTests
    {
        static RegionData Region => TestData.Region;

        [Test]
        public void InventoryAndSave()
        {
            var inv = new Inventory { Mode = InventoryMode.Backpack };
            Assert.That(MathF.Abs(inv.PackKg() - ItemCatalog.BasePackKg), Is.LessThan(0.01f), "sac : matériel de vol au départ");
            int n = 0;
            while (inv.Add("water")) n++;
            Assert.That(n == 9 && inv.PackKg() <= Inventory.MaxPackKg, $"sac : plein après {n} gourdes ({inv.PackKg():0.0} kg)");
            inv.Mode = InventoryMode.Simple;
            Assert.That(inv.Add("water"), "mode simple : pas de limite de poids");
            Assert.That(inv.Add("edelweiss") && !inv.Add("edelweiss"), "collection : objet unique");
            var w = new Walker(Region, WorldTestData.Trails) { Energy = 0.3 };
            inv.Use("water", w);
            Assert.AreEqual(0.7, w.Energy, 0.01, "gourde : +40 % d'énergie");
            inv.Articles.Add("harness_light_gris");
            inv.Equip("harness_light_gris");
            inv.Mode = InventoryMode.Backpack;
            inv.Items.Clear();
            Assert.That(MathF.Abs(inv.PackKg() - (ItemCatalog.BasePackKg - 3.5f + 2.4f)) < 0.01f, "sellette légère portée : 2,4 kg au lieu de 3,5 kg");
            string path = Path.Combine(Path.GetTempPath(), "chmickair_test_progress_" + Guid.NewGuid().ToString("N") + ".json");
            inv.Coins = 7;
            inv.Flags["bell_quest"] = "active";
            inv.MarkTaken("coin:t1:0");
            inv.Add("cord", 2);
            try
            {
                inv.Save(path);
                var inv2 = new Inventory();
                Assert.That(inv2.LoadSaved(path) && inv2.Coins == 7 && inv2.Owns("harness_light_gris"), "sauvegarde : relue à l'identique");
                Assert.AreEqual(2, inv2.Count("cord"));
                Assert.AreEqual("active", inv2.FlagString("bell_quest"));
                Assert.That(inv2.IsTaken("coin:t1:0") && !inv2.IsTaken("coin:t1:1"));
            }
            finally
            {
                File.Delete(path);
            }
            Assert.That(new Inventory().LoadSaved(path), Is.False, "pas de sauvegarde : rien à relire");
            Assert.That(new Inventory().FromJson("{pas du json"), Is.False);
        }

        [Test]
        public void JsonWriterRoundTrip()
        {
            var d = new Dictionary<string, object>
            {
                { "a", 1 }, { "b", 0.1f }, { "c", "é\"\\\n" }, { "d", true }, { "e", null },
                { "f", new List<object> { 1.5, "x" } }, { "g", new Dictionary<string, object>() },
            };
            var back = (Dictionary<string, object>)MiniJson.Parse(JsonWriter.Write(d));
            Assert.AreEqual(1.0, back["a"]);
            Assert.AreEqual(0.1, (double)back["b"], 1e-9);
            Assert.AreEqual("é\"\\\n", back["c"]);
            Assert.AreEqual(true, back["d"]);
            Assert.IsNull(back["e"]);
            Assert.AreEqual(2, ((List<object>)back["f"]).Count);
        }

        [Test]
        public void WorldItemsPlacementAndPickup()
        {
            var wi = new WorldItems(Region);
            var coins = wi.Spawns.FindAll(s => s.Id == "coin");
            var cols = wi.Spawns.FindAll(s => ItemCatalog.Kind(s.Id) == ItemKind.Collection);
            Assert.That(coins.Count, Is.GreaterThanOrEqualTo(25), "pièces le long des sentiers");
            Assert.AreEqual(WorldItems.CollectionSpots.Length, cols.Count, "objets de collection");
            foreach (var s in wi.Spawns) Assert.That(s.Pos.Y, Is.GreaterThan(Region.LakeLevel + 1f), "aucun objet dans le lac : " + s.Key);
            var inv = new Inventory();
            var c = coins[0];
            var got = wi.Pickup(c.Pos, 0.0, inv);
            Assert.That(got.Contains("coin") && inv.Coins >= 1, "pièce ramassée");
            // v25 : une pièce des sentiers revient après 10 min de jeu (et seulement hors de vue) : voir V25CoinsTests.
            Assert.That(!wi.Pickup(c.Pos, 5000.0, inv).Contains("coin"), "pièce : pas reprise avant son retour");
            var u = wi.Spawns.Find(s => s.Respawn && ItemCatalog.Kind(s.Id) == ItemKind.Utility);
            wi.Pickup(u.Pos, 100.0, inv);
            Assert.That(!wi.IsAvailable(u, 500.0, inv) && wi.IsAvailable(u, 100.0 + WorldItems.RespawnS, inv), "utilitaire : réapparaît après 15 min");
            // Déterminisme : même graine → mêmes endroits.
            var wi2 = new WorldItems(Region);
            for (int k = 0; k < wi.Spawns.Count; k++) Assert.AreEqual(wi.Spawns[k].Pos, wi2.Spawns[k].Pos);
        }

        [Test]
        public void NpcsShopQuestsAndPlacement()
        {
            var npcs = new Npcs(Region);
            var inv = new Inventory();
            var disc = new HashSet<string>();
            var r = npcs.Apply("buy:crampons", inv, disc);
            Assert.That(!r.Ok && r.MessageKey == "NPC_NO_MONEY", "boutique : refus sans assez de pièces");
            inv.Coins = 20;
            r = npcs.Apply("buy:crampons", inv, disc);
            Assert.That(r.Ok && inv.HasGear("crampons") && inv.Coins == 8, "boutique : crampons achetés (12 pièces)");
            npcs.Apply("bell_accept", inv, disc);
            Assert.That(npcs.Options("marcel", inv), Is.Empty, "berger : rien à montrer sans la cloche");
            inv.Add("bell");
            var opts = npcs.Options("marcel", inv);
            Assert.That(opts.Count == 1 && opts[0].Action == "bell_done", "berger : on peut montrer la cloche");
            npcs.Apply("bell_done", inv, disc);
            Assert.That(inv.HasGear("thermal_map") && disc.Contains("secret_balcon") && inv.Coins == 18,
                "berger : récompense (carte des thermiques, décollage révélé, 10 pièces)");
            Assert.AreEqual("NPC_MARCEL_THANKS", npcs.Greeting("marcel", inv));
            inv.Add("cord");
            npcs.Apply("give_cord", inv, disc);
            Assert.That(disc.Contains("secret_corniche"), "refuge : la cordelette révèle La Corniche");
            foreach (var id in npcs.Ids)
            {
                var p = npcs.Positions[id];
                Assert.That(p.Y > Region.LakeLevel + 1f && npcs.Nearest(p) == id, $"personnage {id} : bien placé");
            }
            Assert.That(npcs.Options("lucie", inv).Exists(o => o.Action == "buy:poles"));
            Assert.That(!npcs.Options("lucie", inv).Exists(o => o.Action == "buy:crampons"));
        }

        [Test]
        public void CatalogIsConsistent()
        {
            // 12 souvenirs + le gant jaune de Gaspard (v26, objet de quête de catégorie Collection, MondeV26Tests).
            Assert.AreEqual(14, ItemCatalog.IdsOf(ItemKind.Collection).Count);   // v28 : + la bague d'Odile
            foreach (var g in Npcs.Shop) Assert.That(ItemCatalog.Get(g).Price, Is.Not.Null, g);
            Assert.AreEqual("ITEM_OLD_VARIO_DESC", ItemCatalog.DescKey("old_vario"));
        }
    }
}
