using NUnit.Framework;

// v17 : règles des pièces de vol (calcul pur) : gain au-dessus du record seulement, plafond par vol, bonus de posé
// précis une fois par terrain, altitude vue sans paiement (leçon, mission, compétition).
namespace ChMickair.Sim.Tests
{
    public class FlightRewardRulesTests
    {
        [Test]
        public void ClimbBackToTheRecordPaysNothingTwice()
        {
            var m = new FlightRewardMeter();
            m.StartFlight();
            Assert.AreEqual(0, m.AddAltitude(1000f), "premier point du vol : record, rien gagné");
            Assert.AreEqual(0, m.AddAltitude(1100f), "100 m : pas encore une pièce (1 pièce à 150 m)");
            Assert.AreEqual(0, m.AddAltitude(900f), "descente : rien");
            Assert.AreEqual(0, m.AddAltitude(1100f), "remonte au record : rien, pas de repaiement");
            Assert.AreEqual(1, m.AddAltitude(1150f), "50 m au-dessus du record : 150 m cumulés, une pièce");
            Assert.AreEqual(150f, m.LiftM, 0.01f, "gain compté au-dessus du record seulement");
        }

        [Test]
        public void FlightCapLimitsCoinsPerFlight()
        {
            var m = new FlightRewardMeter();
            m.StartFlight();
            int got = m.AddDistance(200000f);   // 40 pièces brutes
            Assert.AreEqual(FlightRewardMeter.FlightCapCoins, got, "distance : plafonnée au plafond du vol");
            Assert.That(m.FlightCapReached, "plafond atteint");
            m.NoteAltitude(1000f);
            Assert.AreEqual(0, m.AddAltitude(1600f), "altitude après le plafond : aucune pièce");
            Assert.AreEqual(0, m.AddDistance(50000f), "distance après le plafond : aucune pièce");
        }

        [Test]
        public void NewFlightResetsRecordAndCap()
        {
            var m = new FlightRewardMeter();
            m.StartFlight();
            m.AddDistance(200000f);
            m.StartFlight();
            Assert.AreEqual(0, m.FlightCoins, "nouveau vol : compteur remis à zéro");
            Assert.AreEqual(1, m.AddDistance(5000f), "nouveau vol : 5 km paient de nouveau");
            Assert.AreEqual(0, m.AddAltitude(2000f), "premier point du nouveau vol : record");
            Assert.AreEqual(1, m.AddAltitude(2150f), "150 m au-dessus du record du nouveau vol");
        }

        [Test]
        public void AltitudeSeenWithoutPayingDoesNotPayLater()
        {
            var m = new FlightRewardMeter();
            m.StartFlight();
            m.NoteAltitude(1000f);
            m.NoteAltitude(1300f);   // leçon ou mission : 300 m gagnés sans paiement
            Assert.AreEqual(0, m.AddAltitude(1300f), "même altitude après la leçon : rien");
            Assert.AreEqual(0, m.AddAltitude(1400f), "100 m au-dessus : pas encore une pièce");
            Assert.AreEqual(1, m.AddAltitude(1450f), "150 m au-dessus du record : une pièce");
        }

        [Test]
        public void PrecisionBonusIsPaidOncePerLandingSite()
        {
            Assert.AreEqual(FlightRewardMeter.PrecisionCoins, FlightRewardMeter.PrecisionBonus(5f, false), "posé à 5 m, terrain neuf : bonus");
            Assert.AreEqual(0, FlightRewardMeter.PrecisionBonus(5f, true), "même terrain déjà payé : rien");
            Assert.AreEqual(0, FlightRewardMeter.PrecisionBonus(12f, false), "posé à 12 m : pas de bonus");
        }
    }
}
