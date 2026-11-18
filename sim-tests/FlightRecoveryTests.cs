using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

// Remise, relevé et étalage après crash ou posé (retours client v11). Suspentes inextensibles : à chaque pas, la
// distance attache–pilote reste ≤ 1,01 × longueur au repos, pendant la remise et le relevé. Plier puis étaler reste
// toujours possible après un crash ou un posé, sur tout terrain praticable (plat, pente 15/30/45°, vent 0-6 m/s).
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class FlightRecoveryTests
    {
        const float Dt = 1f / 120f;
        const float LineTolerance = 1.01f;
        static WingSpec Spec => WingSpec.BiosS();

        /// <summary>Sol incliné : hauteur = tan × x, grille 4 km (même relief que les tests au sol).</summary>
        static Heightfield Slope(float deg)
        {
            const int n = 161;
            const float sp = 25f, ox = -2000f;
            float tan = MathF.Tan(deg * MathF.PI / 180f);
            var data = new float[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                    data[j * n + i] = tan * (ox + i * sp);
            return Heightfield.FromArrays(ox, -2000f, sp, n, data);
        }

        /// <summary>Plus grand rapport distance attache–pilote / longueur au repos, sur les 14 suspentes.</summary>
        static float MaxLineRatio(Paraglider pg)
        {
            float m = 0f;
            var shift = new Vector3(-pg.WeightShiftActual * Paraglider.WeightShiftM, 0f, 0f);
            for (int k = 0; k < pg.Lines.Length; k++)
            {
                var ln = pg.Lines[k];
                float r = Vector3.Distance(pg.Pilot.ToWorld(ln.PilotPoint + shift), pg.Canopy.ToWorld(ln.CanopyPoint)) / ln.RestLength;
                m = MathF.Max(m, r);
            }
            return m;
        }

        /// <summary>Atterrissage jusqu'au posé (freinage progressif près du sol) : départ à 40 m, face au vent.</summary>
        static bool LandSoft(Paraglider pg, out bool ended, float maxS = 240f)
        {
            ended = false;
            // Approche face au vent (le pilote ne dérive pas au vent de travers) : cap d'où vient l'air.
            var w = pg.Atmosphere.WindAt(new Vector3(0f, 40f, 0f), 0f);
            pg.StartInFlight(new Vector3(0f, 40f, 0f), MathF.Atan2(-w.X, w.Z));
            for (int i = 0; i < (int)(maxS / Dt); i++)
            {
                // Freinage progressif près du sol, à fond une fois les pieds posés (on pose la voile en freinant).
                float b = pg.FeetOnGround || pg.HeightAboveGround() < 1.2f ? 1f : SimMath.Clamp((3f - pg.HeightAboveGround()) / 2.6f, 0f, 1f);
                pg.CmdBrakeLeft = b;
                pg.CmdBrakeRight = b;
                pg.Step(Dt);
                if (pg.CurrentState == Paraglider.State.Crashed) { ended = true; return false; }
                if (pg.CurrentState == Paraglider.State.Landed) { ended = true; return true; }
            }
            return false;
        }

        /// <summary>Crash : chute verticale à 9 m/s (impact violent du pilote), puis la voile retombe au sol.</summary>
        static bool CrashHard(Paraglider pg, float maxS = 25f)
        {
            pg.StartInFlight(new Vector3(0f, 1.5f, 0f), 0f);
            pg.Pilot.Velocity = new Vector3(0f, -9f, 0f);
            pg.Canopy.Velocity = pg.Pilot.Velocity;
            for (int i = 0; i < (int)(maxS / Dt) && pg.CurrentState != Paraglider.State.Crashed; i++) pg.Step(Dt);
            if (pg.CurrentState != Paraglider.State.Crashed) return false;
            for (int i = 0; i < (int)(maxS / Dt) && !pg.CanopyDown; i++) pg.Step(Dt);
            return pg.CanopyDown;
        }

        /// <summary>Remise puis relevé : frein tenu tant que la voile est à remettre, relevé dès que possible (crash).
        /// Vérifie la contrainte des suspentes à chaque pas. Renvoie le rapport maximal (sans arrêt à la première erreur).</summary>
        static float RightAndStandUp(Paraglider pg, bool crash, float maxS, out bool done)
        {
            float worst = 0f;
            done = false;
            for (int i = 0; i < (int)(maxS / Dt); i++)
            {
                pg.CmdBrakeLeft = (pg.CanopyNeedsRighting || pg.RightingProgress > 0f) ? 0.6f : 0f;
                if (crash && pg.CanStandUp) pg.StandUp();
                pg.Step(Dt);
                worst = MathF.Max(worst, MaxLineRatio(pg));
                // Fini : pilote debout (après un crash) et voile remise, au repos.
                bool righted = !pg.CanopyNeedsRighting && pg.RightingProgress <= 0f;
                if (righted && (!crash || pg.CurrentState == Paraglider.State.Landed)) { done = true; break; }
            }
            return worst;
        }

        /// <summary>Laisse la physique reprendre la voile tournée à la main (événement, pas un pas du jeu) : 0,25 s sans
        /// remise ni relevé, avant que la mesure ne commence.</summary>
        static void Relax(Paraglider pg, float seconds = 0.25f)
        {
            for (int i = 0; i < (int)(seconds / Dt); i++) pg.Step(Dt);
        }

        /// <summary>Retournement (dessous dessus) ou mise en travers, tournée autour des mousquetons (comme une voile
        /// menée par ses suspentes : les suspentes gardent leur longueur).</summary>
        static void Turn(Paraglider pg, string how)
        {
            var q = Quaternion.Identity;
            if (how == "retournée") q = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI);
            if (how == "en travers") q = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI * 0.5f);
            var c = pg.Pilot.ToWorld(new Vector3(0f, 0.42f, 0f));
            var local = Vector3.Transform(c - pg.Canopy.Position, Quaternion.Conjugate(pg.Canopy.Orientation));
            pg.Canopy.Orientation = Quaternion.Normalize(q * pg.Canopy.Orientation);
            pg.Canopy.Position = c - Vector3.Transform(local, pg.Canopy.Orientation);
        }

        public static IEnumerable<TestCaseData> Cases()
        {
            foreach (float slope in new[] { 0f, 15f, 30f })
                foreach (Vector3 wind in new[] { Vector3.Zero, new Vector3(0f, 0f, 3f), new Vector3(0f, 0f, -6f) })
                    foreach (string turn in new[] { "posée", "retournée", "en travers" })
                        foreach (bool crash in new[] { false, true })
                            yield return new TestCaseData(slope, wind, turn, crash)
                                .SetName($"pente {slope}° vent {wind.X:F0}/{wind.Z:F0} {turn} {(crash ? "crash" : "posé")}");
        }

        [Test, TestCaseSource(nameof(Cases))]
        public void LinesNeverStretchWhileRightingAndStandingUp(float slope, Vector3 wind, string turn, bool crash)
        {
            var pg = new Paraglider(Spec, Slope(slope), new UniformWindAtmosphere(wind));
            // Le posé peut tourner en crash en vent fort : la voile est alors au sol par le crash (même suite).
            bool ended = false;
            bool ok = crash ? CrashHard(pg) : LandSoft(pg, out ended);
            Assert.IsTrue(ok || ended, "la voile arrive au sol (crash ou posé)");
            crash = crash || pg.CurrentState == Paraglider.State.Crashed;
            Turn(pg, turn);
            Relax(pg);
            float worst = RightAndStandUp(pg, crash, 45f, out bool done);
            TestContext.WriteLine($"rapport max {worst:F3}, état {pg.CurrentState}, remise faite {!pg.CanopyNeedsRighting}, face au vent {pg.CanopyFacingWind}");
            Assert.That(worst, Is.LessThanOrEqualTo(LineTolerance), "suspentes jamais plus longues que leur longueur au repos + 1 %");
            Assert.IsTrue(done, "la voile est remise (et le pilote relevé après un crash) dans le délai");
            if (crash) Assert.AreEqual(Paraglider.State.Landed, pg.CurrentState, "relevé : état posé, départ possible");
            if (pg.LaunchAidAvailable) Assert.IsTrue(pg.CanRelaunchFromLanded, "après la remise (et le relevé), vent ou pente : départ possible");
        }

        [Test]
        public void StandingUpIsAllowedBeforeTheCanopyIsRighted()   // étape 1 : se relever ; étape 2 : remettre la voile ; étape 3 : repartir
        {
            var pg = new Paraglider(Spec, FlightBench.FlatWorld(), new Atmosphere());
            Assert.IsTrue(CrashHard(pg), "crash puis voile au sol");
            Turn(pg, "retournée");
            Assert.IsTrue(pg.CanStandUp, "voile à l'envers, pilote immobile : se relever possible (étape 1)");
            Assert.IsTrue(pg.StandUp());
            Assert.IsTrue(pg.StandingUp);
            for (int i = 0; i < 3 * 120 && pg.CurrentState == Paraglider.State.Crashed; i++) pg.Step(Dt);
            Assert.AreEqual(Paraglider.State.Landed, pg.CurrentState, "relevé fini : posé, debout");
            Assert.AreEqual(0f, pg.LyingFraction, 1e-4f, "pilote debout");
            Assert.IsTrue(pg.CanopyNeedsRighting, "debout : la voile est encore à l'envers");
            Assert.IsFalse(pg.CanRelaunchFromLanded, "voile à l'envers : pas de départ");
            RightAndStandUp(pg, false, 10f, out bool righted);
            Assert.IsTrue(righted, "remise faite (étape 2)");
            Assert.IsFalse(pg.CanRelaunchFromLanded, "sans vent ni pente : pas de départ");
            pg.Atmosphere = new UniformWindAtmosphere(new Vector3(0f, 0f, 8f));   // seuil de « Repartir » (7 m/s de face, LaunchSite.FlatWindMs)
            Assert.IsTrue(pg.CanRelaunchFromLanded, "remise faite, vent de face : départ possible (étape 3)");
            Assert.IsTrue(pg.RelaunchFromLanded(pg.PilotWorldPosition() - new Vector3(0f, 0.95f, 0f), pg.HeadingDeg * SimMath.Deg2Rad), "relance du sol");
            Assert.AreEqual(Paraglider.State.Inflating, pg.CurrentState);
        }

        public static IEnumerable<TestCaseData> FoldCases()
        {
            foreach (float slope in new[] { 0f, 15f, 30f, 45f })
                foreach (Vector3 wind in new[] { Vector3.Zero, new Vector3(0f, 0f, 3f), new Vector3(0f, 0f, -6f) })
                    foreach (bool crash in new[] { false, true })
                        yield return new TestCaseData(slope, wind, crash)
                            .SetName($"pente {slope}° vent {wind.X:F0}/{wind.Z:F0} {(crash ? "crash" : "posé")}");
        }

        [Test, TestCaseSource(nameof(FoldCases))]
        public void FoldAndSpreadStillWorkAfterCrashOrLanding(float slope, Vector3 wind, bool crash)
        {
            var pg = new Paraglider(Spec, Slope(slope), new UniformWindAtmosphere(wind));
            bool ok = crash ? CrashHard(pg) : LandSoft(pg, out _);
            // Posé raté (air calme : vitesse sol > 5 m/s au toucher) : le pilote tombe, comme après un crash.
            bool fell = pg.CurrentState == Paraglider.State.Crashed;
            Assert.IsTrue(ok || fell, "la voile arrive au sol");
            RightAndStandUp(pg, crash || fell, 45f, out bool ready);
            Assert.IsTrue(ready, "remise (et relevé) faits");

            // Pliage : toujours possible une fois posé (ou crashé, voile au sol).
            Assert.IsTrue(pg.CanFold, "pliage autorisé");
            Assert.IsTrue(pg.StartFolding(), "le pliage démarre");
            pg.FoldFast = true;
            int foldSteps = 0;
            while (pg.Stowage != Paraglider.WingStowage.Packed && foldSteps++ < 60 * 120) pg.Step(Dt);
            Assert.AreEqual(Paraglider.WingStowage.Packed, pg.Stowage, "la voile se plie");
            pg.FoldFast = false;

            // Étalage : possible sur ce terrain, ailleurs que sur le point d'atterrissage.
            var at = pg.PilotWorldPosition();
            Assert.IsTrue(pg.BeginSpreading(at, pg.HeadingDeg * SimMath.Deg2Rad), "étalage autorisé après pliage");
            int spreadSteps = 0;
            while (pg.Stowage != Paraglider.WingStowage.Spread && spreadSteps++ < 30 * 120) pg.Step(Dt);
            Assert.AreEqual(Paraglider.WingStowage.Spread, pg.Stowage, "la voile s'étale");
            Assert.AreEqual(Paraglider.State.Inflating, pg.CurrentState, "étalée : prête à gonfler");
        }

        [Test]
        public void SpreadingIsAcceptedAgainAfterPackAwayFromAnyState()   // « Partir de… » voile étalée, en vol, posée ou après crash : étaler doit rester possible
        {
            foreach (var setup in new[] { "spread", "ground", "flying", "crashed" })
            {
                var pg = new Paraglider(Spec, FlightBench.FlatWorld(), new Atmosphere());
                pg.PackAway(Vector3.Zero);
                Assert.IsTrue(pg.BeginSpreading(Vector3.Zero, 0f), $"{setup} : premier étalage");
                for (int i = 0; i < 20 * 120 && pg.Stowage != Paraglider.WingStowage.Spread; i++) pg.Step(Dt);
                Assert.AreEqual(Paraglider.WingStowage.Spread, pg.Stowage, $"{setup} : voile étalée");
                if (setup == "ground") for (int i = 0; i < 3 * 120; i++) { pg.CmdBrakeLeft = pg.CmdBrakeRight = 0f; pg.Step(Dt); }
                if (setup == "flying") pg.StartInFlight(new Vector3(0f, 200f, 0f), 0f);
                if (setup == "crashed")
                {
                    pg.StartInFlight(new Vector3(0f, 3f, 0f), 0f, 25f);
                    for (int i = 0; i < 5 * 120; i++) pg.Step(Dt);
                }
                pg.PackAway(new Vector3(300f, 0f, 300f));   // téléportation ailleurs
                Assert.AreEqual(Paraglider.WingStowage.Packed, pg.Stowage, $"{setup} : dans le sac");
                Assert.IsTrue(pg.BeginSpreading(new Vector3(300f, 0f, 300f), 1f), $"{setup} : étalage accepté au nouvel endroit");
                for (int i = 0; i < 20 * 120 && pg.Stowage != Paraglider.WingStowage.Spread; i++) pg.Step(Dt);
                Assert.AreEqual(Paraglider.WingStowage.Spread, pg.Stowage, $"{setup} : voile étalée au nouvel endroit");
            }
        }
    }
}
