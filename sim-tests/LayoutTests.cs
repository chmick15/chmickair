using System;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using ChMickair.Sim.Hud;
using NUnit.Framework;

// Disposition du monde (WorldLayout) et collisions (ObstacleField + Walker) :
// « impossible de passer à travers des objets », à pied comme en vol, et les
// itinéraires balisés ne sont jamais bloqués par le décor.
namespace ChMickair.Sim.Tests
{
    public static class LayoutTestData
    {
        static WorldLayout _layout;
        static Npcs _npcs;
        static Hamlets _hamlets;
        static CableCar _cable;
        static Shuttle _shuttle;

        public static Npcs Npcs => _npcs ??= new Npcs(TestData.Region);
        public static Hamlets Hamlets => _hamlets ??= new Hamlets(TestData.Region, Npcs);
        public static CableCar Cable => _cable ??= new CableCar(TestData.Region);
        public static Shuttle Shuttle => _shuttle ??= new Shuttle(TestData.Region, WorldTestData.Trails, Hamlets);
        public static WorldLayout Layout => _layout ??= Build();

        public static WorldLayout Build()
            => new WorldLayout(TestData.Region, WorldTestData.Trails, Npcs, Hamlets, Cable, Shuttle);

        public static Walker Walker(Vector2 at)
        {
            var w = new Walker(TestData.Region, WorldTestData.Trails) { Obstacles = Layout.Obstacles, FatigueEnabled = false };
            w.Teleport(at);
            return w;
        }
    }

    public class LayoutTests
    {
        static RegionData Region => TestData.Region;
        static WorldLayout Layout => LayoutTestData.Layout;
        const float Dt = WorldTestData.Dt;

        /// Fenêtre d'étude : 3 × 3 km à l'ouest-sud de la vallée, de 450 m à plus de 1 800 m
        /// (feuillus, épicéas, mélèzes : des forêts denses à tous les étages).
        const float WinX0 = -3000f, WinZ0 = -6000f, WinX1 = 0f, WinZ1 = -3000f;

        static List<TreeInstance> TreesIn(float x0, float z0, float x1, float z1)
        {
            var l = new List<TreeInstance>();
            Layout.Forest.CollectIn(x0, z0, x1, z1, l);
            return l;
        }

        static List<TreeInstance> WindowTrees => TreesIn(WinX0, WinZ0, WinX1, WinZ1);

        /// Cellules de la fenêtre dont le couvert est dense (≥ 0,8) et l'altitude entre lo et hi.
        static List<(int ci, int cj)> DenseCells(float lo, float hi)
        {
            var cells = new List<(int, int)>();
            for (int cj = ForestField.CellIndex(WinZ0); cj <= ForestField.CellIndex(WinZ1); cj++)
                for (int ci = ForestField.CellIndex(WinX0); ci <= ForestField.CellIndex(WinX1); ci++)
                {
                    float x = (ci + 0.5f) * ForestField.CellSize, z = (cj + 0.5f) * ForestField.CellSize;
                    float h = Region.Hf.HeightAt(x, z);
                    if (Region.ForestDensity(x, z) >= 0.8f && h >= lo && h <= hi) cells.Add((ci, cj));
                }
            return cells;
        }

        // ---------------------------------------------------------------- disposition

        [Test]
        public void LayoutCounts()
        {
            var L = Layout;
            TestContext.Progress.WriteLine(
                $"Disposition : {L.CountBuildings(BuildingKind.Chalet)} chalets, {L.CountBuildings(BuildingKind.Church)} églises, " +
                $"{L.CountBuildings(BuildingKind.Hut)} abris, {L.CountBuildings(BuildingKind.CableStation)} gares, " +
                $"{L.CountBuildings(BuildingKind.Fountain)} fontaines, {L.Pylons.Count} pylônes, {L.Cables.Count} portées de câble, " +
                $"{L.CountProps(PropKind.BusStop)} arrêts, {L.CountProps(PropKind.Windsock)} manches à air, " +
                $"{L.CountProps(PropKind.SummitCross)} croix, {L.CountProps(PropKind.Signpost)} poteaux, " +
                $"{L.CountProps(PropKind.Waymark)} balises, {L.CountProps(PropKind.Person)} personnages, {L.Obstacles.ShapeCount} formes");
            var trees = WindowTrees;
            var sp = new int[4];
            foreach (var t in trees) sp[(int)t.Species]++;
            var dense = DenseCells(900f, 1700f);
            int denseTrees = 0;
            foreach (var (ci, cj) in dense) denseTrees += L.Forest.Cell(ci, cj).Length;
            float haDense = denseTrees / (dense.Count * ForestField.CellSize * ForestField.CellSize / 10000f);
            TestContext.Progress.WriteLine(
                $"Forêt (fenêtre 3 × 3 km) : {trees.Count} arbres = {trees.Count / 900f:0} /ha en moyenne ; " +
                $"forêt dense 900–1 700 m : {haDense:0} arbres/ha ; épicéas {sp[0]}, mélèzes {sp[1]}, pins {sp[2]}, feuillus {sp[3]}");
            Assert.That(L.CountBuildings(BuildingKind.Church), Is.EqualTo(Region.PoisOfType("village").Count), "une église par village");
            Assert.That(L.CountBuildings(BuildingKind.Chalet), Is.GreaterThan(40), "des dizaines de chalets");
            Assert.That(L.CountBuildings(BuildingKind.Hut), Is.EqualTo(LayoutTestData.Npcs.Ids.Count - 1), "un abri par personnage (dont la boutique de vol libre et l'école), sauf le gardien, logé au refuge (v33)");
            Assert.That(L.CountBuildings(BuildingKind.CableStation), Is.EqualTo(2));
            Assert.That(L.Pylons.Count, Is.EqualTo(LayoutTestData.Cable.Path.Count - 2 + L.Chairs.Sum(c => c.Path.Count - 2)), "pylônes du téléphérique et des télésièges (v33)");
            Assert.That(L.Cables.Count, Is.EqualTo(2 * (LayoutTestData.Cable.Path.Count - 1) + L.Chairs.Sum(c => 2 * (c.Path.Count - 1))), "deux câbles par portée (téléphérique et télésièges)");
            Assert.That(L.CountProps(PropKind.BusStop), Is.EqualTo(LayoutTestData.Shuttle.StopList.Count));
            Assert.That(L.CountProps(PropKind.SummitCross), Is.EqualTo(Region.PoisOfType("summit").Count));
            Assert.That(trees.Count, Is.GreaterThan(50000), "une vraie forêt (des centaines de milliers d'arbres)");
            foreach (var s in sp) Assert.That(s, Is.GreaterThan(100), "les quatre espèces sont présentes");
            Assert.That(L.FountainItems.Count, Is.EqualTo(LayoutTestData.Hamlets.List.Count));
        }

