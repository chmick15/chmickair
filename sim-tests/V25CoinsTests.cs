using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;

// v25 : pièces qui reviennent (délai en temps de jeu, jamais sous les yeux), sauvegarde de l'état, pièces spéciales
// (calendrier à graine, valeur, durée, ramassage), récompense de trajet à pied et à vélo (remises à zéro, anti-farm).
namespace ChMickair.Sim.Tests
{
    [Category("V25")]
    public class V25CoinsTests
    {
        static RegionData Region => TestData.Region;

        static ItemSpawn TrailCoin(WorldItems w)
            => w.Spawns.First(s => s.Id == "coin" && s.Respawn && s.Key.StartsWith("coin:", StringComparison.Ordinal));

        /// <summary>Point à 100 m de la pièce : le joueur est loin, elle peut revenir.</summary>
        static Vector3 Far(ItemSpawn s) => new Vector3(s.Pos.X + 100f, s.Pos.Y, s.Pos.Z);

        // ------------------------------------------------------------------
        // Pièces qui reviennent
        // ------------------------------------------------------------------

        [Test]
        public void CoinReturnsAfterTenMinutesOfPlayOutOfSight()
        {
            var w = new WorldItems(Region);
            var inv = new Inventory();
            var c = TrailCoin(w);
            Assert.That(w.Pickup(c.Pos, 0.0, inv).Contains("coin"), "pièce ramassée");
            Assert.That(!w.IsAvailable(c, 0.0, inv), "aussitôt après : absente");
            Assert.AreEqual(WorldItems.RespawnCoinS, 600.0, "délai : 10 min de jeu");

            inv.AddPlayTime(WorldItems.RespawnCoinS - 1.0);
            w.UpdateRespawns(Far(c), inv);
            Assert.That(!w.IsAvailable(c, 0.0, inv), "une seconde avant le délai : pas de retour");

            inv.AddPlayTime(1.0);
            w.UpdateRespawns(c.Pos, inv);   // le joueur est sur la pièce : elle attend
            Assert.That(!w.IsAvailable(c, 0.0, inv), "délai écoulé mais sous les yeux : elle attend");

            w.UpdateRespawns(Far(c), inv);
            Assert.That(w.IsAvailable(c, 0.0, inv), "hors de vue : elle est revenue");
            Assert.That(w.Pickup(c.Pos, 0.0, inv).Contains("coin"), "et on peut la reprendre");
        }

        [Test]
        public void ReturnedCoinStaysUntilTaken()
        {
            var w = new WorldItems(Region);
            var inv = new Inventory();
            var c = TrailCoin(w);
            w.Pickup(c.Pos, 0.0, inv);
            inv.AddPlayTime(WorldItems.RespawnCoinS);
            w.UpdateRespawns(Far(c), inv);
            // Le joueur s'approche : elle reste là (elle ne disparaît pas à nouveau).
            w.UpdateRespawns(c.Pos, inv);
            Assert.That(w.IsAvailable(c, 0.0, inv), "réapparue : reste présente quand on approche");
        }

        [Test]
        public void CoinStateSurvivesSaveAndReload()
        {
            var w = new WorldItems(Region);
            var inv = new Inventory();
            var c = TrailCoin(w);
            w.Pickup(c.Pos, 0.0, inv);
            inv.AddPlayTime(300.0);
            string json = inv.ToJson();
            Assert.IsTrue(SaveFile.TryParse(json, out var parsed), "la sauvegarde se relit");

            var inv2 = new Inventory();
            Assert.IsTrue(inv2.FromJson(json));
            Assert.AreEqual(300.0, inv2.PlayS, 1e-9, "temps de jeu sauvegardé");
            Assert.AreEqual(inv.CoinBackAt(c.Key), inv2.CoinBackAt(c.Key), 1e-9, "heure de réapparition sauvegardée");
            Assert.AreEqual(inv.CoinBackAt(c.Key), parsed.CoinBackAt(c.Key), 1e-9, "même heure après lecture de la sauvegarde");

            var w2 = new WorldItems(Region);
            var c2 = w2.Spawns.First(s => s.Key == c.Key);
            Assert.That(!w2.IsAvailable(c2, 0.0, inv2), "après rechargement : toujours absente");
            inv2.AddPlayTime(WorldItems.RespawnCoinS - 300.0);
            w2.UpdateRespawns(Far(c2), inv2);
            Assert.That(w2.IsAvailable(c2, 0.0, inv2), "après rechargement : revient à l'heure prévue");
        }

