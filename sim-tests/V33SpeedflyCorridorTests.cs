using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

// Couloir du Speedfly (v33) : le tracé des niveaux speedfly est-il praticable sur le relief et le décor réels ?
// Lot V33-SPEEDFLY-2 : le couloir a quitté l'ancien site (deco_speedfly, 12° de pente moyenne, devenu « Balcon des Prés »)
// pour une vraie pente raide au-dessus du hameau de la Brise (deco_couloir_speedfly) : 1 050 m à 27,6° de moyenne, 549 m de
// dénivelé, prairie sans arbre, posé dans le replat du bas. Lot V33-SPEEDFLY-DECO : départ descendu de 232 m (le haut du couloir
// ne laissait pas décoller la Cometa) ; posé au même endroit, à 843 m du départ ; tests du décollage à pied enchaîné. Mesures : pente, dénivelé, bande libre (arbres, bâtiments,
// pylônes, câbles), posé dégagé, accès par sentier. Puis deux pilotes scriptés (voile Cometa 1, la voile speed du stage) :
// le slalom (spd_2) et la descente complète jusqu'au posé (spd_4), avec la technique de perte de hauteur d'un speedflyer
// (oreilles + accélérateur, virages en S à la sellette).
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class V33SpeedflyCorridorTests
    {
        static RegionData Region => TestData.Region;
        const float Dt = 1f / 120f;
        /// Demi-largeur (m) qu'un pilote doit trouver libre autour de la ligne de pente : 30 m de chaque côté (60 m utiles).
        const float NeededHalfM = 30f;
        /// Hauteurs au-dessus du sol testées pour le décor (m) : le vol rasant (3 m), le carving (8 m), le circuit (15 m), 25 m.
        static readonly float[] FlightAgl = { 3f, 8f, 15f, 25f };
        const float PilotRadiusM = 0.45f;
        /// Hauteur moyenne maximale du pilote scripté dans la partie raide (m) : voir ScriptedSpeedflyPilotFliesTheWholeCorridor….
        const float MeanAglMaxM = 60f;

        /// Repère du couloir : origine au décollage, f = direction de la pente (aval), r = droite.
        struct Corridor
        {
            public Vector2 O, F, R;
            public Vector2 At(float along, float lat) => O + F * along + R * lat;
            public float Along(Vector2 p) => Vector2.Dot(p - O, F);
            public float Lat(Vector2 p) => Vector2.Dot(p - O, R);
        }

        static Corridor Line()
        {
            var site = StageCatalog.SiteOf(StageCatalog.Find("spd_4"), Region);
            var f = StageCatalog.Fwd(site);
            return new Corridor { O = new Vector2(site.X, site.Z), F = f, R = new Vector2(-f.Y, f.X) };
        }

        static WorldLayout Layout => LayoutTestData.Layout;

        /// Les arbres dont la couronne touche la bande |lat| < halfM, entre along0 et along1.
        static List<TreeInstance> TreesInBand(Corridor c, float along0, float along1, float halfM)
        {
            var pts = new[] { c.At(along0, -halfM - 10f), c.At(along0, halfM + 10f), c.At(along1, -halfM - 10f), c.At(along1, halfM + 10f) };
            float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue;
            foreach (var p in pts) { x0 = MathF.Min(x0, p.X); z0 = MathF.Min(z0, p.Y); x1 = MathF.Max(x1, p.X); z1 = MathF.Max(z1, p.Y); }
            var all = new List<TreeInstance>();
            Layout.Forest.CollectIn(x0 - 8f, z0 - 8f, x1 + 8f, z1 + 8f, all);
            var list = new List<TreeInstance>();
            foreach (var t in all)
            {
                var q = new Vector2(t.Pos.X, t.Pos.Z);
                float a = c.Along(q), l = c.Lat(q);
                if (a < along0 - t.CrownRadius || a > along1 + t.CrownRadius) continue;
                if (MathF.Abs(l) - t.CrownRadius < halfM) list.Add(t);
            }
            return list;
        }

        /// Décor solide (hors arbres, déjà testés) au point : vrai si le pilote y touche.
        static bool Solid(Vector2 p, float agl, out string id)
        {
            var g = Region.GroundAt(p.X, p.Y);
            id = "";
            if (Layout.Obstacles.Overlap(new Vector3(p.X, g + agl, p.Y), PilotRadiusM, out var ct) && ct.Depth > 0f)
            {
                id = ct.Id + " (" + ct.Kind + ")";
                return true;
            }
            return false;
        }

        [Test]
        public void TheCorridorLineHasNoTreeCrownAcrossIt()   // la bande de 120 m (±60 m) est dégagée d'arbres, du départ jusqu'au-delà du posé
        {
            var c = Line();
            var trees = TreesInBand(c, -40f, WorldLayout.SpeedflyCorridorToM, 60f);
            TestContext.WriteLine($"arbres dont la couronne touche la bande ±60 m (−40 → {WorldLayout.SpeedflyCorridorToM:F0} m) : {trees.Count}");
            Assert.AreEqual(0, trees.Count, "couloir dégagé d'arbres");
        }

        [Test]
        public void TheCorridorLeavesSixtyMetresOfRoomAtEveryHeightWithNoSolidObject()   // place utile : ±30 m libres de décor, du départ au posé
        {
            var c = Line();
            int blocked = 0;
            string first = "";
            for (float s = 0f; s <= StageCatalog.SpeedflyTargetM + 50f; s += 10f)
                foreach (float agl in FlightAgl)
                    for (float l = -NeededHalfM; l <= NeededHalfM; l += 2f)
                    {
                        var p = c.At(s, l);
                        if (Solid(p, agl, out string id))
                        {
                            if (blocked == 0) first = $"along {s:F0}, lat {l:F0}, AGL {agl:F0} : {id}";
                            blocked++;
                        }
                    }
            TestContext.WriteLine($"points de vol bloqués dans ±30 m (0 → {StageCatalog.SpeedflyTargetM + 50f:F0} m, 3 à 25 m AGL) : {blocked} {first}");
            Assert.AreEqual(0, blocked, "au moins 60 m de large libres de décor sur tout le tracé : " + first);
        }

        [Test]
        public void EachSlalomGateSitsInAClearingOfTrees()   // les balises du slalom : clairière de 60 m (tracé StageCatalog = WorldLayout)
        {
            Assert.AreEqual(StageCatalog.SpeedflyGateStepM, WorldLayout.SpeedflyGateStepM);
            Assert.AreEqual(StageCatalog.SpeedflyGateLatM, WorldLayout.SpeedflyGateLatM);
            var pts = StageCatalog.PointsOf(StageCatalog.Find("spd_2"), Region);
            foreach (var pt in pts)
            {
                var trees = new List<TreeInstance>();
                Layout.Forest.CollectIn(pt.X - 70f, pt.Y - 70f, pt.X + 70f, pt.Y + 70f, trees);
                int inside = 0;
                foreach (var tr in trees) if (Vector2.Distance(new Vector2(tr.Pos.X, tr.Pos.Z), pt) < WorldLayout.SpeedflyGateClearM + tr.CrownRadius) inside++;
                TestContext.WriteLine($"balise ({pt.X:F0}, {pt.Y:F0}) : arbres dans la clairière de {WorldLayout.SpeedflyGateClearM:F0} m : {inside}");
                Assert.AreEqual(0, inside, "clairière de balise sans arbre");
            }
        }

        [Test]
        public void TheLandingSpotIsClearOfTreesAndSolidObjects()   // posé au pied du couloir : 30 m de rayon sans arbre ni décor, presque plat
        {
            var c = Line();
            var target = StageCatalog.LandingOf(StageCatalog.Find("spd_4"), Region).Value;
            var t = target;
            var trees = new List<TreeInstance>();
            Layout.Forest.CollectIn(t.X - 40f, t.Y - 40f, t.X + 40f, t.Y + 40f, trees);
            int near = 0;
            foreach (var tr in trees) if (Vector2.Distance(new Vector2(tr.Pos.X, tr.Pos.Z), t) < 30f + tr.CrownRadius) near++;
            int solid = 0;
            for (float dx = -30f; dx <= 30f; dx += 3f)
                for (float dz = -30f; dz <= 30f; dz += 3f)
                    if (dx * dx + dz * dz <= 900f && Solid(t + new Vector2(dx, dz), 2f, out _)) solid++;
            float ground = Region.GroundAt(t.X, t.Y);
            var grad = Region.Hf.Gradient(t.X, t.Y);
            float slope = MathF.Atan(grad.Length()) * 180f / MathF.PI;
            TestContext.WriteLine($"posé ({t.X:F0}, {t.Y:F0}) sol {ground:F1} m, pente locale {slope:F1}° ; arbres à moins de 30 m : {near} ; décor solide à 2 m : {solid}");
            Assert.AreEqual(0, near, "aucun arbre à moins de 30 m du posé");
            Assert.AreEqual(0, solid, "aucun décor solide à moins de 30 m du posé");
            Assert.AreEqual(StageCatalog.SpeedflyTargetM, WorldLayout.SpeedflyLandingM, "clairière du posé (WorldLayout) = posé du stage");
            Assert.That(c.Along(t), Is.EqualTo(StageCatalog.SpeedflyTargetM).Within(1f), "le posé est au bout du couloir");
            Assert.That(slope, Is.LessThan(12f), "posé dans le replat du bas (pente locale)");
        }

        [Test]
        public void TheCorridorIsARealSpeedflySlope()   // 25-40° de moyenne sur 600-1 200 m, dénivelé ≥ 300 m, régulière
        {
            var e = StageCatalog.Find("spd_4");
            var site = StageCatalog.SiteOf(e, Region);
            var target = StageCatalog.LandingOf(e, Region).Value;
            float drop = site.Y - Region.GroundAt(target.X, target.Y);
            float length = StageCatalog.SpeedflyTargetM;
            float mean = MathF.Atan(drop / length) * 180f / MathF.PI;
            var c = Line();
            // Régularité : pente de chaque tronçon de 50 m (de 0 à 125 m avant le posé : le replat du posé à part ; lot
            // V33-SPEEDFLY-DECO : le départ est sur la pente régulière, juste au-dessus de la barre, la sortie compte).
            float minSeg = 90f, maxSeg = 0f;
            int steep = 0, n = 0;
            for (float s = 0f; s + 50f <= StageCatalog.SpeedflyTargetM - 125f; s += 50f)
            {
                var a = c.At(s, 0f); var b = c.At(s + 50f, 0f);
                float seg = MathF.Atan((Region.GroundAt(a.X, a.Y) - Region.GroundAt(b.X, b.Y)) / 50f) * 180f / MathF.PI;
                minSeg = MathF.Min(minSeg, seg); maxSeg = MathF.Max(maxSeg, seg);
                n++; if (seg >= 20f) steep++;
            }
            TestContext.WriteLine($"couloir : {length:F0} m, dénivelé {drop:F0} m, pente moyenne {mean:F1}° ; tronçons de 50 m : {minSeg:F0}° à {maxSeg:F0}°, {steep}/{n} à 20° ou plus");
            Assert.That(length, Is.InRange(600f, 1200f), "longueur d'un couloir de speedfly");
            Assert.That(drop, Is.GreaterThanOrEqualTo(300f), "dénivelé d'au moins 300 m");
            Assert.That(mean, Is.InRange(25f, 40f), "pente moyenne d'une vraie pente de speedfly");
            Assert.That(minSeg, Is.GreaterThan(5f), "pas de replat ni de contre-pente dans la ligne");
            Assert.That(maxSeg, Is.LessThan(55f), "pas de falaise (une barre courte à 50° au plus)");
            Assert.That(mean, Is.GreaterThanOrEqualTo(25f), "le départ déplacé garde la pente raide du couloir");
            Assert.That(steep, Is.GreaterThanOrEqualTo(n * 3 / 4), "raide sur presque toute la longueur");
        }

        [Test]
        public void TheCorridorIsATakeoffReachedOnFootAndTheOldSiteStaysForChus()   // accès par sentier ; l'ancien site reste (Chus, défi, course)
        {
            var site = Region.Poi(StageCatalog.SpeedflySiteId);
            Assert.IsNotNull(site, "lieu du couloir");
            Assert.AreEqual("takeoff", site.Type);
            Assert.AreEqual(WorldLayout.SpeedflySiteId, StageCatalog.SpeedflySiteId, "même lieu pour le stage et la bande sans arbre");
            var trails = WorldTestData.Trails;
            Assert.IsTrue(trails.HasRoute(site.Id), "un nœud de sentier au décollage (« Aller à… »)");
            var route = trails.RouteToPoi(Region.PoiPosition("saint_aile"), site.Id);
            var st = TrailNetwork.GetPathStats(route);
            TestContext.WriteLine($"Saint-Aile → couloir : {st.LengthM / 1000f:F1} km, D+ {st.AscentM:F0} m ; Brise → couloir : sentier acces_couloir_speedfly");
            Assert.That(route.Count, Is.GreaterThan(1), "itinéraire à pied depuis Saint-Aile");
            // Décollable avec 8 m/s de face (ni eau, ni pente trop forte, ni vent de dos).
            float h = site.HeadingDeg * SimMath.Deg2Rad;
            var fwd = new Vector2(MathF.Sin(h), -MathF.Cos(h));
            var wind = new Vector3(-fwd.X * 8f, 0f, -fwd.Y * 8f);
            var v = LaunchSite.Evaluate(Region.Hf, null, Region.LakeLevel, new Vector3(site.X, Region.Hf.HeightAt(site.X, site.Z) + 1f, site.Z), wind, out _);
            Assert.AreEqual(LaunchVerdict.Ok, v, "décollage accepté avec 8 m/s de face");
            // L'ancien couloir reste un décollage (Chus, son défi de précision, la course des Prés), sans bande ni balises.
            var old = Region.Poi("deco_speedfly");
            Assert.IsNotNull(old);
            Assert.AreEqual("takeoff", old.Type);
            Assert.That(Vector2.Distance(new Vector2(old.X, old.Z), new Vector2(site.X, site.Z)), Is.GreaterThan(3000f), "le couloir a bien déménagé");
            // Pas de téléphérique au-dessus du couloir.
            var cable = LayoutTestData.Cable;
            float minCable = float.MaxValue;
            var c = Line();
            foreach (var p in cable.Path)
                for (float s = 0f; s <= StageCatalog.SpeedflyTargetM; s += 25f)
                    minCable = MathF.Min(minCable, Vector2.Distance(new Vector2(p.X, p.Z), c.At(s, 0f)));
            TestContext.WriteLine($"téléphérique le plus proche du couloir : {minCable:F0} m");
            Assert.That(minCable, Is.GreaterThan(1000f), "le couloir ne croise pas le téléphérique");
        }

        /// Pilote scripté « speedfly » : cap vers la balise (sans compensation du vent : le cap corrige la dérive), freins
        /// différentiels proportionnels à l'écart de cap (zone morte 5°, 30 % au plus : au-delà, la Cometa 1 décroche l'aile
        /// intérieure et part en spirale), vitesse air ramenée vers le trim (13,6 m/s, 49 km/h) par les freins seuls.
        static void Head(Paraglider p, Vector2 target, float trimMs)
        {
            p.RunInput = 0f; p.RaiseInput = 0f;
            p.CmdSpeedbar = 0f; p.BigEars = false; p.WeightShift = 0f;
            var pos = TaskRules.PilotXZ(p);
            float want = MathF.Atan2(target.X - pos.X, -(target.Y - pos.Y)) * 180f / MathF.PI;
            float err = TaskRules.WrapDeg(want - p.HeadingDeg);
            float steer = MathF.Abs(err) > 5f ? SimMath.Clamp((MathF.Abs(err) - 5f) / 30f, 0f, 0.25f) : 0f;
            float bSpeed = SimMath.Clamp((p.Airspeed - trimMs) * 0.1f, 0f, 0.3f);
            p.CmdBrakeLeft = err < 0f ? SimMath.Clamp(bSpeed + steer, 0f, 0.3f) : bSpeed;
            p.CmdBrakeRight = err > 0f ? SimMath.Clamp(bSpeed + steer, 0f, 0.3f) : bSpeed;
        }

        /// Pilote speedfly au départ du décollage : Cometa 1 (la voile speed du stage), en vol à `agl` m, cap sur la pente, décor du monde.
        static Paraglider SpeedflyPilot(out Weather w, float agl)
        {
            var e = StageCatalog.Find("spd_2");
            var s = StageCatalog.SiteOf(e, Region);
            w = new Weather(Region, WeatherPreset.ById(e.Preset), 1) { Dynamic = false };
            var spec = WingSpec.Cometa();
            var pg = new Paraglider(spec, Region.Hf, w) { PilotMass = 85f - spec.CanopyMass, LakeLevel = Region.LakeLevel, Obstacles = Layout.Obstacles };
            pg.StartInFlight(new Vector3(s.X, Region.GroundAt(s.X, s.Z) + agl, s.Z), s.HeadingDeg * MathF.PI / 180f, 13f);
            return pg;
        }

        [Test]
        public void ScriptedSpeedflyPilotPassesTheSlalomGatesOnTheCorridor()   // niveau 2 : les trois balises, dans l'ordre, sans toucher le décor
        {
            var e = StageCatalog.Find("spd_2");
            var region = Region;
            var site = StageCatalog.SiteOf(e, region);
            var pts = StageCatalog.PointsOf(e, region);
            var pg = SpeedflyPilot(out var w, 40f);
            var task = StageCatalog.Build(e, null, pts, site);
            float minAgl = float.MaxValue, t = 0f;
            for (; t < 180f && task.Status == TaskStatus.Running; t += Dt)
            {
                // Étape 0 : décollage (LaunchStep) ; étapes 1..3 : les balises dans l'ordre.
                var target = pts[Math.Max(0, Math.Min(task.Index - 1, pts.Count - 1))];
                Head(pg, target, 13.6f);
                w.Step(Dt);
                pg.Step(Dt);
                task.Update(pg, Dt);
                if (pg.CurrentState == Paraglider.State.Flying) minAgl = MathF.Min(minAgl, pg.HeightAboveGround());
                if (Math.Abs(t % 10f) < Dt / 2f) TestContext.WriteLine($"  {t,5:F0} s  pos ({pg.PilotWorldPosition().X:F0}, {pg.PilotWorldPosition().Z:F0})  AGL {pg.HeightAboveGround():F1}  état {pg.CurrentState}  étape {task.Index}  cible ({target.X:F0}, {target.Y:F0})  vent {w.WindAt(pg.PilotWorldPosition()).Length():F1}");
                if (TaskRules.Ended(pg)) break;
            }
            TestContext.WriteLine($"slalom : {task.Status} à {t:F1} s, étape {task.Index}/{task.Count}, état {pg.CurrentState}, hauteur mini {minAgl:F1} m, échec « {task.FailKey} »");
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "les trois balises : " + task.FailKey + " (" + pg.CurrentState + ")");
            Assert.That(minAgl, Is.GreaterThan(3f), "hauteur sol sûre pendant le slalom");
        }

        /// <summary>Pilote scripté « descente de speedfly » (v33, lots V33-SPEEDFLY-2 et V33-SPEEDWING) : la technique d'un
        /// speedflyer sur une pente plus raide que la finesse de sa voile (Cometa 1 recalée : finesse 4,4 au trim, 2,0 oreilles +
        /// accélérateur ; pente du couloir : 1,9 en moyenne, 1,0 dans la partie à 45°). Sellette seule pour tourner.
        /// - Sortie du décollage (150 premiers mètres) : bras hauts, cap sur la ligne.
        /// - Couloir : hauteur visée 18 m (sol sous le pilote et relief des 3 s à venir). Au-dessus : accélérateur, puis oreilles +
        ///   accélérateur (6 m de trop), puis virages en S doux (sellette 0,5, cap ±15° à ±45°). Sous 12 m : sécurité, ailes à plat.
        /// - Finale (150 derniers mètres), face au point, écart latéral corrigé, sellette par l'inclinaison (sans balancer) :
        ///   tours oreilles + accélérateur seulement si l'arrivée est très haute ; sinon posé prévu « lisse » (6 m par mètre de
        ///   hauteur + 30 m d'arrondi) contre la distance au point : oreilles + accélérateur au-dessus de 8 m, accélérateur dosé
        ///   puis un peu de frein plus bas. Arrondi déclenché à 3 m (ou 0,7 s avant le sol si la chute est forte), piloté au vario
        ///   et verrouillé (une ressource ne relance pas la finale) ; au sol, freins à fond.</summary>
        sealed class DescentPilot
        {
            const float SafeM = 12f, ShiftS = 0.5f, AmpK = 2f, AmpMaxDeg = 45f, CenterK = 0.5f;
            const float CircleShift = 0.6f, CircleTopM = 30f, CircleBottomM = 12f, CircleR = 60f, ExitGlide = 3f, ExitMarginM = 8f, LowCapM = 12f, LowCap = 0.2f;
            // Finale (lot V33-SPEEDWING) : arrondi, cap, posé prévu.
            const float BankPerDeg = 0.6f, MaxBankDeg = 20f, ShiftPerBankDeg = 0.02f;
            const float FlareAtM = 3f, FlareSinkS = 0.7f, FlareFullM = 0.4f, FlareK = 0.9f, FlareGain = 0.3f, FlareVzMin = 0.5f, FlareCap = 0.7f;
            const float SlowBrake = 0.2f, FinalBrake = 0.2f, LongM = 10f, LongBrake = 0.35f, EarsLowM = 8f, BarLowM = 4f, BarSpanM = 30f;
            const float TargetAglM = 18f, FinalFromM = 150f, CleanK = 6f, FlareFloatM = 30f, CircleAimShortM = 75f;
            readonly Vector2 _o, _f;
            readonly float _l;
            bool _ears, _final, _circling, _flaring;
            float _flareB;
            int _side = 1;
            public string Mode = "";
            public DescentPilot(Vector2 o, Vector2 f, float length) { _o = o; _f = f; _l = length; }

            static float Hd(Vector2 d) => MathF.Atan2(d.X, -d.Y) * 180f / MathF.PI;

            /// Sellette pour tenir un cap sans balancer : l'écart de cap donne une inclinaison voulue (20° au plus), la
            /// sellette corrige l'écart d'inclinaison (la voile répond en roulis avec retard : viser le cap directement la
            /// fait osciller de ±40°, jusqu'à la spirale près du sol).
            static float Level(Paraglider p, float wantHd, float cap)
            {
                float err = TaskRules.WrapDeg(wantHd - p.HeadingDeg);
                float wantBank = SimMath.Clamp(err * BankPerDeg, -MaxBankDeg, MaxBankDeg);
                return SimMath.Clamp((wantBank - p.BankDeg) * ShiftPerBankDeg, -cap, cap);
            }

            public void Step(Paraglider p, RegionData r)
            {
                p.RunInput = 0f; p.RaiseInput = 0f; p.CmdSpeedbar = 0f; p.BigEars = false; p.WeightShift = 0f;
                p.CmdBrakeLeft = p.CmdBrakeRight = 0f;
                var rt = new Vector2(-_f.Y, _f.X);
                var pos = TaskRules.PilotXZ(p);
                float along = Vector2.Dot(pos - _o, _f), lat = Vector2.Dot(pos - _o, rt);
                float agl = p.HeightAboveGround();
                var v = p.Pilot.Velocity;
                float gmax = r.GroundAt(pos.X, pos.Y);
                for (float tau = 0.5f; tau <= 3f; tau += 0.5f)
                {
                    var q = pos + new Vector2(v.X, v.Z) * tau;
                    gmax = MathF.Max(gmax, r.GroundAt(q.X, q.Y));
                }
                float clear = p.PilotWorldPosition().Y - gmax;
                if (along >= _l - FinalFromM) _final = true;
                if (_final && p.CurrentState != Paraglider.State.Flying) { p.CmdBrakeLeft = p.CmdBrakeRight = 1f; Mode = "au sol"; return; }
                if (_final)
                {
                    // Centre des tours (arrivée très haute) : 75 m avant le point.
                    float aimAlong = _l - CircleAimShortM;
                    var aim = _o + _f * aimAlong;
                    float dAim = Vector2.Distance(pos, aim);
                    float toGo = aimAlong - along;                   // distance restante le long de la ligne (négative : dépassé)
                    float axis = Hd(_f) - SimMath.Clamp(lat * 1.2f, -30f, 30f);   // face au point, écart latéral corrigé
                    if (_flaring || agl < MathF.Max(FlareAtM, -p.Vario * FlareSinkS))
                    {
                        // Arrondi verrouillé (une ressource ne relance pas la finale), piloté au vario : on vise une descente
                        // proportionnelle à la hauteur (0,5 m/s au toucher) et les freins montent ou baissent selon l'écart ;
                        // freins pleins seulement au ras du sol (au-dessus, la voile décrocherait et tomberait).
                        if (!_flaring) _flareB = SlowBrake;
                        _flaring = true;
                        float vzT = -MathF.Max(FlareVzMin, agl * FlareK);
                        _flareB += FlareGain * (vzT - p.Vario) * (1f / 120f);
                        _flareB = SimMath.Clamp(_flareB, 0f, agl > FlareFullM ? FlareCap : 1f);
                        p.CmdBrakeLeft = p.CmdBrakeRight = _flareB;
                        p.WeightShift = Level(p, Hd(_f), 0.15f);
                        Mode = "arrondi"; return;
                    }
                    // Tours (arrivée très haute seulement) : on en sort dès que la finesse oreilles + accélérateur suffit.
                    if (!_circling && agl > CircleTopM && agl > toGo / ExitGlide + ExitMarginM + 10f && dAim < 120f) _circling = true;
                    if (_circling)
                    {
                        float errA = MathF.Abs(TaskRules.WrapDeg(Hd(aim - pos) - p.HeadingDeg));
                        if (agl < CircleBottomM || (agl < dAim / ExitGlide + ExitMarginM && errA < 45f)) _circling = false;
                    }
                    if (_circling)
                    {
                        p.BigEars = true; p.CmdSpeedbar = 1f;
                        float wantC = Hd(aim - pos) - 90f + SimMath.Clamp((dAim - CircleR) * 1.5f, -60f, 60f);
                        float errC = TaskRules.WrapDeg(wantC - p.HeadingDeg);
                        p.WeightShift = SimMath.Clamp(errC / 40f - p.TurnRateDeg * 0.02f, -CircleShift, CircleShift);
                        Mode = "tours, oreilles + accélérateur"; return;
                    }
                    // Posé prévu si l'on vole lisse à partir d'ici (relevé sur le replat : ~6 m parcourus par mètre de hauteur,
                    // puis ~30 m d'arrondi) contre la distance au point. Trop long et à plus de 8 m : oreilles + accélérateur
                    // (en ligne droite : oreilles + sellette font partir la Cometa en spirale) ; sous 8 m, l'accélérateur dosé,
                    // puis un peu de frein. Trop court : bras hauts.
                    float toT = _l - along;
                    float over = agl * CleanK + FlareFloatM - toT;
                    bool steep = over > 0f && agl > EarsLowM;
                    if (steep) { p.BigEars = true; p.CmdSpeedbar = 1f; }
                    else if (agl > BarLowM) p.CmdSpeedbar = SimMath.Clamp(over / BarSpanM, 0f, 1f);
                    p.WeightShift = Level(p, axis, agl < LowCapM ? LowCap : 0.3f);
                    if (!steep) p.CmdBrakeLeft = p.CmdBrakeRight = over > LongM ? LongBrake : over > 0f ? FinalBrake : 0f;
                    Mode = "finale" + (steep ? ", oreilles + accélérateur" : "") + (!steep && over > 0f ? ", freins" : "");
                    return;
                }
                float center = Hd(_f) - SimMath.Clamp(lat * CenterK, -25f, 25f);
                float low = MathF.Min(agl, clear);
                if (low < SafeM)
                {
                    _ears = false; Mode = "sécurité";
                    float e2 = TaskRules.WrapDeg(center - p.HeadingDeg);
                    p.WeightShift = SimMath.Clamp(e2 / 60f - p.TurnRateDeg * 0.03f, -0.3f, 0.3f);
                    return;
                }
                float excess = low - TargetAglM;
                if (along < 150f) excess = MathF.Min(excess, -1f);   // sortie du décollage : bras hauts
                if (excess < 0f) _ears = false; else if (excess > 6f) _ears = true;
                if (_ears) { p.BigEars = true; p.CmdSpeedbar = 1f; Mode = "oreilles + accélérateur"; }
                else if (excess > 0f) { p.CmdSpeedbar = 1f; Mode = "accélérateur"; }
                else Mode = "bras hauts";
                if (excess > 10f && _ears)
                {
                    float a = SimMath.Clamp(excess * AmpK, 15f, AmpMaxDeg);
                    float dev = TaskRules.WrapDeg(p.HeadingDeg - center);
                    if (dev * _side > a) _side = -_side;
                    p.WeightShift = _side * ShiftS; Mode += ", S"; return;
                }
                float e = TaskRules.WrapDeg(center - p.HeadingDeg);
                p.WeightShift = SimMath.Clamp(e / 60f - p.TurnRateDeg * 0.02f, -0.5f, 0.5f);
            }
        }

        /// Résultat d'une descente scriptée du couloir (niveau 4).
        struct DescentResult
        {
            public TaskStatus Status;
            public Paraglider.State State;
            public string FailKey;
            public float Miss, MinAgl, MeanAgl, MaxAgl, MaxLat, EndAlong, EndLat, LandSlope, Time;
            public override string ToString() => $"{Status}, {State}, posé à {Miss:F1} m du point ({EndAlong:F0} m dans la pente, écart {EndLat:F0} m, pente {LandSlope:F1}°) ; " +
                $"hauteur sol dans la pente mini {MinAgl:F1} m, moyenne {MeanAgl:F0} m, maxi {MaxAgl:F0} m ; écart latéral maxi {MaxLat:F0} m ; {Time:F0} s ; échec « {FailKey} »";
        }

        /// Descente complète du couloir par le pilote scripté (Cometa 1), départ en vol à `startAlong` m dans la pente, `startLat` m
        /// de la ligne, `startAgl` m au-dessus du sol, cap sur la pente ; météo du niveau (graine `seed`). Hauteur sol relevée dans
        /// la partie raide (jusqu'à 200 m avant le posé, où commence le replat).
        static DescentResult FlyDescent(float startAlong, float startLat, float startAgl, int seed, bool log)
        {
            var e = StageCatalog.Find("spd_4");
            var site = StageCatalog.SiteOf(e, Region);
            var target = StageCatalog.LandingOf(e, Region).Value;
            var c = Line();
            var w = new Weather(Region, WeatherPreset.ById(e.Preset), seed) { Dynamic = false };
            var spec = WingSpec.Cometa();
            var pg = new Paraglider(spec, Region.Hf, w) { PilotMass = 85f - spec.CanopyMass, LakeLevel = Region.LakeLevel, Obstacles = Layout.Obstacles };
            var s0 = c.At(startAlong, startLat);
            pg.StartInFlight(new Vector3(s0.X, Region.GroundAt(s0.X, s0.Y) + startAgl, s0.Y), site.HeadingDeg * MathF.PI / 180f, 13f);
            var task = StageCatalog.Build(e, target, null, site);
            var pilot = new DescentPilot(c.O, c.F, StageCatalog.SpeedflyTargetM);
            float minAgl = float.MaxValue, maxAgl = 0f, sumAgl = 0f, maxLat = 0f, t = 0f;
            int nAgl = 0, step = 0;
            for (; t < 240f && task.Status == TaskStatus.Running; t += Dt, step++)
            {
                pilot.Step(pg, Region);
                w.Step(Dt);
                pg.Step(Dt);
                task.Update(pg, Dt);
                var pos = TaskRules.PilotXZ(pg);
                float along = c.Along(pos);
                if (pg.CurrentState == Paraglider.State.Flying && along < StageCatalog.SpeedflyTargetM - 200f)
                {
                    float agl = pg.HeightAboveGround();
                    minAgl = MathF.Min(minAgl, agl); maxAgl = MathF.Max(maxAgl, agl);
                    sumAgl += agl; nAgl++;
                    maxLat = MathF.Max(maxLat, MathF.Abs(c.Lat(pos)));
                }
                if (log && (step % 600 == 0 || (along > StageCatalog.SpeedflyTargetM - 150f && step % 60 == 0)))
                    TestContext.WriteLine($"  {t,5:F1} s  dans la pente {along,5:F0} m, écart {c.Lat(pos),4:F0} m, sol {pg.HeightAboveGround(),5:F1} m, vario {pg.Vario,5:F1}, V {pg.Airspeed,4:F1}, {pilot.Mode}, étape {task.Index}");
            }
            var end = TaskRules.PilotXZ(pg);
            return new DescentResult
            {
                Status = task.Status, State = pg.CurrentState, FailKey = task.FailKey, Time = t,
                Miss = Vector2.Distance(end, target), MinAgl = minAgl, MeanAgl = sumAgl / Math.Max(1, nAgl), MaxAgl = maxAgl, MaxLat = maxLat,
                EndAlong = c.Along(end), EndLat = c.Lat(end), LandSlope = MathF.Atan(Region.Hf.Gradient(end.X, end.Y).Length()) * 180f / MathF.PI,
            };
        }

        [Test]
        public void ScriptedSpeedflyPilotFliesTheWholeCorridorAndLandsOnTheSpot()   // niveau 4 : descente près du relief, posé debout dans le rayon du niveau
        {
            var e = StageCatalog.Find("spd_4");
            // Départ en vol juste après l'aire d'envol (54 m dans la pente, 20 m au-dessus du sol), cap sur la pente.
            var r = FlyDescent(54f, 0f, 20f, 1, true);
            TestContext.WriteLine("descente : " + r + $" ; réussite du niveau ({e.LandingRadiusM:F0} m) : {(r.Miss <= e.LandingRadiusM ? "oui" : "non")}");
            Assert.That(r.MinAgl, Is.GreaterThanOrEqualTo(8f), "jamais sous 8 m du sol dans le couloir");
            // 60 m (50 m avant le lot V33-SPEEDFLY-DECO) : la partie mesurée commence désormais par la barre à 45-50°, deux fois plus
            // raide que la finesse oreilles + accélérateur (le pilote y passe à 60-80 m) ; les 232 m réguliers du haut, où il volait
            // à 18-25 m, sont derrière le départ.
            Assert.That(r.MeanAgl, Is.LessThanOrEqualTo(MeanAglMaxM), "près du relief dans la partie raide (60 m en moyenne au plus)");
            Assert.That(r.MaxLat, Is.LessThan(100f), "les virages en S restent dans la bande dégagée et ses abords");
            Assert.AreEqual(Paraglider.State.Landed, r.State, "posé debout (ni crash, ni arbre)");
            Assert.That(r.LandSlope, Is.LessThan(15f), "posé sur terrain presque plat");
            Assert.That(r.Miss, Is.LessThanOrEqualTo(e.LandingRadiusM), "posé dans le rayon du niveau 4");
            Assert.AreEqual(TaskStatus.Succeeded, r.Status, "niveau 4 réussi : " + r.FailKey);
        }

        [TestCase(54f, 15f, 30f, 2)]
        [TestCase(54f, -15f, 20f, 3)]
        [TestCase(90f, 0f, 35f, 4)]
        [TestCase(54f, 0f, 20f, 5)]
        public void ScriptedSpeedflyPilotLandsOnTheSpotFromOtherStarts(float along, float lat, float agl, int seed)   // robustesse : autres départs et météos
        {
            var e = StageCatalog.Find("spd_4");
            var r = FlyDescent(along, lat, agl, seed, false);
            TestContext.WriteLine($"départ {along:F0} m, écart {lat:F0} m, {agl:F0} m sol, graine {seed} : " + r);
            Assert.That(r.MinAgl, Is.GreaterThanOrEqualTo(8f), "jamais sous 8 m du sol dans le couloir");
            Assert.That(r.MeanAgl, Is.LessThanOrEqualTo(MeanAglMaxM), "près du relief dans la partie raide");
            Assert.AreEqual(Paraglider.State.Landed, r.State, "posé debout");
            Assert.That(r.Miss, Is.LessThanOrEqualTo(e.LandingRadiusM), "posé dans le rayon du niveau 4");
        }

        /// <summary>Décollage à pied (lot V33-SPEEDFLY-DECO), comme le jeu : pilote posé 12 m en arrière du départ, voile étalée,
        /// Z tenu (course), S pendant le gonflage si la voile monte trop vite ; Cometa 1, 85 kg, météo du niveau. Renvoie la voile
        /// en vol (ou au sol si l'envol échoue en 15 s) ; `takeoffS` : temps de l'envol.</summary>
        static Paraglider TakeOffOnFoot(StageExercise e, int seed, out Weather w, out float takeoffS, out float airKmh, Action<Paraglider, float> onStep = null)
        {
            var site = StageCatalog.SiteOf(e, Region);
            w = new Weather(Region, WeatherPreset.ById(e.Preset), seed) { Dynamic = false };
            var spec = WingSpec.Cometa();
            var pg = new Paraglider(spec, Region.Hf, w) { PilotMass = 85f - spec.CanopyMass, LakeLevel = Region.LakeLevel, Obstacles = Layout.Obstacles };
            float h = site.HeadingDeg * MathF.PI / 180f;
            float x = site.X - MathF.Sin(h) * 12f, z = site.Z + MathF.Cos(h) * 12f;
            var pos = new Vector3(x, Region.GroundAt(x, z), z);
            Assert.IsTrue(pg.SpreadNow(pos, h) || pg.PrepareLaunch(pos, h), "voile étalée au départ");
            var fc = new FlightControls();
            takeoffS = -1f; airKmh = 0f;
            for (float t = 0f; t < 15f; t += Dt)
            {
                bool temper = pg.CurrentState == Paraglider.State.Inflating && pg.InflationRate > 0.9f;
                fc.Apply(pg, Dt, false, new FlightInput { MoveForward = 1f, BrakesBothKey = temper });
                w.Step(Dt);
                pg.Step(Dt);
                onStep?.Invoke(pg, t);
                if (pg.CurrentState == Paraglider.State.Flying) { takeoffS = t; airKmh = pg.Airspeed * 3.6f; break; }
                if (pg.CurrentState == Paraglider.State.Crashed) break;
            }
            return pg;
        }

        [TestCase(1), TestCase(2)]
        public void OnFootTakeoffThenSlalomGates(int seed)   // niveau 2 depuis le sol : envol, puis les trois balises, sans toucher le sol
        {
            var e = StageCatalog.Find("spd_2");
            var site = StageCatalog.SiteOf(e, Region);
            var pts = StageCatalog.PointsOf(e, Region);
            var task = StageCatalog.Build(e, null, pts, site);
            var pg = TakeOffOnFoot(e, seed, out var w, out float tk, out float air, (p, t) => task.Update(p, Dt));
            TestContext.WriteLine($"envol {tk:F1} s, {air:F0} km/h air");
            Assert.That(tk, Is.InRange(0f, 10f), "envol à pied en moins de 10 s");
            float minAgl = float.MaxValue, t = 0f;
            for (; t < 180f && task.Status == TaskStatus.Running; t += Dt)
            {
                var target = pts[Math.Max(0, Math.Min(task.Index - 1, pts.Count - 1))];
                if (t < 1.5f) { pg.RunInput = 0f; pg.CmdBrakeLeft = pg.CmdBrakeRight = 0f; } else Head(pg, target, 13.6f);
                w.Step(Dt);
                pg.Step(Dt);
                task.Update(pg, Dt);
                Assert.AreEqual(Paraglider.State.Flying, pg.CurrentState, $"en vol jusqu'à la dernière balise ({t:F1} s après l'envol)");
                minAgl = MathF.Min(minAgl, pg.HeightAboveGround());
            }
            TestContext.WriteLine($"slalom depuis le sol : {task.Status} à {t:F1} s, hauteur mini {minAgl:F1} m");
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "les trois balises : " + task.FailKey);
            Assert.That(minAgl, Is.GreaterThan(1f), "pas de contact sol après l'envol");
        }

        [TestCase(1), TestCase(3)]
        public void OnFootTakeoffThenDescentAndLandingOfLevelFour(int seed)   // niveau 4 joué en entier : décollage à pied, descente, posé
        {
            var e = StageCatalog.Find("spd_4");
            var site = StageCatalog.SiteOf(e, Region);
            var target = StageCatalog.LandingOf(e, Region).Value;
            var c = Line();
            var task = StageCatalog.Build(e, target, null, site);
            var pg = TakeOffOnFoot(e, seed, out var w, out float tk, out float air, (p, t) => task.Update(p, Dt));
            TestContext.WriteLine($"envol {tk:F1} s, {air:F0} km/h air");
            Assert.That(tk, Is.InRange(0f, 10f), "envol à pied en moins de 10 s");
            var pilot = new DescentPilot(c.O, c.F, StageCatalog.SpeedflyTargetM);
            float minAgl = float.MaxValue, sumAgl = 0f, t = 0f;
            int nAgl = 0;
            bool landedEarly = false;
            for (; t < 240f && task.Status == TaskStatus.Running; t += Dt)
            {
                pilot.Step(pg, Region);
                if (t < 1.5f) pg.RunInput = 1f;   // les jambes finissent la course
                w.Step(Dt);
                pg.Step(Dt);
                task.Update(pg, Dt);
                float along = c.Along(TaskRules.PilotXZ(pg));
                if (pg.CurrentState != Paraglider.State.Flying && along < StageCatalog.SpeedflyTargetM - 200f) landedEarly = true;
                if (pg.CurrentState == Paraglider.State.Flying && along < StageCatalog.SpeedflyTargetM - 200f)
                {
                    float agl = pg.HeightAboveGround();
                    minAgl = MathF.Min(minAgl, agl); sumAgl += agl; nAgl++;
                }
            }
            var end = TaskRules.PilotXZ(pg);
            float miss = Vector2.Distance(end, target);
            TestContext.WriteLine($"niveau 4 depuis le sol : {task.Status} à {t:F0} s, {pg.CurrentState}, posé à {miss:F1} m du point ; hauteur dans la pente mini {minAgl:F1} m, moyenne {sumAgl / Math.Max(1, nAgl):F0} m ; échec « {task.FailKey} »");
            Assert.IsFalse(landedEarly, "aucun contact sol dans la pente après l'envol");
            Assert.AreEqual(Paraglider.State.Landed, pg.CurrentState, "posé debout");
            Assert.That(miss, Is.LessThanOrEqualTo(e.LandingRadiusM), "posé dans le rayon du niveau 4");
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "niveau 4 réussi : " + task.FailKey);
        }

        [TestCase(1), TestCase(3)]
        public void OnFootTakeoffThenLowPassOfLevelOne(int seed)   // niveau 1 (vol rasant suivi, bug V1) : décollage à pied puis 200 m entre 3 et 30 m du sol
        {
            var e = StageCatalog.Find("spd_1");
            var site = StageCatalog.SiteOf(e, Region);
            var c = Line();
            var task = StageCatalog.Build(e, null, null, site);
            var pg = TakeOffOnFoot(e, seed, out var w, out float tk, out float air, (p, t) => task.Update(p, Dt));
            TestContext.WriteLine($"envol {tk:F1} s, {air:F0} km/h air");
            Assert.That(tk, Is.InRange(0f, 10f), "envol à pied en moins de 10 s");
            var pilot = new DescentPilot(c.O, c.F, StageCatalog.SpeedflyTargetM);
            float minAgl = float.MaxValue, t = 0f;
            for (; t < 240f && task.Status == TaskStatus.Running; t += Dt)
            {
                pilot.Step(pg, Region);
                if (t < 1.5f) pg.RunInput = 1f;
                w.Step(Dt);
                pg.Step(Dt);
                task.Update(pg, Dt);
                if (pg.CurrentState == Paraglider.State.Flying) minAgl = MathF.Min(minAgl, pg.HeightAboveGround());
            }
            TestContext.WriteLine($"niveau 1 depuis le sol : {task.Status} à {t:F0} s, {pg.CurrentState}, hauteur mini {minAgl:F1} m ; échec « {task.FailKey} »");
            Assert.AreEqual(TaskStatus.Succeeded, task.Status, "niveau 1 réussi : " + task.FailKey);
        }
    }
}