        /// Deux disposition indépendantes (caches vides) donnent les mêmes bâtiments, props et arbres
        /// au bit près ; la forêt ne dépend pas de l'ordre des requêtes (cache vidé ou non).
        [Test]
        public void LayoutIsDeterministic()
        {
            var a = Layout;
            var b = LayoutTestData.Build();
            Assert.That(b.Buildings.Count, Is.EqualTo(a.Buildings.Count));
            Assert.That(b.Props.Count, Is.EqualTo(a.Props.Count));
            Assert.That(b.Obstacles.ShapeCount, Is.EqualTo(a.Obstacles.ShapeCount));
            Assert.That(Hash(b, WinX0, WinZ0, WinX1, WinZ1), Is.EqualTo(Hash(a, WinX0, WinZ0, WinX1, WinZ1)), "mêmes positions au bit près");
            // Ordre inverse, cache vidé entre les deux passes : même forêt.
            var f = new ForestField(Region, null);
            var cells = new List<(int, int)>();
            for (int cj = ForestField.CellIndex(WinZ0); cj <= ForestField.CellIndex(WinZ1); cj += 3)
                for (int ci = ForestField.CellIndex(WinX0); ci <= ForestField.CellIndex(WinX1); ci += 3)
                    cells.Add((ci, cj));
            var first = new List<TreeInstance[]>();
            foreach (var (ci, cj) in cells) first.Add(f.Cell(ci, cj));
            f.ClearCache();
            for (int i = cells.Count - 1; i >= 0; i--)
            {
                var again = f.Cell(cells[i].Item1, cells[i].Item2);
                Assert.That(again.Length, Is.EqualTo(first[i].Length), "même nombre d'arbres par cellule");
                for (int k = 0; k < again.Length; k++)
                    Assert.That(SameTree(again[k], first[i][k]), Is.True, "même arbre au bit près");
            }
        }

        static bool SameTree(TreeInstance a, TreeInstance b)
            => a.Pos == b.Pos && a.Yaw == b.Yaw && a.Species == b.Species && a.Height == b.Height
            && a.TrunkRadius == b.TrunkRadius && a.CrownBase == b.CrownBase && a.CrownRadius == b.CrownRadius && a.Tint == b.Tint;

        static ulong Hash(WorldLayout l, float x0, float z0, float x1, float z1)
        {
            ulong h = 14695981039346656037UL;
            void F(float f)
            {
                h ^= (uint)BitConverter.SingleToInt32Bits(f);
                h *= 1099511628211UL;
            }
            foreach (var b in l.Buildings) { F(b.Pos.X); F(b.Pos.Y); F(b.Pos.Z); F(b.Yaw); F(b.Scale.X); F(b.Scale.Y); }
            foreach (var p in l.Props) { F(p.Pos.X); F(p.Pos.Z); F(p.Yaw); }
            var trees = new List<TreeInstance>();
            l.Forest.CollectIn(x0, z0, x1, z1, trees);
            foreach (var t in trees) { F(t.Pos.X); F(t.Pos.Z); F(t.Height); F(t.CrownRadius); F((float)t.Species); F(t.Tint); }
            return h;
        }

        [Test]
        public void NothingInTheLake()
        {
            foreach (var b in Layout.Buildings)
                Assert.That(Region.Hf.HeightAt(b.Pos.X, b.Pos.Z), Is.GreaterThan(Region.LakeLevel + 0.5f), "bâtiment hors du lac : " + b.Id);
            foreach (var t in WindowTrees)
                Assert.That(t.Pos.Y, Is.GreaterThan(Region.LakeLevel + 25f), "arbre au bord du lac");
            foreach (var p in Layout.Props)
                Assert.That(Region.Hf.HeightAt(p.Pos.X, p.Pos.Z), Is.GreaterThan(Region.LakeLevel), "objet hors du lac : " + p.Id);
        }

