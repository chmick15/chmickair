using NUnit.Framework;

// Chantier 1b (L4) : profil du pilote lu dans l'inventaire pour le moniteur (SchoolProfiles.From) : voile équipée dans ou hors de sa
// plage de PTV, parakite possédé. Les offres elles-mêmes sont testées dans sim-tests-missions/V34Lecons456Tests.
namespace ChMickair.Sim.Tests
{
    public class V34SchoolProfileTests
    {
        [Test]
        public void AStarterWingIsInsideTheRangeAtTheDefaultWeightAndOutsideForAVeryHeavyPilot()
        {
            var inv = new Inventory();
            var p = SchoolProfiles.From(inv, GearLoadout.DefaultPilotKg);
            Assert.IsFalse(p.WingOutOfPtv, "le poids par défaut vole avec la voile de départ");
            Assert.IsFalse(p.OwnsParakite);
            Assert.IsTrue(SchoolProfiles.From(inv, 160f).WingOutOfPtv, "160 kg : la voile de départ est surchargée");
            Assert.IsTrue(SchoolProfiles.From(inv, 35f).WingOutOfPtv, "35 kg : sous-chargée");
            Assert.IsFalse(SchoolProfiles.From(null, 75f).WingOutOfPtv);
        }

        [Test]
        public void OwningAMiniWingIsSeenButOwningAnotherModelIsNot()
        {
            var inv = new Inventory();
            inv.GrantArticle(ShopCatalog.WingId("piej_cross", "M", "origine"));
            Assert.IsFalse(SchoolProfiles.From(inv, 75f).OwnsParakite);
            inv.GrantArticle(ShopCatalog.WingId("nanard_sprint", "M", "origine"));
            Assert.IsTrue(SchoolProfiles.From(inv, 75f).OwnsParakite);
        }
    }
}