        [Test]
        public void OldSaveTakenCoinsOnTrailsComeBack()
        {
            // Une sauvegarde d'avant la v25 marque les pièces des sentiers « prises » à jamais : elles reviennent désormais.
            var w = new WorldItems(Region);
            var inv = new Inventory();
            var c = TrailCoin(w);
            inv.MarkTaken(c.Key);
            Assert.IsTrue(w.IsAvailable(c, 0.0, inv), "pièce des sentiers : présente (la marque d'avant ne compte plus)");
        }

        [Test]
        public void PlaceCoinsStayOneOff()
        {
            var w = new WorldItems(Region);
            var inv = new Inventory();
            var spot = w.Spawns.First(s => s.Key.StartsWith("spot:", StringComparison.Ordinal));
            Assert.That(w.Pickup(spot.Pos, 0.0, inv).Contains("coin"), "pièce de lieu ramassée");
            inv.AddPlayTime(7200.0);
            w.UpdateRespawns(Far(spot), inv);
            Assert.That(!w.IsAvailable(spot, 0.0, inv), "pièce de lieu : ne revient pas");
        }

        // ------------------------------------------------------------------
        // Pièces spéciales
        // ------------------------------------------------------------------

        [Test]
        public void SpecialCoinAppearsAtItsSeededTimesWithinRange()
        {
            var w = new WorldItems(Region);
            var inv = new Inventory();
            int appear = 0, expire = 0;
            double firstAt = -1.0;
            for (int s = 0; s < 36000; s++)   // 10 h de jeu, pas de 1 s
            {
                inv.AddPlayTime(1.0);
                var ev = w.TickSpecial(inv, out _);
                if (ev == WorldItems.SpecialEvent.Appeared)
                {
                    appear++;
                    if (firstAt < 0) firstAt = inv.PlayS;
                    int v = SpecialState.Read(inv).Value;
                    Assert.That(v >= SpecialCoins.ValueMin && v <= SpecialCoins.ValueMax, "valeur entre 10 et 25 : " + v);
                    Assert.IsTrue(SpecialState.Read(inv).Active);
                }
                else if (ev == WorldItems.SpecialEvent.Expired) expire++;
            }
            Assert.That(Math.Abs(firstAt - SpecialCoins.FirstAtS) <= 1.0, "première apparition à 15 min de jeu : " + firstAt);
            Assert.That(appear >= 8 && appear <= 13, "fréquence modérée sur 10 h de jeu : " + appear);
            Assert.That(expire >= appear - 1, "chaque apparition finit par disparaître");
        }

        [Test]
        public void SpecialScheduleIsSeeded()
        {
            List<string> Run(ulong seed)
            {
                var w = new WorldItems(Region, seed);
                var inv = new Inventory();
                var log = new List<string>();
                for (int s = 0; s < 20000; s++)
                {
                    inv.AddPlayTime(1.0);
                    if (w.TickSpecial(inv, out _) == WorldItems.SpecialEvent.Appeared)
                    {
                        var st = SpecialState.Read(inv);
                        var xz = w.SpecialXZ(inv).Value;
                        log.Add(inv.PlayS + ":" + st.Value + ":" + xz.X.ToString("R") + ":" + xz.Y.ToString("R"));
                    }
                }
                return log;
            }
            var a = Run(7);
            var b = Run(7);
            var other = Run(99);
            Assert.That(a.Count > 0, "des apparitions");
            CollectionAssert.AreEqual(a, b, "même graine : mêmes apparitions, valeurs et endroits");
            Assert.That(!a.SequenceEqual(other), "graine différente : calendrier différent");
        }

