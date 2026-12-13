using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

// Portage de game/tests/test_region.gd (Jalon 1 : relief, région, sentiers,
// marcheur) et de la partie monde de game/tests/test_hikefly.gd (Jalon 4),
// plus l'horloge à pas fixe (game/tests/test_runner.gd). Mêmes seuils.
namespace ChMickair.Sim.Tests
{
    /// Réseau de sentiers partagé (construit une seule fois).
    public static class WorldTestData
    {
        static TrailNetwork _trails;
        public static TrailNetwork Trails => _trails ??= new TrailNetwork(TestData.Region);
        public const float Dt = 1f / 120f;

        static Dictionary<string, string[]> _strings;

        /// Traduction depuis game/i18n/strings.csv (colonnes : clé, fr, en, es).
        public static string Translate(string key, string lang)
        {
            if (_strings == null)
            {
                _strings = new Dictionary<string, string[]>();
                var d = new System.IO.DirectoryInfo(AppContext.BaseDirectory);
                while (d != null && !System.IO.Directory.Exists(System.IO.Path.Combine(d.FullName, "game"))) d = d.Parent;
                foreach (var line in System.IO.File.ReadAllLines(System.IO.Path.Combine(d.FullName, "game/i18n/strings.csv")))
                {
                    var cols = line.Split(',');
                    if (cols.Length >= 4) _strings[cols[0]] = cols;
                }
            }
            int col = Array.IndexOf(_strings["keys"], lang);
            return _strings[key][col];
        }

        public static Walker FlatWalker()
        {
            var r = TestData.Region;
            var w = new Walker(r, Trails);
            var p = r.Poi("saint_aile");
            w.Teleport(new Vector2(p.X, p.Z));
            return w;
        }
    }

    public class WorldTests
    {
        static RegionData Region => TestData.Region;
        static TrailNetwork Trails => WorldTestData.Trails;
        const float Dt = WorldTestData.Dt;

        // ---------------------------------------------------------------- relief

        /// Les sommets de la grille sont restitués exactement, et l'interpolation
        /// est continue de part et d'autre de la diagonale des triangles.
        [Test]
        public void HeightfieldExact()
        {
            var data = new float[] { 0, 10, 20, 5, 15, 40, 9, 3, 7 };
            var hf = Heightfield.FromArrays(0, 0, 10, 3, data);
            for (int j = 0; j < 3; j++)
                for (int i = 0; i < 3; i++)
                    Assert.That(MathF.Abs(hf.HeightAt(i * 10f, j * 10f) - data[j * 3 + i]), Is.LessThan(0.01f), "altitudes exactes aux sommets");
            float a = hf.HeightAt(4.999f, 5f), b = hf.HeightAt(5.001f, 5f);
            Assert.That(MathF.Abs(a - b), Is.LessThan(0.05f), $"continu sur la diagonale ({a} / {b})");
            var g = hf.Gradient(2f, 2f);
            Assert.That(Vector2.Distance(g, new Vector2(1f, 0.5f)), Is.LessThan(1e-5f), $"pente du triangle ({g})");
        }

        [Test]
        public void RegionDataIsValid()
        {
            // ADR-029 : relief fin 6,25 m (3841²) sur 24 × 24 km ; grille grossière 25 m (961²) conservée.
            Assert.That(Region.Coarse.N == 961 && Region.Coarse.Spacing == 25f, "région : grille grossière 25 m");
            Assert.That(Region.Hf.N == 3841 && Region.Hf.Spacing == 6.25f && Region.Hf.SizeM == 24000f, "région : relief fin 6,25 m sur 24 × 24 km");
            var takeoffs = Region.PoisOfType("takeoff");
            var secrets = takeoffs.FindAll(p => p.Secret);
            Assert.That(takeoffs.Count >= 5 && secrets.Count >= 2, $"région : {takeoffs.Count} décollages dont {secrets.Count} secrets");
            foreach (var p in Region.Pois)
            {
                Assert.That(Region.Hf.HeightAt(p.X, p.Z), Is.GreaterThan(Region.LakeLevel + 2f), "aucun lieu sous le niveau du lac : " + p.Id);
                // Décollages : 10° à 33°. La borne de 17° était le critère de la cuisson des décollages générés
                // (game/tools/bake_region.gd, _snap_to_takeoff) ; les sites posés à la main en v26 sont plus doux par
                // conception (pente-école des Prés 10,6°, décollage acro 14,9°, comme les pentes-écoles réelles, 10-15°).
                if (p.Type == "takeoff")
                    Assert.That(p.SlopeDeg, Is.InRange(10f, 33f), "décollages entre 10° et 33° de pente : " + p.Id);
            }
        }

