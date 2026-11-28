using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

// v26 : codes secrets « parapente » (+100 pièces) et « arcoiris » (coloris arc-en-ciel pour les voiles possédées, une seule
// fois, sans vente), récompenses de temps (marche, vélo, vol : blocs de 5 min, plafonds par heure, temps cumulé sauvegardé).
namespace ChMickair.Sim.Tests
{
    [Category("V26")]
    public class V26CodesTests
    {
        [Test]
        public void Parapente_GivesOneHundredCoinsOnlyOnce()
        {
            var inv = new Inventory();
            int c0 = inv.Coins;
            Assert.That(SecretCodes.Redeem(inv, "parapente"), Is.EqualTo(SecretCodeResult.Coins));
            Assert.That(inv.Coins, Is.EqualTo(c0 + 100));
            Assert.That(SecretCodes.Redeem(inv, "parapente"), Is.EqualTo(SecretCodeResult.CodeUsed));
            Assert.That(inv.Coins, Is.EqualTo(c0 + 100), "une seule fois");
        }

        [Test]
        public void Codes_IgnoreCaseAndAccents_AndTrimSpaces()
        {
            var inv = new Inventory();
            Assert.That(SecretCodes.Redeem(inv, "  PARAPENTE "), Is.EqualTo(SecretCodeResult.Coins));
            Assert.That(SecretCodes.Redeem(inv, "Arcoíris"), Is.EqualTo(SecretCodeResult.Rainbow));
        }

        [Test]
        public void UnknownCode_ChangesNothing()
        {
            var inv = new Inventory();
            int c0 = inv.Coins;
            int articles = inv.Articles.Count;
            Assert.That(SecretCodes.Redeem(inv, "bonjour"), Is.EqualTo(SecretCodeResult.Unknown));
            Assert.That(SecretCodes.Redeem(inv, ""), Is.EqualTo(SecretCodeResult.Unknown));
            Assert.That(inv.Coins, Is.EqualTo(c0));
            Assert.That(inv.Articles.Count, Is.EqualTo(articles));
        }

        [Test]
        public void Bicycle_CodeStillReturnsBicycleAndChangesNoFlagHere()
        {
            var inv = new Inventory();
            Assert.That(SecretCodes.Redeem(inv, "bicicleta"), Is.EqualTo(SecretCodeResult.Bicycle));
            Assert.That(inv.Flags.ContainsKey(SecretCodes.CoinsFlag), Is.False);
        }

        [Test]
        public void Arcoiris_GrantsRainbowToEveryOwnedWingOnlyOnce()
        {
            var inv = new Inventory();
            var owned = ShopCatalog.All.Where(a => a.IsWing && !a.Secret && a.WingSize == "M").Take(3).Select(a => a.Id).ToList();
            foreach (var id in owned) inv.GrantArticle(id);
            Assert.That(SecretCodes.Redeem(inv, "arcoiris"), Is.EqualTo(SecretCodeResult.Rainbow));
            foreach (var id in owned)
            {
                var a = ShopCatalog.Get(id);
                string rainbow = ShopCatalog.WingId(a.Model.Key, a.WingSize, WingRange.RainbowKey);
                Assert.That(inv.Owns(rainbow), Is.True, rainbow);
                Assert.That(inv.Owns(rainbow) && ShopCatalog.Get(rainbow).Secret, Is.True);
            }
            int n = inv.Articles.Count;
            Assert.That(SecretCodes.Redeem(inv, "arcoiris"), Is.EqualTo(SecretCodeResult.CodeUsed));
            Assert.That(inv.Articles.Count, Is.EqualTo(n));
        }

        [Test]
        public void Arcoiris_IsNeverSoldNorBoughtNorSold()
        {
            var inv = new Inventory();
            inv.Coins = 100000;
            string rainbow = ShopCatalog.All.Last(a => a.Secret).Id;   // un modèle que le joueur ne possède pas (le départ est la Niko Bio)
            Assert.That(inv.PriceOf(rainbow), Is.EqualTo(0));
            Assert.That(inv.Buy(rainbow), Is.EqualTo(Inventory.BuyResult.Secret));
            Assert.That(inv.Owns(rainbow), Is.False);
            SecretCodes.Redeem(inv, "arcoiris");
            Assert.That(inv.Owns(rainbow), Is.False, "le code ne le donne qu'aux voiles possédées");
        }

        [Test]
        public void Arcoiris_BoughtLaterAlsoGetsRainbow()
        {
            var inv = new Inventory();
            inv.Coins = 100000;
            SecretCodes.Redeem(inv, "arcoiris");
            string wing = ShopCatalog.All.First(a => a.IsWing && !a.Secret && a.WingSize == "S").Id;
            Assert.That(inv.Buy(wing), Is.EqualTo(Inventory.BuyResult.Ok));
            var a = ShopCatalog.Get(wing);
            Assert.That(inv.Owns(ShopCatalog.WingId(a.Model.Key, "S", WingRange.RainbowKey)), Is.True);
        }

