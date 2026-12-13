using System;
using System.Numerics;
using NUnit.Framework;

// v29 : décollage en cobra (retour client). Deux niveaux : la machine d'états pure (CobraLaunch : arc, recentrage,
// demi-tour, échecs) et le gonflage joué dans Paraglider (voile étalée devant le pilote, vent de dos, demi-tour, course).
// Valeurs [E] : les tests vérifient la cohérence et la réussite atteignable, pas une donnée publiée.
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class V29CobraTests
    {
        const float Dt = 1f / 120f;
        static WingSpec Spec => WingSpec.BiosS();

        // =====================================================================
        // Verdict au sol (vent et cap du pilote)
        // =====================================================================

        [Test]
        public void Verdict_WindInRangeFromBehind_IsOk()
        {
            var back = new Vector3(0f, 0f, -1f);
            var v = CobraLaunch.Evaluate(new Vector3(0f, 0f, -6f), back, out float head, out float off);
            Assert.That(v, Is.EqualTo(CobraVerdict.Ok));
            Assert.That(head, Is.EqualTo(6f).Within(1e-4f), "vent de dos de 6 m/s");
            Assert.That(off, Is.LessThan(0.01f));
        }

        [Test]
        public void Verdict_CalmAndLightWind_IsWeak()
        {
            var back = new Vector3(0f, 0f, -1f);
            Assert.That(CobraLaunch.Evaluate(new Vector3(0f, 0f, -0.2f), back, out _, out _), Is.EqualTo(CobraVerdict.WindWeak));
            Assert.That(CobraLaunch.Evaluate(new Vector3(0f, 0f, -3.9f), back, out _, out _), Is.EqualTo(CobraVerdict.WindWeak),
                "sous 15 km/h : pas de cobra");
        }

        [Test]
        public void Verdict_GaleAboveThirtyKmh_IsStrong()
        {
            var back = new Vector3(0f, 0f, -1f);
            Assert.That(CobraLaunch.Evaluate(new Vector3(0f, 0f, -9f), back, out _, out _), Is.EqualTo(CobraVerdict.WindStrong),
                "au-delà de 30 km/h : pas de cobra");
        }

        [Test]
        public void Verdict_WindFromFrontOrSide_IsNotBack()
        {
            var back = new Vector3(0f, 0f, -1f);
            Assert.That(CobraLaunch.Evaluate(new Vector3(0f, 0f, 6f), back, out _, out _), Is.EqualTo(CobraVerdict.NotBack),
                "vent de face : le pilote doit se tourner");
            Assert.That(CobraLaunch.Evaluate(new Vector3(6f, 0f, 0f), back, out _, out _), Is.EqualTo(CobraVerdict.NotBack),
                "vent de travers");
        }

        [Test]
        public void Verdict_ThirtyDegreesOffIsStillAcceptable()
        {
            // Vent de dos à 25° du cap : encore dans la tolérance (30°).
            var a = 25f * MathF.PI / 180f;
            var wind = new Vector3(MathF.Sin(a) * 6f, 0f, -MathF.Cos(a) * 6f);
            Assert.That(CobraLaunch.Evaluate(wind, new Vector3(0f, 0f, -1f), out _, out _), Is.EqualTo(CobraVerdict.Ok));
        }

        // =====================================================================
        // Machine d'états pure : scénarios réussis et échecs
        // =====================================================================

        /// Pilote scripté : tire le frein droit jusqu'à la levée `holdTo`, relâche, attend le recentrage, puis se retourne
        /// (`turnEarly` : se retourne dès le relâché). Retourne le cobra et le temps du demi-tour fini (−1 sinon).
        static CobraLaunch PureRun(float headMs, float holdTo, bool turnEarly, float maxS, out float doneS)
        {
            var c = new CobraLaunch();
            c.Reset();
            doneS = -1f;
            for (int i = 0; i < (int)(maxS / Dt); i++)
            {
                float t = i * Dt;
                float br = 0f;
                bool turn = false;
                switch (c.Phase)
                {
                    case CobraPhase.Ready:
                        br = t >= 0.3f ? 1f : 0f;
                        break;
                    case CobraPhase.Arc:
                        br = c.Lift < holdTo ? 1f : 0f;
                        break;
                    case CobraPhase.Centre:
                        turn = turnEarly || (MathF.Abs(c.Roll) <= CobraLaunch.CentredRad && c.Lift >= CobraLaunch.OverheadMin);
                        break;
                    case CobraPhase.Turn:
                        turn = true;
                        break;
                }
                c.Step(Dt, 0f, br, headMs, turn);
                if (c.Phase == CobraPhase.Done) { doneS = t; break; }
                if (c.Phase == CobraPhase.Failed) break;
            }
            return c;
        }

        [Test]
        public void Cobra_WithMidWind_IsCompletedAndCentred()
        {
            var c = PureRun(6f, 0.8f, false, 20f, out float doneS);
            Assert.That(c.Phase, Is.EqualTo(CobraPhase.Done), $"phase {c.Phase}, motif {c.Fail}");
            Assert.That(c.Fail, Is.EqualTo(CobraFail.None));
            Assert.That(doneS, Is.GreaterThan(0f));
            Assert.That(doneS, Is.LessThan(6f), $"cobra en {doneS:F1} s : trop long pour « presque sur place »");
        }

        [Test]
        public void Cobra_ReachableAtBothWindLimits()
        {
            var weak = PureRun(CobraLaunch.MinWindMs, 0.8f, false, 20f, out _);
            var strong = PureRun(CobraLaunch.MaxWindMs, 0.8f, false, 20f, out _);
            Assert.That(weak.Phase, Is.EqualTo(CobraPhase.Done), $"vent minimum : {weak.Fail}");
            Assert.That(strong.Phase, Is.EqualTo(CobraPhase.Done), $"vent maximum : {strong.Fail}");
        }

        [Test]
        public void Cobra_TurningBeforeCentredFails()
        {
            var c = PureRun(6f, 0.6f, true, 20f, out _);
            Assert.That(c.Phase, Is.EqualTo(CobraPhase.Failed));
            Assert.That(c.Fail, Is.EqualTo(CobraFail.Early), "demi-tour avant le recentrage : la voile tombe devant");
        }

        [Test]
        public void Cobra_HoldingBrakeTooLongOvershoots()
        {
            // Frein tenu sans jamais relâcher : l'aile dépasse le zénith et bascule.
            var c = PureRun(6f, 2f, false, 20f, out _);
            Assert.That(c.Phase, Is.EqualTo(CobraPhase.Failed));
            Assert.That(c.Fail, Is.EqualTo(CobraFail.Overshoot));
        }

        [Test]
        public void Cobra_ReleasingBeforeTheArcIsHighFails()
        {
            // Tape rapide : frein relâché avant que l'aile soit en arc.
            var c = new CobraLaunch();
            c.Reset();
            for (int i = 0; i < 12; i++) c.Step(Dt, 0f, 1f, 6f, false);   // 0,1 s de frein
            for (int i = 0; i < 10; i++) c.Step(Dt, 0f, 0f, 6f, false);
            Assert.That(c.Phase, Is.EqualTo(CobraPhase.Failed));
            Assert.That(c.Fail, Is.EqualTo(CobraFail.ArcTooShort));
        }

        [Test]
        public void Cobra_WindDroppingDuringTheArcFails()
        {
            var c = new CobraLaunch();
            c.Reset();
            for (int i = 0; i < 60; i++) c.Step(Dt, 0f, 1f, 2f, false);   // vent tombé à 2 m/s
            Assert.That(c.Phase, Is.EqualTo(CobraPhase.Failed));
            Assert.That(c.Fail, Is.EqualTo(CobraFail.WindLost));
        }

        [Test]
        public void Cobra_NeedsASideBrakeNotBoth()
        {
            // Les deux freins ensemble (touche S) ne lèvent pas l'aile d'un côté : rien ne commence.
            var c = new CobraLaunch();
            c.Reset();
            for (int i = 0; i < 120; i++) c.Step(Dt, 1f, 1f, 6f, false);
            Assert.That(c.Phase, Is.EqualTo(CobraPhase.Ready));
            Assert.That(c.Lift, Is.EqualTo(0f));
        }

        [Test]
        public void Cobra_ReleaseAfterOneSideSetsTheSide()
        {
            var c = new CobraLaunch();
            c.Reset();
            for (int i = 0; i < 30; i++) c.Step(Dt, 1f, 0f, 6f, false);   // frein gauche
            Assert.That(c.Phase, Is.EqualTo(CobraPhase.Arc));
            Assert.That(c.Side, Is.EqualTo(-1), "frein gauche : aile gauche levée");
            Assert.That(c.Roll, Is.LessThan(0f), "l'aile gauche monte (inclinaison négative)");
        }

        // =====================================================================
        // Gonflage joué dans Paraglider (voile devant le pilote, vent de dos)
        // =====================================================================

        sealed class CobraRun
        {
            public CobraFail Fail;
            public bool Done;
            public float DoneS = -1f, FlyingS = -1f;
            public string Phase = "";
        }

        /// Décollage en cobra joué : voile étalée devant le pilote (SpreadNow, cobra choisi), vent de dos, pilote scripté
        /// (frein droit, relâché à la levée 0,8 ; demi-tour dès centrée) ; `flyS` : durée de course après le demi-tour.
        static (Paraglider pg, CobraRun r) RunCobra(float windMs, float holdTo = 0.8f, bool turnEarly = false, float seconds = 40f,
                                                    float windSign = 1f)
        {
            var back = new Vector3(0f, 0f, -1f);   // cap 0 : le pilote regarde vers −z ; la voile est devant lui (+z)
            // Vent de dos : l'air se déplace dans le sens du regard (il arrive sur la voile).
            var wind = back * windMs * windSign;
            var pg = new Paraglider(Spec, FlightBench.FlatWorld(), new UniformWindAtmosphere(wind));
            pg.Stowage = Paraglider.WingStowage.Packed;
            pg.SetCobraChosen(true);
            pg.SpreadNow(new Vector3(0f, 0f, 0f), 0f);
            var r = new CobraRun();
            for (int i = 0; i < (int)(seconds / Dt); i++)
            {
                float t = i * Dt;
                float br = 0f, run = 0f;
                if (pg.CobraOn)
                {
                    var c = pg.Cobra;
                    r.Phase = c.Phase.ToString();
                    switch (c.Phase)
                    {
                        case CobraPhase.Ready: br = t >= 0.3f ? 1f : 0f; break;
                        case CobraPhase.Arc: br = c.Lift < holdTo ? 1f : 0f; break;
                        case CobraPhase.Centre:
                            run = turnEarly || (MathF.Abs(c.Roll) <= CobraLaunch.CentredRad && c.Lift >= CobraLaunch.OverheadMin) ? 1f : 0f;
                            break;
                        case CobraPhase.Turn: run = 1f; break;
                    }
                }
                else
                {
                    // Demi-tour fini (ou échec) : au sol, le pilote court pour décoller.
                    if (pg.Cobra.Phase == CobraPhase.Done && r.DoneS < 0f) r.DoneS = t;
                    if (pg.Cobra.Phase == CobraPhase.Failed && r.Fail == CobraFail.None) r.Fail = pg.Cobra.Fail;
                    run = r.DoneS >= 0f ? 1f : 0f;
                }
                // Après le demi-tour, le pilote tient les freins (touche S, frein de technique 0,3) pour porter la voile.
                float tech = pg.CobraOn ? 0f : (r.DoneS >= 0f ? 0.3f : 0f);
                pg.CmdBrakeRight = pg.CobraOn ? br : tech;
                pg.CmdBrakeLeft = pg.CobraOn ? 0f : tech;
                pg.RunInput = run;
                pg.Step(Dt);
                if (pg.CurrentState == Paraglider.State.Flying) { r.FlyingS = t; break; }
                if (r.Fail != CobraFail.None && !pg.CobraOn && pg.CurrentState == Paraglider.State.Inflating && pg.Cobra.Phase == CobraPhase.Ready)
                    break;   // échec, puis réarmement : on s'arrête là
            }
            r.Done = r.DoneS >= 0f;
            return (pg, r);
        }

        [Test]
        public void Paraglider_CobraChosenAndWindFromBehind_Spreads_FacingTheCanopy()
        {
            var (pg, _) = RunCobra(6f, seconds: 0.5f);
            Assert.That(pg.Style, Is.EqualTo(Paraglider.LaunchStyle.Face), "voile étalée devant le pilote");
            Assert.That(pg.CobraOn, Is.True);
            Assert.That(pg.CurrentState, Is.EqualTo(Paraglider.State.Inflating));
        }

        [Test]
        public void Paraglider_CobraCompletes_AndCanopyEndsOverTheHead()
        {
            var (pg, r) = RunCobra(6f);
            Assert.That(r.Fail, Is.EqualTo(CobraFail.None), $"échec : {r.Fail}, phase {r.Phase}");
            Assert.That(r.Done, Is.True, "demi-tour fini");
            Assert.That(pg.CurrentState, Is.EqualTo(Paraglider.State.Ground).Or.EqualTo(Paraglider.State.Flying),
                "la voile passe au sol (course) après le demi-tour");
            float up = pg.Canopy.Position.Y - pg.Pilot.Position.Y;
            Assert.That(up, Is.GreaterThan(1.5f), $"voile au-dessus du pilote ({up:F2} m)");
            var rel = new Vector2(pg.Canopy.Position.X - pg.Pilot.Position.X, pg.Canopy.Position.Z - pg.Pilot.Position.Z);
            Assert.That(rel.Length(), Is.LessThan(3f), "voile posée sur le pilote, pas à côté");
            float turned = MathF.Abs(MathF.IEEERemainder(pg.InflationHeading - MathF.PI, 2f * MathF.PI));
            Assert.That(turned, Is.LessThan(0.05f), "le pilote s'est retourné (demi-tour)");
        }

        [Test]
        public void Paraglider_CobraLeadsToFlightInMidWind()
        {
            var (_, r) = RunCobra(6f, seconds: 60f);
            Assert.That(r.Done, Is.True, $"demi-tour : {r.Fail}");
            Assert.That(r.FlyingS, Is.GreaterThan(0f), $"envol après le cobra (demi-tour à {r.DoneS:F1} s)");
            Assert.That(r.FlyingS, Is.LessThan(r.DoneS + 15f), "décolle presque sur place : moins de 15 s après le demi-tour");
        }

        [Test]
        public void Paraglider_EarlyTurnFailsAndTheCanopyFallsInFront()
        {
            var (pg, r) = RunCobra(6f, turnEarly: true, seconds: 10f);
            Assert.That(r.Fail, Is.EqualTo(CobraFail.Early));
            Assert.That(r.Done, Is.False);
            Assert.That(pg.CurrentState, Is.EqualTo(Paraglider.State.Inflating), "le cobra raté reste au gonflage (voile au sol)");
        }

        [Test]
        public void Paraglider_CobraRetriesAfterAFailure()
        {
            // Échec (demi-tour trop tôt) : la voile retombe devant le pilote, puis le cobra se réarme seul (pilote relâché).
            var back = new Vector3(0f, 0f, -1f);
            var pg = new Paraglider(Spec, FlightBench.FlatWorld(), new UniformWindAtmosphere(back * 6f));
            pg.Stowage = Paraglider.WingStowage.Packed;
            pg.SetCobraChosen(true);
            pg.SpreadNow(new Vector3(0f, 0f, 0f), 0f);
            bool failed = false;
            for (int i = 0; i < (int)(10f / Dt) && !failed; i++)
            {
                float t = i * Dt;
                pg.CmdBrakeRight = pg.Cobra.Phase == CobraPhase.Ready && t >= 0.3f ? 1f
                                  : pg.Cobra.Phase == CobraPhase.Arc && pg.Cobra.Lift < 0.6f ? 1f : 0f;
                pg.RunInput = pg.Cobra.Phase == CobraPhase.Centre ? 1f : 0f;   // demi-tour trop tôt
                pg.Step(Dt);
                failed = pg.Cobra.Phase == CobraPhase.Failed;
            }
            Assert.That(failed, Is.True, "le demi-tour trop tôt doit échouer");
            Assert.That(pg.CobraOn, Is.False, "pas de cobra pendant la chute de la voile");
            bool rearmed = false;
            for (int i = 0; i < (int)(6f / Dt) && !rearmed; i++)
            {
                pg.CmdBrakeRight = pg.CmdBrakeLeft = 0f;
                pg.RunInput = 0f;
                pg.Step(Dt);
                rearmed = pg.CobraOn && pg.Cobra.Phase == CobraPhase.Ready;
            }
            Assert.That(rearmed, Is.True, "le cobra se réarme une fois la voile posée");
            Assert.That(pg.CurrentState, Is.EqualTo(Paraglider.State.Inflating));
        }

        [Test]
        public void Paraglider_CobraLinesStayNearTheirLength()
        {
            var back = new Vector3(0f, 0f, -1f);
            var pg = new Paraglider(Spec, FlightBench.FlatWorld(), new UniformWindAtmosphere(back * 6f));
            pg.Stowage = Paraglider.WingStowage.Packed;
            pg.SetCobraChosen(true);
            pg.SpreadNow(new Vector3(0f, 0f, 0f), 0f);
            float worst = 1f;
            for (int i = 0; i < (int)(6f / Dt); i++)
            {
                float t = i * Dt;
                pg.CmdBrakeRight = pg.CobraOn && pg.Cobra.Phase == CobraPhase.Ready && t >= 0.3f ? 1f
                                  : pg.CobraOn && pg.Cobra.Phase == CobraPhase.Arc && pg.Cobra.Lift < 0.8f ? 1f : 0f;
                pg.RunInput = pg.CobraOn && pg.Cobra.Phase == CobraPhase.Centre && pg.Cobra.Lift >= 0.95f && MathF.Abs(pg.Cobra.Roll) < 0.12f ? 1f : 0f;
                pg.Step(Dt);
                if (pg.CurrentState != Paraglider.State.Inflating) break;
                var pose = pg.InflationCanopyTransform();
                for (int k = 0; k < 12; k++)
                {
                    var ln = pg.Lines[k];
                    if (ln == null || ln.RestLength <= 0f) continue;
                    var a = pose.Apply(ln.CanopyPoint);
                    var b = pg.ToWorld(pg.Pilot.ToWorld(ln.PilotPoint));
                    float ratio = Vector3.Distance(a, b) / ln.RestLength;
                    if (ratio > worst) worst = ratio;
                }
            }
            Assert.That(worst, Is.LessThan(1.03f), $"suspente étirée de {(worst - 1f) * 100f:F1} % pendant le cobra");
        }
    }
}