        // ---------------------------------------------------------------- sentiers

        [Test]
        public void TrailNetworkRoutes()
        {
            var missing = new List<string>();
            foreach (var p in Region.Pois)
                if (!p.Secret && !Trails.HasRoute(p.Id)) missing.Add(p.Id);
            Assert.That(missing, Is.Empty, "tous les lieux non secrets sont reliés");
            var start = Region.PoiPosition("saint_aile");
            var path = Trails.RouteToPoi(start, "pic_cumulus");
            var st = TrailNetwork.GetPathStats(path);
            Assert.That(path.Count > 10 && st.AscentM > 2000f, $"Saint-Aile → Pic du Cumulus : {st.LengthM / 1000f:0.0} km, D+ {st.AscentM:0} m");
            Assert.That(Trails.IsOnTrail(start.X, start.Z), "le village est sur un sentier");
            float t = TrailNetwork.HikingTimeHours(4000f, 600f, 0f);
            Assert.AreEqual(2.5f, t, 1e-5f, "temps DIN 33466 : 4 km / D+ 600 m = 2 h 30");
        }

        [Test]
        public void TrailNetworkHelpers()
        {
            // Le chemin A* est continu (nœuds voisins), sans doublon, et la distance au
            // sentier est nulle sur un nœud ; un lieu secret n'a pas d'itinéraire.
            var start = Region.PoiPosition("saint_aile");
            int n = Trails.NearestNode(start);
            Assert.That(n, Is.GreaterThanOrEqualTo(0));
            var np = Trails.NodePosition(n);
            Assert.That(Trails.DistanceToTrail(np.X, np.Z), Is.LessThan(0.01f));
            Assert.That(float.IsPositiveInfinity(Trails.DistanceToTrail(1e6f, 1e6f)));
            Assert.That(Trails.RouteToPoi(start, "secret_corniche"), Is.Empty);
            var ids = Trails.GetIdPath(n, Trails.NearestNode(Region.PoiPosition("deco_alpages")));
            Assert.That(ids.Count, Is.GreaterThan(2));
            Assert.That(new HashSet<int>(ids).Count, Is.EqualTo(ids.Count));
            Assert.That(Trails.GetIdPath(n, n), Is.EqualTo(new List<int> { n }));
            Assert.AreEqual("2 h 30", TrailNetwork.FormatDuration(2.5f));
            Assert.AreEqual("5 min", TrailNetwork.FormatDuration(0.01f));
            Assert.AreEqual("45 min", TrailNetwork.FormatDuration(0.75f));
        }

        // ---------------------------------------------------------------- marcheur

        [Test]
        public void WalkerToblerSpeed()
        {
            float v = Walker.ToblerSpeed(0f) * 3.6f;
            Assert.That(MathF.Abs(v - 5.04f), Is.LessThan(0.01f), $"Tobler : 5,04 km/h sur le plat ({v:0.00})");
            float up = Walker.ToblerSpeed(0.3f) * 3.6f;
            float down = Walker.ToblerSpeed(-0.05f) * 3.6f;
            Assert.That(up, Is.LessThan(2f), "Tobler : < 2 km/h en montée à 17°");
            Assert.AreEqual(6f, down, 1e-5f, "Tobler : 6 km/h en légère descente");
        }