        /// Maisons sur replat (pente < 0,18 au centre, comme Godot), pied sous les
        /// quatre coins des murs (jamais de vide dessous), faîtage dans la pente.
        [Test]
        public void HousesOnFlatGround()
        {
            var hf = Region.Hf;
            foreach (var b in Layout.Buildings)
            {
                if (b.Kind != BuildingKind.Chalet) continue;
                Assert.That(hf.Gradient(b.Pos.X, b.Pos.Z).Length(), Is.LessThanOrEqualTo(WorldLayout.MaxHouseGradient), "replat : " + b.Id);
                float c = MathF.Cos(b.Yaw), s = MathF.Sin(b.Yaw);
                foreach (var (lx, lz) in new[] { (4.6f, 6.1f), (-4.6f, 6.1f), (4.6f, -6.1f), (-4.6f, -6.1f) })
                {
                    float x = b.Pos.X + (lx * c + lz * s) * b.Scale.X, z = b.Pos.Z + (-lx * s + lz * c) * b.Scale.Z;
                    Assert.That(b.Pos.Y, Is.LessThan(hf.HeightAt(x, z)), "pied du chalet sous le sol : " + b.Id);
                }
            }
        }

        // ---------------------------------------------------------------- sentiers libres

        static bool BodyHits(Vector2 xz, float margin, out Contact c)
        {
            float g = Region.Hf.HeightAt(xz.X, xz.Y);
            var o = Layout.Obstacles;
            return o.Overlap(new Vector3(xz.X, g + Walker.BodyLow, xz.Y), Walker.BodyRadius + margin, out c)
                || o.Overlap(new Vector3(xz.X, g + Walker.BodyHigh, xz.Y), Walker.BodyRadius + margin, out c);
        }

        /// Aucun bâtiment, arbre, poteau… sur un sentier (le corps du marcheur, élargi
        /// de 0,2 m, passe partout sur l'axe), ni sur un arrêt de navette, une gare,
        /// un lieu, devant un personnage ou sur une gourde de fontaine.
        [Test]
        public void TrailsAndStopsAreClear()
        {
            var bad = new List<string>();
            var segs = new List<(string, Vector2, Vector2)>();
            foreach (var t in Region.Trails)
                for (int k = 0; k + 1 < t.Points.Length; k++) segs.Add((t.Id, t.Points[k], t.Points[k + 1]));
            foreach (var (a, b) in WorldLayout.Connectors(Region, WorldTestData.Trails, LayoutTestData.Shuttle)) segs.Add(("raccord", a, b));
            foreach (var (tid, a, b) in segs)
            {
                int n = Math.Max((int)MathF.Ceiling(Vector2.Distance(a, b)), 1);
                for (int i = 0; i <= n; i++)
                {
                    var p = Vector2.Lerp(a, b, (float)i / n);
                    if (BodyHits(p, 0.2f, out var c) && bad.Count < 20) bad.Add($"{tid} ({p.X:0},{p.Y:0}) : {c.Id}");
                }
            }
            var spots = new List<(string, Vector2)>();
            foreach (var s in LayoutTestData.Shuttle.StopList) spots.Add(("arrêt " + s.Id, SimMath.XZ(s.Pos)));
            spots.Add(("gare aval", SimMath.XZ(LayoutTestData.Cable.Bottom)));
            spots.Add(("gare amont", SimMath.XZ(LayoutTestData.Cable.Top)));
            foreach (var p in Region.Pois) spots.Add(("lieu " + p.Id, new Vector2(p.X, p.Z)));
            foreach (var kv in Layout.FountainItems) spots.Add(("gourde " + kv.Key, SimMath.XZ(kv.Value)));
            foreach (var (name, p) in spots)
                if (BodyHits(p, 0.2f, out var c)) bad.Add($"{name} : {c.Id}");
            Assert.That(bad, Is.Empty, "objets posés sur un sentier ou un point d'arrêt");
        }

        /// Suivi d'itinéraire avec collisions, accéléré ×16 : on arrive, sans jamais
        /// être bloqué par le décor (Saint-Aile → Pic du Cumulus, → Dent de la Brise).
        [Test]
        public void RouteFollowingIsNeverBlocked()
        {
            foreach (var goal in new[] { "pic_cumulus", "dent_brise", "deco_mont_venturi" })
            {
                var w = LayoutTestData.Walker(new Vector2(Region.Poi("saint_aile").X, Region.Poi("saint_aile").Z));
                w.TravelMult = 16f;
                w.AllowSnow = true;
                string arrived = "";
                w.Arrived += id => arrived = id;
                w.FollowRoute(WorldTestData.Trails.RouteToPoi(w.Position, goal), goal);
                int blocked = 0;
                for (int i = 0; i < 400000 && arrived == ""; i++)
                {
                    w.Step(Dt);
                    if (w.Blocked == WalkBlock.Obstacle) blocked++;
                }
                Assert.That(arrived, Is.EqualTo(goal), "arrivé à " + goal);
                Assert.That(blocked, Is.Zero, "jamais bloqué par un objet vers " + goal);
            }
        }