        [Test]
        public void RainbowColour_IsSecretBandsAndOnEveryModel()
        {
            Assert.That(WingRange.SecretColours.Length, Is.EqualTo(1));
            var c = WingRange.SecretColours[0];
            Assert.That(c.Key, Is.EqualTo(WingRange.RainbowKey));
            Assert.That(c.Secret, Is.True);
            Assert.That(c.Pattern, Is.EqualTo(WingPattern.Rainbow));
            Assert.That(WingRange.Common.All(x => !x.Secret), Is.True, "les communs restent vendus");
            foreach (var m in WingRange.Models) Assert.That(m.Colours.Contains(c), Is.True, m.Key);
        }
    }

    [Category("V26")]
    public class V26TimeRewardTests
    {
        static TimeRewards Make(Dictionary<string, object> flags = null) => new TimeRewards(flags ?? new Dictionary<string, object>());

        [Test]
        public void Walking_FiveMinutesPaysTwoCoins()
        {
            var r = Make();
            RewardPayout last = default;
            for (int i = 0; i < 300; i++) last = r.Tick(RewardActivity.Walk, 1.0);   // 300 s
            Assert.That(last.Blocks, Is.EqualTo(1));
            Assert.That(last.Coins, Is.EqualTo(2));
            Assert.That(r.CoinsEarned(RewardActivity.Walk), Is.EqualTo(2));
        }

        [Test]
        public void Biking_FiveMinutesPaysOneCoin_Flying_ThreeCoins()
        {
            var r = Make();
            Assert.That(r.Tick(RewardActivity.Bike, 300.0).Coins, Is.EqualTo(1));
            Assert.That(r.Tick(RewardActivity.Fly, 300.0).Coins, Is.EqualTo(3));
        }

        [Test]
        public void PartialBlock_IsKeptAndCompletesLater()
        {
            var r = Make();
            Assert.That(r.Tick(RewardActivity.Fly, 200.0).Any, Is.False);
            Assert.That(r.Tick(RewardActivity.Fly, 99.0).Any, Is.False);
            var p = r.Tick(RewardActivity.Fly, 1.0);
            Assert.That(p.Blocks, Is.EqualTo(1));
            Assert.That(p.Coins, Is.EqualTo(3));
        }

        [Test]
        public void HourlyCap_LimitsWalkingTo12CoinsThenStopsUntilNextHour()
        {
            var r = Make();
            int paid = 0;
            // 45 min de marche : 9 blocs, 18 pièces naturelles ; plafond 12 par heure.
            for (int i = 0; i < 9; i++) paid += r.Tick(RewardActivity.Walk, 300.0).Coins;
            Assert.That(paid, Is.EqualTo(12));
            Assert.That(r.EarnedThisHour(RewardActivity.Walk), Is.EqualTo(12));
            // Le temps reste compté (blocs complétés, sans pièce).
            Assert.That(r.TotalS(RewardActivity.Walk), Is.EqualTo(2700.0).Within(1e-6));
        }

        [Test]
        public void HourWindow_ResetsCapsAfterOneHourOfActivity()
        {
            var r = Make();
            for (int i = 0; i < 12; i++) r.Tick(RewardActivity.Walk, 300.0);   // 60 min : plafond atteint
            Assert.That(r.EarnedThisHour(RewardActivity.Walk), Is.EqualTo(12));
            // Nouvelle heure : le plafond repart.
            var p = r.Tick(RewardActivity.Walk, 300.0);
            Assert.That(p.Coins, Is.EqualTo(2));
            Assert.That(r.EarnedThisHour(RewardActivity.Walk), Is.EqualTo(2));
        }

        [Test]
        public void Ignores_NonPositiveAndInfiniteTime()
        {
            var r = Make();
            Assert.That(r.Tick(RewardActivity.Walk, 0.0).Any, Is.False);
            Assert.That(r.Tick(RewardActivity.Walk, -5.0).Any, Is.False);
            Assert.That(r.Tick(RewardActivity.Walk, double.PositiveInfinity).Any, Is.False);
            Assert.That(r.TotalS(RewardActivity.Walk), Is.EqualTo(0.0));
        }

        [Test]
        public void ActivitiesAreSeparate_AndStoredInFlags()
        {
            var flags = new Dictionary<string, object>();
            var r = Make(flags);
            r.Tick(RewardActivity.Bike, 150.0);
            r.Tick(RewardActivity.Walk, 60.0);
            Assert.That(r.TotalS(RewardActivity.Bike), Is.EqualTo(150.0));
            Assert.That(r.TotalS(RewardActivity.Walk), Is.EqualTo(60.0));
            Assert.That(flags["rw_bike_s"], Is.TypeOf<double>());
            // Sauvegarde : une nouvelle lecture des mêmes drapeaux reprend le temps et le bloc partiel.
            var again = Make(flags);
            Assert.That(again.TotalS(RewardActivity.Bike), Is.EqualTo(150.0));
            Assert.That(again.Tick(RewardActivity.Bike, 150.0).Coins, Is.EqualTo(1));
        }

        [Test]
        public void Minutes_MatchBlocks()
        {
            Assert.That(TimeRewardRules.Minutes(1), Is.EqualTo(5));
            Assert.That(TimeRewardRules.Minutes(2), Is.EqualTo(10));
        }
    }
}
