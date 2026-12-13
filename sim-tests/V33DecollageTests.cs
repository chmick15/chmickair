using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

// V33-DECOLLAGE : décollage à pied sur le relief réel, à chaque décollage de leçon et de stage, avec la météo de la leçon,
// la voile portée (voile de départ, ou la Cometa 1 du stage speedfly), le décor (arbres, bâtiments) et le départ du jeu
// (pilote posé 12 m en arrière du point, voile étalée). Pilote scripté comme au clavier : Z tenu (course et traction des
// A), S tenu pendant le gonflage si la voile monte trop vite (comme l'essai en jeu V33RetryPosePlayTest) ; variante
// « freins légers » : 25 % de frein une fois la voile au-dessus de la tête (le geste enseigné).
// Lot V33-SPEEDFLY-DECO : départ du couloir du speedfly déplacé (voir plus bas).
// Avant ce lot, la pente-école (4800, −104) ne décollait pas sans vent : 20 m de pente puis un creux et le fond de
// vallée qui remonte (course de 160 m, 1 m de hauteur, 16 km/h). Défaut ancien (identique au commit 663ab62).
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class V33DecollageTests
    {
        const float Dt = 1f / 120f;
        const float BackOffsetM = 12f;   // ValleyBootstrap.BackOffset : on se pose derrière le point de décollage

        public struct Result { public float TakeoffS, AirKmh, RunM; public bool Crashed; public override string ToString() => $"envol {TakeoffS:F1} s, {AirKmh:F0} km/h air, {RunM:F0} m de course{(Crashed ? ", écrasé ensuite" : "")}"; }

        /// <summary>Départ du jeu pour un lieu de décollage : 12 m en arrière, face au cap.</summary>
        static Vector3 StartOf(Poi p, out float heading)
        {
            heading = p.HeadingDeg * MathF.PI / 180f;
            float x = p.X - MathF.Sin(heading) * BackOffsetM, z = p.Z + MathF.Cos(heading) * BackOffsetM;
            return new Vector3(x, TestData.Region.GroundAt(x, z), z);
        }

        /// <summary>Décollage scripté ; temps jusqu'à l'état « Flying » (−1 si jamais en `maxS` s).</summary>
        public static Result Launch(Poi site, string preset, float hour, WingSpec spec, float pilotKg, float lightBrake, float maxS = 20f)
        {
            var r = TestData.Region;
            var p = WeatherPreset.ById(preset);
            if (hour > 0f) p.StartHour = hour;
            var inv = new Inventory();
            var pg = new Paraglider(spec, r.Hf, new Weather(r, p, 1) { Dynamic = false })
            {
                LakeLevel = r.LakeLevel, Obstacles = LayoutTestData.Layout.Obstacles,
                PilotMass = GearLoadout.SimPilotMass(inv, pilotKg),
            };
            pg.Harness = ShopCatalog.HarnessOf(inv);
            var pos = StartOf(site, out float h);
            Assert.IsTrue(pg.SpreadNow(pos, h) || pg.PrepareLaunch(pos, h), "voile étalée");
            var fc = new FlightControls();
            var p0 = pg.PilotWorldPosition();
            var res = new Result { TakeoffS = -1f };
            for (float t = 0f; t < maxS + 4f; t += Dt)
            {
                bool flying = res.TakeoffS >= 0f;
                bool temper = pg.CurrentState == Paraglider.State.Inflating && pg.InflationRate > 0.9f;
                fc.Apply(pg, Dt, false, new FlightInput { MoveForward = !flying || t < res.TakeoffS + 1.5f ? 1f : 0f, BrakesBothKey = temper });
                if (pg.CurrentState == Paraglider.State.Ground && lightBrake > 0f) pg.CmdBrakeLeft = pg.CmdBrakeRight = lightBrake;
                pg.Step(Dt);
                if (!flying && pg.CurrentState == Paraglider.State.Flying)
                {
                    res.TakeoffS = t;
                    res.AirKmh = pg.Airspeed * 3.6f;
                    var q = pg.PilotWorldPosition();
                    res.RunM = new Vector2(q.X - p0.X, q.Z - p0.Z).Length();
                }
                if (pg.CurrentState == Paraglider.State.Crashed) { res.Crashed = true; break; }
                if (!flying && t > maxS) break;
                if (flying && t > res.TakeoffS + 3f) break;
            }
            return res;
        }

        static Poi School => LessonCatalog.SiteOf(LessonCatalog.All().Find(d => d.Id == "decollage"), TestData.Region);
        static WingSpec Default => ShopCatalog.WingSpecOf(ShopCatalog.DefaultWing);

        static void Expect(string what, Result res, float maxS, bool noCrash = true)
        {
            TestContext.WriteLine($"{what} : {res}");
            Assert.That(res.TakeoffS, Is.InRange(0f, maxS), what + " : envol en moins de " + maxS + " s");
            if (noCrash) Assert.IsFalse(res.Crashed, what + " : pas d'écrasement dans les 3 s après l'envol");
        }

        // ---- Pente-école : leçons au sol (préréglage « soaring »), et vent nul ou faible ----

        [TestCase("soaring"), TestCase("calm"), TestCase("blue_morning")]
        public void SchoolSlopeTakesOffWithTheKeyAloneUnderTenSeconds(string preset)   // Z seul, poids par défaut, voile de départ
        {
            Expect($"pente-école, {preset}, Z seul, {GearLoadout.DefaultPilotKg} kg", Launch(School, preset, 0f, Default, GearLoadout.DefaultPilotKg, 0f), 10f);
        }

        [TestCase("soaring", 55f), TestCase("soaring", 110f), TestCase("calm", 55f), TestCase("calm", 110f),
         TestCase("blue_morning", 55f), TestCase("blue_morning", 110f)]
        public void SchoolSlopeTakesOffWithLightBrakesForEveryPilotWeight(string preset, float kg)   // geste enseigné : 25 % de frein
        {
            Expect($"pente-école, {preset}, freins légers, {kg} kg", Launch(School, preset, 0f, Default, kg, 0.25f), 8f, noCrash: false);
        }

        [Test]
        public void SchoolSlopeTakesOffWithTheSchoolWing()   // voile école (Niko École 2) : même course
        {
            var ecole = WingRange.SpecOf("niko_ecole", "M");
            Expect("pente-école, calme, voile école, Z seul", Launch(School, "calm", 0f, ecole, GearLoadout.DefaultPilotKg, 0f), 10f);
            Expect("pente-école, soaring, voile école, freins légers", Launch(School, "soaring", 0f, ecole, GearLoadout.DefaultPilotKg, 0.25f), 6f);
        }

        [Test]
        public void SchoolSlopeLightBrakeTakeoffIsSlowerThanHandsUp()   // L1 : les freins légers font décoller plus lentement (moins de vitesse air)
        {
            var up = Launch(School, "calm", 0f, Default, GearLoadout.DefaultPilotKg, 0f);
            var light = Launch(School, "calm", 0f, Default, GearLoadout.DefaultPilotKg, 0.25f);
            TestContext.WriteLine($"bras hauts : {up} ; freins légers : {light}");
            Assert.That(light.AirKmh, Is.LessThan(up.AirKmh), "vitesse air à l'envol plus faible avec 25 % de frein");
            Assert.That(light.TakeoffS, Is.LessThanOrEqualTo(up.TakeoffS + 0.1f), "et pas plus long");
        }

        // ---- Autres décollages de leçons et de stages ----

        [TestCase("deco_soaring", "soaring", 0f), TestCase("deco_soaring", "post_frontal", 0f), TestCase("deco_soaring", "calm", 0f),
         TestCase("deco_alpages", "cross_day", 14f), TestCase("deco_alpages", "blue_morning", 0f),
         TestCase("deco_cumulus", "blue_morning", 0f), TestCase("deco_cumulus", "cross_day", 14f),
         TestCase("deco_crete_lac", "soaring", 0f), TestCase("deco_crete_lac", "post_frontal", 0f)]
        public void LessonAndStageTakeoffsWorkWithTheKeyAlone(string poi, string preset, float hour)
        {
            var site = TestData.Region.Poi(poi);
            Expect($"{poi}, {preset}, Z seul", Launch(site, preset, hour, Default, GearLoadout.DefaultPilotKg, 0f), 8f);
            Expect($"{poi}, {preset}, freins légers, 110 kg", Launch(site, preset, hour, Default, 110f, 0.25f), 8f, noCrash: false);
        }

        [Test]
        public void SpeedflyCorridorTakesOffWithTheCometa()   // stage speedfly : Cometa 1, « blue_morning »
        {
            var site = TestData.Region.Poi(StageCatalog.SpeedflySiteId);
            var cometa = WingRange.SpecOf("chmick_cometa", "M");
            Expect("couloir du speedfly, Cometa, Z seul", Launch(site, "blue_morning", 0f, cometa, GearLoadout.DefaultPilotKg, 0f), 8f, noCrash: false);
            Expect("couloir du speedfly, Cometa, freins légers", Launch(site, "blue_morning", 0f, cometa, GearLoadout.DefaultPilotKg, 0.25f), 8f, noCrash: false);
        }

        // ---- Couloir du speedfly (lot V33-SPEEDFLY-DECO) ----
        // Avant : départ en haut du couloir (−4748 ; 4029,4), relief fin non verrouillé (bosse, marche à 45° de 4 m, replat) :
        // la Cometa quittait le sol en 6,2 s à 25 km/h et tombait 1 s après. Le départ est descendu de 232 m dans la ligne, sur la
        // pente régulière de 27° au-dessus de la barre à 45-50° (relief fin = relief grossier dans 120 m, comme tout décollage).

        [Test]
        public void SpeedflyCorridorCometaTakeoffDoesNotCrashRightAfter()
        {
            var site = TestData.Region.Poi(StageCatalog.SpeedflySiteId);
            Expect("couloir du speedfly, Cometa", Launch(site, "blue_morning", 0f, WingRange.SpecOf("chmick_cometa", "M"), GearLoadout.DefaultPilotKg, 0f), 8f);
        }

        [TestCase("calm", 55f, 0f), TestCase("calm", 110f, 0f), TestCase("calm", 55f, 0.25f), TestCase("calm", 110f, 0.25f),
         TestCase("valley_breeze", 55f, 0f), TestCase("valley_breeze", 110f, 0.25f),
         TestCase("blue_morning", 55f, 0.25f), TestCase("blue_morning", 110f, 0f), TestCase("blue_morning", 110f, 0.25f)]
        public void SpeedflyCorridorCometaTakesOffForEveryWeightAndWeather(string preset, float kg, float brake)   // vent nul, faible, météo du stage
        {
            var site = TestData.Region.Poi(StageCatalog.SpeedflySiteId);
            Expect($"couloir du speedfly, Cometa, {preset}, {kg} kg, frein {brake:F2}",
                   Launch(site, preset, 0f, WingRange.SpecOf("chmick_cometa", "M"), kg, brake), 10f);
        }

        [TestCase(0f, 4f), TestCase(0f, -4f), TestCase(-3.5f, 0f), TestCase(3.5f, 0f)]
        public void SpeedflyCorridorCometaTakesOffFromAnOffsetStart(float along, float lat)   // départ décalé (le joueur n'est pas au mètre près)
        {
            var src = TestData.Region.Poi(StageCatalog.SpeedflySiteId);
            float h = src.HeadingDeg * MathF.PI / 180f;
            var f = new Vector2(MathF.Sin(h), -MathF.Cos(h));
            var r = new Vector2(-f.Y, f.X);
            var q = new Vector2(src.X, src.Z) + f * along + r * lat;
            var site = new Poi { Id = src.Id, Type = src.Type, X = q.X, Z = q.Y, Y = TestData.Region.GroundAt(q.X, q.Y), HeadingDeg = src.HeadingDeg };
            foreach (var (preset, kg) in new[] { ("calm", 110f), ("blue_morning", 55f) })
                Expect($"couloir, départ décalé ({along:F1} ; {lat:F1}), {preset}, {kg} kg", Launch(site, preset, 0f, WingRange.SpecOf("chmick_cometa", "M"), kg, 0f), 10f);
        }

        [Test]
        public void SpeedflyCorridorTakeoffAreaFollowsTheCoarseSlope()   // verrou de cuisson : pente régulière (15-35° par 5 m) sur la course
        {
            var r = TestData.Region;
            var site = r.Poi(StageCatalog.SpeedflySiteId);
            float h = site.HeadingDeg * MathF.PI / 180f;
            var f = new Vector2(MathF.Sin(h), -MathF.Cos(h));
            var o = new Vector2(site.X, site.Z);
            float maxDev = 0f, minSeg = 90f, maxSeg = 0f;
            for (float a = -20f; a < 20f; a += 5f)
            {
                var p = o + f * a; var q = o + f * (a + 5f);
                maxDev = MathF.Max(maxDev, MathF.Abs(r.Hf.HeightAt(p.X, p.Y) - r.Coarse.HeightAt(p.X, p.Y)));
                float seg = MathF.Atan((r.GroundAt(p.X, p.Y) - r.GroundAt(q.X, q.Y)) / 5f) * 180f / MathF.PI;
                minSeg = MathF.Min(minSeg, seg); maxSeg = MathF.Max(maxSeg, seg);
            }
            TestContext.WriteLine($"course −20 → +20 m : écart fin/grossier {maxDev:F2} m, tronçons de 5 m {minSeg:F1}° à {maxSeg:F1}°");
            Assert.That(maxDev, Is.LessThan(0.05f), "relief fin = relief grossier sur la course (cuisson relancée)");
            Assert.That(minSeg, Is.GreaterThan(15f), "pas de replat ni de bosse dans la course");
            Assert.That(maxSeg, Is.LessThan(35f), "pas de marche dans la course");
        }
    }
}
