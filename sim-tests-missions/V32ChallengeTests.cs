using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

// v32 « contenu » : défis libres (sommets à atteindre, photos cadrées) et leur progression. Les sommets doivent être
// atteignables à pied depuis leur décollage conseillé (marche sous 8 h, sans chronomètre), et leur tranche d'altitude doit
// contenir du terrain réel dans le rayon (sinon le défi serait impossible à valider).
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class V32ChallengeTests
    {
        static RegionData Region => TestData.Region;

        [Test]
        public void ThreeSummitsGetHarderAndPayMore()
        {
            var all = SummitChallenges.All();
            Assert.AreEqual(3, all.Count);
            for (int i = 0; i < all.Count; i++)
            {
                Assert.AreEqual("", SummitChallenges.Check(all[i], Region), "le sommet existe dans la région");
                Assert.AreEqual(i + 1, all[i].Tier, "difficulté croissante");
                if (i == 0) continue;
                Assert.Less(all[i].RadiusM, all[i - 1].RadiusM, "le rayon se resserre");
                Assert.Less(all[i].BelowM + all[i].AboveM, all[i - 1].BelowM + all[i - 1].AboveM, "la tranche d'altitude se resserre");
                Assert.Greater(all[i].Coins, all[i - 1].Coins, "la récompense grandit");
            }
        }

        [Test]
        public void EachSummitCanBeWalkedUpFromItsAdvisedParking()   // v33 (révisé) : le départ conseillé est un parking, au bord d'un sentier ou d'une piste
        {
            foreach (var c in SummitChallenges.All())
            {
                Assert.IsNull(Region.Poi(c.Start), c.Id + " : le parking n'est pas un lieu de la carte (il est ajouté par la navette)");
                Assert.Less(Region.TrailDistance(c.StartX, c.StartZ), 12f, c.Id + " : le parking est au bord de la route, de la piste ou du sentier");
                double s = WalkPace.EstimateS(Region, SummitChallenges.StartPos(c), new Vector2(Region.Poi(c.Poi).X, Region.Poi(c.Poi).Z));
                Assert.Less(s, 5 * 3600.0, c.Id + " : marche depuis " + c.Start + " (" + s.ToString("0") + " s)");
            }
        }

        [Test]
        public void EachSummitHasGroundInItsAltitudeBandWithinItsRadius()   // on peut s'y tenir à pied, à une altitude valable
        {
            foreach (var c in SummitChallenges.All())
            {
                var p = Region.Poi(c.Poi);
                bool found = false;
                for (float dx = -c.RadiusM; dx <= c.RadiusM && !found; dx += 5f)
                    for (float dz = -c.RadiusM; dz <= c.RadiusM && !found; dz += 5f)
                    {
                        if (dx * dx + dz * dz > c.RadiusM * c.RadiusM) continue;
                        float g = Region.GroundAt(p.X + dx, p.Z + dz);
                        if (SummitChallenges.Reached(c, Region, p.X + dx, g, p.Z + dz)) found = true;
                    }
                Assert.IsTrue(found, c.Id + " : du terrain à pied dans le défi");
            }
        }

        [Test]
        public void SummitIsReachedOnTopAndNotFromTheValley()
        {
            var c = SummitChallenges.Find("sommet_venturi");
            var p = Region.Poi(c.Poi);
            Assert.IsTrue(SummitChallenges.Reached(c, Region, p.X, p.Y, p.Z), "au sommet");
            Assert.IsTrue(SummitChallenges.Reached(c, Region, p.X + 20f, p.Y + 30f, p.Z), "à 20 m, 30 m au-dessus");
            Assert.IsFalse(SummitChallenges.Reached(c, Region, p.X + 60f, p.Y, p.Z), "hors du rayon de 45 m");
            Assert.IsFalse(SummitChallenges.Reached(c, Region, p.X, p.Y - 400f, p.Z), "trop bas : la vallée ne compte pas");
            Assert.IsFalse(SummitChallenges.Reached(c, Region, p.X, p.Y + 300f, p.Z), "trop haut");
        }

        [Test]
        public void PhotoFramesTheTargetFromTheRightDistanceAndDirection()
        {
            var c = PhotoChallenges.Find("photo_saint_aile");
            Assert.AreEqual("", PhotoChallenges.Check(c, Region));
            Assert.True(PhotoChallenges.TargetPoint(c, Region, null, out var aim));
            var eye = aim + new Vector3(0f, 0f, -200f);   // 200 m au sud du village, regard vers le nord
            Assert.IsTrue(PhotoChallenges.Framed(c, Region, null, eye, new Vector3(0f, 0f, 1f)), "bonne distance, bon cap");
            Assert.IsFalse(PhotoChallenges.Framed(c, Region, null, eye, new Vector3(1f, 0f, 0f)), "regard à 90 degrés : rien dans le cadre");
            Assert.IsFalse(PhotoChallenges.Framed(c, Region, null, aim + new Vector3(0f, 0f, -20f), new Vector3(0f, 0f, 1f)), "trop près");
            Assert.IsFalse(PhotoChallenges.Framed(c, Region, null, aim + new Vector3(0f, 0f, -900f), new Vector3(0f, 0f, 1f)), "trop loin");
            Assert.IsFalse(PhotoChallenges.Framed(c, Region, null, eye, Vector3.Zero), "pas de direction de visée");
        }

        [Test]
        public void CableCarPhotoNeedsTheStationPosition()
        {
            var c = PhotoChallenges.Find("photo_telepherique");
            Assert.AreEqual("", PhotoChallenges.Check(c, Region), "la cible « téléphérique » ne dépend pas d'un POI");
            Assert.IsFalse(PhotoChallenges.TargetPoint(c, Region, null, out _), "sans gare, pas de cible");
            var station = new Vector2(3000f, 200f);
            Assert.IsTrue(PhotoChallenges.TargetPoint(c, Region, station, out var aim));
            Assert.AreEqual(station.X, aim.X, 0.01f);
            Assert.AreEqual(station.Y, aim.Z, 0.01f);
            Assert.AreEqual(Region.GroundAt(station.X, station.Y) + c.AimHeightM, aim.Y, 0.01f, "visée à la hauteur de la gare, au-dessus du sol");
        }

        [Test]
        public void EveryPhotoTargetExistsInTheRegion()
        {
            foreach (var c in PhotoChallenges.All())
                Assert.AreEqual("", PhotoChallenges.Check(c, Region), c.Id);
            Assert.GreaterOrEqual(PhotoChallenges.All().Count, 3);
        }

        [Test]
        public void ProgressPaysOnceAndSurvivesASave()
        {
            var flags = new Dictionary<string, object>();
            var p = new ChallengeProgress(flags);
            Assert.IsTrue(p.RecordSummit("sommet_brise"), "première réussite : payée");
            Assert.IsFalse(p.RecordSummit("sommet_brise"), "déjà réussie : pas de second paiement");
            Assert.IsTrue(p.RecordPhoto("photo_lac"));
            Assert.AreEqual(1, p.SummitsDone());
            Assert.AreEqual(1, p.PhotosDone());

            var again = new ChallengeProgress(flags);   // relecture depuis les drapeaux (sauvegarde)
            Assert.IsTrue(again.SummitDone("sommet_brise"));
            Assert.IsTrue(again.PhotoDone("photo_lac"));
            Assert.IsFalse(again.SummitDone("sommet_cumulus"));
            Assert.IsFalse(again.RecordPhoto("photo_lac"));
        }

        [Test]
        public void ProgressKeepsTheOtherFlagsUntouched()
        {
            var flags = new Dictionary<string, object> { { "coin_seed", 4.0 } };
            new ChallengeProgress(flags).RecordSummit("sommet_cumulus");
            Assert.AreEqual(4.0, flags["coin_seed"]);
            Assert.IsTrue(flags.ContainsKey(ChallengeProgress.FlagKey));
        }
    }
}
