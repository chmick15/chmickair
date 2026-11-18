using System;
using System.Numerics;
using NUnit.Framework;
using ChMickair.Sim;

// v25 « Vela a recolocar » : après un posé ou un crash en pente (neige), la remise (étape 2) étale la voile à plat sur le
// sol, derrière le pilote, bord d'attaque face au vent (ou dans la pente sans vent). Le message « remise » n'est donné que si
// la voile est à l'endroit, face au vent et réellement étalée. Le pilote qui se relève ne la soulève pas (suspentes tenues
// avec le pilote debout) ; le gonflage (W) la relève et le décollage suit. Uniquement au sol : les états en vol ne bougent pas.
namespace ChMickair.Sim.Tests
{
    [Category("V25")]
    [Parallelizable(ParallelScope.All)]
    public class V25RightingTests
    {
        const float Dt = 1f / 120f;
        /// <summary>Hauteur max admise de la voile étalée au-dessus du sol (m).</summary>
        const float FlatMaxHeightM = 0.5f;

        /// <summary>Sol incliné : hauteur = tan × x (monte vers +x), grille 4 km, origine à x = −2000 m.</summary>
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

        /// <summary>Crash : vol de 2 s à 30 m, puis chute verticale à 7 m/s (même scénario que CrashCanopyTests).</summary>
        /// <param name="flip">Voile posée dessous dessus (retournée autour de son envergure) : à remettre quel que soit le vent.</param>
        internal static Paraglider Crash(float slopeDeg, Vector3 wind, bool flip = false)
        {
            var pg = new Paraglider(WingSpec.BiosS(), Slope(slopeDeg), new UniformWindAtmosphere(wind));
            pg.StartInFlight(new Vector3(0f, 30f, 0f), 0f);
            for (int i = 0; i < 2 * 120; i++) pg.Step(Dt);
            var feet = pg.PilotWorldPosition();
            float dy = pg.Hf.HeightAt(feet.X, feet.Z) + 1.5f - feet.Y;
            pg.Pilot.Position += new Vector3(0f, dy, 0f);
            pg.Canopy.Position += new Vector3(0f, dy, 0f);
            pg.Pilot.Velocity = new Vector3(0f, -7f, 0f);
            pg.Canopy.Velocity = pg.Pilot.Velocity;
            for (int i = 0; i < 10 * 120 && pg.CurrentState != Paraglider.State.Crashed; i++) pg.Step(Dt);
            if (flip && pg.CurrentState == Paraglider.State.Crashed)
            {
                // Posée et couchée : retournée autour de l'envergure, puis elle reprend appui sur le relief.
                pg.Canopy.Orientation = Quaternion.Normalize(pg.Canopy.Orientation * Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI));
                for (int i = 0; i < 2 * 120; i++) pg.Step(Dt);
            }
            return pg;
        }

        /// <summary>Remise par le pilote : frein tenu tant que la voile est à remettre ou en remise, 20 s au plus (le temps de
        /// l'étape 1 et de l'étape 2), puis frein relâché.</summary>
        static void RightUntilDone(Paraglider pg)
        {
            for (int i = 0; i < 20 * 120; i++)
            {
                pg.CmdBrakeLeft = pg.CmdBrakeRight = (pg.CanopyNeedsRighting || pg.RightingProgress > 0f) ? 0.6f : 0f;
                pg.Step(Dt);
            }
            pg.CmdBrakeLeft = pg.CmdBrakeRight = 0f;
        }

        /// <summary>Relevé du pilote couché (pilote au repos), jusqu'à l'état posé.</summary>
        static void StandUpUntilLanded(Paraglider pg)
        {
            for (int i = 0; i < 40 * 120 && pg.CurrentState != Paraglider.State.Landed; i++)
            {
                if (pg.CanStandUp) pg.StandUp();
                pg.Step(Dt);
            }
        }

        /// <summary>Hauteur max de la voile au-dessus du sol (bords, caissons), en m.</summary>
        static float MaxCanopyHeight(Paraglider pg)
        {
            float max = float.MinValue;
            void Take(Vector3 p)
            {
                var w = pg.ToWorld(pg.Canopy.ToWorld(p));
                max = Math.Max(max, w.Y - pg.Hf.HeightAt(w.X, w.Z));
            }
            for (int k = 0; k < Paraglider.Panels; k++)
            {
                Take(pg.LeadingEdge[k]);
                Take(pg.TrailingEdge[k]);
                Take(pg.PanelPos[k]);
            }
            return max;
        }