        /// Navette (14 m/s réels, temps ×4 : 0,5 m par tick) : tous les trajets entre arrêts arrivent sans heurt.
        [Test]
        public void ShuttleRoutesAreClear()
        {
            var sh = LayoutTestData.Shuttle;
            foreach (var from in sh.StopList)
            foreach (var to in sh.StopList)
            {
                if (to == from) continue;
                var w = LayoutTestData.Walker(SimMath.XZ(from.Pos));
                w.VehicleSpeed = Shuttle.Speed;
                w.TravelMult = 4f;
                string arrived = "";
                w.Arrived += id => arrived = id;
                w.FollowRoute(sh.Route(from.Id, to.Id), to.Id);
                int hits = 0;
                for (int i = 0; i < 200000 && arrived == ""; i++)
                {
                    w.Step(Dt);
                    if (w.LastContact.Id != null) hits++;
                }
                Assert.That(arrived, Is.EqualTo(to.Id), $"navette {from.Id} → {to.Id} arrivée");
                Assert.That(hits, Is.Zero, $"aucun contact sur le trajet {from.Id} → {to.Id}");
            }
        }

        // ---------------------------------------------------------------- collisions

        static Building SomeHouse()
            => Layout.Buildings.Find(b => b.Kind == BuildingKind.Chalet && b.Group == "saint_aile");

        static Vector2 HouseAxis(Building b, float lx, float lz)
        {
            float c = MathF.Cos(b.Yaw), s = MathF.Sin(b.Yaw);
            return new Vector2(lx * c + lz * s, -lx * s + lz * c);
        }

        /// On marche droit sur une maison, à toutes les vitesses (marche, ×8, navette
        /// accélérée à 240 m/s, soit 2 m par tick) : on s'arrête contre le mur, sans
        /// jamais le traverser, et le blocage est signalé.
        [Test]
        public void CannotWalkThroughHouse()
        {
            var b = SomeHouse();
            var side = HouseAxis(b, 1f, 0f);   // +x local : un long pan
            var c = SimMath.XZ(b.Pos);
            foreach (float mult in new[] { 1f, 8f, 50f, 0f })
            {
                var w = LayoutTestData.Walker(c + side * 16f * b.Scale.X);
                if (mult > 0f) w.SpeedMult = mult;
                else
                {
                    w.VehicleSpeed = 240f;
                    w.FollowRoute(new List<Vector3> { new Vector3(c.X, 0, c.Y) - new Vector3(side.X, 0, side.Y) * 30f }, "x");
                }
                bool blocked = false;
                for (int i = 0; i < 4000; i++)
                {
                    if (mult > 0f) w.InputDir = -side;
                    w.Step(Dt);
                    blocked |= w.Blocked == WalkBlock.Obstacle;
                    float along = Vector2.Dot(SimMath.XZ(w.Position) - c, side);
                    Assert.That(along, Is.GreaterThan(4.6f * b.Scale.X + Walker.BodyRadius - 0.05f), $"traversée du mur (×{mult}) au tick {i}");
                }
                Assert.That(blocked, "blocage signalé (×" + mult + ")");
                Assert.That(w.LastContact.Kind, Is.EqualTo(ObstacleKind.Building));
            }
        }

        /// En marchant en biais contre un mur, on glisse le long (pas d'arrêt sec).
        [Test]
        public void SlidesAlongWall()
        {
            var b = SomeHouse();
            var side = HouseAxis(b, 1f, 0f);
            var along = HouseAxis(b, 0f, 1f);
            var c = SimMath.XZ(b.Pos);
            var start = c + side * (4.6f * b.Scale.X + 1f) - along * 4f;
            var w = LayoutTestData.Walker(start);
            w.InputDir = Vector2.Normalize(-side + along);   // 45° vers le mur
            for (int i = 0; i < 600; i++) w.Step(Dt);   // 5 s
            var d = SimMath.XZ(w.Position) - start;
            Assert.That(Vector2.Dot(d, along), Is.GreaterThan(3f), $"glissé le long du mur ({Vector2.Dot(d, along):0.0} m)");
            Assert.That(Vector2.Dot(SimMath.XZ(w.Position) - c, side), Is.GreaterThan(4.6f * b.Scale.X + 0.25f), "toujours dehors");
            Assert.That(w.Blocked, Is.Not.EqualTo(WalkBlock.Obstacle), "glisser n'est pas être bloqué");
        }

