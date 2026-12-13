using System.Collections.Generic;
using System.Linq;
using ChMickair.Sim.Hud;
using NUnit.Framework;

// Lot V33-LISIBILITE : états de l'interface (couleur, icône, libellé), contrastes sur le fond réel, daltonisme, tri et compteurs.
namespace ChMickair.Sim.Tests
{
    public class ItemStatusTests
    {
        static readonly Cvd[] AllCvd = { Cvd.None, Cvd.Protan, Cvd.Deutan, Cvd.Tritan };

        [Test]
        public void EachStatusHasItsOwnIconAndLabel()
        {
            var icons = ItemStatuses.All.Select(ItemStatuses.IconName).ToList();
            var labels = ItemStatuses.All.Select(ItemStatuses.LabelKey).ToList();
            Assert.That(icons.Distinct().Count(), Is.EqualTo(icons.Count), "une icône par état");
            Assert.That(labels.Distinct().Count(), Is.EqualTo(labels.Count), "un libellé par état");
            Assert.That(labels, Has.All.StartWith("V33L_ST_"));
        }

        [Test]
        public void TextContrastIsAtLeast45OnRealCardBackground_WithAndWithoutColourBlindness()
        {
            foreach (var s in ItemStatuses.All)
                foreach (var cvd in AllCvd)
                    Assert.That(ItemStatuses.WorstContrastOnCard(s, cvd), Is.GreaterThanOrEqualTo(4.5), s + " / " + cvd);
        }

        [Test]
        public void ChipTextIsReadableOnDarkChip()
        {
            // Pastille sombre (sur une carte choisie dorée) : chaque couleur d'état garde 4,5:1.
            var gold = new Rgb(0.62f, 0.48f, 0.14f);
            var chip = ItemStatuses.Over(ItemStatuses.ChipRgb, ItemStatuses.ChipAlpha, gold);
            foreach (var s in ItemStatuses.All)
            {
                if (ItemStatuses.Filled(s)) continue;
                Assert.That(ItemStatuses.Contrast(ItemStatuses.Color(s), chip), Is.GreaterThanOrEqualTo(4.5), s.ToString());
            }
        }

        [Test]
        public void CoreListStatesStayDistinctForColourBlindPlayers()
        {
            // À faire, en cours, fait, échoué, verrouillé : écart ΔE ≥ 20 deux à deux, pour chaque simulation.
            var core = new[] { ItemStatus.Todo, ItemStatus.InProgress, ItemStatus.Done, ItemStatus.Failed, ItemStatus.Locked };
            foreach (var cvd in AllCvd)
                for (int i = 0; i < core.Length; i++)
                    for (int j = i + 1; j < core.Length; j++)
                    {
                        double d = ItemStatuses.DeltaE(ItemStatuses.Simulate(ItemStatuses.Color(core[i]), cvd),
                                                       ItemStatuses.Simulate(ItemStatuses.Color(core[j]), cvd));
                        Assert.That(d, Is.GreaterThanOrEqualTo(20.0), $"{core[i]} / {core[j]} ({cvd})");
                    }
        }

        [Test]
        public void DoneAndTodoAreNotAGreenRedPair()
        {
            // Fait / à faire s'opposent sur l'axe jaune–bleu-vert et par la luminance, jamais vert contre rouge.
            var todo = ItemStatuses.Color(ItemStatus.Todo);
            Assert.That(todo.R, Is.GreaterThan(todo.B), "à faire : ambre");
            Assert.That(todo.G, Is.GreaterThan(0.6f), "à faire n'est pas rouge");
        }