        [Test]
        public void WalkerBlockedBySteepWall()
        {
            // Cherche une paroi > 45° loin des sentiers et essaie de la gravir.
            bool found = false;
            for (float x = -11000f; x < 11000f && !found; x += 250f)
                for (float z = -11000f; z < 11000f && !found; z += 250f)
                {
                    var g = Region.Hf.Gradient(x, z);
                    if (g.Length() > 1.3f && Trails.DistanceToTrail(x, z) > 50f)
                    {
                        var w = new Walker(Region, Trails);
                        w.Teleport(new Vector2(x, z));
                        w.InputDir = Vector2.Normalize(g);   // droit dans la pente, vers le haut
                        var before = w.Position;
                        w.Step(Dt);
                        // Arrêté dans la pente (il ne grimpe pas au-delà de 45° dans le sens du pas) ; il peut glisser le long du bord.
                        float run = new Vector2(w.Position.X - before.X, w.Position.Z - before.Z).Length();
                        Assert.That(w.Blocked == WalkBlock.Steep, "bloqué face à une paroi > 45° hors sentier");
                        Assert.That(run < 1e-4f || (w.Position.Y - before.Y) / run <= 1f + 1e-3f, "le pas ne grimpe pas au-delà de 45°");
                        found = true;
                    }
                }
            Assert.That(found, "terrain : il existe des parois > 45°");
        }

        [Test]
        public void WalkerFatigue()
        {
            var w = WorldTestData.FlatWalker();
            w.FollowRoute(Trails.RouteToPoi(w.Position, "deco_alpages"), "deco_alpages");
            for (int i = 0; i < 120 * 2400; i++) w.Step(Dt);   // 40 min de marche dont la montée
            double afterClimb = w.Energy;
            Assert.That(afterClimb < 1.0 && w.AscentM > 50.0, $"l'énergie baisse en montée ({afterClimb * 100:0} %, D+ {w.AscentM:0} m)");
            w.StopRoute();
            w.InputDir = Vector2.Zero;
            for (int i = 0; i < 120 * 120; i++) w.Step(Dt);    // 2 min de pause
            Assert.That(w.Energy, Is.GreaterThan(afterClimb), "l'énergie remonte à l'arrêt");
            var w2 = WorldTestData.FlatWalker();
            w2.FatigueEnabled = false;
            w2.FollowRoute(Trails.RouteToPoi(w2.Position, "deco_alpages"), "deco_alpages");
            for (int i = 0; i < 120 * 600; i++) w2.Step(Dt);
            Assert.AreEqual(1.0, w2.Energy, "fatigue désactivée : énergie constante");
        }

        [Test]
        public void WalkerDeterminism()
        {
            var a = WorldTestData.FlatWalker();
            var b = WorldTestData.FlatWalker();
            for (int i = 0; i < 6000; i++)
            {
                var d = new Vector2(MathF.Cos(i * 0.001f), MathF.Sin(i * 0.0013f));
                a.InputDir = d;
                b.InputDir = d;
                a.Step(Dt);
                b.Step(Dt);
            }
            Assert.AreEqual(a.StateHash(), b.StateHash(), "mêmes entrées → même état");
        }

        /// Critère de validation du Jalon 1 : marcher d'un point A à un point B.
        /// Saint-Aile → Décollage des Alpages en suivant le sentier, vitesse réaliste.
        [Test]
        public void WalkAToB()
        {
            var w = WorldTestData.FlatWalker();
            string arrived = "";
            w.Arrived += id => arrived = id;
            var path = Trails.RouteToPoi(w.Position, "deco_alpages");
            var st = TrailNetwork.GetPathStats(path);
            float din = TrailNetwork.HikingTimeHours(st.LengthM, st.AscentM, st.DescentM);
            w.FollowRoute(path, "deco_alpages");
            int ticks = 0;
            while (arrived == "" && ticks < 120 * 3600 * 4)
            {
                w.Step(Dt);
                ticks++;
            }
            float hours = ticks / 120f / 3600f;
            var end = Region.PoiPosition("deco_alpages");
            Assert.That(arrived == "deco_alpages" && Vector3.Distance(w.Position, end) < 2f, "A → B : Décollage des Alpages atteint");
            Assert.That(hours > din * 0.6f && hours < din * 1.6f,
                $"A → B : {TrailNetwork.FormatDuration(hours)} de marche simulée (panneau DIN : {TrailNetwork.FormatDuration(din)})");
        }