        /// On ne traverse pas un tronc d'arbre (ni sa couronne basse).
        [Test]
        public void CannotWalkThroughTree()
        {
            int tested = 0;
            foreach (var t in WindowTrees)
            {
                if (Region.Hf.Gradient(t.Pos.X, t.Pos.Z).Length() > 0.3f) continue;
                // Arbre isolé (aucun autre à moins de 8 m) : on vérifie le tronc, pas les voisins.
                var around = new List<TreeInstance>();
                Layout.Forest.CollectIn(t.Pos.X - 8f, t.Pos.Z - 8f, t.Pos.X + 8f, t.Pos.Z + 8f, around);
                if (around.Count > 1) continue;
                var c = SimMath.XZ(t.Pos);
                var start = c + new Vector2(t.CrownRadius + 3f, 0f);
                if (BodyHits(start, 0.1f, out _)) continue;
                var w = LayoutTestData.Walker(start);
                w.SpeedMult = 20f;
                for (int i = 0; i < 1200; i++)
                {
                    w.InputDir = new Vector2(-1f, 0f);
                    w.Step(Dt);
                    Assert.That(Vector2.Distance(SimMath.XZ(w.Position), c), Is.GreaterThan(t.TrunkRadius + Walker.BodyRadius - 0.05f), "traversée d'un tronc");
                }
                Assert.That(w.Position.X, Is.GreaterThan(c.X - 0.5f), "resté du bon côté de l'arbre");
                if (++tested == 20) break;
            }
            Assert.That(tested, Is.EqualTo(20));
        }

        /// Les câbles du téléphérique sont détectés par un balayage (parapente qui
        /// les croise à 15 m/s, en un seul tick ou en un grand pas).
        [Test]
        public void CableDetectedBySweep()
        {
            var o = Layout.Obstacles;
            var span = Layout.Cables[Layout.Cables.Count / 4];
            var mid = (span.A + span.B) * 0.5f;
            var dir = Vector3.Normalize(span.B - span.A);
            var across = Vector3.Normalize(Vector3.Cross(dir, Vector3.UnitY));
            Assert.That(o.SweepSphere(mid + across * 20f, mid - across * 20f, 0.5f, out float t, out var c), "croisement du câble");
            Assert.That(c.Kind, Is.EqualTo(ObstacleKind.Cable));
            Assert.That(t, Is.InRange(0.3f, 0.5f));
            Assert.That(o.SweepSphere(mid + Vector3.UnitY * 0.2f + across * 0.06f, mid + Vector3.UnitY * 0.2f - across * 0.06f, 0.2f, out _, out c), "pas d'un tick (15 m/s)");
            Assert.That(o.SweepSphere(mid + Vector3.UnitY * 5f, mid + Vector3.UnitY * 5f + dir * 30f, 0.5f, out _, out _), Is.False, "5 m au-dessus : libre");
        }

        /// Formes exactes : distance à une boîte tournée, un cône, une capsule.
        [Test]
        public void ShapesAreExact()
        {
            var f = new ObstacleField();
            int o = f.AddOwner("box");
            f.AddBox(o, ObstacleKind.Building, new Vector3(0, 5, 0), MathF.PI / 6f, new Vector3(2, 5, 4));
            int k = f.AddOwner("cone");
            f.AddFrustum(k, ObstacleKind.Tree, new Vector3(50, 0, 0), 3f, 2f, 0f, 14f);
            int cap = f.AddOwner("cap");
            f.AddCapsule(cap, ObstacleKind.Cable, new Vector3(0, 30, -500), new Vector3(0, 30, 500), 0.05f);
            f.Build();
            // Boîte : face +x locale à 2 m du centre → (cos 30°, 0, −sin 30°) × 2.
            var n = new Vector3(MathF.Cos(MathF.PI / 6f), 0, -MathF.Sin(MathF.PI / 6f));
            Assert.That(f.Overlap(new Vector3(0, 5, 0) + n * 2.4f, 0.5f, out var c), "contact face de boîte");
            Assert.AreEqual(0.1f, c.Depth, 1e-4f);
            Assert.That(Vector3.Distance(c.Normal, n), Is.LessThan(1e-4f));
            Assert.That(f.Overlap(new Vector3(0, 5, 0) + n * 2.6f, 0.5f, out _), Is.False);
            // Cône : à mi-hauteur (y = 8), rayon 1,5 ; surface inclinée.
            Assert.That(f.Overlap(new Vector3(51.5f, 8, 0), 0.01f, out c) && c.Kind == ObstacleKind.Tree);
            Assert.That(f.Overlap(new Vector3(52.2f, 8, 0), 0.5f, out _), Is.False, "hors du cône (distance 0,7·cos)");
            Assert.That(f.Overlap(new Vector3(50, 14.4f, 0), 0.5f, out _), Is.True, "au-dessus de la pointe");
            Assert.That(f.Overlap(new Vector3(50, 1.4f, 0), 0.5f, out _), Is.False, "sous la couronne");
            // Capsule de 1 km rangée dans la grille sur toute sa longueur.
            Assert.That(f.Overlap(new Vector3(0.3f, 30, 412f), 0.3f, out c) && c.Id == "cap");
            // Balayage rapide à travers la boîte : t exact.
            Assert.That(f.SweepSphere(new Vector3(-20, 5, 0), new Vector3(20, 5, 0), 0.5f, out float t, out _));
            float expect = (20f - (2f / MathF.Cos(MathF.PI / 6f)) - 0.5f / MathF.Cos(MathF.PI / 6f)) / 40f;
            Assert.AreEqual(expect, t, 0.02f);
            // Départ au contact : on peut s'éloigner, pas s'enfoncer.
            var touch = new Vector3(0, 5, 0) + n * 2.45f;
            Assert.That(f.SweepSphere(touch, touch + n, 0.5f, out _, out _), Is.False, "s'éloigner d'un mur");
            Assert.That(f.SweepSphere(touch, touch - n, 0.5f, out t, out _) && t == 0f, "s'enfoncer est refusé");
        }