        /// <summary>Plus grand allongement d'une suspente (m), 0 si toutes tiennent.</summary>
        static float MaxLineStretch(Paraglider pg)
        {
            float worst = 0f;
            foreach (var ln in pg.Lines)
            {
                if (ln == null) continue;
                worst = Math.Max(worst, Vector3.Distance(pg.Pilot.ToWorld(ln.PilotPoint), pg.Canopy.ToWorld(ln.CanopyPoint)) - ln.RestLength);
            }
            return worst;
        }

        /// <summary>Gonflage (W tenu, freins de temporisation comme au décollage libre) : temps d'envol, ou -1.</summary>
        static float TakeoffAfterRelaunch(Paraglider pg, float maxS)
        {
            var feet = pg.PilotWorldPosition();
            Assert.IsTrue(pg.CanRelaunchFromLanded, "W : repartir possible");
            Assert.IsTrue(pg.RelaunchFromLanded(feet - new Vector3(0f, 0.95f, 0f), pg.LaunchHeadingRad()), "gonflage lancé");
            pg.RunInput = 1f;
            pg.RaiseInput = 1f;
            for (int i = 0; i < (int)(maxS / Dt); i++)
            {
                if (pg.CurrentState == Paraglider.State.Inflating)
                    pg.CmdBrakeLeft = pg.CmdBrakeRight = SimMath.Clamp((pg.InflationRate - 0.8f) / 0.6f, 0f, 1f);
                else if (pg.CurrentState == Paraglider.State.Ground)
                    pg.CmdBrakeLeft = pg.CmdBrakeRight = 0f;
                pg.Step(Dt);
                if (pg.CurrentState == Paraglider.State.Flying) return i * Dt;
            }
            return -1f;
        }

        /// <summary>Cas de remise : la voile posée dessous dessus (à remettre). Vent de face ou de travers, ou pas de vent en
        /// pente : départ possible ; vent de dos sur la pente : refusé (LaunchSite) ; plat sans pente : pas de départ.</summary>
        public static System.Collections.Generic.IEnumerable<TestCaseData> Cases()
        {
            yield return new TestCaseData(35f, new Vector3(3f, 0f, 0f), true, true).SetName("pente 35° vent de face 3 m/s");
            yield return new TestCaseData(35f, new Vector3(0f, 0f, 3f), true, true).SetName("pente 35° vent de travers 3 m/s");
            yield return new TestCaseData(35f, new Vector3(-3f, 0f, 0f), true, false).SetName("pente 35° vent de dos 3 m/s");
            yield return new TestCaseData(30f, new Vector3(3f, 0f, 0f), true, true).SetName("pente 30° vent de face 3 m/s");
            yield return new TestCaseData(30f, Vector3.Zero, true, true).SetName("pente 30° sans vent");
            yield return new TestCaseData(0f, new Vector3(0f, 0f, 3f), true, false).SetName("plat vent de travers 3 m/s");
        }