        // ---------------------------------------------------------------- horloge

        /// 10 s de jeu à 30, 60, 144 ou 47,3 FPS → 1200 ticks (± 1) et, à nombre de
        /// ticks égal, exactement le même état de simulation.
        [Test]
        public void FixedStepIndependentOfFramerate()
        {
            var byTick = new Dictionary<long, ulong>();
            foreach (double fps in new[] { 30.0, 60.0, 144.0, 47.3 })
            {
                var clock = new SimClock();
                var w = WorldTestData.FlatWalker();
                w.InputDir = new Vector2(0.6f, -0.8f);
                clock.Ticked += (_, dt) => w.Step(dt);
                int frames = (int)Math.Round(10.0 * fps);
                for (int i = 0; i < frames; i++) clock.Advance(1.0 / fps);
                Assert.That(Math.Abs(clock.Tick - 1200), Is.LessThanOrEqualTo(1), $"10 s à {fps} FPS = {clock.Tick} ticks");
                Assert.That(clock.Alpha, Is.InRange(0f, 1f));
                if (byTick.TryGetValue(clock.Tick, out ulong h)) Assert.AreEqual(h, w.StateHash(), "même nombre de ticks → état identique");
                byTick[clock.Tick] = w.StateHash();
            }
        }

        [Test]
        public void SpiralOfDeathGuard()
        {
            var clock = new SimClock();
            int steps = clock.Advance(5.0);   // frame énorme (onglet en arrière-plan)
            Assert.AreEqual(SimClock.MaxStepsPerFrame, steps, "garde-fou : max ticks par frame");
            Assert.That(clock.DroppedSteps, Is.GreaterThan(0));
            clock.Paused = true;
            Assert.AreEqual(0, clock.Advance(1.0));
            clock.Reset();
            Assert.AreEqual(0L, clock.Tick);
        }

        // ---------------------------------------------------------------- Jalon 4 : monde

        [Test]
        public void CableCarRide()
        {
            var cc = new CableCar(Region);
            var inv = new Inventory();
            Assert.AreEqual("", cc.CanBoard(cc.BoardPoint(true), inv), "fermé sans forfait");
            inv.Add("cable_pass");
            Assert.AreEqual("up", cc.CanBoard(cc.BoardPoint(true), inv), "on embarque avec le forfait, sur le quai");
            Assert.AreEqual("down", cc.CanBoard(cc.BoardPoint(false), inv), "et à la gare amont");
            for (int k = 4; k < 196; k++)
            {
                var p = cc.PointAt(cc.Length * k / 200f);
                Assert.That(p.Y, Is.GreaterThan(Region.Hf.HeightAt(p.X, p.Z) + 5f),
                    $"la cabine reste au-dessus du relief ({cc.Length:0} m de câble, {cc.Top.Y - cc.Bottom.Y:0} m de D+)");
            }
            // Le joueur attend la prochaine cabine (approche, arrêt à quai, embarquement), puis part.
            cc.Board(true);
            float wait = 0f;
            while (!cc.Riding && wait < 180f) { cc.Step(Dt); wait += Dt; }
            Assert.That(cc.Riding, Is.True, "une cabine finit par s'arrêter au quai");
            float maxWait = cc.Spacing / CableCar.CableSpeed + 2f * CableCar.DockDistance / CableCar.CableSpeed + CableCar.BoardTime + 1f;
            Assert.That(wait, Is.LessThanOrEqualTo(maxWait), "attente au plus d'un intervalle entre cabines, arrêt et embarquement compris");
            float t = 0f;
            while (!cc.Step(Dt) && t < 2000f) t += Dt;
            Assert.That(cc.Phase, Is.EqualTo(CablePhase.Alighting), "arrivée : la cabine s'arrête à la gare d'arrivée");
            Assert.That(t, Is.GreaterThan(cc.Length / CableCar.CableSpeed - 1f).And.LessThan(cc.Length / CableCar.CableSpeed + 15f),
                "trajet (accélération et ralentissement compris)");
            Assert.That(cc.Arrival(), Is.EqualTo(cc.Top));
        }

