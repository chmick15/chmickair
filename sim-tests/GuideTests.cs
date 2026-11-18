using System;
using System.IO;
using System.Linq;
using NUnit.Framework;

// v12 : repère (géométrie du GPS et arrivée), étapes de remise / relevé de la voile, pièces (nombre, valeur,
// accessibilité, déterminisme) et récompenses.
namespace ChMickair.Sim.Tests
{
    public class GuideTests
    {
        // ------------------------------------------------------------------ repère

        [Test]
        public void WaypointBearingAndRelativeAngle()
        {
            Assert.AreEqual(0f, Waypoint.BearingDeg(0f, -100f), 0.01f, "nord = −z : relèvement 0°");
            Assert.AreEqual(90f, Waypoint.BearingDeg(100f, 0f), 0.01f, "est = +x : relèvement 90°");
            Assert.AreEqual(180f, Waypoint.BearingDeg(0f, 100f), 0.01f, "sud = +z : relèvement 180°");
            Assert.AreEqual(270f, Waypoint.BearingDeg(-100f, 0f), 0.01f, "ouest : relèvement 270°");
            Assert.AreEqual(-20f, Waypoint.RelativeDeg(350f, 10f), 0.01f, "repère à gauche de 20°");
            Assert.AreEqual(20f, Waypoint.RelativeDeg(10f, 350f), 0.01f, "repère à droite de 20° (passage par le nord)");
            Assert.AreEqual(180f, Waypoint.RelativeDeg(0f, 180f), 0.01f, "derrière : +180° (intervalle (−180, 180])");
        }

        [Test]
        public void WaypointGlideAndArrival()
        {
            Assert.AreEqual(10f, Waypoint.RequiredGlide(1000f, 100f), 1e-4f, "1 km pour 100 m de hauteur : finesse 10");
            Assert.That(float.IsPositiveInfinity(Waypoint.RequiredGlide(1000f, 0f)), "même hauteur : il faut monter");
            Assert.That(float.IsPositiveInfinity(Waypoint.RequiredGlide(1000f, -20f)), "repère plus haut : il faut monter");
            Assert.That(Waypoint.Reachable(10f, 12f), "finesse 12 ≥ 10 : atteignable");
            Assert.That(!Waypoint.Reachable(10f, 8f), "finesse 8 < 10 : trop loin");
            Assert.That(Waypoint.Reachable(10f, float.PositiveInfinity), "en ascendance : atteignable");
            Assert.That(!Waypoint.Reachable(float.PositiveInfinity, float.PositiveInfinity), "il faut monter d'abord");

            var wp = new Waypoint();
            Assert.That(!wp.IsSet && !wp.Reached(0f), "pas de repère : jamais atteint");
            wp.Set(10f, 20f);
            Assert.That(wp.IsSet && wp.X == 10f && wp.Z == 20f, "repère posé");
            Assert.That(wp.Reached(29.9f) && !wp.Reached(30f), "arrivée : moins de 30 m");
            wp.Clear();
            Assert.That(!wp.IsSet, "repère effacé");
        }

        // ------------------------------------------------------------------ étapes de remise / relevé

        static RecoveryGuide.Input In(Paraglider.State st, bool needs = false, bool down = false, bool spread = true, float prog = 0f)
            => new RecoveryGuide.Input { State = st, Spread = spread, CanopyNeedsRighting = needs, CanopyDown = down, RightingProgress = prog };

