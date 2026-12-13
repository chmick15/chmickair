using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using NUnit.Framework;

// v33 « refuge et télésièges » (lot V33-REFUGE) : deux télésièges qui rapprochent les sommets du Venturi et du Cumulus, un
// refuge du Cumulus tenu par un gardien (nuit et petit déjeuner payés en pièces). Durées Naismith depuis les gares amont et
// depuis le refuge ; prix, énergie, heure et pièces insuffisantes des services ; ouverture de jour des télésièges.
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class V33RefugeTests
    {
        static RegionData Region => TestData.Region;

        static float Slope(RegionData region, Vector2 c, float r = 20f)
        {
            float dx = Math.Abs(region.Hf.HeightAt(c.X + r, c.Y) - region.Hf.HeightAt(c.X - r, c.Y)) / (2f * r);
            float dz = Math.Abs(region.Hf.HeightAt(c.X, c.Y + r) - region.Hf.HeightAt(c.X, c.Y - r)) / (2f * r);
            return Math.Max(dx, dz);
        }

        static Vector2 Xz(Vector3 p) => new Vector2(p.X, p.Z);

        static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float l2 = ab.LengthSquared();
            float u = l2 < 1e-6f ? 0f : Math.Max(0f, Math.Min(1f, Vector2.Dot(p - a, ab) / l2));
            return Vector2.Distance(p, a + ab * u);
        }

        static Inventory Wallet(int coins)
        {
            var inv = new Inventory();
            inv.Coins = coins;
            return inv;
        }

        // ------------------------------------------------------------------ télésièges : réglages

        [Test]
        public void TwoChairliftsAreDefinedWithTheClientSpeedAndFare()
        {
            var specs = ChairliftCatalog.All();
            Assert.AreEqual(2, specs.Length, "deux télésièges : Venturi et Cumulus (16 km les séparent)");
            Assert.AreEqual(1, specs.Count(s => s.Id == ChairliftCatalog.VenturiId));
            Assert.AreEqual(1, specs.Count(s => s.Id == ChairliftCatalog.CumulusId));
            foreach (var s in specs)
            {
                Assert.IsTrue(s.Chair, s.Id + " : télésiège (sièges)");
                Assert.AreEqual(2.3f, s.SpeedMs, 1e-4f, s.Id + " : 2,3 m/s");
                Assert.AreEqual(3, s.Fare, s.Id + " : 3 pièces par passage");
                Assert.That(s.Seats, Is.InRange(2, 4), s.Id + " : 2 à 4 places");
                Assert.AreEqual(8f, s.OpenFromH, s.Id + " : ouvert de jour, à partir de 8 h");
                Assert.AreEqual(17.5f, s.OpenToH, s.Id + " : fermé à 17 h 30");
            }
        }

        [Test]
        public void ChairliftsOpenOnlyByDay()
        {
            var s = ChairliftCatalog.All()[0];
            Assert.IsFalse(s.IsOpen(7.9f));
            Assert.IsTrue(s.IsOpen(8f));
            Assert.IsTrue(s.IsOpen(12f));
            Assert.IsTrue(s.IsOpen(17.4f));
            Assert.IsFalse(s.IsOpen(17.5f));
            Assert.IsFalse(s.IsOpen(20f));
            Assert.IsTrue(LiftSpecCable().IsOpen(3f), "le téléphérique reste toujours ouvert");
        }

        static LiftSpec LiftSpecCable() => LiftSpec.Cable((Vector2.Zero, Vector2.One));

        [Test]
        public void StationsStandNearTheirParkingAndTheTopStationsAreWhereTheDurationsNeedThem()
        {
            var lifts = ChairliftCatalog.Network(Region);
            var venturi = lifts.Lines.First(l => l.Spec.Id == ChairliftCatalog.VenturiId);
            var cumulus = lifts.Lines.First(l => l.Spec.Id == ChairliftCatalog.CumulusId);
            var pv = Region.PoiPosition("deco_mont_venturi");
            var pc = Region.PoiPosition("deco_cumulus");
            Assert.Less(Vector2.Distance(Xz(venturi.Bottom), new Vector2(pv.X, pv.Z)), 80f, "gare aval du Venturi à 40 m du parking, hors du sentier");
            Assert.Less(Vector2.Distance(Xz(cumulus.Bottom), new Vector2(pc.X, pc.Z)), 80f, "gare aval du Cumulus près du parking (≈ 55 m)");
            var cableTop = Xz(new CableCar(Region).Top);
            Assert.Greater(Vector2.Distance(Xz(cumulus.Bottom), cableTop), 90f, "la gare aval du Cumulus ne tombe pas sur la gare du téléphérique");
            Assert.That(venturi.Top.Y, Is.InRange(2400f, 2520f), "amont du Venturi vers 2 400 m (2 476 m)");
            Assert.That(cumulus.Top.Y, Is.InRange(2600f, 2720f), "amont du Cumulus à 2 660 m (≤ 2 h de marche)");
            foreach (var l in new[] { venturi, cumulus })
            {
                Assert.Less(Slope(Region, l.Spec.Bottom), 0.3f, l.Spec.Id + " : gare aval posée sur un terrain peu pentu");
                Assert.Less(Slope(Region, l.Spec.Top), 0.3f, l.Spec.Id + " : gare amont posée sur un terrain peu pentu");
            }
        }

        [Test]
        public void ChairliftRidesAreRealisticInLengthAndTime()
        {
            foreach (var spec in ChairliftCatalog.All())
            {
                var line = new CableCar(Region, spec);
                double rideMin = line.Length / spec.SpeedMs / 60.0;
                Console.WriteLine($"[V33R] {spec.Id} : longueur {line.Length:0} m, montée {rideMin:0.0} min, {line.Cabins} sièges, pylônes {line.Path.Count - 2}");
                Assert.That(line.Length, Is.InRange(1500f, 2500f), spec.Id + " : longueur d'une ligne de télésiège");
                Assert.That(rideMin, Is.InRange(9.0, 18.0), spec.Id + " : une montée de 9 à 18 min à 2,3 m/s");
                Assert.That(line.Cabins, Is.GreaterThanOrEqualTo(40), spec.Id + " : assez de sièges sur la boucle");
                Assert.AreEqual(0, line.Cabins % 2, spec.Id + " : une moitié par voie");
            }
        }

        [Test]
        public void ARideFromTheBottomArrivesAtTheTopStation()
        {
            var lifts = ChairliftCatalog.Network(Region);
            var venturi = lifts.Lines.First(l => l.Spec.Id == ChairliftCatalog.VenturiId);
            var inv = Wallet(10);
            Assert.AreEqual("up", venturi.CanBoard(venturi.BoardPoint(true), inv, 10f), "on peut monter au bas de la ligne à 10 h");
            Assert.IsTrue(venturi.Charge(inv), "le passage est payé");
            Assert.AreEqual(7, inv.Coins, "3 pièces prises");
            lifts.Board(venturi, true);
            double t = 0.0;
            bool arrived = false;
            for (int i = 0; i < 120 * 3000 && !arrived; i++)
            {
                arrived = lifts.Step(1f / 120f);
                t += 1.0 / 120.0;
            }
            Assert.IsTrue(arrived, "la cabine arrive à la gare amont");
            double expected = venturi.Length / venturi.SpeedMs;
            Assert.That(t, Is.InRange(expected, expected + 120.0), "durée de la montée : longueur / vitesse, plus l'attente du siège (≤ 40 s), l'approche et l'embarquement");
            Assert.AreEqual(CablePhase.Alighting, lifts.Phase, "débarquement à la gare amont");
        }

        [Test]
        public void ChairliftRefusesWhenClosedOrWithoutCoins()
        {
            var lifts = ChairliftCatalog.Network(Region);
            var cumulus = lifts.Lines.First(l => l.Spec.Id == ChairliftCatalog.CumulusId);
            Assert.AreEqual(LiftRefusal.Closed, cumulus.Refusal(Wallet(10), 7f), "fermé avant 8 h");
            Assert.AreEqual(LiftRefusal.Closed, cumulus.Refusal(Wallet(10), 18f), "fermé le soir");
            Assert.AreEqual(LiftRefusal.Money, cumulus.Refusal(Wallet(2), 10f), "deux pièces ne suffisent pas");
            Assert.AreEqual(LiftRefusal.None, cumulus.Refusal(Wallet(3), 10f), "trois pièces suffisent");
            var poor = Wallet(2);
            Assert.IsFalse(cumulus.Charge(poor), "le passage n'est pas pris sans pièces");
            Assert.AreEqual(2, poor.Coins, "aucune pièce prise");
            Assert.AreEqual("", cumulus.CanBoard(cumulus.BoardPoint(true), Wallet(10), 6f), "pas de montée fermé");
            Assert.AreEqual("", cumulus.CanBoard(cumulus.BoardPoint(true), Wallet(2), 10f), "pas de montée sans pièces");
        }

        [Test]
        public void CableCarStillNeedsItsPassAndIsAlwaysOpen()
        {
            var cable = new CableCar(Region);
            Assert.AreEqual(LiftRefusal.Pass, cable.Refusal(Wallet(50), 10f), "le téléphérique demande le forfait");
            var inv = Wallet(0);
            inv.Add("cable_pass");
            Assert.AreEqual(LiftRefusal.None, cable.Refusal(inv, 3f), "forfait : ouvert à toute heure");
            Assert.AreEqual(0, cable.Spec.Fare);
        }

        // ------------------------------------------------------------------ durées de marche

        [Test]
        public void VenturiSummitIsWithinAnHourAndAHalfFromItsChairliftTop()
        {
            var venturi = ChairliftCatalog.Network(Region).Lines.First(l => l.Spec.Id == ChairliftCatalog.VenturiId);
            var summit = Region.PoiPosition("mont_venturi");
            double s = WalkPace.EstimateS(Region, Xz(venturi.Top), Xz(summit));
            Console.WriteLine($"[V33R] Venturi depuis la gare amont : {s / 60:0} min");
            Assert.That(s / 60, Is.InRange(45, 90), "cible ≤ 1 h 30 depuis la gare amont (Naismith, ×1,3)");
        }

        [Test]
        public void CumulusSummitIsBetweenFortyFiveMinutesAndTwoHoursFromItsChairliftTop()
        {
            var cumulus = ChairliftCatalog.Network(Region).Lines.First(l => l.Spec.Id == ChairliftCatalog.CumulusId);
            var summit = Region.PoiPosition("pic_cumulus");
            double s = WalkPace.EstimateS(Region, Xz(cumulus.Top), Xz(summit));
            Console.WriteLine($"[V33R] Cumulus depuis la gare amont : {s / 60:0} min");
            Assert.That(s / 60, Is.InRange(45, 120), "entre 45 min (mérité) et 2 h depuis la gare amont");
        }

        [Test]
        public void SummitTimesFromTheRefugeAreReported()
        {
            var refuge = Xz(Region.PoiPosition(RefugeRules.PoiId));
            double c = WalkPace.EstimateS(Region, refuge, Xz(Region.PoiPosition("pic_cumulus"))) / 60;
            double v = WalkPace.EstimateS(Region, refuge, Xz(Region.PoiPosition("mont_venturi"))) / 60;
            Console.WriteLine($"[V33R] depuis le refuge : Cumulus {c:0} min, Venturi {v:0} min");
            Assert.That(c, Is.InRange(90, 120), "depuis le refuge, le Cumulus est à 1 h 30 - 2 h : le refuge sert au sommet");
        }

        // ------------------------------------------------------------------ refuge : lieu et services

        [Test]
        public void TheRefugeIsASecretPlaceOnTheCumulusRoute()
        {
            var p = Region.Poi(RefugeRules.PoiId);
            Assert.IsNotNull(p, "le refuge est un lieu de region.json");
            Assert.AreEqual("refuge", p.Type);
            Assert.IsTrue(p.Secret, "découvert en s'en approchant (« Aller à… » et carte ensuite)");
            Assert.That(p.Y, Is.InRange(2650f, 2720f), "refuge à 2 690 m, près de la gare amont du Cumulus (≈ 1 h 40 du sommet)");
            Assert.Less(Region.TrailDistance(p.X, p.Z), 260f, "à moins de 260 m de l'itinéraire du Cumulus (le raccord du sentier)");
            var cumulus = ChairliftCatalog.Network(Region).Lines.First(l => l.Spec.Id == ChairliftCatalog.CumulusId);
            float dTop = Vector2.Distance(Xz(new Vector3(p.X, p.Y, p.Z)), Xz(cumulus.Top));
            Assert.That(dTop, Is.InRange(60f, 160f), "près de la gare amont, sans toucher la gare");
            float dLine = float.MaxValue;
            for (int i = 1; i < cumulus.Path.Count; i++)
                dLine = Math.Min(dLine, SegmentDistance(Xz(new Vector3(p.X, p.Y, p.Z)), Xz(cumulus.Path[i - 1]), Xz(cumulus.Path[i])));
            Assert.Greater(dLine, 60f, "à l'écart du câble du télésiège");
            Assert.Less(Slope(Region, Xz(Region.PoiPosition(RefugeRules.PoiId))), 0.5f, "pente modérée : le soubassement de pierre descend jusqu'au sol");
        }

        [Test]
        public void NightCostsSixCoinsAndWakesTheDayAtSeven()
        {
            var inv = Wallet(10);
            var r = RefugeRules.Night(inv, 0.2, 19f);
            Assert.AreEqual(RefugeOutcome.Done, r.Outcome);
            Assert.AreEqual(4, inv.Coins, "6 pièces prises");
            Assert.AreEqual(1.0, r.Energy, 1e-9, "énergie rechargée à fond");
            Assert.AreEqual(7f, r.Hour, "le matin suivant, 7 h");
            Assert.AreEqual(RefugeRules.NightPrice, r.Price);
        }

        [Test]
        public void NightRefusesPolitelyWhenTheCoinsAreMissingOrTooEarly()
        {
            var poor = Wallet(5);
            var r = RefugeRules.Night(poor, 0.4, 19f);
            Assert.AreEqual(RefugeOutcome.NoMoney, r.Outcome, "cinq pièces ne suffisent pas");
            Assert.AreEqual(5, poor.Coins, "aucune pièce prise");
            Assert.AreEqual(0.4, r.Energy, 1e-9, "énergie inchangée");
            Assert.AreEqual(-1f, r.Hour, "heure inchangée");
            var early = RefugeRules.Night(Wallet(10), 0.4, 12f);
            Assert.AreEqual(RefugeOutcome.WrongTime, early.Outcome, "pas de nuit à midi");
        }

        [Test]
        public void BreakfastGivesEnergyOncePerMorningAndCostsThreeCoins()
        {
            var inv = Wallet(6);
            var r = RefugeRules.Breakfast(inv, 0.2, 8f, 0);
            Assert.AreEqual(RefugeOutcome.Done, r.Outcome);
            Assert.AreEqual(3, inv.Coins, "3 pièces prises");
            Assert.AreEqual(0.2 + RefugeRules.BreakfastEnergy, r.Energy, 1e-9, "énergie remontée");
            var again = RefugeRules.Breakfast(inv, r.Energy, 9f, 0);
            Assert.AreEqual(RefugeOutcome.AlreadyServed, again.Outcome, "un seul petit déjeuner par matin");
            Assert.AreEqual(3, inv.Coins, "rien pris la seconde fois");
            var nextDay = RefugeRules.Breakfast(inv, 0.5, 8f, 1);
            Assert.AreEqual(RefugeOutcome.Done, nextDay.Outcome, "le lendemain matin, un nouveau petit déjeuner");
        }

        [Test]
        public void BreakfastEnergyIsCappedAtFullAndNeedsTheMorning()
        {
            var inv = Wallet(10);
            var full = RefugeRules.Breakfast(inv, 0.9, 7f, 0);
            Assert.AreEqual(1.0, full.Energy, 1e-9, "plafonnée à 100 %");
            Assert.AreEqual(RefugeOutcome.WrongTime, RefugeRules.Breakfast(Wallet(10), 0.5, 11f, 0).Outcome, "pas après 11 h");
            Assert.AreEqual(RefugeOutcome.WrongTime, RefugeRules.Breakfast(Wallet(10), 0.5, 6f, 0).Outcome, "pas avant 7 h");
            Assert.AreEqual(RefugeOutcome.NoMoney, RefugeRules.Breakfast(Wallet(2), 0.5, 9f, 0).Outcome, "deux pièces ne suffisent pas");
        }

        [Test]
        public void TheGuardianOffersNightAndBreakfastOnlyAtTheRightHours()
        {
            var npcs = new Npcs(Region);
            var inv = Wallet(10);
            var evening = npcs.Options(RefugeRules.GuardianId, inv, 18f).Select(o => o.Action).ToList();
            CollectionAssert.Contains(evening, "refuge_night");
            CollectionAssert.DoesNotContain(evening, "refuge_breakfast");
            var morning = npcs.Options(RefugeRules.GuardianId, inv, 8f).Select(o => o.Action).ToList();
            CollectionAssert.Contains(morning, "refuge_breakfast");
            CollectionAssert.DoesNotContain(morning, "refuge_night");
            Assert.IsEmpty(npcs.Options(RefugeRules.GuardianId, inv, 13f), "rien à midi");
            Assert.AreEqual("V33R_GUARDIAN_HELLO", npcs.Greeting(RefugeRules.GuardianId, inv));
            Assert.IsTrue(npcs.Positions.ContainsKey(RefugeRules.GuardianId), "le gardien est posé au refuge");
            float d = Vector2.Distance(Xz(npcs.Positions[RefugeRules.GuardianId]), Xz(Region.PoiPosition(RefugeRules.PoiId)));
            Assert.That(d, Is.InRange(8f, 30f), "le gardien est près du refuge, hors du bâtiment (7 m de demi-largeur)");
        }

        [Test]
        public void TheRefugeIsBuiltWithItsGuardianAndTheChairliftsHaveStations()
        {
            var npcs = new Npcs(Region);
            var hamlets = new Hamlets(Region, npcs);
            var trails = new TrailNetwork(Region);
            var cable = new CableCar(Region);
            var shuttle = new Shuttle(Region, trails, hamlets);
            var layout = new WorldLayout(Region, trails, npcs, hamlets, cable, shuttle);
            Assert.AreEqual(1, layout.CountBuildings(BuildingKind.Refuge), "un refuge");
            Assert.AreEqual(4, layout.CountBuildings(BuildingKind.ChairStation), "deux gares par télésiège");
            Assert.AreEqual(2, layout.Chairs.Count);
            Assert.AreEqual(npcs.Ids.Count - 1, layout.CountBuildings(BuildingKind.Hut), "un abri par personnage, sauf le gardien (dans le refuge)");
            Assert.That(layout.Pylons.Count, Is.GreaterThan(10), "pylônes du téléphérique et des télésièges");
        }

        [Test]
        public void EveryRefugeAndLiftTextIsTranslatedInStringsCsv()
        {
            string i18n = Path.GetFullPath(Path.Combine(TestData.RegionDir, "..", "..", "i18n", "strings.csv"));
            var lines = File.ReadAllLines(i18n, Encoding.UTF8);
            string[] keys =
            {
                "V33R_GUARDIAN_ROLE", "V33R_GUARDIAN_HELLO", "V33R_GUARDIAN_NIGHT", "V33R_GUARDIAN_BREAKFAST", "V33R_NIGHT_DONE",
                "V33R_BREAKFAST_DONE", "V33R_NO_MONEY", "V33R_BREAKFAST_ALREADY", "V33R_NIGHT_LATE", "V33R_BREAKFAST_LATE",
                "V33R_LIFT_CLOSED", "V33R_LIFT_MONEY", "V33R_PROMPT_CHAIR", "V33R_TOAST_CHAIR_WAIT", "V33R_TRIP_HUD_CHAIR",
                "V33R_CHAIR_VENTURI", "V33R_CHAIR_CUMULUS", "POI_NAME_refuge_cumulus", "V33R_SUMMIT_VENTURI_BRIEF",
                "V33R_SUMMIT_CUMULUS_BRIEF",
            };
            foreach (var k in keys)
            {
                var line = lines.FirstOrDefault(l => l.StartsWith(k + ",", StringComparison.Ordinal));
                Assert.IsNotNull(line, k + " : clé dans strings.csv");
                // Quatre colonnes au moins : la clé, puis fr, en, es (les virgules des textes sont entre guillemets ou non).
                Assert.That(line.Length - k.Length - 1, Is.GreaterThan(20), k + " : texte non vide");
                Assert.That(line.Count(c => c == ','), Is.GreaterThanOrEqualTo(3), k + " : trois langues");
            }
        }
        [Test]
        public void ThePilotSitsOnAChairlistSeatWithHangingFeet()
        {
            var lifts = ChairliftCatalog.Network(Region);
            var venturi = lifts.Lines.First(l => l.Spec.Id == ChairliftCatalog.VenturiId);
            var inv = Wallet(10);
            Assert.IsTrue(venturi.Charge(inv));
            lifts.Board(venturi, true);
            for (int i = 0; i < 120 * 600 && !venturi.Riding; i++) lifts.Step(1f / 120f);
            Assert.IsTrue(venturi.Riding, "la cabine roule");
            var seat = venturi.CabinPosition();
            var feet = venturi.PilotPosition();
            Assert.That(seat.Y - feet.Y, Is.EqualTo(CableCar.SeatedFeetDropM).Within(1e-3f), "pieds pendants sous le siège");
            var cable = new CableCar(Region);
            Assert.IsFalse(cable.Spec.Chair, "le téléphérique n'est pas un télésiège");
        }

        [Test]
        public void ThePilotSitsDownWhenBoardingAndStandsUpWhenAlighting()
        {
            var lifts = ChairliftCatalog.Network(Region);
            var venturi = lifts.Lines.First(l => l.Spec.Id == ChairliftCatalog.VenturiId);
            Assert.That(venturi.Charge(Wallet(10)), Is.True);
            lifts.Board(venturi, true);
            float maxBoarding = 0f;
            for (int i = 0; i < 120 * 600 && !venturi.Riding; i++)
            {
                lifts.Step(1f / 120f);
                if (venturi.Phase == CablePhase.Waiting || venturi.Phase == CablePhase.Docking)
                    Assert.That(lifts.SeatedFraction, Is.EqualTo(0f), "debout sur le quai");
                if (venturi.Phase == CablePhase.Boarding) maxBoarding = Math.Max(maxBoarding, lifts.SeatedFraction);
            }
            Assert.That(maxBoarding, Is.GreaterThan(0.9f), "assis à la fin de l'embarquement");
            Assert.That(lifts.SeatedFraction, Is.EqualTo(1f), "assis pendant le trajet");
            bool alighting = false;
            for (int i = 0; i < 120 * 3000 && venturi.Phase != CablePhase.Idle; i++)
            {
                lifts.Step(1f / 120f);
                alighting |= venturi.Phase == CablePhase.Alighting;
            }
            Assert.That(alighting, Is.True, "débarquement");
            Assert.That(venturi.SeatedFraction, Is.EqualTo(0f), "debout à l'arrivée");
            Assert.That(new CableCar(Region).SeatedFraction, Is.EqualTo(0f), "le téléphérique : debout");
        }

        [Test]
        public void TheRefugeStoneBaseTouchesTheGroundUnderItsWholeFootprint()
        {
            var npcs = new Npcs(Region);
            var hamlets = new Hamlets(Region, npcs);
            var trails = new TrailNetwork(Region);
            var layout = new WorldLayout(Region, trails, npcs, hamlets, new CableCar(Region), new Shuttle(Region, trails, hamlets));
            var b = layout.Buildings.First(x => x.Kind == BuildingKind.Refuge);
            // Le pied est au point le plus bas de l'emprise : rien ne flotte (aucun point du sol sous le pied), et le sol
            // touche le pied du côté aval (ce point). Côté amont, le relief dépasse le pied : le bâtiment est adossé à la pente.
            float lowest = float.MaxValue;
            for (float dx = -7f; dx <= 7f; dx += 1f)
                for (float dz = -5.5f; dz <= 5.5f; dz += 1f)
                    lowest = Math.Min(lowest, Region.Hf.HeightAt(b.Pos.X + dx, b.Pos.Z + dz) - b.Pos.Y);
            Assert.That(lowest, Is.InRange(-0.2f, 0.2f), "le pied touche le sol au point le plus bas de l'emprise (pas de vide)");
        }
    }
}