        [Test]
        public void StatusRules()
        {
            Assert.That(ItemStatuses.Of(done: false, unlocked: true), Is.EqualTo(ItemStatus.Todo));
            Assert.That(ItemStatuses.Of(done: true, unlocked: true), Is.EqualTo(ItemStatus.Done));
            Assert.That(ItemStatuses.Of(done: false, unlocked: false), Is.EqualTo(ItemStatus.Locked));
            Assert.That(ItemStatuses.Of(done: false, unlocked: true, failedTries: 2), Is.EqualTo(ItemStatus.Failed));
            Assert.That(ItemStatuses.Of(done: true, unlocked: true, active: true), Is.EqualTo(ItemStatus.InProgress));
            Assert.That(ItemStatuses.Of(done: true, unlocked: true, failedTries: 3), Is.EqualTo(ItemStatus.Done), "réussi après échecs");
            Assert.That(ItemStatuses.Of(false, true, recommended: true), Is.EqualTo(ItemStatus.Recommended));
            Assert.That(ItemStatuses.OfQuestFlag(""), Is.EqualTo(ItemStatus.Todo));
            Assert.That(ItemStatuses.OfQuestFlag("", unlocked: false), Is.EqualTo(ItemStatus.Locked));
            Assert.That(ItemStatuses.OfQuestFlag("carry"), Is.EqualTo(ItemStatus.InProgress));
            Assert.That(ItemStatuses.OfQuestFlag("active"), Is.EqualTo(ItemStatus.InProgress));
            Assert.That(ItemStatuses.OfQuestFlag("done"), Is.EqualTo(ItemStatus.Done));
            Assert.That(ItemStatuses.OfArticle(true, true, true, true), Is.EqualTo(ItemStatus.Equipped));
            Assert.That(ItemStatuses.OfArticle(false, true, false, false), Is.EqualTo(ItemStatus.Owned));
            Assert.That(ItemStatuses.OfArticle(false, false, true, false), Is.EqualTo(ItemStatus.Locked), "trop cher");
            Assert.That(ItemStatuses.OfArticle(false, false, false, true), Is.EqualTo(ItemStatus.Locked), "niveau");
            Assert.That(ItemStatuses.OfArticle(false, false, true, true), Is.EqualTo(ItemStatus.Todo));
        }

        [Test]
        public void ReadingOrder_ToDoThenInProgressThenLockedThenDone_StableInsideEachGroup()
        {
            var s = new List<ItemStatus>
            {
                ItemStatus.Done, ItemStatus.Locked, ItemStatus.Todo, ItemStatus.InProgress,
                ItemStatus.Failed, ItemStatus.Done, ItemStatus.Todo, ItemStatus.Locked,
            };
            var order = ItemStatuses.ReadingOrder(s);
            Assert.That(order, Is.EqualTo(new[] { 2, 4, 6, 3, 1, 7, 0, 5 }));
        }

        [Test]
        public void Counter()
        {
            var s = new[] { ItemStatus.Done, ItemStatus.Todo, ItemStatus.Failed, ItemStatus.Done, ItemStatus.Locked, ItemStatus.InProgress, ItemStatus.Done };
            var (done, total) = ItemStatuses.Count(s);
            Assert.That(done, Is.EqualTo(3));
            Assert.That(total, Is.EqualTo(7));
            Assert.That(ItemStatuses.CountIn(s, StatusBucket.ToDo), Is.EqualTo(2));
            Assert.That(ItemStatuses.CountIn(s, StatusBucket.Locked), Is.EqualTo(1));
        }

        [Test]
        public void LinearCompositionIsLighterThanGammaMix()
        {
            // Rappel du piège (ui-guide) : un blanc à 30 % sur du noir, composé en linéaire, paraît gris moyen (≈ 0,58 sRGB).
            var c = ItemStatuses.Over(new Rgb(1f, 1f, 1f), 0.3, new Rgb(0f, 0f, 0f));
            Assert.That(c.R, Is.InRange(0.55f, 0.61f));
        }
    }
}

namespace ChMickair.Sim.Tests
{
    public class QuestLogTests
    {
        [Test]
        public void QuestStatesFollowFlags()
        {
            var inv = new Inventory();
            var all = QuestLog.All();
            Assert.That(all.Select(q => q.Id).Distinct().Count(), Is.EqualTo(all.Count));
            var letter = all.First(q => q.Id == "letter");
            var parcel = all.First(q => q.Id == "parcel");
            Assert.That(QuestLog.StatusOf(letter, inv), Is.EqualTo(ItemStatus.Locked), "la lettre attend le panier");
            Assert.That(QuestLog.StatusOf(parcel, inv), Is.EqualTo(ItemStatus.Todo));
            inv.Flags["basket_quest"] = "done";
            inv.Flags["parcel_quest"] = "carry";
            Assert.That(QuestLog.StatusOf(letter, inv), Is.EqualTo(ItemStatus.Todo));
            Assert.That(QuestLog.StatusOf(parcel, inv), Is.EqualTo(ItemStatus.InProgress));
            inv.Flags["parcel_quest"] = "done";
            Assert.That(QuestLog.StatusOf(parcel, inv), Is.EqualTo(ItemStatus.Done));
            Assert.That(all.Where(q => q.Coins > 0).Count(), Is.EqualTo(Npcs.Challenges.Length), "les défis de personnages ont leurs pièces");
        }
    }
}

namespace ChMickair.Sim.Tests
{
    public class GearCompareTests
    {
        static string Harness(string model) => ShopCatalog.ArticleId(model, ClothingRange.Find(model).Colours[0].Key);