        [Test]
        public void RecoveryStepsFollowTheSituation()   // ordre v14 : 1. se relever, 2. remettre la voile, 3. repartir ou ranger
        {
            var g = new RecoveryGuide();
            g.Update(In(Paraglider.State.Landed));
            Assert.That(!g.Active, "posé normal, voile bien placée : pas de panneau");

            g.Update(In(Paraglider.State.Landed, needs: true));
            Assert.That(g.Active && !g.Show1 && g.Show2 && g.Show3, "posé, voile à l'envers, pilote debout : étapes 2 et 3 seulement");
            Assert.That(!g.Done2 && g.Current == 2, "étape 2 (remettre) courante tant que la voile est à l'envers");

            g.Update(In(Paraglider.State.Landed, needs: false, prog: 0f));
            Assert.That(g.Done2 && g.Current == 3, "voile remise : étape 2 cochée, étape 3 courante");

            g.Update(In(Paraglider.State.Flying));
            Assert.That(!g.Active, "départ : le panneau disparaît");

            // Crash : pilote couché, voile qui tombe ; étape 1 (se relever) d'abord, même voile à l'envers.
            g.Update(In(Paraglider.State.Crashed));
            Assert.That(g.Active && g.Show1 && !g.Show2 && !g.Show3 && g.Current == 1, "crash : étape 1 (se relever) courante");
            g.Update(In(Paraglider.State.Crashed, needs: true));
            Assert.That(g.Show1 && g.Show2 && !g.Done1 && g.Current == 1, "voile à l'envers mais pilote couché : toujours se relever d'abord");
            g.Update(In(Paraglider.State.Landed, needs: true));
            Assert.That(g.Done1 && g.Show2 && !g.Done2 && g.Current == 2, "debout : étape 1 cochée, étape 2 (remettre) courante");
            g.Update(In(Paraglider.State.Landed, needs: false, prog: 0f));
            Assert.That(g.Done1 && g.Done2 && g.Show3 && g.Current == 3, "voile remise : étapes 1 et 2 cochées, étape 3 (repartir ou ranger) courante");
            g.Update(In(Paraglider.State.Landed, spread: false));
            Assert.That(!g.Active, "voile rangée : le panneau disparaît");
        }

        [Test]
        public void RightingCountsAsStepTwoWhileTheCanopyIsStillTurning()   // remise commencée : étape 2 cochée une fois finie
        {
            var g = new RecoveryGuide();
            g.Update(In(Paraglider.State.Crashed));
            g.Update(In(Paraglider.State.Crashed, needs: true));
            g.Update(In(Paraglider.State.Crashed, needs: true, prog: 0.5f));
            Assert.That(!g.Done2 && g.Show2, "remise en cours : étape 2 pas encore cochée");
            g.Update(In(Paraglider.State.Landed, prog: 0f));
            Assert.That(g.Done2 && g.Current == 3, "remise faite : étape 2 cochée, étape 3 courante");
        }

        [Test]
        public void RecoveryWrongWayLandingHasNoStepOne()   // posé à l'envers sans crash : pas d'étape « se relever »
        {
            var g = new RecoveryGuide();
            g.Update(In(Paraglider.State.Landed, needs: true));
            Assert.That(!g.Show1, "posé à l'envers sans crash : pas d'étape « se relever »");
            Assert.That(g.Show2 && g.Current == 2, "posé à l'envers : étape 2 (remettre) courante");
        }

        [Test]
        public void RecoveryIgnoresOrdinaryCrashFreeStates()
        {
            var g = new RecoveryGuide();
            g.Update(In(Paraglider.State.Settling));
            Assert.That(!g.Active, "voile qui retombe : pas encore de panneau");
            g.Update(In(Paraglider.State.Flying, needs: true));
            Assert.That(!g.Active, "en vol : jamais de panneau de remise");
            g.Update(In(Paraglider.State.Landed, needs: true, spread: false));
            Assert.That(!g.Active, "voile pliée : rien à remettre");
        }

        // ------------------------------------------------------------------ pièces

        static WorldItems ValleyItems(ulong seed = 7) => new WorldItems(TestData.Region, seed, LayoutTestData.Layout.Obstacles);

        static int CoinUnits(WorldItems w) => w.Spawns.Where(s => s.Id == "coin").Sum(s => s.Value);