        /// Cailloux du sol : fonction pure de la case (le rendu les retrouve partout),
        /// assez petits pour être enjambés (pas des obstacles).
        [Test]
        public void GroundRocksAreSmallAndStable()
        {
            var p = Region.Poi("pic_cumulus");
            int ci = (int)MathF.Floor(p.X / WorldLayout.RockCell), cj = (int)MathF.Floor(p.Z / WorldLayout.RockCell);
            int n = 0;
            for (int j = cj - 40; j <= cj + 40; j++)
                for (int i = ci - 40; i <= ci + 40; i++)
                {
                    if (!WorldLayout.GroundRock(Region, i, j, out var r)) continue;
                    Assert.That(WorldLayout.GroundRock(Region, i, j, out var r2) && r2.Pos == r.Pos, "même caillou à chaque appel");
                    float top = r.Pos.Y + 0.3f * r.Scale - Region.Hf.HeightAt(r.Pos.X, r.Pos.Z);
                    Assert.That(top, Is.LessThan(Walker.BodyLow - Walker.BodyRadius), "caillou franchissable");
                    n++;
                }
            Assert.That(n, Is.GreaterThan(50), "des cailloux au sommet");
        }

        // ---------------------------------------------------------------- forêt procédurale

        /// Forêt dense (couvert ≥ 0,8, 900–1 700 m) : 300 à 600 arbres par hectare, comme une forêt alpine.
        [Test]
        public void DenseForestHasRealDensity()
        {
            var cells = DenseCells(900f, 1700f);
            Assert.That(cells.Count, Is.GreaterThan(200), "assez de forêt dense pour mesurer");
            long n = 0;
            foreach (var (ci, cj) in cells) n += Layout.Forest.Cell(ci, cj).Length;
            float perHa = n / (cells.Count * ForestField.CellSize * ForestField.CellSize / 10000f);
            Assert.That(perHa, Is.InRange(300f, 600f), "arbres par hectare en forêt dense");
            // Couronnes jointives : la somme des surfaces de couronne couvre le sol (chevauchements compris).
            double crown = 0;
            foreach (var (ci, cj) in cells)
                foreach (var t in Layout.Forest.Cell(ci, cj)) crown += Math.PI * t.CrownRadius * t.CrownRadius;
            float cover = (float)(crown / (cells.Count * ForestField.CellSize * ForestField.CellSize));
            TestContext.Progress.WriteLine($"Forêt dense : {perHa:0} arbres/ha, couverture des couronnes {cover:0.00}");
            Assert.That(cover, Is.GreaterThan(1.0f), "couronnes jointives (couvert fermé)");
        }

        /// Étagement : feuillus en bas, épicéas au milieu, mélèzes et pins cembro en haut ; limite des arbres.
        [Test]
        public void SpeciesFollowAltitude()
        {
            int low = 0, lowB = 0, mid = 0, midS = 0, high = 0, highLP = 0, above = 0, total = 0;
            float maxH = 0f;
            foreach (var t in WindowTrees)
            {
                total++;
                float h = t.Pos.Y;
                maxH = Math.Max(maxH, h);
                if (h < 1000f) { low++; if (t.Species == TreeSpecies.Broadleaf) lowB++; }
                else if (h < 1700f) { mid++; if (t.Species == TreeSpecies.Spruce) midS++; }
                else if (h < 2200f) { high++; if (t.Species == TreeSpecies.Larch || t.Species == TreeSpecies.Pine) highLP++; }
                if (h > ForestField.TreeLine) above++;
            }
            TestContext.Progress.WriteLine($"Étages : <1000 m {low} arbres ({lowB} feuillus) ; 1000–1700 m {mid} ({midS} épicéas) ; " +
                                           $"1700–2200 m {high} ({highLP} mélèzes/cembros) ; au-dessus de la limite {above} ; max {maxH:0} m");
            Assert.That((float)lowB / low, Is.GreaterThan(0.6f), "feuillus dominants sous 1 000 m");
            Assert.That((float)midS / mid, Is.GreaterThan(0.3f), "épicéas à l'étage montagnard");
            Assert.That((float)highLP / high, Is.GreaterThan(0.6f), "mélèzes et cembros à l'étage supérieur");
            Assert.That((float)above / total, Is.LessThan(0.01f), "arbres isolés seulement au-dessus de la limite");
            Assert.That(maxH, Is.LessThan(ForestField.TreeLine + 250f), "aucun arbre au-dessus de la limite");
        }

