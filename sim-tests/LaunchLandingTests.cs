using System;
using System.Numerics;
using NUnit.Framework;

// Retours client v14 (posé, crash, relevé, décollage) : posé debout dans les limites → redécollage possible ; posé raté →
// chute du pilote, avec sa raison ; crash → relevé → voile remise → départ ; décollage par bon vent sans fermeture
// asymétrique ni message de fermeture ; décollage sans temporisation → frontale expliquée ; décollage raté → conseil, et
// le décollage reste possible.
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class LaunchLandingTests
    {
        const float Dt = 1f / 120f;
        static WingSpec Spec => WingSpec.BiosS();

        /// <summary>Vent de face (m/s, au-dessus du terrain plat) avec rafales : sa composante de face varie d'un bout
        /// d'aile à l'autre et dans le temps (turbulence), donc l'incidence de la voile n'est pas la même partout.</summary>
        sealed class GustyAir : Atmosphere
        {
            readonly Vector3 _base;
            readonly float _amp;
            public GustyAir(Vector3 baseWind, float amplitude) { _base = baseWind; _amp = amplitude; }
            public override Vector3 WindAt(Vector3 worldPos, float timeS)
                => _base + new Vector3(0f, 0f, _amp * MathF.Sin(0.9f * worldPos.X + 0.7f * timeS));
        }

        // -----------------------------------------------------------------
        // Posé : debout dans les limites (approche détectée), puis redécollage ; posé raté : le pilote tombe
        // -----------------------------------------------------------------

        [Test]
        public void GoodLandingLeavesThePilotStandingAndCanTakeOffAgain()   // posé dans les limites : debout, message, départ possible
        {
            var pg = new Paraglider(Spec, FlightBench.FlatWorld(), new UniformWindAtmosphere(new Vector3(0f, 0f, 3f)));
            pg.StartInFlight(new Vector3(0f, 40f, 0f), 0f);
            bool approachStood = false, landedMessage = false;
            for (int i = 0; i < 90 * 120; i++)
            {
                float b = SimMath.Clamp((3f - pg.HeightAboveGround()) / 2.6f, 0f, 1f);
                pg.CmdBrakeLeft = b;
                pg.CmdBrakeRight = b;
                pg.Step(Dt);
                if (pg.CurrentState == Paraglider.State.Flying && pg.HeightAboveGround() < 2.5f && pg.ApproachDetected && pg.PilotState.Standing)
                    approachStood = true;
                if (pg.EventText == "EVENT_LANDED") landedMessage = true;
                if (pg.CurrentState == Paraglider.State.Landed || pg.CurrentState == Paraglider.State.Crashed) break;
            }
            TestContext.WriteLine($"posé : état {pg.CurrentState}, approche détectée et debout {approachStood}, vertical {pg.TouchdownVz:F2} m/s, sol {pg.TouchdownSpeed:F2} m/s");
            Assert.AreEqual(Paraglider.State.Landed, pg.CurrentState, "posé dans les limites : pas de crash");
            Assert.IsTrue(approachStood, "approche finale détectée sous 3 m, pilote debout (jambes sorties)");
            Assert.IsTrue(landedMessage, "message : atterrissage réussi");
            Assert.IsTrue(pg.PilotState.Standing, "posé : le pilote reste debout");
            Assert.IsTrue(pg.CanFold, "posé debout : rangement possible");
            pg.Atmosphere = new UniformWindAtmosphere(new Vector3(0f, 0f, 8f));   // seuil de « Repartir » (7 m/s de face, LaunchSite.FlatWindMs)
            Assert.IsTrue(pg.CanRelaunchFromLanded, "posé debout, vent de face : redécollage possible");
            Assert.IsTrue(pg.RelaunchFromLanded(pg.PilotWorldPosition() - new Vector3(0f, 0.95f, 0f), 0f), "redécollage : gonflage");
            Assert.AreEqual(Paraglider.State.Inflating, pg.CurrentState);
        }

        [Test]
        public void TooFastLandingWithoutApproachIsACrashAndThePilotFalls()   // air calme, pas d'arrondi : crash « trop vite », le pilote tombe
        {
            var pg = new Paraglider(Spec, FlightBench.FlatWorld(), new Atmosphere());
            pg.StartInFlight(new Vector3(0f, 40f, 0f), 0f);
            string ev = "";
            for (int i = 0; i < 90 * 120 && pg.CurrentState != Paraglider.State.Crashed; i++)
            {
                pg.Step(Dt);
                if (pg.EventText.StartsWith("EVENT_FALL", StringComparison.Ordinal)) ev = pg.EventText;
            }
            TestContext.WriteLine($"sans arrondi : événement {ev}, vitesse sol alignée {pg.TouchdownAligned:F1} m/s");
            Assert.AreEqual(Paraglider.State.Crashed, pg.CurrentState, "pas d'approche : crash");
            Assert.AreEqual("EVENT_FALL_FAST", ev, "raison affichée : touché trop vite");
            for (int i = 0; i < 3 * 120; i++) pg.Step(Dt);
            Assert.IsFalse(pg.PilotState.Standing, "chute : le pilote est couché, il ne reste pas debout");
            Assert.That(pg.LyingFraction, Is.GreaterThan(0.5f), "chute : pilote couché au sol");
        }

        // -----------------------------------------------------------------
        // Crash → relevé → voile remise → départ
        // -----------------------------------------------------------------

        /// <summary>Tourne la voile posée autour de ses mousquetons (les suspentes gardent leur longueur), comme une voile menée
        /// à la main ; `q` = rotation autour de l'axe vertical (en travers) ou de l'envergure (à l'envers).</summary>
        static void TurnAboutCarabiners(Paraglider pg, Quaternion q)
        {
            var c = pg.Pilot.ToWorld(new Vector3(0f, 0.42f, 0f));
            var local = Vector3.Transform(c - pg.Canopy.Position, Quaternion.Conjugate(pg.Canopy.Orientation));
            pg.Canopy.Orientation = Quaternion.Normalize(q * pg.Canopy.Orientation);
            pg.Canopy.Position = c - Vector3.Transform(local, pg.Canopy.Orientation);
        }

        [Test]
        public void AfterACrashThePilotStandsUpThenPutsTheWingBackAndCanTakeOff()   // étapes 1, 2, 3 dans cet ordre
        {
            var pg = new Paraglider(Spec, FlightBench.FlatWorld(), new Atmosphere());
            pg.StartInFlight(new Vector3(0f, 1.5f, 0f), 0f);
            pg.Pilot.Velocity = new Vector3(0f, -9f, 0f);
            pg.Canopy.Velocity = pg.Pilot.Velocity;
            for (int i = 0; i < 10 * 120 && pg.CurrentState != Paraglider.State.Crashed; i++) pg.Step(Dt);
            Assert.AreEqual(Paraglider.State.Crashed, pg.CurrentState, "crash");

            // Étape 1 : voile au sol, pilote immobile : se relever est possible tout de suite.
            for (int i = 0; i < 6 * 120 && !pg.CanStandUp; i++) pg.Step(Dt);
            Assert.IsTrue(pg.CanStandUp, "étape 1 : se relever possible dès l'arrêt");
            Assert.IsTrue(pg.StandUp(), "relevé lancé");
            for (int i = 0; i < 4 * 120 && pg.CurrentState == Paraglider.State.Crashed; i++) pg.Step(Dt);
            Assert.AreEqual(Paraglider.State.Landed, pg.CurrentState, "relevé fini : posé, debout");
            Assert.IsTrue(pg.PilotState.Standing, "debout");
            Assert.IsFalse(pg.CanRelaunchFromLanded, "sans vent ni pente : pas de départ");

            // Étape 2 : la voile, posée de travers face au vent, est à remettre (menu « Remettre la voile », sans frein tenu).
            pg.Atmosphere = new UniformWindAtmosphere(new Vector3(0f, 0f, 3f));
            TurnAboutCarabiners(pg, Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI * 0.5f));
            Assert.IsTrue(pg.CanopyNeedsRighting, "étape 2 : la voile est à remettre");
            Assert.IsFalse(pg.CanRelaunchFromLanded, "voile de travers : pas de départ");
            pg.RequestRighting();
            for (int i = 0; i < 6 * 120 && (pg.CanopyNeedsRighting || pg.RightingProgress > 0f); i++) pg.Step(Dt);
            Assert.IsFalse(pg.CanopyNeedsRighting, "étape 2 : voile remise");

            // Étape 3 : repartir (vent de face) ou ranger.
            pg.Atmosphere = new UniformWindAtmosphere(new Vector3(0f, 0f, 8f));   // seuil de « Repartir » (7 m/s de face, LaunchSite.FlatWindMs)
            Assert.IsTrue(pg.CanRelaunchFromLanded, "étape 3 : voile remise, vent de face : décollage possible");
            Assert.IsTrue(pg.RelaunchFromLanded(pg.PilotWorldPosition() - new Vector3(0f, 0.95f, 0f), 0f), "décollage : gonflage");
            Assert.AreEqual(Paraglider.State.Inflating, pg.CurrentState);
        }

        // -----------------------------------------------------------------
        // Décollage : bon vent sans fermeture asymétrique, frontale expliquée, décollage raté conseillé
        // -----------------------------------------------------------------

        /// <summary>Décollage (course, gonflage, premiers mètres) : tempère aux freins si la voile monte vite, comme le joueur.</summary>
        static void PilotLaunch(Paraglider pg, float run = 1f, float brake = 0.3f)
        {
            bool inflating = pg.CurrentState == Paraglider.State.Inflating;
            bool onGround = inflating || pg.CurrentState == Paraglider.State.Ground;
            pg.RunInput = onGround ? run : 0f;
            pg.RaiseInput = pg.RunInput;
            if (onGround)
            {
                // Temporisation : le joueur freine à mesure que la voile monte trop vite (au-delà de ~0,8 rad/s).
                float b = inflating ? SimMath.Clamp((pg.InflationRate - 0.8f) / 0.6f, 0f, 1f) : brake;
                pg.CmdBrakeLeft = pg.CmdBrakeRight = b;
            }
        }

        [Test]
        public void TakeoffInGoodWindLiftsOffWithoutACollapseMessage()   // 7 m/s de face, pas de rafale, course à fond : envol, rien ne ferme
        {
            var pg = new Paraglider(Spec, FlightBench.FlatWorld(), new UniformWindAtmosphere(new Vector3(0f, 0f, 7f)));
            pg.PrepareLaunch(Vector3.Zero, 0f);
            bool collapseMessage = false, flew = false;
            for (int i = 0; i < 40 * 120 && !flew; i++)
            {
                PilotLaunch(pg, brake: 0f);
                pg.Step(Dt);
                if (pg.EventText == "EVENT_COLLAPSE") collapseMessage = true;
                flew = pg.CurrentState == Paraglider.State.Flying;
            }
            Assert.IsTrue(flew, "décollage réussi par bon vent de face");
            Assert.IsFalse(collapseMessage, "aucun message de fermeture pendant le décollage");
        }

        [Test]
        public void TakeoffInGustsHasNoSpontaneousCollapseInTheFirstMetres()   // rafales ±1,5 m/s : pas de fermeture en vol pendant les premiers mètres
        {
            var pg = new Paraglider(Spec, FlightBench.FlatWorld(), new GustyAir(new Vector3(0f, 0f, 6f), 1.5f));
            pg.PrepareLaunch(Vector3.Zero, 0f);
            bool collapseMessage = false;
            float maxFlyingClosed = 0f;   // fermeture en vol, hors contact de la voile avec le sol (le contact ferme les caissons)
            for (int i = 0; i < 40 * 120; i++)
            {
                PilotLaunch(pg, brake: 0f);
                pg.Step(Dt);
                if (pg.EventText == "EVENT_COLLAPSE") collapseMessage = true;
                bool touching = false;
                for (int k = 0; k < Paraglider.Panels; k++) touching |= pg.PanelTouching[k];
                if (pg.CurrentState == Paraglider.State.Flying && pg.InTakeoff && !touching)
                    maxFlyingClosed = MathF.Max(maxFlyingClosed, pg.CollapsedFraction);
                if (pg.CurrentState == Paraglider.State.Flying && pg.HeightAboveGround() > Paraglider.TakeoffClimbM) break;
            }
            TestContext.WriteLine($"rafales : fermeture max en vol pendant les premiers mètres (hors contact) {maxFlyingClosed:P0}, message de fermeture {collapseMessage}");
            Assert.IsFalse(collapseMessage, "aucun message de fermeture pendant le décollage, même avec des rafales");
            Assert.That(maxFlyingClosed, Is.LessThan(0.15f), "pas de fermeture asymétrique due à l'incidence pendant les premiers mètres");
        }

        [Test]
        public void AcceleratingBeforeTheWingIsOverheadGivesAnExplainedFrontal()   // pas de temporisation : frontale, message « temporise »
        {
            var pg = new Paraglider(Spec, FlightBench.FlatWorld(), new UniformWindAtmosphere(new Vector3(0f, 0f, 15f / 3.6f)));
            pg.PrepareLaunch(Vector3.Zero, 0f);
            string ev = "";
            for (int i = 0; i < 30 * 120 && pg.CurrentState == Paraglider.State.Inflating; i++)
            {
                pg.RunInput = 1f;
                pg.RaiseInput = 1f;
                pg.CmdBrakeLeft = pg.CmdBrakeRight = 0f;
                pg.Step(Dt);
                if (pg.EventText == "EVENT_OVERSHOOT") ev = pg.EventText;
            }
            TestContext.WriteLine($"accéléré avant la voile au-dessus : état {pg.CurrentState}, message {ev}");
            Assert.AreEqual(Paraglider.State.Settling, pg.CurrentState, "voile passée devant : elle tombe");
            Assert.AreEqual("EVENT_OVERSHOOT", ev, "le message de décollage explique : temporise, laisse la voile monter");
        }

        [Test]
        public void ATooShortRunGivesAHintAndTheTakeoffCanStillBeRetried()   // course courte : conseil « cours plus longtemps », puis décollage
        {
            var pg = new Paraglider(Spec, FlightBench.FlatWorld(), new Atmosphere());   // air calme : la voile retombe après l'arrêt
            pg.PrepareLaunch(Vector3.Zero, 0f);
            string hint = "";
            // Première tentative : on court jusqu'à mi-hauteur, puis on s'arrête : la voile retombe.
            for (int i = 0; i < 20 * 120 && pg.InflationAngle < 0.6f; i++)
            {
                PilotLaunch(pg);
                pg.Step(Dt);
            }
            for (int i = 0; i < 8 * 120 && pg.InflationAngle > 0.05f; i++)
            {
                pg.RunInput = 0f;
                pg.RaiseInput = 0f;
                pg.Step(Dt);
                if (pg.EventText.StartsWith("LAUNCH_FAIL_", StringComparison.Ordinal)) hint = pg.EventText;
            }
            TestContext.WriteLine($"course courte : conseil {hint}, angle {pg.InflationAngle:F2} rad");
            Assert.AreEqual("LAUNCH_FAIL_RUN", hint, "décollage raté : le conseil dit de courir plus longtemps");
            Assert.AreEqual(Paraglider.State.Inflating, pg.CurrentState, "la voile est retombée, toujours étalée : on peut recommencer");

            // Deuxième tentative, avec du vent de face et une course complète : la voile remonte au-dessus de la tête
            // (le conseil ne bloque pas le gonflage).
            pg.Atmosphere = new UniformWindAtmosphere(new Vector3(0f, 0f, 7f));
            bool overhead = false;
            for (int i = 0; i < 15 * 120 && !overhead; i++)
            {
                PilotLaunch(pg, brake: 0f);
                pg.Step(Dt);
                overhead = pg.CurrentState == Paraglider.State.Ground || pg.CurrentState == Paraglider.State.Flying;
            }
            Assert.IsTrue(overhead, "le conseil ne rend pas le gonflage impossible : la voile remonte au-dessus de la tête");
        }
    
        // -----------------------------------------------------------------
        // Décollage fiable (sondage vent de face × terrain) et garde-fou contre les NaN
        // -----------------------------------------------------------------

        /// <summary>Terrain qui descend devant le pilote (il regarde −z) : la disposition réelle des décollages de la région
        /// (pentes de 17 à 25°, face au vent qui monte la pente).</summary>
        static Heightfield FacingSlope(float deg)
        {
            const int n = 241; const float sp = 25f, o = -3000f;
            float tan = MathF.Tan(deg * MathF.PI / 180f);
            var d = new float[n * n];
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) d[j * n + i] = tan * (o + j * sp);
            return Heightfield.FromArrays(o, o, sp, n, d);
        }

        /// <summary>Décollage joué à l'entrée standard (Haut = course et gonflage ; freins de temporisation quand la voile monte
        /// trop vite ; course à fond, sans frein, au sol). Renvoie le temps d'envol, ou -1.</summary>
        static float TakeoffTime(Heightfield hf, float headMs)
        {
            var pg = new Paraglider(Spec, hf, new UniformWindAtmosphere(new Vector3(0f, 0f, headMs)));
            pg.PrepareLaunch(Vector3.Zero, 0f);
            for (int i = 0; i < 15 * 120; i++)
            {
                bool inf = pg.CurrentState == Paraglider.State.Inflating;
                bool gr = inf || pg.CurrentState == Paraglider.State.Ground;
                pg.RunInput = gr ? 1f : 0f;
                pg.RaiseInput = pg.RunInput;
                if (gr) pg.CmdBrakeLeft = pg.CmdBrakeRight = inf ? SimMath.Clamp((pg.InflationRate - 0.8f) / 0.6f, 0f, 1f) : 0f;
                pg.Step(Dt);
                if (pg.CurrentState == Paraglider.State.Flying) return i * Dt;
            }
            return -1f;
        }

        [Test]
        public void TakeoffSucceedsOnFlatAndGentleSlopeInGoodWind()   // 7 et 9 m/s de face, plat et pente de 10° : envol en moins de 15 s
        {
            foreach (float slope in new[] { 0f, 10f })
                foreach (float head in new[] { 7f, 9f })
                {
                    var hf = slope == 0f ? FlightBench.FlatWorld() : FacingSlope(slope);
                    float t = TakeoffTime(hf, head);
                    TestContext.WriteLine($"pente {slope}°, vent de face {head} m/s : envol à {t:F1} s");
                    Assert.That(t, Is.GreaterThan(0f).And.LessThan(15f), $"pente {slope}°, vent {head} m/s : décollage");
                }
        }

        [Test]
        public void TakeoffMatrixOnRealSlopesFliesWithAnyWindUpToEight()   // pentes 15, 20, 25° × vent 0 à 8 m/s : envol en moins de 15 s
        {
            foreach (float slope in new[] { 15f, 20f, 25f })
                foreach (float head in new[] { 0f, 2f, 4f, 6f, 8f })
                {
                    float t = TakeoffTime(FacingSlope(slope), head);
                    TestContext.WriteLine($"pente {slope}°, vent {head} m/s : envol à {t:F1} s");
                    Assert.That(t, Is.GreaterThan(0f).And.LessThan(15f), $"pente {slope}°, vent {head} m/s : décollage");
                }
        }

        [Test]
        public void FlatTakeoffFliesFromAboutSixAndAQuarterToNine()   // plat : envol de 6,25 à 9 m/s (en dessous, LAUNCH_FLAT refuse le décollage)
        {
            foreach (float head in new[] { 6.25f, 6.5f, 7f, 8f, 9f })
            {
                float t = TakeoffTime(FlightBench.FlatWorld(), head);
                TestContext.WriteLine($"plat, vent {head} m/s : envol à {t:F1} s");
                Assert.That(t, Is.GreaterThan(0f).And.LessThan(15f), $"plat, vent {head} m/s : décollage");
            }
        }

        static bool AllFinite(Paraglider pg)
        {
            if (!float.IsFinite(pg.Canopy.Position.X + pg.Canopy.Position.Y + pg.Canopy.Position.Z)) return false;
            if (!float.IsFinite(pg.Pilot.Position.X + pg.Pilot.Position.Y + pg.Pilot.Position.Z)) return false;
            if (!float.IsFinite(pg.Canopy.Orientation.X + pg.Canopy.Orientation.Y + pg.Canopy.Orientation.Z + pg.Canopy.Orientation.W)) return false;
            if (!float.IsFinite(pg.Canopy.Velocity.X + pg.Canopy.Velocity.Y + pg.Canopy.Velocity.Z)) return false;
            for (int k = 0; k < Paraglider.Panels; k++)
                if (!float.IsFinite(pg.PanelForce[k].X + pg.PanelForce[k].Y + pg.PanelForce[k].Z)) return false;
            return true;
        }

        [Test]
        public void TurnedOverCanopyNeverProducesANaN()   // voile retournée (autour des mousquetons, ou hors pose) au sol : aucun NaN, jamais
        {
            foreach (bool aboutOrigin in new[] { false, true })
            {
                var pg = new Paraglider(Spec, FlightBench.FlatWorld(), new Atmosphere());
                pg.StartInFlight(new Vector3(0f, 1.5f, 0f), 0f);
                pg.Pilot.Velocity = new Vector3(0f, -9f, 0f);
                pg.Canopy.Velocity = pg.Pilot.Velocity;
                for (int i = 0; i < 10 * 120 && pg.CurrentState != Paraglider.State.Crashed; i++) pg.Step(Dt);
                for (int i = 0; i < 6 * 120 && !pg.CanStandUp; i++) pg.Step(Dt);
                var flip = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI);
                if (aboutOrigin)
                {
                    pg.Canopy.Orientation = Quaternion.Normalize(flip * pg.Canopy.Orientation);
                }
                else
                {
                    TurnAboutCarabiners(pg, flip);
                }
                int bad = 0;
                for (int i = 0; i < 6 * 120; i++)
                {
                    pg.Step(Dt);
                    if (!AllFinite(pg)) bad++;
                }
                TestContext.WriteLine($"retournée {(aboutOrigin ? "hors pose" : "autour des mousquetons")} : pas non finis {bad}, état {pg.CurrentState}");
                Assert.AreEqual(0, bad, "aucun NaN ni infini dans la simulation");
            }
        }
}
}