        [Test]
        public void ValleyHasMoreMoneyAndSomeHiddenPurses()
        {
            var w = ValleyItems();
            int units = CoinUnits(w);
            int purses = w.Spawns.Count(s => s.Id == "coin" && s.Value >= 5);
            int cols = w.Spawns.Count(s => s.Key.StartsWith("col:", StringComparison.Ordinal) && s.Id == "coin");
            TestContext.Progress.WriteLine($"Vallée : {w.Spawns.Count(s => s.Id == "coin")} pièces posées, {units} pièces au total, {purses} bourses, {cols} cols");
            Assert.That(units >= 150, $"vallée : au moins 150 pièces à trouver ({units})");
            Assert.That(purses == 2, "vallée : deux bourses cachées (décollages secrets)");
            Assert.That(cols >= 20, $"vallée : des cols portent des pièces ({cols})");
            Assert.That(w.Spawns.Any(s => s.Key.StartsWith("spot:pic_cumulus", StringComparison.Ordinal)), "vallée : pièces au pied du pic Cumulus");
        }

        [Test]
        public void CoinsAreAccessible()
        {
            var v = ValleyItems();
            var hf = TestData.Region.Hf;
            var obs = LayoutTestData.Layout.Obstacles;
            foreach (var s in v.Spawns.Where(x => x.Id == "coin"))
            {
                float h = hf.HeightAt(s.Pos.X, s.Pos.Z);
                Assert.That(h > TestData.Region.LakeLevel, $"pièce {s.Key} : dans le lac");
                Assert.That(!obs.Overlap(new System.Numerics.Vector3(s.Pos.X, h + 0.8f, s.Pos.Z), 0.6f, out _), $"pièce {s.Key} : dans un obstacle");
            }
        }

        [Test]
        public void CoinPlacementIsDeterministic()
        {
            var a = ValleyItems(7);
            var b = ValleyItems(7);
            Assert.AreEqual(a.Spawns.Count, b.Spawns.Count, "même graine : même nombre d'objets");
            for (int i = 0; i < a.Spawns.Count; i++)
            {
                Assert.That(a.Spawns[i].Key == b.Spawns[i].Key && a.Spawns[i].Pos == b.Spawns[i].Pos && a.Spawns[i].Value == b.Spawns[i].Value,
                            "même graine : mêmes places et valeurs");
            }
            var c = ValleyItems(8);
            Assert.That(c.Spawns.Any(s => s.Key.StartsWith("coin:", StringComparison.Ordinal) && a.Spawns.All(x => x.Key != s.Key || x.Pos != s.Pos)),
                        "autre graine : les pièces de sentier bougent");
        }

        [Test]
        public void PickingUpABourseAddsItsValue()
        {
            var w = ValleyItems();
            var purse = w.Spawns.First(s => s.Id == "coin" && s.Value == 5);
            var inv = new Inventory();
            var got = w.Pickup(purse.Pos, 0.0, inv);
            Assert.AreEqual(5, inv.Coins, "bourse : 5 pièces ajoutées d'un coup");
            Assert.AreEqual(5, got.Count(g => g == "coin"), "bourse : une entrée par pièce, pour le message");
            Assert.That(w.Pickup(purse.Pos, 1.0, inv).Count == 0 && inv.Coins == 5, "bourse : ramassée une seule fois");
            Assert.That(inv.IsTaken(purse.Key), "bourse : marquée prise (sauvegarde)");
        }

        // ------------------------------------------------------------------ récompenses (calcul pur)

        [Test]
        public void FlightRewardsStepEvery5KmAndEvery150mOfLift()
        {
            var m = new FlightRewardMeter();
            m.StartFlight();
            Assert.AreEqual(0, m.AddDistance(4999f), "4,999 km : rien encore");
            Assert.AreEqual(1, m.AddDistance(1f), "5 km : une pièce");
            Assert.AreEqual(0, m.AddDistance(4000f), "4 km de plus : rien");
            Assert.AreEqual(2, m.AddDistance(6100f), "10,1 km au total : deux pièces, le reste est gardé");
            m.NoteAltitude(1000f);
            Assert.AreEqual(0, m.AddAltitude(1149f), "149 m au-dessus du record : rien");
            Assert.AreEqual(1, m.AddAltitude(1150f), "150 m au-dessus du record : une pièce");
            Assert.AreEqual(2, m.AddAltitude(1450f), "300 m de plus : deux pièces");
        }
    }
}