        /// Aucun arbre sur un sentier : le tronc (ou la couronne basse) reste à plus de 1 m de l'axe.
        [Test]
        public void NoTreeOnTrail()
        {
            var seen = new HashSet<(float, float)>();
            var near = new List<TreeInstance>();
            int checkedTrees = 0;
            foreach (var t in Region.Trails)
                for (int k = 0; k < t.Points.Length; k += 2)
                {
                    var p = t.Points[k];
                    var buf = new List<TreeInstance>();
                    Layout.Forest.CollectIn(p.X - 30f, p.Y - 30f, p.X + 30f, p.Y + 30f, buf);
                    foreach (var tr in buf)
                    {
                        if (!seen.Add((tr.Pos.X, tr.Pos.Z))) continue;
                        checkedTrees++;
                        float footR = tr.CrownBase < WorldLayout.TreeCrownClearance ? tr.CrownRadius : tr.TrunkRadius;
                        float d = WorldTestData.Trails.DistanceToTrail(tr.Pos.X, tr.Pos.Z);
                        Assert.That(d, Is.GreaterThan(footR + 1f), $"arbre sur un sentier en ({tr.Pos.X:0},{tr.Pos.Z:0})");
                    }
                }
            TestContext.Progress.WriteLine($"Sentiers : {checkedTrees} arbres proches vérifiés.");
            Assert.That(checkedTrees, Is.GreaterThan(500), "des arbres le long des sentiers");
        }

        /// Chaque arbre est dans la borne de couronne utilisée par les requêtes.
        [Test]
        public void CrownsWithinQueryBound()
        {
            foreach (var t in WindowTrees)
                Assert.That(t.CrownRadius, Is.LessThanOrEqualTo(ForestField.MaxCrownRadius), "couronne plus large que la borne");
        }

        /// Génération d'une cellule : pas de coût exagéré (ordre de grandeur de quelques µs).
        [Test]
        public void ForestCellGenerationIsFast()
        {
            var f = new ForestField(Region, null);
            var sw = Stopwatch.StartNew();
            int n = 0, trees = 0;
            for (int cj = ForestField.CellIndex(WinZ0); cj < ForestField.CellIndex(WinZ1); cj++)
                for (int ci = ForestField.CellIndex(WinX0); ci < ForestField.CellIndex(WinX1); ci++)
                {
                    trees += f.Generate(ci, cj).Length;
                    n++;
                }
            sw.Stop();
            double us = sw.Elapsed.TotalMilliseconds * 1000.0 / n;
            TestContext.Progress.WriteLine($"Génération : {us:0.0} µs par cellule (fenêtre 3 km, {trees} arbres).");
            Assert.That(us, Is.LessThan(60.0), "génération d'une cellule");
        }

        /// Total de la région (lent : toutes les cellules). Lancer avec --where "test == ..." ou -e.
        [Test, Explicit("calcul long : nombre total d'arbres effectifs de la région")]
        public void ForestFullCount()
        {
            var f = new ForestField(Region, AcceptAllTrees);
            var hf = Region.Hf;
            int i0 = ForestField.CellIndex(hf.OriginX), i1 = ForestField.CellIndex(hf.OriginX + hf.SizeM);
            int j0 = ForestField.CellIndex(hf.OriginZ), j1 = ForestField.CellIndex(hf.OriginZ + hf.SizeM);
            long total = 0, sumSpecies = 0;
            var sp = new long[4];
            double crownArea = 0;
            var sw = Stopwatch.StartNew();
            for (int cj = j0; cj <= j1; cj++)
                for (int ci = i0; ci <= i1; ci++)
                    foreach (var t in f.Generate(ci, cj))
                    {
                        total++;
                        sp[(int)t.Species]++;
                        crownArea += Math.PI * t.CrownRadius * t.CrownRadius;
                    }
            sumSpecies = sp[0] + sp[1] + sp[2] + sp[3];
            double area = (double)hf.SizeM * hf.SizeM;
            TestContext.Progress.WriteLine(
                $"Région entière : {total} arbres effectifs ({total / (area / 10000.0):0.0} /ha en moyenne sur {area / 1e6:0} km²), " +
                $"épicéas {sp[0]}, mélèzes {sp[1]}, pins {sp[2]}, feuillus {sp[3]} ; couverture des couronnes {crownArea / area:0.00} ; " +
                $"{sw.Elapsed.TotalSeconds:0.0} s.");
            Assert.That(sumSpecies, Is.EqualTo(total));
        }

        static bool AcceptAllTrees(TreeInstance t) => true;

        // ---------------------------------------------------------------- performance