        [Test, TestCaseSource(nameof(Cases))]
        public void RecolocatedWingLiesFlatBehindThePilot(float slope, Vector3 wind, bool flip, bool relaunchExpected)
        {
            var pg = Crash(slope, wind, flip);
            Assert.AreEqual(Paraglider.State.Crashed, pg.CurrentState, "le pilote crashe");

            // Remise : frein tenu tant que la voile est à remettre (étape 1 puis 2), au plus 20 s.
            RightUntilDone(pg);

            // Le message « remise » n'est donné que si la voile est à l'endroit, face au vent, ET étalée à plat.
            TestContext.Progress.WriteLine($"[v25 remise] {slope}° vent {wind}: haut {pg.CanopyUpDot():0.00}, face au vent {pg.CanopyFacingWind}, étalée {pg.CanopyLaidFlat}, besoin {pg.CanopyNeedsRighting}, hauteur max {MaxCanopyHeight(pg):0.00} m");
            Assert.IsTrue(pg.CanopyUpright && pg.CanopyFacingWind && pg.CanopyLaidFlat, "voile à l'endroit, face au vent, étalée après la remise");
            Assert.IsFalse(pg.CanopyNeedsRighting, "plus rien à remettre");

            // À plat : aucun point de la voile à plus de 0,5 m du sol (pas de tente), suspentes tenues.
            Assert.That(MaxCanopyHeight(pg), Is.LessThan(FlatMaxHeightM), "voile à plat : hauteur max < 0,5 m");
            Assert.That(MaxLineStretch(pg), Is.LessThan(0.05f), "suspentes tenues");

            // Relevé : le pilote debout ne soulève pas la voile, qui reste à plat DERRIÈRE lui (bord d'attaque vers lui).
            StandUpUntilLanded(pg);
            Assert.AreEqual(Paraglider.State.Landed, pg.CurrentState, "relevé, voile posée");
            for (int i = 0; i < 3 * 120; i++) pg.Step(Dt);
            TestContext.Progress.WriteLine($"[v25 remise] debout : hauteur max {MaxCanopyHeight(pg):0.00} m");
            Assert.That(MaxCanopyHeight(pg), Is.LessThan(FlatMaxHeightM), "debout : voile toujours à plat");
            Assert.That(MaxLineStretch(pg), Is.LessThan(0.05f), "debout : suspentes tenues");
            var pilot = pg.PilotWorldPosition();
            var centre = AttachCentre(pg);
            var fwd = pg.Pilot.DirToWorld(new Vector3(0f, 0f, -1f));
            float along = Vector3.Dot(new Vector3(centre.X - pilot.X, 0f, centre.Z - pilot.Z), new Vector3(fwd.X, 0f, fwd.Z));
            Assert.That(along, Is.LessThan(0f), "voile derrière le pilote");
            float horiz = Vector2.Distance(new Vector2(centre.X, centre.Z), new Vector2(pilot.X, pilot.Z));
            Assert.That(horiz, Is.LessThanOrEqualTo(1.2f * pg.Spec.LineLength), "voile étalée près du pilote, pas en tas");
            if (!relaunchExpected) Assert.IsFalse(pg.CanRelaunchFromLanded, "pas de départ : vent de dos, ou pas de pente ni de vent");
        }

        [Test, TestCaseSource(nameof(Cases))]
        public void AfterRecolocationTheWingCanBeInflatedAgain(float slope, Vector3 wind, bool flip, bool relaunchExpected)
        {
            var pg = Crash(slope, wind, flip);
            RightUntilDone(pg);
            StandUpUntilLanded(pg);
            for (int i = 0; i < 3 * 120; i++) pg.Step(Dt);
            if (!relaunchExpected) return;

            float t = TakeoffAfterRelaunch(pg, 15f);
            TestContext.Progress.WriteLine($"[v25 remise] {slope}° vent {wind}: envol à {t:0.0} s");
            Assert.That(t, Is.GreaterThan(0f).And.LessThan(15f), "W : la voile se gonfle et le pilote décolle en moins de 15 s");
        }

        [Test]
        public void SlopeWithoutWindAfterRecolocationTakesOffInUnderFifteenSeconds()
        {
            // Voile remise dans le vent (3 m/s), puis vent nul : le pilote fait face à la pente (course vers le bas).
            var pg = Crash(30f, new Vector3(3f, 0f, 0f));
            RightUntilDone(pg);
            Assert.That(MaxCanopyHeight(pg), Is.LessThan(FlatMaxHeightM), "voile à plat après la remise");
            pg.Atmosphere = new UniformWindAtmosphere(Vector3.Zero);
            StandUpUntilLanded(pg);
            for (int i = 0; i < 3 * 120; i++) pg.Step(Dt);
            Assert.That(MaxCanopyHeight(pg), Is.LessThan(FlatMaxHeightM), "debout, vent nul : voile à plat");
            Assert.IsTrue(pg.CanRelaunchFromLanded, "pente 30°, vent nul : repartir possible");

            float t = TakeoffAfterRelaunch(pg, 15f);
            TestContext.Progress.WriteLine($"[v25 remise] pente 30° vent nul : envol à {t:0.0} s");
            Assert.That(t, Is.GreaterThan(0f).And.LessThan(15f), "pente 30° sans vent : envol en moins de 15 s");
        }

        /// <summary>Centre d'attaches de la voile, en monde (moyenne des points d'attache des suspentes).</summary>
        static Vector3 AttachCentre(Paraglider pg)
        {
            var sum = Vector3.Zero;
            int n = 0;
            foreach (var ln in pg.Lines)
            {
                if (ln == null) continue;
                sum += pg.Canopy.ToWorld(ln.CanopyPoint);
                n++;
            }
            return pg.ToWorld(sum / n);
        }
    }
}
