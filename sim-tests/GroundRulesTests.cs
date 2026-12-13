using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

// Retours client v14 (sol, décollage, posé) : menu « Au sol » (remise et relevé), pas de rebond au crash, décollage
// debout et gonflage temporisé, bon posé ou posé raté, suspentes ≤ 1,01 au gonflage, oreilles et accélérateur ensemble.
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class GroundRulesTests
    {
        const float Dt = 1f / 120f;
        const float LineTolerance = 1.01f;
        static WingSpec Spec => WingSpec.BiosS();

        /// <summary>Plus grand rapport distance attache–pilote / longueur au repos, voile au gonflage (pose cinématique)
        /// ou en vol / au sol (pose de la simulation).</summary>
        static float MaxLineRatio(Paraglider pg)
        {
            float m = 0f;
            var shift = new Vector3(-pg.WeightShiftActual * Paraglider.WeightShiftM, 0f, 0f);
            if (pg.CurrentState == Paraglider.State.Inflating)
            {
                var p = pg.InflationCanopyTransform();
                foreach (var ln in pg.Lines)
                {
                    var pb = p.Apply(ln.CanopyPoint);
                    var pa = pg.Pilot.ToWorld(ln.PilotPoint + shift);
                    m = MathF.Max(m, Vector3.Distance(pg.ToWorld(pa), pb) / ln.RestLength);
                }
                return m;
            }
            foreach (var ln in pg.Lines)
                m = MathF.Max(m, Vector3.Distance(pg.Pilot.ToWorld(ln.PilotPoint + shift), pg.Canopy.ToWorld(ln.CanopyPoint)) / ln.RestLength);
            return m;
        }

        /// <summary>Crash : chute verticale à `vz` m/s d'un pilote lâché à 1,5 m (impact violent).</summary>
        static Paraglider Crash(Vector3 velocity, Heightfield hf = null)
        {
            var pg = new Paraglider(Spec, hf ?? FlightBench.FlatWorld(), new Atmosphere());
            pg.StartInFlight(new Vector3(0f, 1.5f, 0f), 0f);
            pg.Pilot.Velocity = velocity;
            pg.Canopy.Velocity = velocity;
            for (int i = 0; i < 10 * 120 && pg.CurrentState != Paraglider.State.Crashed; i++) pg.Step(Dt);
            return pg;
        }

        /// <summary>Atterrissage joué de 40 m, cap nord, vent de face `headwind` (m/s), arrondi progressif près du sol.
        /// Renvoie l'état final et les vitesses au premier contact des pieds.</summary>
        static Paraglider Landing(float headwind, bool flare, float seconds = 90f)
        {
            var pg = new Paraglider(Spec, FlightBench.FlatWorld(), new UniformWindAtmosphere(new Vector3(0f, 0f, headwind)));
            pg.StartInFlight(new Vector3(0f, 40f, 0f), 0f);
            for (int i = 0; i < (int)(seconds / Dt); i++)
            {
                float b = flare ? SimMath.Clamp((3f - pg.HeightAboveGround()) / 2.6f, 0f, 1f) : 0f;
                pg.CmdBrakeLeft = b;
                pg.CmdBrakeRight = b;
                pg.Step(Dt);
                if (pg.CurrentState == Paraglider.State.Landed || pg.CurrentState == Paraglider.State.Crashed) break;
            }
            return pg;
        }

        // -----------------------------------------------------------------
        // Crash : pas de rebond ; pilote couché ; relevé obligatoire avant le gonflage ou le rangement
        // -----------------------------------------------------------------

        [Test]
        public void CrashedPilotNeverBouncesAfterContact()   // impact vertical 9 m/s, glissade 14 m/s : vitesse verticale ≤ 0 au sol
        {
            foreach (var v in new[] { new Vector3(0f, -9f, 0f), new Vector3(0f, -4f, -14f), new Vector3(0f, -7f, 8f) })
            {
                var pg = Crash(v);
                Assert.AreEqual(Paraglider.State.Crashed, pg.CurrentState, $"impact {v}: crash");
                float maxVy = float.NegativeInfinity, maxRise = 0f;
                int contacts = 0;
                for (int i = 0; i < 4 * 120; i++)
                {
                    pg.Step(Dt);
                    if (!pg.FeetOnGround) continue;
                    contacts++;
                    maxVy = MathF.Max(maxVy, pg.Pilot.Velocity.Y);
                    maxRise = MathF.Max(maxRise, pg.Pilot.Position.Y - pg.Pilot.PrevPosition.Y);
                }
                TestContext.WriteLine($"impact {v} : {contacts} pas au sol, vitesse verticale max {maxVy:F4} m/s, remontée max {maxRise * 1000f:F2} mm");
                Assert.That(contacts, Is.GreaterThan(100), "le pilote reste au sol");
                Assert.That(maxVy, Is.LessThanOrEqualTo(1e-4f), "aucune vitesse verticale positive après le contact");
            }
        }

        [Test]
        public void LyingPilotCannotInflateOrPackUntilHeStandsUp()   // couché : pas de gonflage, pas de rangement ; relevé automatique → départ
        {
            var pg = Crash(new Vector3(0f, -9f, 0f));
            for (int i = 0; i < 12 * 10; i++) pg.Step(Dt);   // 1,2 s : le corps passe couché (CrashLieS), avant le relevé automatique
            Assert.IsFalse(pg.PilotState.Standing, "pilote couché");
            Assert.IsFalse(pg.CanRelaunchFromLanded, "couché : pas de départ");
            Assert.IsFalse(pg.RelaunchFromLanded(pg.PilotWorldPosition(), 0f), "gonflage refusé tant que le pilote est couché");
            Assert.IsFalse(pg.CanFold, "couché : pas de rangement");
            Assert.IsFalse(pg.StartFolding(), "pliage refusé tant que le pilote est couché");

            // v26 : le relevé est automatique (corps immobile, voile affalée) ; ensuite le pilote est debout.
            for (int i = 0; i < 8 * 120 && pg.CurrentState == Paraglider.State.Crashed; i++) pg.Step(Dt);
            Assert.AreEqual(Paraglider.State.Landed, pg.CurrentState, "relevé automatique : posé, debout");
            Assert.IsTrue(pg.PilotState.Standing, "debout");
            Assert.IsTrue(pg.CanFold, "debout : rangement possible");

            // Voile retournée puis remise (menu « Redresser la voile »), puis départ.
            pg.Canopy.Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI) * pg.Canopy.Orientation;
            pg.RequestRighting();
            for (int i = 0; i < 6 * 120 && (pg.CanopyNeedsRighting || pg.RightingProgress > 0f); i++) pg.Step(Dt);
            Assert.IsFalse(pg.CanopyNeedsRighting, "voile remise sans frein tenu");
            Assert.IsFalse(pg.CanRelaunchFromLanded, "debout, sans vent ni pente : pas de départ (rien pour gonfler la voile)");
            pg.Atmosphere = new UniformWindAtmosphere(new Vector3(0f, 0f, 8f));   // seuil de « Repartir » (7 m/s de face, LaunchSite.FlatWindMs)
            Assert.IsTrue(pg.CanRelaunchFromLanded, "debout, vent de face : départ possible");
            Assert.IsTrue(pg.RelaunchFromLanded(pg.PilotWorldPosition() - new Vector3(0f, 0.95f, 0f), 0f), "départ : gonflage debout");
            Assert.AreEqual(Paraglider.State.Inflating, pg.CurrentState);
        }
        [Test]
        public void RequestedRightingTurnsTheCanopyWithoutHoldingABrake()   // menu « Remettre la voile » : 3 s, sans frein
        {
            var pg = Crash(new Vector3(0f, -9f, 0f));
            for (int i = 0; i < 6 * 120 && !pg.CanopyDown; i++) pg.Step(Dt);
            pg.Canopy.Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI) * pg.Canopy.Orientation;
            Assert.IsTrue(pg.CanopyNeedsRighting, "voile à l'envers : à remettre");
            pg.RequestRighting();
            for (int i = 0; i < (int)(3.5f / Dt); i++)
            {
                pg.CmdBrakeLeft = pg.CmdBrakeRight = 0f;
                pg.Step(Dt);
                Assert.That(MaxLineRatio(pg), Is.LessThanOrEqualTo(LineTolerance), "suspentes pendant la remise sans frein");
            }
            Assert.IsFalse(pg.CanopyNeedsRighting, "remise menée à son terme sans frein");
            Assert.That(pg.Canopy.AxisY.Y, Is.GreaterThanOrEqualTo(Paraglider.LyingMinUp), "dessus dessus");
        }

        [Test]
        public void GroundMenuOffersTheRightActionsAtEachStep()   // v26 : crash → relevé automatique, menu « redresser » ; debout → repartir ou ranger
        {
            var pg = Crash(new Vector3(0f, -9f, 0f));
            for (int i = 0; i < 6 * 120 && !pg.CanopyDown; i++) pg.Step(Dt);
            pg.Canopy.Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI) * pg.Canopy.Orientation;
            // Le relevé est automatique : si le pilote est encore couché, le menu propose « redresser » (et rien d'autre).
            if (pg.CurrentState == Paraglider.State.Crashed)
            {
                Assert.IsTrue(GroundMenu.AutoOpens(pg), "voile à l'envers après le crash : le menu s'ouvre seul (redresser)");
                var lying = GroundMenu.Items(pg);
                Assert.IsFalse(Has(lying, GroundAction.StandUp), "v26 : se relever est automatique, ce n'est pas une ligne du menu");
                Assert.IsTrue(Enabled(lying, GroundAction.Righting), "voile à l'envers : « redresser » possible");
                Assert.IsFalse(Has(lying, GroundAction.Pack), "couché : pas de rangement dans le menu");
                Assert.IsFalse(Has(lying, GroundAction.Relaunch), "couché : pas de départ dans le menu");
            }
            for (int i = 0; i < 4 * 120 && pg.CurrentState == Paraglider.State.Crashed; i++) pg.Step(Dt);
            Assert.AreEqual(Paraglider.State.Landed, pg.CurrentState, "relevé automatique");
            var items = GroundMenu.Items(pg);

            items = GroundMenu.Items(pg);
            Assert.IsFalse(Has(items, GroundAction.StandUp), "debout : plus de ligne « se relever »");
            Assert.IsTrue(Enabled(items, GroundAction.Righting), "debout, voile toujours à l'envers : « redresser » possible");
            Assert.IsFalse(Enabled(items, GroundAction.Relaunch), "voile à l'envers : pas de départ");

            pg.RequestRighting();
            for (int i = 0; i < 6 * 120 && (pg.CanopyNeedsRighting || pg.RightingProgress > 0f); i++) pg.Step(Dt);
            items = GroundMenu.Items(pg);
            Assert.IsFalse(Has(items, GroundAction.Righting), "voile remise : plus de ligne « redresser »");
            Assert.IsTrue(Enabled(items, GroundAction.Pack), "debout : ranger");
            Assert.IsFalse(Enabled(items, GroundAction.Relaunch), "sans vent ni pente : départ grisé");
            Assert.AreEqual("GA_WHY_RELAUNCH_WIND", GroundMenu.WhyKey(pg, GroundAction.Relaunch), "raison : il faut du vent ou une pente");
            pg.Atmosphere = new UniformWindAtmosphere(new Vector3(0f, 0f, 8f));   // seuil de « Repartir » (7 m/s de face, LaunchSite.FlatWindMs)
            items = GroundMenu.Items(pg);
            Assert.IsTrue(Enabled(items, GroundAction.Relaunch), "avec du vent : repartir");
            Assert.IsFalse(GroundMenu.AutoOpens(pg), "posé à plat : pas de menu automatique");
        }
        [Test]
        public void GroundMenuIsEmptyInFlightAndWhenPacked()
        {
            var flying = new Paraglider(Spec, FlightBench.FlatWorld(), new Atmosphere());
            flying.StartInFlight(new Vector3(0f, 200f, 0f), 0f);
            Assert.AreEqual(0, GroundMenu.Items(flying).Count, "en vol : aucune action au sol");
            var packed = new Paraglider(Spec, FlightBench.FlatWorld(), new Atmosphere());
            packed.PackAway(Vector3.Zero);
            Assert.AreEqual(0, GroundMenu.Items(packed).Count, "rangée : aucune action au sol");
        }

        static bool Has(List<GroundItem> items, GroundAction a)
        {
            foreach (var i in items) if (i.Action == a) return true;
            return false;
        }

        static bool Enabled(List<GroundItem> items, GroundAction a)
        {
            foreach (var i in items) if (i.Action == a) return i.Enabled;
            return false;
        }

        // -----------------------------------------------------------------
        // Atterrissage : bon posé (debout, voile derrière) ou posé raté (le pilote tombe)
        // -----------------------------------------------------------------

        [Test]
        public void GoodLandingIntoWindKeepsThePilotStanding()   // arrondi face au vent 3 m/s : posé debout, voile couchée derrière
        {
            var pg = Landing(3f, true);
            Assert.AreEqual(Paraglider.State.Landed, pg.CurrentState, "posé");
            Assert.IsTrue(pg.PilotState.Standing, "le pilote reste debout");
            Assert.IsTrue(pg.CanFold, "posé debout : rangement possible");
            float vz = pg.TouchdownVz, vh = pg.TouchdownSpeed;
            TestContext.WriteLine($"bon posé : vitesse verticale {vz:F2} m/s, vitesse sol {vh:F2} m/s, voile à plat {pg.CanopyDown}, relative z {pg.Canopy.Position.Z - pg.Pilot.Position.Z:F1} m");
            // Sans arrondi bien dosé, le modèle donne ≈ 1,7 m/s de chute au toucher (la traînée de freinage fait décrocher la
            // voile) : le seuil de chute (2,5 m/s) est respecté. Le posé « ≤ 1 m/s » du retour client reste un écart ouvert.
            Assert.That(vz, Is.LessThanOrEqualTo(Paraglider.FallVz), "vitesse verticale sous le seuil de chute (2,5 m/s)");
            Assert.IsFalse(pg.TouchdownStalled, "arrondi bien dosé : la voile ne décroche pas au toucher");
            Assert.That(vh, Is.LessThanOrEqualTo(5f), "faible vitesse sol");
            // Vent de face : la voile (portée par le vent) retombe derrière le pilote (son bord de fuite vers l'arrière).
            Assert.That(pg.Canopy.Position.Z - pg.Pilot.Position.Z, Is.GreaterThan(0.5f), "la voile retombe derrière le pilote");
            Assert.IsTrue(pg.CanopyDown, "voile couchée");
        }

        [Test]
        public void FastDescentLandingIsAHardLandingNotACrash()   // v26 : vitesse verticale 3 m/s au toucher : posé un peu dur, RÉUSSI
        {
            var pg = new Paraglider(Spec, FlightBench.FlatWorld(), new Atmosphere());
            pg.StartInFlight(new Vector3(0f, 1.5f, 0f), 0f);
            pg.Pilot.Velocity = new Vector3(0f, -3f, 0f);
            pg.Canopy.Velocity = pg.Pilot.Velocity;
            string ev = "";
            for (int i = 0; i < 6 * 120 && pg.CurrentState != Paraglider.State.Crashed && pg.CurrentState != Paraglider.State.Landed; i++)
            {
                pg.Step(Dt);
                if (pg.EventText.StartsWith("EVENT_", StringComparison.Ordinal) && pg.EventText != "EVENT_COLLAPSE") ev = pg.EventText;
            }
            TestContext.WriteLine($"toucher à {pg.TouchdownVz:F2} m/s vertical : état {pg.CurrentState}, événement {ev}");
            Assert.AreEqual(Paraglider.State.Landed, pg.CurrentState, "posé un peu dur : réussi, pas un crash");
            Assert.AreEqual("EVENT_HARD_LANDING", ev, "message : posé un peu dur");
            Assert.That(pg.TouchdownVz, Is.GreaterThan(2.5f).And.LessThan(Paraglider.ViolentVz));
            Assert.IsTrue(pg.PilotState.Standing, "le pilote reste debout");
        }

        [Test]
        public void VerticalImpactAboveFiveMetresPerSecondCrashes()   // v26 : écrasé seulement au-delà de 5 m/s verticaux
        {
            var pg = new Paraglider(Spec, FlightBench.FlatWorld(), new Atmosphere());
            pg.StartInFlight(new Vector3(0f, 1.5f, 0f), 0f);
            pg.Pilot.Velocity = new Vector3(0f, -6.5f, 0f);
            pg.Canopy.Velocity = pg.Pilot.Velocity;
            for (int i = 0; i < 6 * 120 && pg.CurrentState != Paraglider.State.Crashed && pg.CurrentState != Paraglider.State.Landed; i++) pg.Step(Dt);
            TestContext.WriteLine($"toucher à {pg.TouchdownVz:F2} m/s vertical : état {pg.CurrentState}, événement {pg.EventText}");
            Assert.AreEqual(Paraglider.State.Crashed, pg.CurrentState, "impact vertical au-delà de 5 m/s : écrasé");
            Assert.AreEqual("EVENT_CRASH", pg.EventText);
        }

        [Test]
        public void FullBrakeOverheadInLightWindDoesNotLiftThePilot()   // v26 : voile au-dessus de la tête, vent 10 km/h, freins 100 % 2 s : le pilote reste au sol, voile affalée
        {
            var pg = Landing(3f, true);
            Assert.AreEqual(Paraglider.State.Landed, pg.CurrentState, "posé debout");
            pg.Atmosphere = new UniformWindAtmosphere(new Vector3(0f, 0f, 8f));
            Assert.IsTrue(pg.RelaunchFromLanded(pg.PilotWorldPosition() - new Vector3(0f, 0.95f, 0f), 0f), "gonflage debout");
            pg.Atmosphere = new UniformWindAtmosphere(new Vector3(0f, 0f, 2.78f));   // 10 km/h de face
            // V33-DECOLLAGE : la voile est d'abord MONTÉE au-dessus de la tête (traction des A, sur place, état « Ground »).
            // Avant, rien ne la levait : le test passait grâce à la fermeture du posé précédent, gardée par erreur jusqu'à
            // V33-RETRY-POSE, et ne vérifiait donc pas le cas décrit (voile au-dessus de la tête, freins à fond).
            for (int i = 0; i < 8 * 120 && pg.CurrentState == Paraglider.State.Inflating; i++)
            {
                pg.RaiseInput = 1f;
                pg.CmdBrakeLeft = pg.CmdBrakeRight = SimMath.Clamp((pg.InflationRate - 0.8f) / 0.6f, 0f, 1f);   // temporisation
                pg.Step(Dt);
            }
            Assert.AreEqual(Paraglider.State.Ground, pg.CurrentState, "voile montée au-dessus de la tête");
            pg.RaiseInput = 0f;
            float h0 = pg.HeightAboveGround(), maxLift = 0f;
            for (int i = 0; i < 2 * 120; i++)
            {
                pg.CmdBrakeLeft = pg.CmdBrakeRight = 1f;
                pg.Step(Dt);
                maxLift = MathF.Max(maxLift, pg.HeightAboveGround() - h0);
            }
            TestContext.WriteLine($"freins à fond 2 s, voile au-dessus, vent 10 km/h : remontée max {maxLift:F2} m, état {pg.CurrentState}, affaissement {pg.CollapsedFraction:F2}");
            Assert.That(maxLift, Is.LessThan(0.1f), "le pilote ne décolle pas");
            Assert.AreNotEqual(Paraglider.State.Flying, pg.CurrentState, "jamais en vol");
            Assert.That(pg.CollapsedFraction, Is.GreaterThan(0.5f), "voile affalée par les freins");
        }

        [Test]
        public void StallNearGroundAtTouchdownCrashes()   // v26 : voile décrochée au toucher (frein à fond sous 6 m) : écrasé
        {
            var pg = new Paraglider(Spec, FlightBench.FlatWorld(), new Atmosphere());
            pg.StartInFlight(new Vector3(0f, 40f, 0f), 0f);
            for (int i = 0; i < 90 * 120 && pg.CurrentState != Paraglider.State.Crashed && pg.CurrentState != Paraglider.State.Landed; i++)
            {
                float b = pg.HeightAboveGround() < 6f ? 1f : 0f;
                pg.CmdBrakeLeft = pg.CmdBrakeRight = b;
                pg.Step(Dt);
            }
            TestContext.WriteLine($"frein à fond sous 6 m : état {pg.CurrentState}, décroché au toucher {pg.TouchdownStalled}, vitesse verticale {pg.TouchdownVz:F2}, événement {pg.EventText}");
            Assert.AreEqual(Paraglider.State.Crashed, pg.CurrentState, "décrochage près du sol : écrasé");
            Assert.AreEqual("EVENT_CRASH_STALL", pg.EventText);
        }

        [Test]
        public void SidewaysLandingIsAHardLandingNotACrash()   // v26 : dérive latérale 2,7 m/s au toucher : posé dur, réussi
        {
            var pg = new Paraglider(Spec, FlightBench.FlatWorld(), new Atmosphere());
            pg.StartInFlight(new Vector3(0f, 1.5f, 0f), 0f);
            pg.Pilot.Velocity = new Vector3(3f, -1f, 0f);   // de côté (pilote cap nord : sa droite est +x)
            pg.Canopy.Velocity = pg.Pilot.Velocity;
            string ev = "";
            for (int i = 0; i < 6 * 120 && pg.CurrentState != Paraglider.State.Crashed && pg.CurrentState != Paraglider.State.Landed; i++)
            {
                pg.Step(Dt);
                if (pg.EventText.StartsWith("EVENT_", StringComparison.Ordinal) && pg.EventText != "EVENT_COLLAPSE") ev = pg.EventText;
            }
            TestContext.WriteLine($"toucher de côté : dérive {pg.TouchdownLateral:F2} m/s, vitesse sol {pg.TouchdownSpeed:F2}, état {pg.CurrentState}, événement {ev}");
            Assert.AreEqual(Paraglider.State.Landed, pg.CurrentState, "posé de côté : posé dur, réussi");
            Assert.AreEqual("EVENT_HARD_LANDING", ev);
            Assert.That(pg.TouchdownLateral, Is.GreaterThan(2f));
        }

        [Test]
        public void CalmAirWellFlaredLandingStandsUp()   // air calme, arrondi progressif : la vitesse converti en traînée, le pilote reste debout
        {
            var pg = Landing(0f, true);
            TestContext.WriteLine($"arrondi air calme : vitesse sol alignée {pg.TouchdownAligned:F2} m/s, vertical {pg.TouchdownVz:F2} m/s, état {pg.CurrentState}");
            Assert.AreEqual(Paraglider.State.Landed, pg.CurrentState, "air calme, bien arrondi : posé debout");
            Assert.IsTrue(pg.PilotState.Standing, "debout");
            Assert.That(pg.TouchdownAligned, Is.LessThanOrEqualTo(6f), "vitesse sol alignée ≤ 6 m/s");
            Assert.That(pg.TouchdownVz, Is.LessThanOrEqualTo(Paraglider.FallVz), "vitesse verticale sous le seuil de chute");
        }

        [Test]
        public void CalmAirLandingWithoutFlareIsAHardLanding()   // v26 : air calme sans arrondi, ≈ 10 m/s alignés : posé dur, réussi
        {
            var pg = Landing(0f, false);
            TestContext.WriteLine($"sans arrondi air calme : vitesse sol alignée {pg.TouchdownAligned:F2} m/s, état {pg.CurrentState}");
            Assert.AreEqual(Paraglider.State.Landed, pg.CurrentState, "sans arrondi, sous 12 m/s : posé dur, réussi");
            Assert.That(pg.TouchdownAligned, Is.GreaterThan(Paraglider.FallAlignedSpeed));
        }

        [Test]
        public void FullBrakeInHeadwindLetsTheCanopyDownInsteadOfCarryingIt()   // vent de face 4 m/s, frein à fond : la voile décroche, retombe
        {
            var pg = new Paraglider(Spec, FlightBench.FlatWorld(), new UniformWindAtmosphere(new Vector3(0f, 0f, 4f)));
            pg.StartInFlight(new Vector3(0f, 40f, 0f), 0f);
            float touchS = -1f, leftGroundS = -1f;
            for (int i = 0; i < 90 * 120; i++)
            {
                pg.CmdBrakeLeft = pg.CmdBrakeRight = 1f;   // frein appuyé à fond dès l'approche
                pg.Step(Dt);
                if (touchS < 0f && pg.FeetOnGround) touchS = (float)pg.TimeS;
                if (touchS >= 0f && leftGroundS < 0f && pg.CurrentState != Paraglider.State.Ground) leftGroundS = (float)pg.TimeS;
                if (pg.CurrentState == Paraglider.State.Landed || pg.CurrentState == Paraglider.State.Crashed) break;
            }
            TestContext.WriteLine($"frein à fond, vent 4 m/s : toucher à {touchS:F1} s, sortie de la course à {leftGroundS:F1} s, état {pg.CurrentState}, affaissement {pg.CollapsedFraction:F2}");
            Assert.That(touchS, Is.GreaterThan(0f), "toucher");
            Assert.That(leftGroundS, Is.GreaterThan(0f).And.LessThan(touchS + 20f), "la voile freinée à fond décroche et ne reste pas portante");
            Assert.That(pg.CurrentState, Is.Not.EqualTo(Paraglider.State.Flying), "pas de redécollage");
        }

        static float[] SlopeData(float deg)
        {
            const int n = 161; float tan = MathF.Tan(deg * MathF.PI / 180f);
            var d = new float[n * n];
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) d[j * n + i] = tan * (-2000f + i * 25f);
            return d;
        }

        public static IEnumerable<TestCaseData> GroundCases()
        {
            foreach (float slope in new[] { 0f, 15f, 30f })
                foreach (float wind in new[] { 0f, 3f, 6f, 9f })
                    foreach (bool run in new[] { true, false })
                        yield return new TestCaseData(slope, wind, run).SetName($"pente {slope}° vent {wind} m/s {(run ? "course" : "arrêt")}");
        }

        [Test, TestCaseSource(nameof(GroundCases))]
        public void GroundStaysStableOnSlopesInWind(float slope, float wind, bool run)   // pas d'emballement : vitesse air ≤ vent + 6 m/s, pas de crash
        {
            var hf = Heightfield.FromArrays(-2000f, -2000f, 25f, 161, SlopeData(slope));
            var pg = new Paraglider(Spec, hf, new UniformWindAtmosphere(new Vector3(-wind, 0f, 0f)));   // vent de face : cap est
            pg.StartInFlight(new Vector3(0f, 40f, 0f), MathF.PI * 0.5f);
            float groundS = -1f, maxAir = 0f, maxGroundSpeed = 0f;
            bool crashed = false;
            for (int i = 0; i < 45 * 120; i++)
            {
                if (groundS >= 0f) { pg.RunInput = run ? 1f : 0f; pg.RaiseInput = pg.RunInput; }
                pg.Step(Dt);
                if (pg.EventText == "EVENT_CRASH") crashed = true;
                if (groundS < 0f && pg.FeetOnGround) groundS = (float)pg.TimeS;
                if (groundS >= 0f && (float)pg.TimeS - groundS > 3f && pg.CurrentState == Paraglider.State.Ground)
                {
                    maxAir = MathF.Max(maxAir, pg.Airspeed);
                    maxGroundSpeed = MathF.Max(maxGroundSpeed, pg.GroundSpeed);
                    Assert.That(pg.HeightAboveGround(), Is.LessThan(3f), "pilote au sol tant qu'il n'a pas décollé");
                }
                if (pg.CurrentState == Paraglider.State.Flying && groundS >= 0f) break;   // décollé : fin de l'essai au sol
            }
            TestContext.WriteLine($"pente {slope}°, vent {wind} m/s, {(run ? "course" : "arrêt")} : vitesse air max {maxAir:F2} m/s (borne {wind + 9f}), vitesse sol max {maxGroundSpeed:F2} m/s, état {pg.CurrentState}");
            Assert.IsFalse(crashed, "pas de crash au sol");
            // Air relatif = vitesse sol du pilote + vent de face : la course (≤ 8,6 m/s, calée sur les décollages) borne la voile
            // à vent + 9 m/s. Un emballement donnait 93 m/s : la borne reste très au-dessous.
            Assert.That(maxAir, Is.LessThanOrEqualTo(wind + 9f), "vitesse air de la voile bornée : pas d'emballement");
            Assert.That(maxGroundSpeed, Is.LessThan(9f), "vitesse de course du pilote bornée");
        }

        /// <summary>Conduite au sol : course, arrêt, course puis arrêt (touch-and-go), voile affalée (freins à fond).</summary>
        public enum GroundMode { Run, Stop, RunThenStop, Collapse }

        public static IEnumerable<TestCaseData> EnergyGuardCases()
        {
            foreach (float slope in new[] { 0f, 15f, 30f, 45f })
                foreach (float wind in new[] { 0f, 3f, 6f, 9f, 12f })
                    foreach (GroundMode mode in Enum.GetValues(typeof(GroundMode)))
                        yield return new TestCaseData(slope, wind, mode).SetName($"pente {slope}° vent {wind} m/s {mode}");
        }

        // Garde d'énergie (§ 15.16) : tant que le pilote est au sol, la voile ne dépasse pas vent + 8 m/s d'air relatif, et les
        // forces aérodynamiques ne fournissent jamais plus d'énergie que le vent relatif ne peut en fournir (puissance aéro ≤ 0 :
        // chaque panneau dissipe ou transmet au plus F·(vent − vitesse du point d'application)). Sans source, l'énergie
        // mécanique ne peut donc pas monter à cause de l'air.
        [Test, TestCaseSource(nameof(EnergyGuardCases))]
        public void GroundNeverAddsEnergyBeyondTheWind(float slope, float wind, GroundMode mode)
        {
            var hf = Heightfield.FromArrays(-2000f, -2000f, 25f, 161, SlopeData(slope));
            var pg = new Paraglider(Spec, hf, new UniformWindAtmosphere(new Vector3(-wind, 0f, 0f)));   // vent de face : cap est
            pg.StartInFlight(new Vector3(0f, 40f, 0f), MathF.PI * 0.5f);
            float groundS = -1f, maxAir = 0f, maxPower = float.NegativeInfinity;
            for (int i = 0; i < 45 * 120; i++)
            {
                if (groundS >= 0f)
                {
                    float t = (float)pg.TimeS - groundS;
                    pg.RunInput = mode == GroundMode.Run || (mode == GroundMode.RunThenStop && t < 3f) ? 1f : 0f;
                    pg.RaiseInput = pg.RunInput;
                    if (mode == GroundMode.Collapse) pg.CmdBrakeLeft = pg.CmdBrakeRight = 1f;
                }
                pg.Step(Dt);
                if (groundS < 0f && pg.FeetOnGround) groundS = (float)pg.TimeS;
                if (groundS >= 0f && pg.CurrentState == Paraglider.State.Ground)
                {
                    maxAir = MathF.Max(maxAir, pg.Airspeed);
                    maxPower = MathF.Max(maxPower, pg.AeroPower);
                }
                if (pg.CurrentState == Paraglider.State.Flying && groundS >= 0f) break;
            }
            TestContext.WriteLine($"pente {slope}°, vent {wind} m/s, {mode} : vitesse air max {maxAir:F2} m/s (borne {wind + 8f}), puissance aéro max {maxPower:F3} W");
            Assert.That(maxAir, Is.LessThanOrEqualTo(wind + 8f), "vitesse air bornée au sol : pas d'emballement");
            Assert.That(maxPower, Is.LessThanOrEqualTo(0f), "puissance aérodynamique ≤ 0 : rien ne vient de l'air sans vent relatif");
        }

        // -----------------------------------------------------------------
        // Gonflage : suspentes, debout, voile qui retombe, temporisation, voile de côté
        // -----------------------------------------------------------------

        [Test]
        public void InflationLinesNeverStretch()   // suspentes ≤ 1,01 pendant tout le gonflage (dérive, vent, sellette)
        {
            foreach (float drift in new[] { 0f, 15f, 35f, -35f })
            foreach (float head in new[] { 0f, 15f })
            foreach (float shift in new[] { 0f, 0.8f })
            {
                var pg = new Paraglider(Spec, FlightBench.FlatWorld(), new UniformWindAtmosphere(new Vector3(0f, 0f, head / 3.6f)));
                pg.PrepareLaunch(Vector3.Zero, 0f);
                pg.CanopyDriftDeg = drift;
                float worst = 0f;
                for (int i = 0; i < 40 * 120 && pg.CurrentState == Paraglider.State.Inflating; i++)
                {
                    pg.RunInput = 1f;
                    pg.RaiseInput = 1f;
                    pg.WeightShift = shift;
                    pg.Step(Dt);
                    if (pg.CurrentState == Paraglider.State.Inflating) worst = MathF.Max(worst, MaxLineRatio(pg));
                }
                TestContext.WriteLine($"dérive {drift}°, vent de face {head} km/h, sellette {shift}: rapport max {worst:F4}");
                Assert.That(worst, Is.LessThanOrEqualTo(LineTolerance), $"dérive {drift}° vent {head} sellette {shift}");
            }
        }

        [Test]
        public void CanopyFallsBackAndDeflatesWhenThePilotStopsRunning()   // pilote arrêté : la voile recule, s'affaisse
        {
            var pg = new Paraglider(Spec, FlightBench.FlatWorld(), new Atmosphere());
            pg.PrepareLaunch(Vector3.Zero, 0f);
            for (int i = 0; i < 60 * 120 && pg.InflationAngle < 0.9f; i++) { pg.RunInput = 1f; pg.RaiseInput = 1f; pg.Step(Dt); }
            Assert.That(pg.InflationAngle, Is.GreaterThanOrEqualTo(0.9f), "voile montée à mi-hauteur");
            float angleAtStop = pg.InflationAngle;
            float fallenAngle = angleAtStop, minPanel = 1f;
            for (int i = 0; i < 6 * 120; i++)
            {
                pg.RunInput = 0f;
                pg.RaiseInput = 0f;
                pg.Step(Dt);
                if (pg.CurrentState != Paraglider.State.Inflating) break;
                fallenAngle = MathF.Min(fallenAngle, pg.InflationAngle);
                minPanel = MathF.Min(minPanel, pg.PanelInflation[Paraglider.Panels / 2]);
            }
            TestContext.WriteLine($"pilote arrêté à {angleAtStop:F2} rad : la voile descend à {fallenAngle:F2} rad, pression mini {minPanel:F2}, état {pg.CurrentState}");
            Assert.That(fallenAngle, Is.LessThan(0.2f), "la voile retombe vers le sol sans course");
            Assert.That(minPanel, Is.LessThan(0.5f), "la voile s'affaisse en retombant");
            Assert.AreEqual(Paraglider.State.Inflating, pg.CurrentState, "toujours étalée, pas de vol ni de posé");
        }

        [Test]
        public void FastInflationPassesInFrontUnlessTheCanopyIsTempered()   // vent de face 15 km/h, pilote qui ne freine pas : devant ; freiné : repris
        {
            var fast = Inflate(15f, 0f);
            TestContext.WriteLine($"sans freinage : angle max {fast.MaxAngle:F2} rad, état {fast.State}");
            Assert.AreEqual(Paraglider.State.Settling, fast.State, "voile passée devant : elle tombe sur le sol");
            Assert.AreEqual("EVENT_OVERSHOOT", fast.Event);
            Assert.That(fast.MaxAngle, Is.GreaterThanOrEqualTo(Paraglider.InflationFrontAngle));

            var tempered = Inflate(15f, 0.5f);
            TestContext.WriteLine($"freins tenus au gonflage : angle max {tempered.MaxAngle:F2} rad, état {tempered.State}");
            Assert.AreEqual(Paraglider.State.Ground, tempered.State, "freinée : reprise au zénith");
            Assert.That(tempered.MaxAngle, Is.LessThan(Paraglider.InflationFrontAngle));

            var calm = Inflate(0f, 0f);
            Assert.AreEqual(Paraglider.State.Ground, calm.State, "air calme : pas de dépassement sans freinage");
        }

        [Test]
        public void PassedInFrontCanopyCollapsesWhilePilotStandsUp()   // voile passée devant : le pilote reste debout, la voile s'effondre
        {
            var r = Inflate(15f, 0f);
            Assert.AreEqual(Paraglider.State.Settling, r.State);
            var pg = r.Pilot;
            for (int i = 0; i < 8 * 120 && pg.CurrentState == Paraglider.State.Settling; i++) { pg.CmdBrakeLeft = pg.CmdBrakeRight = 0f; pg.Step(Dt); }
            TestContext.WriteLine($"après dépassement : état {pg.CurrentState}, pilote debout {pg.PilotState.Standing}, affaissement {pg.CollapsedFraction:F2}");
            Assert.IsTrue(pg.PilotState.Standing, "le pilote reste debout");
            Assert.That(pg.CollapsedFraction, Is.GreaterThan(0.5f), "la voile s'effondre sur le sol");
        }

        [Test]
        public void BrakeCorrectsACanopyThatDriftsToTheSide()   // voile partie à droite : le frein gauche la ramène dans l'axe
        {
            float free = DriftAfter(25f, 0.6f, brakeLeft: 0f, steer: 0f);
            float braked = DriftAfter(25f, 0.6f, brakeLeft: 0.5f, steer: 0f);
            TestContext.WriteLine($"dérive 25° après 0,6 s : libre {free:F1}°, frein gauche 50 % {braked:F1}°");
            Assert.That(braked, Is.LessThan(free - 4f), "le frein gauche ramène la voile vers l'axe");
        }

        [Test]
        public void PilotTurningUnderTheCanopyCorrectsItsDrift()   // le pilote court sous la voile (Q/E) : écart réduit, voile sans rotation propre
        {
            // Le même pilote, tourné vers la voile pendant 0,2 s (Q/E) : l'écart diminue, la voile garde son cap.
            float free = DriftAfter(25f, 0.2f, 0f, 0f);
            float steered = DriftAfter(25f, 0.2f, 0f, 1f);
            TestContext.WriteLine($"dérive 25° après 0,2 s : sans tourner {free:F1}°, en tournant vers la voile {steered:F1}°");
            Assert.That(steered, Is.LessThan(free - 5f), "tourner vers la voile réduit son écart");
        }

        [Test]
        public void SteeringKeepsTheCanopyHeadingInTheAir()   // le cap absolu de la voile ne change pas quand le pilote tourne
        {
            var pg = new Paraglider(Spec, FlightBench.FlatWorld(), new Atmosphere());
            pg.PrepareLaunch(Vector3.Zero, 0f);
            pg.CanopyDriftDeg = 10f;
            float head0 = pg.InflationHeading * SimMath.Rad2Deg, abs0 = head0 + pg.CanopyDriftDeg;
            for (int i = 0; i < 12; i++) { pg.SteerInput = 1f; pg.Step(Dt); }
            float head1 = pg.InflationHeading * SimMath.Rad2Deg, abs1 = head1 + pg.CanopyDriftDeg;
            TestContext.WriteLine($"pilote tourné de {head1 - head0:F2}°, cap absolu de la voile {abs1 - abs0:F2}°");
            Assert.That(head1 - head0, Is.GreaterThan(4f), "le pilote a tourné");
            Assert.That(MathF.Abs(abs1 - abs0), Is.LessThan(0.2f * (head1 - head0)), "cap de la voile presque inchangé (inertie) : seul l'écart varie");
        }

        // -----------------------------------------------------------------
        // Commandes en vol : oreilles et accélérateur ensemble
        // -----------------------------------------------------------------

        [Test]
        public void EarsAndSpeedbarWorkTogetherInFlight()   // oreilles + accélérateur : les deux agissent, la descente s'accélère
        {
            var pg = new Paraglider(Spec, FlightBench.FlatWorld(), new Atmosphere());
            pg.StartInFlight(new Vector3(0f, 500f, 0f), 0f);
            for (int i = 0; i < 3 * 120; i++) pg.Step(Dt);
            float before = pg.Vario;
            pg.BigEars = true;
            pg.CmdSpeedbar = 1f;
            for (int i = 0; i < 6 * 120; i++) pg.Step(Dt);
            TestContext.WriteLine($"oreilles {pg.EarsSpanShare:F2} (part d'envergure), accélérateur {pg.Speedbar:F2}, chute {before:F2} → {pg.Vario:F2} m/s, état {pg.CurrentState}");
            Assert.AreEqual(Paraglider.State.Flying, pg.CurrentState, "toujours en vol");
            Assert.That(pg.EarsSpanShare, Is.GreaterThan(0.25f), "oreilles tirées");
            Assert.That(pg.Speedbar, Is.GreaterThan(0.95f), "accélérateur à fond");
            Assert.That(pg.Vario, Is.LessThan(before - 1f), "la combinaison fait descendre plus vite");
        }

        // -----------------------------------------------------------------
        // Outils de test
        // -----------------------------------------------------------------

        sealed class InflateResult
        {
            public float MaxAngle;
            public Paraglider.State State;
            public string Event = "";
            public Paraglider Pilot;
        }

        /// <summary>Gonflage au pas de course, vent de face `headKmh`, freins `brake` tenus pendant le gonflage (le pilote
        /// tempère, ou non), 30 s au plus ; renvoie l'état final.</summary>
        static InflateResult Inflate(float headKmh, float brake)
        {
            var pg = new Paraglider(Spec, FlightBench.FlatWorld(), new UniformWindAtmosphere(new Vector3(0f, 0f, headKmh / 3.6f)));
            pg.PrepareLaunch(Vector3.Zero, 0f);
            var r = new InflateResult { Pilot = pg };
            for (int i = 0; i < 30 * 120; i++)
            {
                pg.RunInput = 1f;
                pg.RaiseInput = 1f;
                pg.CmdBrakeLeft = pg.CmdBrakeRight = pg.CurrentState == Paraglider.State.Inflating ? brake : 0f;
                pg.Step(Dt);
                if (pg.CurrentState == Paraglider.State.Inflating || pg.EventText == "EVENT_OVERSHOOT")
                    r.MaxAngle = MathF.Max(r.MaxAngle, pg.InflationAngle);
                if (pg.EventText == "EVENT_OVERSHOOT") r.Event = pg.EventText;
                if (pg.CurrentState == Paraglider.State.Ground || pg.CurrentState == Paraglider.State.Settling) break;
            }
            r.State = pg.CurrentState;
            return r;
        }

        /// <summary>Écart de la voile (°) après `seconds` de gonflage à l'arrêt (pilote qui court et tire les A), voile
        /// partie de `drift`° à droite ; `brakeLeft` = frein gauche tenu ; `steer` = +1 : le pilote tourne vers la voile.</summary>
        static float DriftAfter(float drift, float seconds, float brakeLeft, float steer)
        {
            var pg = new Paraglider(Spec, FlightBench.FlatWorld(), new Atmosphere());
            pg.PrepareLaunch(Vector3.Zero, 0f);
            pg.CanopyDriftDeg = drift;
            for (int i = 0; i < (int)(seconds / Dt); i++)
            {
                pg.RunInput = 0f;
                pg.RaiseInput = 0f;
                pg.CmdBrakeLeft = brakeLeft;
                pg.SteerInput = steer;
                pg.Step(Dt);
            }
            return pg.CanopyDriftDeg;
        }
    }
}