        [Test]
        public void CableLoopCarriesRiderAsOneOfItsCabins()
        {
            var cc = new CableCar(Region);
            Assert.That(cc.Cabins % 2, Is.EqualTo(0), "une moitié de cabines par voie");
            Assert.That(MathF.Abs(cc.Spacing - CableCar.CableCabinSpacing), Is.LessThan(0.3f * CableCar.CableCabinSpacing), "écart entre cabines");
            cc.Board(false);
            for (int i = 0; i < 120 * 60 && !cc.Riding; i++) cc.Step(Dt);
            Assert.That(cc.Riding, Is.True);
            // Accélérer la boucle accélère toutes les cabines ensemble : le joueur reste l'une d'elles,
            // il ne peut dépasser aucune cabine et il n'y a pas de cabine fantôme.
            float[] mults = { 1f, 4f, 16f, 1f };
            for (int step = 0; cc.Riding && step < 400000; step++)
            {
                cc.SpeedMult = mults[(step / 3000) % mults.Length];
                cc.Step(Dt);
                if (step % 97 != 0 || !cc.Riding) continue;
                var me = cc.CabinPosition();
                float best = float.MaxValue;
                for (int i = 0; i < cc.Cabins; i++) best = MathF.Min(best, Vector3.Distance(me, cc.CabinAt(i, out _)));
                Assert.That(best, Is.LessThan(0.01f), $"la cabine du joueur n'est pas une cabine de la boucle (pas {step})");
            }
            Assert.That(cc.Riding, Is.False, "arrivée en haut");
            Assert.AreEqual(cc.Bottom, cc.Arrival(), "voie descendante : arrivée à la gare aval");
        }

        [Test]
        public void StationDeckIsClimbedByItsRamp()
        {
            var cc = new CableCar(Region);
            var inv = new Inventory();
            inv.Add("cable_pass");
            float deck = cc.Bottom.Y + CableCar.PlatformHeight;
            Assert.That(cc.DeckLevel(SimMath.XZ(cc.Bottom)), Is.EqualTo(deck), "le quai est à 0,5 m au-dessus du sol de la gare");
            Assert.That(float.IsNegativeInfinity(cc.DeckLevel(SimMath.XZ(cc.Bottom) + new Vector2(0f, 60f))), "hors du quai : pas de plancher");
            // Depuis la rampe (côté câble) : on monte sur le quai et on peut embarquer.
            var fwd = SimMath.SafeNormalize(new Vector2(cc.DirAt(0f).X, cc.DirAt(0f).Z));
            var side = new Vector2(-fwd.Y, fwd.X);
            var centre = SimMath.XZ(cc.Bottom);
            var w = new Walker(Region, WorldTestData.Trails) { FatigueEnabled = false, DeckLevel = cc.DeckLevel };
            w.Teleport(centre + fwd * 16f + side * 0.5f);
            Assert.That(w.Position.Y, Is.LessThan(deck - 0.2f), "au pied de la rampe, sur le sol");
            bool onDeck = false;
            for (int i = 0; i < 120 * 60 && !onDeck; i++)
            {
                w.InputDir = SimMath.SafeNormalize(centre - SimMath.XZ(w.Position));
                w.Step(Dt);
                onDeck = w.Position.Y > deck - 0.01f;
                if (w.Blocked == WalkBlock.Steep) break;
            }
            Assert.That(onDeck, Is.True, "le quai se monte par la rampe");
            Assert.That(w.Blocked, Is.Not.EqualTo(WalkBlock.Steep), "pas de bond sur le bord du quai");
            for (int i = 0; i < 120 * 30 && Vector2.Distance(SimMath.XZ(w.Position), centre) > 2f; i++)
            {
                w.InputDir = SimMath.SafeNormalize(centre - SimMath.XZ(w.Position));
                w.Step(Dt);
            }
            Assert.AreEqual("up", cc.CanBoard(w.Position, inv), "on embarque depuis le quai");
        }

