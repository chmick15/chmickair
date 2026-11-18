using System.Numerics;
using NUnit.Framework;

// Vente au magasin (moitié du prix d'achat pour un article, prix propre pour un objet, rien pour les objets de quête),
// et règles du sac : un article équipé ne se vend pas, un objet de collection revient après vente.
namespace ChMickair.Sim.Tests
{
    [Category("Vente")]
    public class SellAndSackTests
    {
        [Test]
        public void Article_SellsForHalfItsPrice_AndNotWhileWorn()
        {
            var inv = new Inventory { Coins = 100 };
            inv.Buy("wing_niko_ecole_m_origine");
            Assert.That(inv.SellValue("wing_niko_ecole_m_origine"), Is.EqualTo(ShopCatalog.Get("wing_niko_ecole_m_origine").Price / 2));
            Assert.That(inv.Equip("wing_niko_ecole_m_origine"), Is.True);
            Assert.That(inv.Sell("wing_niko_ecole_m_origine"), Is.EqualTo(Inventory.SellResult.Worn), "équipé : on le range d'abord");
            inv.Equip("wing_niko_bio_s_origine");
            int before = inv.Coins;
            Assert.That(inv.Sell("wing_niko_ecole_m_origine"), Is.EqualTo(Inventory.SellResult.Ok));
            Assert.That(inv.Coins, Is.EqualTo(before + 15));
            Assert.That(inv.Owns("wing_niko_ecole_m_origine"), Is.False);
        }

        [Test]
        public void StarterArticles_AreNotSellable()
        {
            var inv = new Inventory { Coins = 100 };
            inv.Buy("helmet_pro_blanc");
            inv.Equip("helmet_pro_blanc");
            Assert.That(inv.Sell("helmet_std_blanc"), Is.EqualTo(Inventory.SellResult.NotSellable), "prix 0 : de départ, on ne le rachète pas");
        }

        [Test]
        public void Collection_SellsForItsOwnPrice_AndCanBeFoundAgain()
        {
            var inv = new Inventory();
            inv.Add("edelweiss");
            Assert.That(inv.SellValue("edelweiss"), Is.EqualTo(ItemCatalog.Get("edelweiss").Sell));
            Assert.That(inv.Sell("edelweiss"), Is.EqualTo(Inventory.SellResult.Ok));
            Assert.That(inv.Coins, Is.EqualTo(ItemCatalog.Get("edelweiss").Sell));
            Assert.That(inv.Count("edelweiss"), Is.EqualTo(0));
            Assert.That(inv.Add("edelweiss"), Is.True, "vendue : on peut la retrouver");
        }

        [Test]
        public void QuestAndEarnedItems_AreNotBought()
        {
            var inv = new Inventory();
            inv.Add("bell");
            inv.Add("summit_badge");
            Assert.That(inv.Sell("bell"), Is.EqualTo(Inventory.SellResult.NotSellable));
            Assert.That(inv.Sell("summit_badge"), Is.EqualTo(Inventory.SellResult.NotSellable));
            Assert.That(inv.Count("bell"), Is.EqualTo(1), "rien n'a bougé");
        }

        [Test]
        public void Gear_SellsForHalfPrice()
        {
            var inv = new Inventory();
            inv.Add("poles");
            Assert.That(inv.Sell("poles"), Is.EqualTo(Inventory.SellResult.Ok));
            Assert.That(inv.HasGear("poles"), Is.False);
            Assert.That(inv.Coins, Is.EqualTo(ItemCatalog.Get("poles").Price / 2));
            Assert.That(inv.Sell("poles"), Is.EqualTo(Inventory.SellResult.NotOwned));
        }

        [Test]
        public void Utility_SellsOneUnit()
        {
            var inv = new Inventory();
            inv.Add("water", 2);
            Assert.That(inv.Sell("water"), Is.EqualTo(Inventory.SellResult.Ok));
            Assert.That(inv.Count("water"), Is.EqualTo(1));
            Assert.That(inv.Coins, Is.EqualTo(ItemCatalog.Get("water").Sell));
        }
    }
}
