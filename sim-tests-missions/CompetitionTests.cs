using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;

// Compétitions contre IA (jalon 6) : pilote virtuel (thermiques, transit, approche de posé), passage physique complète /
// polaire, course et précision sur la vraie région, classement, déterminisme, progression et licences.
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class CompetitionTests
    {
        const float Dt = 1f / 120f;
        const int roster5Count = 5;

        static float Ground(float x, float z) => 0f;

        static FlightWorld FlatFlight(Atmosphere air) => new FlightWorld
        {
            Air = air, Hf = FlightBench.FlatWorld(), Ground = Ground, Obstacles = NoObstacles.Instance,
        };

        static FlightWorld RegionFlight(ulong seed, string preset)
        {
            var region = TestData.Region;
            return new FlightWorld
            {
                Air = new Weather(region, WeatherPreset.ById(preset), (int)seed),
                Hf = region.Hf,
                Ground = region.GroundAt,
                Obstacles = NoObstacles.Instance,
            };
        }

        static AiSense Sense(float x, float y, float z, float heading, float vario, float agl, float tx, float tz, float tAlt, bool landing)
            => new AiSense { X = x, Y = y, Z = z, HeadingDeg = heading, Vario = vario, AglM = agl, TargetX = tx, TargetZ = tz, TargetAltM = tAlt, Landing = landing, CeilingM = float.MaxValue };

        // ------------------------------------------------------------------
        // Pilote virtuel
        // ------------------------------------------------------------------

        [Test]
        public void AiTurnsTowardTheNextGate()   // cible à l'est (+x), cap plein nord : virage à droite (cap croissant)
        {
            var ai = new AiPilot(AiLevel.Confirmed, 1);
            var c = ai.Decide(Sense(0f, 500f, 0f, 0f, 0f, 200f, 1000f, 0f, 0f, false), Dt);
            Assert.That(c.Shift, Is.GreaterThanOrEqualTo(0.5f), "la balise est à droite : sellette à droite (plafonnée à 0,5)");
            Assert.That(c.Turn, Is.EqualTo(0f), "en transit, pas de frein de virage");
            var c2 = ai.Decide(Sense(0f, 500f, 0f, 90f, 0f, 200f, 1000f, 0f, 0f, false), Dt);
            Assert.That(Math.Abs(c2.Shift), Is.LessThan(0.02f), "cap sur la balise : pas de virage");
        }

        [Test]
        public void AiCirclesWhileTheVarioClimbsAndLeavesWhenItWeakens()   // hystérésis : entrée à 0,6 m/s, sortie à 0
        {
            var ai = new AiPilot(AiLevel.Confirmed, 2);
            for (int i = 0; i < 6 * 120; i++) ai.Decide(Sense(0f, 800f, 0f, 0f, 1.5f, 300f, 0f, -3000f, 0f, false), Dt);
            Assert.IsTrue(ai.Circling, "vario fort : enroulement");
            Assert.That(Math.Abs(ai.Decide(Sense(0f, 800f, 0f, 0f, 1.5f, 300f, 0f, -3000f, 0f, false), Dt).Turn),
                        Is.EqualTo(AiLevels.Of(AiLevel.Confirmed).CircleBrake).Within(0.001f), "frein d'enroulement du niveau");
            for (int i = 0; i < 8 * 120; i++) ai.Decide(Sense(0f, 800f, 0f, 0f, -0.8f, 300f, 0f, -3000f, 0f, false), Dt);
            Assert.IsFalse(ai.Circling, "vario tombé : on quitte la thermique");
        }

        [Test]
        public void ExpertAiCirclesInWeakerLiftThanABeginner()   // seuil d'entrée : expert à 0,35 m/s, débutant à 0,9
        {
            var expert = new AiPilot(AiLevel.Expert, 3);
            var beginner = new AiPilot(AiLevel.Beginner, 3);
            for (int i = 0; i < 6 * 120; i++)
            {
                expert.Decide(Sense(0f, 800f, 0f, 0f, 0.6f, 300f, 0f, -3000f, 0f, false), Dt);
                beginner.Decide(Sense(0f, 800f, 0f, 0f, 0.6f, 300f, 0f, -3000f, 0f, false), Dt);
            }
            Assert.IsTrue(expert.Circling, "l'expert s'enroule à 0,6 m/s");
            Assert.IsFalse(beginner.Circling, "le débutant ne s'enroule pas à 0,6 m/s");
        }

        [Test]
        public void ApproachBrakesToTheGlideRatioAndFlaresAtThreeMetres()   // finesse résolue sur la polaire ; arrondi à 1,5 m
        {
            var ai = new AiPilot(AiLevel.Expert, 4);
            var mid = ai.Decide(Sense(0f, 120f, 0f, 180f, -1f, 110f, 0f, 800f, 0f, true), Dt);   // finesse 6,7 : entre le freinage nul (8,8) et le maximum (5,4)   // cap vers la cible (+z)
            Assert.That(mid.Flare, Is.GreaterThan(0.05f).And.LessThanOrEqualTo(AiPilot.MaxLandingFlare), "freinage résolu sur la finesse");
            Assert.That(mid.Turn, Is.EqualTo(0f), "pas de spirale quand la finesse suffit");
            var low = ai.Decide(Sense(0f, 1.5f, 0f, 0f, -1f, 1.5f, 0f, 0f, 0f, true), Dt);
            Assert.That(low.Flare, Is.InRange(0.5f, 1f), "1,5 m du sol : arrondi (loi de freins du posé)");
            Assert.That(low.Shift, Is.EqualTo(0f), "pas de sellette dans l'arrondi");
        }

        [Test]
        public void FlareForRatioIsMonotoneOnThePolar()
        {
            Assert.AreEqual(0f, AiPilot.FlareForRatio(100f), "finesse trop grande : pas de frein");
            Assert.AreEqual(AiPilot.MaxLandingFlare, AiPilot.FlareForRatio(0.1f), 1e-4f, "finesse trop faible : frein maximal");
            float a = AiPilot.FlareForRatio(7f), b = AiPilot.FlareForRatio(6f);
            Assert.That(b, Is.GreaterThan(a), "plus de finesse demandée = moins de frein");
        }

        [Test]
        public void CeilingStopsCirclingAboveTheTargetAltitude()   // même vario fort : au plafond, on ne s'enroule pas
        {
            var ai = new AiPilot(AiLevel.Expert, 2);
            var s = Sense(0f, 900f, 0f, 0f, 2f, 300f, 0f, -3000f, 0f, false);
            s.CeilingM = 800f;
            for (int i = 0; i < 4 * 120; i++) ai.Decide(s, Dt);
            Assert.IsFalse(ai.Circling, "au-dessus du plafond : pas d'enroulement");
        }

        // ------------------------------------------------------------------
        // Physique complète et polaire
        // ------------------------------------------------------------------

        [Test]
        public void ExpertInFullPhysicsCirclesInAThermalAndGainsHeight()   // thermique de 3 m/s : gain net > 40 m en 60 s
        {
            var air = new ScenarioAir(Vector3.Zero, updraft: 3f);
            var c = new Competitor(new AiEntry { Name = "t", WingModel = "niko_bio", Size = "M", Level = AiLevel.Confirmed, Seed = 5 });
            c.Place(new Vector3(0f, 500f, 0f), 0f);
            var w = FlatFlight(air);
            float y0 = c.Position.Y;
            bool circled = false;
            for (int i = 0; i < 60 * 120; i++)
            {
                c.Step(Dt, i * Dt, w, Vector3.Zero, 0f, -5000f, 0f, false, 1e9f);
                circled |= c.Pilot.Circling;
            }
            TestContext.WriteLine($"Enroulement en physique complète : gain {c.Position.Y - y0:F0} m en 60 s, enroulé {circled}");
            Assert.IsTrue(c.IsFull, "physique complète forcée");
            Assert.IsTrue(circled, "l'IA s'enroule");
            Assert.That(c.Position.Y - y0, Is.GreaterThan(40f));
        }

        [Test]
        public void SwitchingToThePolarKeepsThePosition()   // LOD : 500 m du joueur → physique ; au-delà → polaire, même point
        {
            var c = new Competitor(new AiEntry { Name = "t", WingModel = "piej_cross", Size = "M", Level = AiLevel.Confirmed, Seed = 6 });
            c.Place(new Vector3(0f, 800f, 0f), 0f);
            var w = FlatFlight(new ScenarioAir(Vector3.Zero));
            c.Step(Dt, 0, w, new Vector3(100f, 800f, 0f), 0f, -3000f, 0f, false, 500f);
            Assert.IsTrue(c.IsFull, "joueur à 100 m : physique complète");
            var before = c.Position;
            c.Step(Dt, 0, w, new Vector3(5000f, 800f, 0f), 0f, -3000f, 0f, false, 500f);
            Assert.IsFalse(c.IsFull, "joueur à 5 km : polaire");
            Assert.That(Vector3.Distance(before, c.Position), Is.LessThan(1f), "le passage garde la position");
        }

        [Test]
        public void RaceAiGlidesToTheGateAndFinishes()   // 3 km devant, 300 m de haut, air calme, polaire
        {
            var course = new CourseSpec { Start = new Vector3(0f, 300f, 0f), StartHeadingDeg = 0f };
            course.Gates.Add(new Gate(0f, -3000f, 400f));
            var roster = new List<AiEntry> { new AiEntry { Name = "a", WingModel = "niko_bio", Size = "M", Level = AiLevel.Expert, Seed = 8 } };
            var run = new CompetitionRun(CompetitionKind.Race, course, FlatFlight(new ScenarioAir(Vector3.Zero)), roster, null) { FullRadiusM = 0f };
            run.Begin();
            for (int i = 0; i < 600 * 120 && run.Phase != RunPhase.Finished; i++) run.Step(Dt, i * Dt, null, Vector3.Zero);
            var st = run.Ranking();
            TestContext.WriteLine($"Course en air calme : {st[0].Entrant.Name} arrive à {st[0].Value:F1} s, statut {st[0].Status}");
            Assert.AreEqual(StandingStatus.Finished, st[0].Status);
            Assert.That(st[0].Value, Is.InRange(200.0, 500.0), "3 km à ~10 m/s, avec le départ à 5 s");
        }

        [Test]
        public void ExpertsInFullPhysicsFinishTheRegionRace()   // course des Alpages, IA en physique complète : au moins trois arrivées
        {
            var def = CompetitionCatalog.Find("course_alpages");
            var region = TestData.Region;
            var course = CompetitionCatalog.Build(def, region);
            var run = new CompetitionRun(CompetitionKind.Race, course, RegionFlight(3, def.Preset), CompetitionCatalog.Roster(AiLevel.Expert, 3), null)
            {
                FullRadiusM = 1e9f, TimeLimitS = def.TimeLimitS,
            };
            run.Begin();
            for (int i = 0; i < 1200 * 120 && run.Phase != RunPhase.Finished; i++) run.Step(Dt, i * Dt, null, Vector3.Zero);
            var st = run.Ranking();
            foreach (var s in st) TestContext.WriteLine($"  {s.Rank}. {s.Entrant.Name} {s.Status} {s.Value:F1} s, balises {s.Entrant.GatesPassed}/2");
            Assert.That(st.Count(s => s.Status == StandingStatus.Finished), Is.GreaterThanOrEqualTo(3));
            Assert.That(st.Where(s => s.Status == StandingStatus.Finished).Select(s => s.Value).Max(), Is.LessThan(1000.0));
        }

        [Test]
        public void PrecisionRunLandsEveryoneAndRanksByDistance()
        {
            var course = new CourseSpec { Start = new Vector3(0f, 300f, 0f), StartHeadingDeg = 180f, TargetX = 0f, TargetZ = 800f };   // cap vers la cible (+z)
            var roster = CompetitionCatalog.Roster(AiLevel.Confirmed, 11);
            var run = new CompetitionRun(CompetitionKind.Precision, course, FlatFlight(new ScenarioAir(new Vector3(0f, 0f, 1f))), roster, null) { PrecisionFullRadiusM = 0f };
            run.Begin();
            for (int i = 0; i < 420 * 120 && run.Phase != RunPhase.Finished; i++) run.Step(Dt, i * Dt, null, Vector3.Zero);
            var st = run.Ranking();
            foreach (var s in st) TestContext.WriteLine($"  {s.Rank}. {s.Entrant.Name} {s.Status} {s.Value:F1} m");
            Assert.That(st.Count(s => s.Status == StandingStatus.Landed), Is.EqualTo(roster.Count), "tous posés");
            for (int i = 1; i < st.Count; i++) Assert.That(st[i].Value, Is.GreaterThanOrEqualTo(st[i - 1].Value), "classement par distance croissante");
        }

        [Test]
        public void CompetitionOnTheRealRegionIsFinishedByAnExpertInPlausibleTime()   // course Cumulus, polaire, 5 IA expertes
        {
            var def = CompetitionCatalog.Find("course_alpages");
            var region = TestData.Region;
            Assert.AreEqual("", CompetitionCatalog.Check(def, region));
            var course = CompetitionCatalog.Build(def, region);
            var run = new CompetitionRun(CompetitionKind.Race, course, RegionFlight(3, def.Preset), CompetitionCatalog.Roster(AiLevel.Expert, 3), null)
            {
                FullRadiusM = 0f, TimeLimitS = def.TimeLimitS,
            };
            run.Begin();
            for (int i = 0; i < 1200 * 120 && run.Phase != RunPhase.Finished; i++) run.Step(Dt, i * Dt, null, Vector3.Zero);
            var st = run.Ranking();
            foreach (var s in st) TestContext.WriteLine($"  {s.Rank}. {s.Entrant.Name} {s.Status} {s.Value:F1} s, balises {s.Entrant.GatesPassed}/2");
            Assert.That(st.Count(s => s.Status == StandingStatus.Finished), Is.EqualTo(roster5Count), "les cinq IA expertes arrivent");
            var first = st.First();
            Assert.That(first.Value, Is.InRange(250.0, 700.0), "5,7 km en vol de course : entre 4 et 12 min");
        }

        [Test]
        public void RunsAreDeterministicForASeed()
        {
            var def = CompetitionCatalog.Find("precision_soaring");
            var region = TestData.Region;
            var course = CompetitionCatalog.Build(def, region);
            string Run()
            {
                var run = new CompetitionRun(CompetitionKind.Precision, course, RegionFlight(5, def.Preset), CompetitionCatalog.Roster(AiLevel.Confirmed, 5), null)
                {
                    FullRadiusM = 0f, TimeLimitS = def.TimeLimitS,
                };
                run.Begin();
                for (int i = 0; i < 420 * 120 && run.Phase != RunPhase.Finished; i++) run.Step(Dt, i * Dt, null, Vector3.Zero);
                return string.Join(";", run.Ranking().Select(s => s.Entrant.Name + ":" + s.Status + ":" + s.Value.ToString("R")));
            }
            string a = Run(), b = Run();
            TestContext.WriteLine("Classement : " + a);
            Assert.AreEqual(a, b, "même graine, même manche");
        }

        [Test]
        public void FullPhysicsRunIsDeterministic()   // IA en physique complète : même empreinte d'état après 20 s
        {
            ulong Hash()
            {
                var c = new Competitor(new AiEntry { Name = "d", WingModel = "nanard_soar", Size = "M", Level = AiLevel.Confirmed, Seed = 9 });
                c.Place(new Vector3(0f, 1200f, 0f), 30f);
                var w = FlatFlight(new ScenarioAir(new Vector3(0f, 0f, 2f), 1.5f));
                for (int i = 0; i < 20 * 120; i++) c.Step(Dt, i * Dt, w, Vector3.Zero, 0f, -4000f, 0f, false, 1e9f);
                return c.Full.StateHash();
            }
            Assert.AreEqual(Hash(), Hash());
        }

        [Test]
        public void CountdownFreezesTheRaceAndGatesCountOnlyAfterGo()
        {
            var course = new CourseSpec { Start = new Vector3(0f, 300f, 0f), StartHeadingDeg = 0f };
            course.Gates.Add(new Gate(0f, 0f, 400f));   // la balise est sous le départ : elle ne doit pas compter avant le GO
            var run = new CompetitionRun(CompetitionKind.Race, course, FlatFlight(new ScenarioAir(Vector3.Zero)),
                                         CompetitionCatalog.Roster(AiLevel.Beginner, 1), null) { FullRadiusM = 0f };
            run.Begin();
            var start = run.Entrants[1].Position;
            for (int i = 0; i < 4 * 120; i++) run.Step(Dt, i * Dt, null, Vector3.Zero);
            Assert.AreEqual(RunPhase.Countdown, run.Phase, "toujours avant le départ");
            Assert.AreEqual(start, run.Entrants[1].Position, "les IA sont figées pendant le compte à rebours");
            Assert.AreEqual(0, run.Entrants[1].GatesPassed);
        }

        [Test]
        public void ExpertGainsHeightInTheWeatherThermalField()   // champ de thermiques réel (cross_day, 13 h) : gain net en 4 min
        {
            var def = CompetitionCatalog.Find("course_alpages");
            var region = TestData.Region;
            var air = CompetitionCatalog.MakeWeather(def, region, 3);
            // Le point le plus ascendant d'une grille autour du décollage, à 1 400 m.
            float bestX = 0f, bestZ = 0f, bestV = float.NegativeInfinity;
            for (float x = 4000f; x <= 12000f; x += 250f)
                for (float z = -5000f; z <= 1000f; z += 250f)
                {
                    float v = air.WindAt(new Vector3(x, 1400f, z), 0f).Y;
                    if (v > bestV) { bestV = v; bestX = x; bestZ = z; }
                }
            TestContext.WriteLine($"Ascendance la plus forte : {bestV:F2} m/s en ({bestX:F0}, {bestZ:F0})");
            var c = new Competitor(new AiEntry { Name = "t", WingModel = "piej_cross", Size = "M", Level = AiLevel.Expert, Seed = 21 });
            c.Place(new Vector3(bestX, 1400f, bestZ), 0f);
            var w = new FlightWorld { Air = air, Hf = region.Hf, Ground = region.GroundAt, Obstacles = NoObstacles.Instance };
            float y0 = c.Position.Y, maxY = y0;
            for (int i = 0; i < 240 * 120 && !c.Ended; i++)
            {
                // Plafond très haut : le test vérifie le gain, pas le plafond.
                c.Step(Dt, i * Dt, w, c.Position, bestX, bestZ + 2000f, region.GroundAt(bestX, bestZ + 2000f), false, 0f, 3000f);
                maxY = Math.Max(maxY, c.Position.Y);
            }
            TestContext.WriteLine($"Thermique réelle : altitude {y0:F0} → {maxY:F0} m (max) en 4 min, circling {c.Pilot.Circling}");
            Assert.That(maxY - y0, Is.GreaterThan(30f), "l'expert s'enroule dans l'ascendance et gagne de l'altitude");
        }

        [Test]
        public void PrecisionLandingsAreAccurateInCalmAir()   // expert < 15 m, débutant < 50 m, sur la vraie cible, air calme
        {
            var def = CompetitionCatalog.Find("precision_soaring");
            var region = TestData.Region;
            var course = CompetitionCatalog.Build(def, region);
            float Miss(AiLevel lvl, ulong seed)
            {
                var air = CompetitionCatalog.MakeWeather(def, region, (int)seed);
                var c = new Competitor(new AiEntry { Name = "p", WingModel = "niko_bio", Size = "M", Level = lvl, Seed = seed });
                c.Place(course.Start, course.StartHeadingDeg);
                var w = new FlightWorld { Air = air, Hf = region.Hf, Ground = region.GroundAt, Obstacles = NoObstacles.Instance };
                for (int i = 0; i < 420 * 120 && !c.Ended; i++)
                    c.Step(Dt, i * Dt, w, Vector3.Zero, course.TargetX, course.TargetZ, region.GroundAt(course.TargetX, course.TargetZ), true, 0f);
                float d = TaskRules.Horizontal(c.Position.X, c.Position.Z, course.TargetX, course.TargetZ);
                TestContext.WriteLine($"Posé {lvl} graine {seed} : {(c.Landed ? "posé" : "pas posé")} à {d:F1} m du centre");
                return c.Landed ? d : float.PositiveInfinity;
            }
            foreach (ulong seed in new ulong[] { 3, 4, 5 })
            {
                Assert.That(Miss(AiLevel.Expert, seed), Is.LessThan(15f), "expert < 15 m");
                Assert.That(Miss(AiLevel.Beginner, seed), Is.LessThan(50f), "débutant < 50 m");
            }
        }

        // ------------------------------------------------------------------
        // Catalogue, progression, licences
        // ------------------------------------------------------------------

        [Test]
        public void CompetitionDefinitionsExistInTheRegion()
        {
            var region = TestData.Region;
            foreach (var d in CompetitionCatalog.All())
            {
                Assert.AreEqual("", CompetitionCatalog.Check(d, region), d.Id);
                var c = CompetitionCatalog.Build(d, region);
                var launch = region.Poi(d.Launch);
                Assert.AreEqual(launch.Y + d.StartAltM, c.Start.Y, 0.01f, d.Id + " : départ au-dessus du décollage");
                if (d.Kind == CompetitionKind.Race) Assert.AreEqual(d.GatePois.Length, c.Gates.Count);
            }
        }

        [Test]
        public void RosterHasFiveNamedPilotsWithCatalogWings()
        {
            var roster = CompetitionCatalog.Roster(AiLevel.Expert, 42);
            Assert.AreEqual(5, roster.Count);
            Assert.AreEqual(5, roster.Select(r => r.Name).Distinct().Count());
            foreach (var r in roster) Assert.IsNotNull(WingRange.Find(r.WingModel), r.WingModel);
            Assert.AreNotEqual(CompetitionCatalog.Roster(AiLevel.Expert, 43)[0].Seed, roster[0].Seed, "graine propre à la manche");
        }

        [Test]
        public void PrizesPayOnlyAnImprovementOfRank()
        {
            var flags = new Dictionary<string, object>();
            var p = new CompetitionProgress(flags);
            Assert.AreEqual(12, p.Record("course_cumulus", 3), "premier classement au 3e rang : 12 pièces");
            Assert.AreEqual(0, p.Record("course_cumulus", 3), "même rang : rien");
            Assert.AreEqual(18, p.Record("course_cumulus", 1), "1er rang : 30 − 12 = 18 pièces de plus");
            Assert.AreEqual(0, p.Record("course_cumulus", 0), "hors classement : rien");
            Assert.AreEqual(1, p.BestRank("course_cumulus"));
            Assert.AreEqual(4, p.Tries("course_cumulus"));
            Assert.AreEqual(0, CompetitionCatalog.Prize(7));
            var again = new CompetitionProgress(flags);
            Assert.AreEqual(1, again.BestRank("course_cumulus"), "la progression survit à une relecture");
        }

        [Test]
        public void RegistrationIsWorthThreeTriesAndAnAbandonedTryComesBack()   // v18 : 3 essais ; abandon avant le posé → essai rendu
        {
            var flags = new Dictionary<string, object>();
            var p = new CompetitionProgress(flags);
            p.Register("course_alpages");
            Assert.IsTrue(p.Registered("course_alpages"), "inscrit");
            Assert.AreEqual(3, p.Remaining("course_alpages"), "une inscription vaut trois essais");
            Assert.IsTrue(p.Consume("course_alpages"), "le départ consomme un essai");
            Assert.AreEqual(2, p.Remaining("course_alpages"), "il reste deux essais après le premier départ");
            p.Consume("course_alpages"); p.Consume("course_alpages");
            Assert.IsFalse(p.Registered("course_alpages"), "plus inscrit après le troisième départ");
            Assert.IsFalse(p.Consume("course_alpages"), "sans essai, rien à consommer");
            p.Refund("course_alpages");   // manche abandonnée : l'essai revient
            Assert.AreEqual(1, new CompetitionProgress(flags).Remaining("course_alpages"), "rendu, et sauvegardé dans les drapeaux");
        }

        [Test]
        public void CompetitionsAreGatedByTheirLicence()
        {
            var inv = new Dictionary<string, object>();
            var m = new MissionProgress(inv);
            Assert.AreEqual("cross", CompetitionCatalog.Find("course_alpages").Licence, "la course demande la licence Cross");
            Assert.AreEqual("decollage", CompetitionCatalog.Find("precision_soaring").Licence, "la précision demande le Décollage");
            Assert.IsFalse(m.HasLicence("cross"), "sans la licence : fermée");
            m.GrantLicence("cross");
            Assert.IsTrue(m.HasLicence("cross"), "avec la licence : ouverte");
        }
    }
}