        [Test]
        public void SnowAndCrampons()
        {
            var inv = new Inventory();
            foreach (bool crampons in new[] { false, true })
            {
                var w = new Walker(Region, Trails);
                if (crampons) inv.Add("crampons");
                inv.ApplyToWalker(w);
                w.SpeedMult = 8f;
                var dc = Region.Poi("deco_cumulus");
                w.Teleport(new Vector2(dc.X, dc.Z));
                w.FollowRoute(Trails.RouteToPoi(w.Position, "pic_cumulus"), "pic_cumulus");
                bool arrived = false;
                w.Arrived += _ => arrived = true;
                bool snow = false;
                for (int i = 0; i < 120 * 3600; i++)
                {
                    w.Step(Dt);
                    snow = snow || w.Blocked == WalkBlock.Snow;
                    if (arrived || (snow && !crampons)) break;
                }
                if (crampons) Assert.That(arrived, "avec crampons : on atteint le Pic du Cumulus (3 091 m)");
                else Assert.That(snow && !arrived, $"sans crampons : bloqué par la neige au-dessus de {Walker.SnowLine} m");
            }
        }

        [Test]
        public void HamletsAndShuttle()
        {
            var npcs = new Npcs(Region);
            var hamlets = new Hamlets(Region, npcs);
            foreach (var h in hamlets.List)
            {
                var p = h.Pos;
                float tilt = 0f;
                foreach (var o in new[] { new Vector2(8, 0), new Vector2(-8, 0), new Vector2(0, 8), new Vector2(0, -8) })
                    tilt = MathF.Max(tilt, MathF.Abs(Region.Hf.HeightAt(p.X + o.X, p.Z + o.Y) - p.Y));
                Assert.That(p.Y >= Region.LakeLevel + 2f && tilt <= 5f, $"hameau {h.Id} au sec et sur replat (pente {tilt:0.0} m)");
            }
            Assert.That(hamlets.List.Count, Is.GreaterThanOrEqualTo(4));
            var shuttle = new Shuttle(Region, Trails, hamlets);
            Assert.AreEqual("saint_aile", shuttle.NearestStop(shuttle.Stops["saint_aile"].Pos), "arrêt trouvé à Saint-Aile");
            var path = shuttle.Route("saint_aile", "granges");
            var w = new Walker(Region, Trails);
            var a = shuttle.Stops["saint_aile"].Pos;
            w.Teleport(new Vector2(a.X, a.Z));
            w.VehicleSpeed = Shuttle.Speed;
            w.TravelMult = 4f;   // temps ×4 (réglage du joueur) : la vitesse affichée reste réelle
            bool arrived = false;
            w.Arrived += id => arrived = id == "shuttle:granges";
            w.FollowRoute(path, "shuttle:granges");
            double e0 = w.Energy;
            float t = 0f;
            while (!arrived && t < 600f)
            {
                w.Step(Dt);
                t += Dt;
            }
            var b = shuttle.Stops["granges"].Pos;
            Assert.That(arrived && new Vector2(w.Position.X - b.X, w.Position.Z - b.Z).Length() < 5f && w.Energy == e0,
                $"navette Saint-Aile → Les Granges : {t:0} s, sans fatigue");
        }