        /// Requêtes Overlap en forêt et au village : cible < 2 µs (M1).
        [Test]
        public void QueryPerformance()
        {
            var o = Layout.Obstacles;
            var rng = new Rng(7);
            var pts = new Vector3[4096];
            var trees = WindowTrees;
            for (int i = 0; i < pts.Length; i++)
            {
                // Moitié près d'arbres, moitié près de maisons.
                Vector3 p;
                if (i % 2 == 0)
                {
                    var t = trees[rng.Randi(trees.Count)];
                    p = t.Pos + new Vector3(rng.RandfRange(-6, 6), rng.RandfRange(0, 12), rng.RandfRange(-6, 6));
                }
                else
                {
                    var b = Layout.Buildings[rng.Randi(Layout.Buildings.Count)];
                    p = b.Pos + new Vector3(rng.RandfRange(-12, 12), rng.RandfRange(0, 10), rng.RandfRange(-12, 12));
                }
                pts[i] = p;
            }
            int hits = 0;
            for (int i = 0; i < pts.Length; i++) if (o.Overlap(pts[i], 0.3f, out _)) hits++;   // chauffe
            double best = double.MaxValue;
            const int N = 400000;
            for (int rep = 0; rep < 5; rep++)
            {
                var sw = Stopwatch.StartNew();
                for (int i = 0; i < N; i++) if (o.Overlap(pts[i & 4095], 0.3f, out _)) hits++;
                sw.Stop();
                best = Math.Min(best, sw.Elapsed.TotalMilliseconds * 1000.0 / N);
            }
            double bestSweep = double.MaxValue;
            for (int rep = 0; rep < 5; rep++)
            {
                var sw = Stopwatch.StartNew();
                for (int i = 0; i < N / 4; i++)
                {
                    var p = pts[i & 4095];
                    o.SweepSphere(p, p + new Vector3(0.5f, 0, 0.3f), 0.3f, out _, out _);
                }
                sw.Stop();
                bestSweep = Math.Min(bestSweep, sw.Elapsed.TotalMilliseconds * 1000.0 / (N / 4));
            }
            TestContext.Progress.WriteLine($"Overlap (forêt et bâtiments) : {best * 1000:0} ns / requête ; SweepSphere (0,6 m) : {bestSweep * 1000:0} ns ({hits} contacts)");
            // Budgets vérifiés en build optimisé (-c Release) : le build Debug n'est pas représentatif.
#if DEBUG
            TestContext.Progress.WriteLine("Build Debug : budgets non vérifiés (lancer dotnet test -c Release).");
#else
            Assert.That(best, Is.LessThan(2.0), "Overlap < 2 µs");
            Assert.That(bestSweep, Is.LessThan(10.0), "SweepSphere < 10 µs");
#endif
        }
    }
}

// Lot 1 de l'interface (v31) : instruments « à la demande » du vol, modes essentiel / complet / masqué, et apparition
// et fondu des freins, de l'accélérateur, du cadran G et de la carte GPS (HudLayout, calcul pur).
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class HudFlightRevealTests
    {
        [Test]
        public void BrakesAppearAboveTenPercentOnly()
        {
            Assert.IsFalse(FlightReveal.Brakes(0.05f, 0.09f), "sous 10 % : rien");
            Assert.IsTrue(FlightReveal.Brakes(0.12f, 0f), "frein gauche tiré");
            Assert.IsTrue(FlightReveal.Brakes(0f, 0.5f), "frein droit tiré");
        }

        [Test]
        public void BarsAppearWhenSpeedbarOrShiftUsed()
        {
            Assert.IsFalse(FlightReveal.Bars(0f, 0.05f), "sellette légère : pas de barre");
            Assert.IsTrue(FlightReveal.Bars(0.3f, 0f), "accélérateur enfoncé");
            Assert.IsTrue(FlightReveal.Bars(0f, -0.4f), "sellette décalée");
        }

        [Test]
        public void GDialAppearsAboveOnePointFiveG()
        {
            Assert.IsFalse(FlightReveal.GLoad(1.4f));
            Assert.IsTrue(FlightReveal.GLoad(1.6f));
        }

        [Test]
        public void GpsAppearsNearWaypointOrLanding()
        {
            Assert.IsFalse(FlightReveal.GpsNeeded(false, 100f, true, 800f), "pas de repère, loin du sol");
            Assert.IsTrue(FlightReveal.GpsNeeded(true, 1200f, true, 800f), "repère à 1,2 km");
            Assert.IsFalse(FlightReveal.GpsNeeded(true, 3000f, true, 800f), "repère trop loin");
            Assert.IsTrue(FlightReveal.GpsNeeded(false, 0f, true, 60f), "approche du posé");
        }

        [Test]
        public void RevealStaysThreeSecondsThenFadesOut()
        {
            var t = new RevealTimer();
            t.Update(0.05f, true);
            Assert.IsTrue(t.Shown, "visible tout de suite");
            t.Update(0.3f, true);
            Assert.IsTrue(t.Alpha >= 0.99f, "pleine après le fondu d'entrée");
            t.Update(0.3f, false);
            Assert.IsTrue(t.Alpha >= 0.99f, "encore pleine après la condition");
            t.Update(2.5f, false);
            Assert.IsTrue(t.Alpha >= 0.99f, "encore pleine à 2,85 s");
            t.Update(0.4f, false);
            Assert.IsTrue(t.Alpha < 1f && t.Alpha > 0f, "en fondu");
            t.Update(0.6f, false);
            Assert.IsFalse(t.Shown, "éteint après le fondu de 0,5 s");
        }

        [Test]
        public void HideIsImmediate()
        {
            var t = new RevealTimer();
            t.Update(1f, true);
            t.Hide();
            Assert.AreEqual(0f, t.Alpha);
            Assert.IsFalse(t.Shown);
        }

        [Test]
        public void HudModesCycleEssentialCompleteMasked()
        {
            Assert.AreEqual(HudModes.Essential, 0, "défaut : essentiel");
            Assert.AreEqual(HudModes.Complete, HudModes.Next(HudModes.Essential));
            Assert.AreEqual(HudModes.Masked, HudModes.Next(HudModes.Complete));
            Assert.AreEqual(HudModes.Essential, HudModes.Next(HudModes.Masked));
        }
    }
}