        [Test]
        public void WingComparisonShowsGlideSpeedWeightAndCertification()
        {
            var cur = ShopCatalog.DefaultWing;
            var cand = ShopCatalog.All.First(a => a.IsWing && a.ModelKey != ShopCatalog.Get(cur).ModelKey && ShopCatalog.WingSpecOf(a.Id).TargetGlide > ShopCatalog.WingSpecOf(cur).TargetGlide + 0.2f).Id;
            var rows = GearCompare.Rows(cur, cand);
            var glide = rows.First(r => r.LabelKey == "SHOP_STAT_GLIDE");
            Assert.That(glide.Trend, Is.EqualTo(CompareTrend.Better));
            Assert.That(glide.Direction, Is.EqualTo(1));
            Assert.That(rows.Select(r => r.LabelKey), Does.Contain("V33L_CMP_WEIGHT"));
            Assert.That(rows.Select(r => r.LabelKey), Does.Contain("SHOP_STAT_CERT"));
            Assert.That(rows.First(r => r.LabelKey == "SHOP_STAT_CERT").Trend, Is.Not.EqualTo(CompareTrend.Better), "la classe EN n'est jamais « mieux »");
        }

        [Test]
        public void RaceHarnessIsLighterAndLessProtectiveThanStandard()
        {
            var rows = GearCompare.Rows(Harness("harness_std"), Harness("harness_race"));
            Assert.That(rows.First(r => r.LabelKey == "V33L_CMP_WEIGHT").Trend, Is.EqualTo(CompareTrend.Better), "1,9 kg contre 3,5 kg");
            Assert.That(rows.First(r => r.LabelKey == "V33L_CMP_WEIGHT").Direction, Is.EqualTo(-1));
            Assert.That(rows.Select(r => r.LabelKey), Does.Contain("V33L_CMP_DRAG"));
        }

        [Test]
        public void WornSpecialWingCountsInTheWindAdvice()
        {
            // V33-LISIBILITE : la voile Rufus (hors boutique) portée doit être conseillée quand le vent lui convient.
            var inv = new Inventory();
            inv.Articles.Add(SpecialPilot.WingArticle);
            Assert.That(GearLoadout.Equip(inv, SpecialPilot.WingArticle, true), Is.EqualTo(EquipResult.Ok));
            var adv = GearAdvice.For(inv, 15f, 1200f);
            Assert.That(adv.WingFits, Is.True);
            Assert.That(adv.Wing, Is.EqualTo(SpecialPilot.WingArticle));
        }

        [Test]
        public void SameArticleHasNothingToCompare()
        {
            Assert.That(GearCompare.Rows(ShopCatalog.DefaultWing, ShopCatalog.DefaultWing), Is.Empty);
            Assert.That(GearCompare.Rows(null, ShopCatalog.DefaultWing), Is.Empty);
        }

        [Test]
        public void TrendAndCertRank()
        {
            Assert.That(GearCompare.Trend(9f, 10f, true), Is.EqualTo(CompareTrend.Better));
            Assert.That(GearCompare.Trend(4f, 5f, false), Is.EqualTo(CompareTrend.Worse));
            Assert.That(GearCompare.Trend(4f, 4f, false), Is.EqualTo(CompareTrend.Same));
            Assert.That(GearCompare.CertRank("EN-A"), Is.LessThan(GearCompare.CertRank("EN-C")));
            Assert.That(GearCompare.CertRank("CCC"), Is.EqualTo(5));
        }

        [Test]
        public void CategoriesAndOwnedArticles()
        {
            var inv = new Inventory();
            var race = Harness("harness_race");
            inv.Articles.Add(race);
            Assert.That(GearCompare.CategoryOf(ShopSlot.Harness), Is.EqualTo(BagCategory.Harness));
            Assert.That(GearCompare.CategoryOf(ShopSlot.Gloves), Is.EqualTo(BagCategory.Clothing));
            var owned = GearCompare.OwnedArticles(inv, BagCategory.Harness);
            Assert.That(owned, Does.Contain(race));
            Assert.That(owned[0], Is.EqualTo(inv.Worn(ShopSlot.Harness)), "le porté d'abord");
            Assert.That(GearCompare.StatusOfArticle(inv, race), Is.EqualTo(ItemStatus.Owned));
            Assert.That(GearCompare.StatusOfArticle(inv, inv.Worn(ShopSlot.Harness)), Is.EqualTo(ItemStatus.Equipped));
            Assert.That(GearCompare.Order.Select(GearCompare.CategoryKey).Distinct().Count(), Is.EqualTo(8));
        }
    }
}