        [Test]
        public void SpecialCoinExpiresAfterItsLifetime()
        {
            var w = new WorldItems(Region);
            var inv = new Inventory();
            inv.AddPlayTime(SpecialCoins.FirstAtS);
            Assert.AreEqual(WorldItems.SpecialEvent.Appeared, w.TickSpecial(inv, out var near));
            Assert.IsNotNull(near, "lieu le plus proche annoncé");
            var sp = w.Spawns.First(s => s.Id == SpecialCoins.Id);
            Assert.IsTrue(w.IsAvailable(sp, 0.0, inv), "présente à son apparition");

            inv.AddPlayTime(SpecialCoins.LifetimeS - 1.0);
            Assert.AreEqual(WorldItems.SpecialEvent.None, w.TickSpecial(inv, out _), "pas encore expirée");
            Assert.IsTrue(w.IsAvailable(sp, 0.0, inv));

            inv.AddPlayTime(1.0);
            Assert.AreEqual(WorldItems.SpecialEvent.Expired, w.TickSpecial(inv, out _), "expirée à son terme");
            Assert.IsFalse(w.IsAvailable(sp, 0.0, inv), "plus présente");
            Assert.IsFalse(w.SpecialXZ(inv).HasValue, "plus sur la carte");
            var st = SpecialState.Read(inv);
            double gap = st.Next - inv.PlayS;
            Assert.That(gap >= SpecialCoins.GapMinS - 1e-6 && gap <= SpecialCoins.GapMaxS + 1e-6, "prochaine apparition dans 30 à 50 min : " + gap);
        }

        [Test]
        public void SpecialCoinPaysItsValueOnceAndSchedulesTheNext()
        {
            var w = new WorldItems(Region);
            var inv = new Inventory();
            inv.AddPlayTime(SpecialCoins.FirstAtS);
            w.TickSpecial(inv, out _);
            var sp = w.Spawns.First(s => s.Id == SpecialCoins.Id);
            var got = w.Pickup(sp.Pos, 0.0, inv);
            var tag = got.FirstOrDefault(g => g.StartsWith("special:", StringComparison.Ordinal));
            Assert.IsNotNull(tag, "pièce spéciale ramassée");
            int value = int.Parse(tag.Substring(8));
            Assert.That(value >= 10 && value <= 25);
            Assert.That(inv.Coins >= value, "sa valeur versée d'un coup");
            Assert.IsFalse(w.IsAvailable(sp, 0.0, inv), "ramassée : disparaît");
            int coins = inv.Coins;
            Assert.That(w.Pickup(sp.Pos, 0.0, inv).All(g => g != "special:" + value) && inv.Coins == coins, "une seule fois");
            var st = SpecialState.Read(inv);
            Assert.That(st.Next - inv.PlayS >= SpecialCoins.GapMinS - 1e-6, "la suivante vient après un délai");
        }

        [Test]
        public void SpecialCoinSurvivesSaveAndReload()
        {
            var w = new WorldItems(Region);
            var inv = new Inventory();
            inv.AddPlayTime(SpecialCoins.FirstAtS + 60.0);
            w.TickSpecial(inv, out _);
            var xz = w.SpecialXZ(inv).Value;
            var inv2 = new Inventory();
            Assert.IsTrue(inv2.FromJson(inv.ToJson()));
            var w2 = new WorldItems(Region);
            w2.SyncSpecial(inv2);
            var xz2 = w2.SpecialXZ(inv2);
            Assert.IsTrue(xz2.HasValue, "toujours en place après rechargement");
            Assert.AreEqual(xz.X, xz2.Value.X, 1e-4f);
            Assert.AreEqual(xz.Y, xz2.Value.Y, 1e-4f);
            Assert.AreEqual(WorldItems.SpecialEvent.None, w2.TickSpecial(inv2, out _), "pas d'apparition en double");
        }

