using System;
using System.Diagnostics;
using System.Linq;
using ChMickair.Sim;
using NUnit.Framework;

namespace ChMickair.Sim.Tests
{
    /// <summary>Recette du 23/12/2026 : à 6 dans la salle d'essai, le jeu tombait à quelques images par seconde. Chaque pilote fantôme simulait
    /// TOUTE la manche (6 parapentes chacun, 36 en tout) : il ne simule plus que le sien.</summary>
    public class OnlineTrialRoomSpeedTests
    {
        static (double Ms, FakeLocalSession S) Run(int ghosts, float seconds)
        {
            var s = new FakeLocalSession(TestData.Region, 77, ghosts);
            s.Player.LocalSource = new LocalPilotSource(t => default);
            s.Player.CreateRoom("Moi", "niko_bio", "M", OnlineHarness.Settings("altitude", 60, 1, 1, 0));
            for (int i = 0; i < 120 * 3; i++) s.Update(OnlineHarness.Dt);
            Assert.That(s.Player.Launch(), Is.True);
            for (int i = 0; i < 120 * 12; i++) s.Update(OnlineHarness.Dt);   // compte à rebours
            var w = Stopwatch.StartNew();
            for (int i = 0; i < 120 * seconds; i++) s.Update(OnlineHarness.Dt);
            return (w.Elapsed.TotalMilliseconds / seconds, s);
        }

        [Test]
        public void SixPilotsCostLittleMoreThanOneRound()
        {
            Run(0, 2f);   // échauffement
            var one = Run(0, 5f);
            var six = Run(5, 5f);
            TestContext.WriteLine($"1 pilote : {one.Ms:0.0} ms par seconde de vol ; 6 pilotes : {six.Ms:0.0} ms");
            // Une manche à 6 pilotes simulés chez le joueur + 5 fantômes légers : avant la correction, 26 fois une manche à un pilote.
            Assert.That(six.Ms, Is.LessThan(one.Ms * 16.0), "les fantômes ne simulent pas les autres pilotes");
            foreach (var g in six.S.Ghosts)
                foreach (var p in g.Round.Pilots.Where(x => !x.IsLocal && !x.Entrant.Ended))
                {
                    var truth = six.S.Player.Round.Pilots[p.Index];
                    if (truth.Entrant.Ended) continue;
                    float gap = System.Numerics.Vector3.Distance(p.Glider.PilotWorldPosition(), truth.Glider.PilotWorldPosition());
                    Assert.That(gap, Is.LessThan(40f), "le fantôme suit bien la position des autres");
                }
        }
    }
}
