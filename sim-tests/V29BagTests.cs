using System.Linq;
using NUnit.Framework;

// v29 : sac par cases (BagLayout). Quels objets sont dans le sac, leur poids total, la vitrine des souvenirs, l'icône de
// chaque objet et de chaque accessoire, la jauge de charge. Logique pure, sans Unity.
namespace ChMickair.Sim.Tests
{
    public class V29BagTests
    {
        // ------------------------------------------------------------------ contenu du sac

        [Test]
        public void Carried_UtilitairesPuisMaterielDansLOrdreDuCatalogue()
        {
            var inv = new Inventory();
            inv.Add("bar", 2);
            inv.Add("water", 3);
            inv.Gear.Add("crampons");
            inv.Gear.Add("poles");
            var ids = BagLayout.Carried(inv).Select(e => e.Id).ToArray();
            CollectionAssert.AreEqual(new[] { "water", "bar", "poles", "crampons" }, ids);
        }

        [Test]
        public void Carried_SacVideSansCase()
        {
            Assert.That(BagLayout.Carried(new Inventory()).Count, Is.EqualTo(0));
            Assert.That(BagLayout.Carried(null).Count, Is.EqualTo(0));
        }

        [Test]
        public void Carried_QuantitePoidsTotalEtUsage()
        {
            var inv = new Inventory();
            inv.Add("water", 3);
            var e = BagLayout.Carried(inv).Single();
            Assert.That(e.Count, Is.EqualTo(3));
            Assert.That(e.UnitKg, Is.EqualTo(0.8f).Within(1e-4f));
            Assert.That(e.TotalKg, Is.EqualTo(2.4f).Within(1e-4f), "3 gourdes à 0,8 kg");
            Assert.That(e.Consumable, Is.True, "l'eau se boit");
            Assert.That(e.Sell, Is.EqualTo(1));
        }

        [Test]
        public void Carried_MaterielDeMarcheUneCaseChacunNonConsommable()
        {
            var inv = new Inventory();
            inv.Gear.Add("poles");
            var e = BagLayout.Carried(inv).Single();
            Assert.That(e.Count, Is.EqualTo(1));
            Assert.That(e.Consumable, Is.False);
            Assert.That(e.Sell, Is.EqualTo(4));
        }

        [Test]
        public void Carried_LesSouvenirsNeSontPasDansLeSac()
        {
            var inv = new Inventory();
            float before = inv.PackKg();
            inv.Add("edelweiss");
            Assert.That(BagLayout.Carried(inv).Count, Is.EqualTo(0), "la vitrine, pas le sac");
            Assert.That(inv.PackKg(), Is.EqualTo(before).Within(1e-5f), "un souvenir ne pèse rien");
        }

        // ------------------------------------------------------------------ vitrine

        [Test]
        public void Collection_TousLesSouvenirsDansLOrdreAvecTrouveOuNon()
        {
            var inv = new Inventory();
            inv.Add("edelweiss");
            var tiles = BagLayout.Collection(inv);
            CollectionAssert.AreEqual(ItemCatalog.IdsOf(ItemKind.Collection), tiles.Select(t => t.Id).ToList());
            Assert.That(tiles.Single(t => t.Id == "edelweiss").Found, Is.True);
            Assert.That(tiles.Count(t => t.Found), Is.EqualTo(inv.CollectionCount()));
            Assert.That(tiles.Count(t => !t.Found), Is.EqualTo(tiles.Count - 1), "les autres sont grisés (« ? ? ? »)");
        }

        [Test]
        public void Collection_IconeDeKeepsakeEtVideSansInventaire()
        {
            Assert.That(BagLayout.Collection(null).All(t => !t.Found), Is.True);
            Assert.That(BagLayout.Collection(null).All(t => t.Icon == BagIcon.Keepsake), Is.True);
        }

        // ------------------------------------------------------------------ icônes

        [Test]
        public void IconOf_ChaqueObjetDuSacAUneIconeDediee()
        {
            foreach (var d in ItemCatalog.All.Where(x => x.Kind != ItemKind.Coin))
                Assert.That(BagLayout.IconOf(d.Id), Is.Not.EqualTo(BagIcon.Generic), d.Id + " : icône propre");
        }

        [Test]
        public void IconOf_Categories()
        {
            Assert.That(BagLayout.IconOf("water"), Is.EqualTo(BagIcon.Water));
            Assert.That(BagLayout.IconOf("bar"), Is.EqualTo(BagIcon.Food));
            Assert.That(BagLayout.IconOf("cord"), Is.EqualTo(BagIcon.Cord));
            Assert.That(BagLayout.IconOf("poles"), Is.EqualTo(BagIcon.Poles));
            Assert.That(BagLayout.IconOf("crampons"), Is.EqualTo(BagIcon.Crampons));
            Assert.That(BagLayout.IconOf("cable_pass"), Is.EqualTo(BagIcon.Pass));
            Assert.That(BagLayout.IconOf("parcel"), Is.EqualTo(BagIcon.Parcel));
            Assert.That(BagLayout.IconOf("edelweiss"), Is.EqualTo(BagIcon.Keepsake));
            Assert.That(BagLayout.IconOf("inconnu"), Is.EqualTo(BagIcon.Generic));
        }

        [Test]
        public void IconOf_ChaqueAccessoireAUneIcone()
        {
            foreach (var a in ShopCatalog.All.Where(x => x.IsAccessory))
                Assert.That(BagLayout.IconOf(a.Id), Is.Not.EqualTo(BagIcon.Generic), a.Id + " : icône propre");
        }

        // ------------------------------------------------------------------ jauge

        [Test]
        public void Fill_EntreZeroEtUn()
        {
            Assert.That(BagLayout.Fill(9f, 18f), Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(BagLayout.Fill(25f, 18f), Is.EqualTo(1f));
            Assert.That(BagLayout.Fill(-1f, 18f), Is.EqualTo(0f));
            Assert.That(BagLayout.Fill(5f, 0f), Is.EqualTo(0f), "sans limite : jauge vide");
        }

        [Test]
        public void Over_SeulementAuDessusDeLaLimite()
        {
            Assert.That(BagLayout.Over(18f, 18f), Is.False);
            Assert.That(BagLayout.Over(18.5f, 18f), Is.True);
            Assert.That(BagLayout.Over(30f, 0f), Is.False, "sans limite : jamais en alerte");
        }
    }
}