        // ------------------------------------------------------------------
        // Récompense de trajet
        // ------------------------------------------------------------------

        static Poi Place(string id, float x, float z) => new Poi { Id = id, Name = id, Type = "takeoff", X = x, Y = 0f, Z = z };

        /// <summary>Marche (ou vélo) en droite ligne de `from` à `to`, avec `ascTotal` m de montée répartie. Renvoie les arrivées
        /// à un lieu (PlaceId renseigné, pièces éventuellement nulles).</summary>
        static List<TripArrival> Walk(TripLog log, Inventory inv, Vector2 from, Vector2 to, double ascTotal,
                                      TripMode mode = TripMode.Foot, double stepM = 10.0)
        {
            var list = new List<TripArrival>();
            double len = Vector2.Distance(from, to);
            int n = Math.Max(1, (int)Math.Ceiling(len / stepM));
            for (int i = 1; i <= n; i++)
            {
                var q = Vector2.Lerp(from, to, i / (float)n);
                var r = log.Step(mode, q, len / n, ascTotal / n, inv);
                if (!string.IsNullOrEmpty(r.PlaceId)) list.Add(r);
            }
            return list;
        }

        static List<TripArrival> Transport(TripLog log, Inventory inv, Vector2 from, Vector2 to)
            => Walk(log, inv, from, to, 0.0, TripMode.Transport);

        [Test]
        public void WalkingToAPlaceRewardsDistanceAndAscent()
        {
            var pois = new List<Poi> { Place("a", 0f, 0f), Place("b", 3200f, 0f) };
            var log = new TripLog(pois);
            var inv = new Inventory();
            log.Reset(new Vector2(0f, 0f));
            var arr = Walk(log, inv, new Vector2(0f, 0f), new Vector2(3200f, 0f), 640.0);
            Assert.AreEqual(1, arr.Count, "une arrivée");
            Assert.AreEqual("b", arr[0].PlaceId);
            Assert.AreEqual(12, arr[0].Coins, "3,2 km et +640 m : 12 pièces à pied");
            Assert.That(Math.Abs(arr[0].DistM - 3180.0) < 30.0, "distance parcourue : " + arr[0].DistM);
            Assert.IsFalse(arr[0].Bike);
        }

        [Test]
        public void BikeRewardsLessPerMetreButCountsAscent()
        {
            Assert.That(TripRewards.BikeDistPerCoinM > TripRewards.FootDistPerCoinM, "à vélo : moins de pièces par mètre");
            Assert.That(TripRewards.BikeAscPerCoinM > TripRewards.FootAscPerCoinM, "à vélo : la montée compte, moins vite");
            var pois = new List<Poi> { Place("a", 0f, 0f), Place("b", 3200f, 0f) };
            var log = new TripLog(pois);
            var inv = new Inventory();
            log.Reset(new Vector2(0f, 0f));
            var arr = Walk(log, inv, new Vector2(0f, 0f), new Vector2(3200f, 0f), 640.0, TripMode.Bike);
            Assert.AreEqual(1, arr.Count);
            Assert.IsTrue(arr[0].Bike, "trajet à vélo");
            Assert.AreEqual(7, arr[0].Coins, "3,2 km et +640 m à vélo : 7 pièces (3 + 4)");
            Assert.That(arr[0].Coins < 12, "moins qu'à pied");
            Assert.AreEqual(TripRewards.Coins(3180.0, 636.0, true), arr[0].Coins);
        }