        [Test]
        public void PolesAndCoinText()
        {
            var w = new Walker(Region, Trails) { HasPoles = true, ClimbDrainMult = 0.85f };
            // Un point en pente franche : on monte, puis on descend.
            var p = Region.PoiPosition("deco_alpages");
            w.Teleport(new Vector2(p.X, p.Z));
            var g = Vector2.Normalize(Region.Hf.Gradient(p.X, p.Z));
            w.InputDir = g;
            w.Step(Dt);
            bool up = w.UsingPoles;
            w.InputDir = -g;
            w.Step(Dt);
            Assert.That(up && !w.UsingPoles, "bâtons : sortis en montée, rangés en descente");
            foreach (var lang in new[] { "fr", "en", "es" })
            {
                Func<string, string> tr = k => WorldTestData.Translate(k, lang);
                string one = TextFormat.Coins(1, tr), two = TextFormat.Coins(2, tr);
                Assert.That(one.Contains("1") && one != two.Replace("2", "1"), $"pièce au singulier : « {one} » / « {two} »");
            }
            Assert.AreEqual("1:01:05", TextFormat.Duration(3665.9));
            Assert.AreEqual("850 m", TextFormat.Km(850f));
            Assert.AreEqual("1.2 km", TextFormat.Km(1234f));
        }

        [Test]
        public void TravelSkipAndSpeedUp()
        {
            var w = new Walker(Region, Trails);
            var a = Region.PoiPosition("saint_aile");
            w.Teleport(new Vector2(a.X, a.Z));
            string got = "";
            w.Arrived += id => got = id;
            w.FollowRoute(Trails.RouteToPoi(w.Position, "deco_alpages"), "deco_alpages");
            double t = w.SkipRoute();
            var b = Region.PoiPosition("deco_alpages");
            Assert.That(got == "deco_alpages" && new Vector2(w.Position.X - b.X, w.Position.Z - b.Z).Length() < 30f,
                "trajet sauté : arrivé au Décollage des Alpages");
            Assert.That(w.AscentM > 400.0 && w.Energy < 1.0 && t > 1800.0,
                $"trajet sauté : D+ {w.AscentM:0} m, énergie {w.Energy * 100:0} %, durée {TextFormat.Duration(t)} comptés");
            // Accélération ×4 sur un itinéraire : on va 4 fois plus vite.
            var w2 = new Walker(Region, Trails);
            w2.Teleport(new Vector2(a.X, a.Z));
            w2.FollowRoute(Trails.RouteToPoi(w2.Position, "deco_alpages"), "deco_alpages");
            w2.Step(Dt);
            float v1 = w2.Speed;
            w2.TravelMult = 4f;
            w2.Step(Dt);
            Assert.That(MathF.Abs(w2.Speed / v1 - 4f), Is.LessThan(0.3f), $"itinéraire accéléré ×4 : {v1:0.0} → {w2.Speed:0.0} m/s");
        }

        /// Critère du Jalon 4 (partie monde) : montée à pied Saint-Aile → Décollage des
        /// Alpages, puis retour à pied au village (le vol est testé côté Flight/).
        [Test]
        public void HikeUpAndWalkBack()
        {
            var w = new Walker(Region, Trails) { SpeedMult = 8f };
            var sa = Region.Poi("saint_aile");
            w.Teleport(new Vector2(sa.X, sa.Z));
            w.FollowRoute(Trails.RouteToPoi(w.Position, "deco_alpages"), "deco_alpages");
            bool atTakeoff = false;
            w.Arrived += _ => atTakeoff = true;
            for (int i = 0; i < 120 * 1200 && !atTakeoff; i++) w.Step(Dt);
            Assert.That(atTakeoff, $"Hike & Fly : montée à pied jusqu'au décollage (D+ {w.AscentM:0} m)");
            var w2 = new Walker(Region, Trails) { SpeedMult = 8f };
            w2.Teleport(SimMath.XZ(w.Position));
            w2.FollowRoute(Trails.RouteToPoi(w2.Position, "saint_aile"), "saint_aile");
            bool home = false;
            w2.Arrived += _ => home = true;
            for (int i = 0; i < 120 * 600 && !home; i++) w2.Step(Dt);
            Assert.That(home, "Hike & Fly : retour à pied au village — boucle bouclée");
            Assert.That(w2.DescentM, Is.GreaterThan(400.0));
        }
    }
}