        [Test]
        public void ShortHopsPayNothingAndTripIsShownFromTwentyMetres()
        {
            var pois = new List<Poi> { Place("a", 0f, 0f), Place("b", 300f, 0f) };
            var log = new TripLog(pois);
            var inv = new Inventory();
            log.Reset(new Vector2(0f, 0f));
            Assert.IsFalse(log.Valid, "rien de marché : pas de trajet affiché");
            var arr = Walk(log, inv, new Vector2(0f, 0f), new Vector2(300f, 0f), 0.0);
            Assert.AreEqual(1, arr.Count);
            Assert.AreEqual(0, arr[0].Coins, "moins de 500 m : rien");
            Assert.IsTrue(double.IsNaN(inv.PaidAt("b")), "rien payé");
        }

        [Test]
        public void TransportRestartsTheTripFromWhereYouAreSetDown()
        {
            var pois = new List<Poi> { Place("a", 0f, 0f), Place("b", 3200f, 0f) };
            var log = new TripLog(pois);
            var inv = new Inventory();
            log.Reset(new Vector2(0f, 0f));
            Walk(log, inv, new Vector2(0f, 0f), new Vector2(1500f, 0f), 0.0);   // 1,5 km à pied, avant de prendre le transport
            Transport(log, inv, new Vector2(1500f, 0f), new Vector2(1600f, 0f));
            Assert.IsFalse(log.Valid, "pendant le transport : pas de trajet");
            var arr = Walk(log, inv, new Vector2(1600f, 0f), new Vector2(3200f, 0f), 0.0);
            Assert.AreEqual(1, arr.Count);
            Assert.AreEqual(3, arr[0].Coins, "seul le trajet après le transport compte : 1,57 km, 3 pièces");
        }

        [Test]
        public void FlightRestartsTheTripFromTheLanding()
        {
            var pois = new List<Poi> { Place("a", 0f, 0f), Place("b", 1600f, 0f) };
            var log = new TripLog(pois);
            var inv = new Inventory();
            log.Reset(new Vector2(0f, 0f));
            Transport(log, inv, new Vector2(0f, 0f), new Vector2(800f, 0f));   // un vol de 800 m
            var arr = Walk(log, inv, new Vector2(800f, 0f), new Vector2(1600f, 0f), 0.0);
            Assert.AreEqual(1, arr.Count);
            Assert.AreEqual(1, arr[0].Coins, "le trajet repart du posé : 800 m à pied, 1 pièce (pas 2)");
        }

        [Test]
        public void TeleportRestartsTheTrip()
        {
            var pois = new List<Poi> { Place("a", 0f, 0f), Place("b", 3200f, 0f), Place("c", 6400f, 0f) };
            var log = new TripLog(pois);
            var inv = new Inventory();
            log.Reset(new Vector2(0f, 0f));
            Walk(log, inv, new Vector2(0f, 0f), new Vector2(1000f, 0f), 0.0);
            log.Reset(new Vector2(3200f, 0f));   // « Aller à… » : on arrive à b
            Assert.AreEqual("b", log.OriginId, "le lieu d'arrivée est le point de départ : il ne paie pas");
            Assert.AreEqual(0.0, log.DistM, "trajet remis à zéro");
            var arr = Walk(log, inv, new Vector2(3200f, 0f), new Vector2(6400f, 0f), 0.0);
            Assert.AreEqual(1, arr.Count);
            Assert.AreEqual("c", arr[0].PlaceId);
            Assert.AreEqual(6, arr[0].Coins, "depuis b seulement : 3,17 km, 6 pièces");
        }

        [Test]
        public void GoingBackToThePlaceJustLeftPaysNothing()
        {
            var pois = new List<Poi> { Place("a", 0f, 0f), Place("b", 3200f, 0f) };
            var log = new TripLog(pois);
            var inv = new Inventory();
            log.Reset(new Vector2(0f, 0f));
            var ab = Walk(log, inv, new Vector2(0f, 0f), new Vector2(3200f, 0f), 0.0);
            var ba = Walk(log, inv, new Vector2(3200f, 0f), new Vector2(0f, 0f), 0.0);
            var ab2 = Walk(log, inv, new Vector2(0f, 0f), new Vector2(3200f, 0f), 0.0);
            Assert.That(ab[0].Coins > 0, "aller : paie");
            Assert.AreEqual(0, ba[0].Coins, "retour au lieu qu'on vient de quitter : rien");
            Assert.AreEqual(0, ab2[0].Coins, "nouvel aller-retour : rien");
        }

        [Test]
        public void EachPlacePaysOncePerHourOfPlay()
        {
            var pois = new List<Poi> { Place("a", 0f, 0f), Place("b", 3200f, 0f), Place("c", 3200f, 3200f) };
            var log = new TripLog(pois);
            var inv = new Inventory();
            log.Reset(new Vector2(0f, 0f));
            var r1 = Walk(log, inv, new Vector2(0f, 0f), new Vector2(3200f, 0f), 0.0);     // a -> b : paie
            var r2 = Walk(log, inv, new Vector2(3200f, 0f), new Vector2(3200f, 3200f), 0.0); // b -> c : paie
            var r3 = Walk(log, inv, new Vector2(3200f, 3200f), new Vector2(0f, 0f), 0.0);   // c -> a : paie (a n'a pas encore payé)
            Assert.That(r1[0].Coins > 0 && r2[0].Coins > 0 && r3[0].Coins > 0, "trois lieux distincts : chacun paie");
            var r4 = Walk(log, inv, new Vector2(0f, 0f), new Vector2(3200f, 0f), 0.0);      // a -> b : b a déjà payé, dans l'heure
            Assert.AreEqual(0, r4[0].Coins, "b a payé il y a moins d'une heure : rien");
            inv.AddPlayTime(TripRewards.PlaceCooldownS);
            var r5 = Walk(log, inv, new Vector2(3200f, 0f), new Vector2(3200f, 3200f), 0.0); // b -> c : une heure plus tard, c paie de nouveau
            Assert.That(r5[0].Coins > 0, "une heure de jeu plus tard : le lieu paie de nouveau");
        }

        [Test]
        public void PaymentsSurviveSaveAndReload()
        {
            var inv = new Inventory();
            inv.AddPlayTime(500.0);
            inv.SetPaidAt("b", inv.PlayS);
            var inv2 = new Inventory();
            Assert.IsTrue(inv2.FromJson(inv.ToJson()));
            Assert.AreEqual(500.0, inv2.PaidAt("b"), 1e-9, "dernier paiement sauvegardé");
            Assert.IsTrue(double.IsNaN(inv2.PaidAt("zz")), "lieu jamais payé : NaN");
        }

        [Test]
        public void RewardIsCapped()
        {
            Assert.That(TripRewards.Coins(30000.0, 3000.0, false) > TripRewards.MaxPerArrival, "sans plafond, le barème donnerait plus");
            var pois = new List<Poi> { Place("a", 0f, 0f), Place("b", 30000f, 0f) };
            var log = new TripLog(pois);
            var inv = new Inventory();
            log.Reset(new Vector2(0f, 0f));
            var arr = Walk(log, inv, new Vector2(0f, 0f), new Vector2(30000f, 0f), 3000.0, TripMode.Foot, 100.0);
            Assert.AreEqual(TripRewards.MaxPerArrival, arr[0].Coins, "plafond par arrivée");
        }

        [Test]
        public void ValidTripNeedsSomeWalking()
        {
            var pois = new List<Poi> { Place("a", 0f, 0f) };
            var log = new TripLog(pois);
            var inv = new Inventory();
            log.Reset(new Vector2(0f, 0f));
            Walk(log, inv, new Vector2(0f, 0f), new Vector2(30f, 0f), 0.0);
            Assert.IsTrue(log.Valid, "30 m à pied : trajet affiché");
            Assert.That(log.DistFootM > 0.0);
        }
    }
}
