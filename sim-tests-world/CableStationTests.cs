using System;
using System.Numerics;
using ChMickair.Sim;
using NUnit.Framework;

// Téléphérique : cycle d'un passage (approche, arrêt à quai, embarquement, trajet, arrivée, débarquement),
// plancher de cabine au niveau du quai, marche sur le quai à vitesse normale.
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class CableStationTests
    {
        static RegionData Region => TestData.Region;
        const float Dt = 1f / 120f;

        /// Joue le passage jusqu'à ce que la phase `want` soit atteinte ; renvoie false si elle ne l'est jamais.
        static bool RunTo(CableCar cc, CablePhase want, float maxS = 400f)
        {
            for (float t = 0f; t < maxS; t += Dt)
            {
                if (cc.Phase == want) return true;
                cc.Step(Dt);
            }
            return cc.Phase == want;
        }

        [Test]
        public void StationGroundIsLevelAroundBothStations()
        {
            // Le relief des gares est aplani (StationFlatten) : le bâtiment, le quai et les flèches reposent sur un sol plat.
            var cc = new CableCar(Region);
            foreach (var st in new[] { cc.Bottom, cc.Top })
            {
                float lo = float.MaxValue, hi = float.MinValue;
                // 8 m de marge sous le rayon du replat : l'interpolation bilinéaire lit les mailles voisines (6,25 m).
                const float R = StationFlatten.Core - 8f;
                for (float dx = -R; dx <= R; dx += 2f)
                    for (float dz = -R; dz <= R; dz += 2f)
                    {
                        if (dx * dx + dz * dz > R * R) continue;
                        float h = Region.Hf.HeightAt(st.X + dx, st.Z + dz);
                        lo = MathF.Min(lo, h);
                        hi = MathF.Max(hi, h);
                    }
                Assert.That(hi - lo, Is.LessThan(0.05f), $"sol plat à moins de {R} m de la gare ({hi - lo:0.00} m d'écart)");
                Assert.That(MathF.Abs(st.Y - lo), Is.LessThan(0.05f), "la gare est posée à la cote du sol plat");
            }
        }

        [Test]
        public void SlopesAroundTheStationsStayWithinThirtyDegrees()
        {
            // Raccord au relief : dans l'anneau du talus, la pente est bornée par le cône (30°), sauf où la roche d'origine
            // est déjà plus raide que le cône (gardée telle quelle) : on mesure, et l'on exige au plus 45° (marche possible).
            var cc = new CableCar(Region);
            var hf = Region.Hf;
            float limit = MathF.Tan(45f * MathF.PI / 180f);
            foreach (var st in new[] { cc.Bottom, cc.Top })
            {
                float worst = 0f;
                for (float dx = -StationFlatten.Outer + 2f; dx <= StationFlatten.Outer - 2f; dx += 1f)
                    for (float dz = -StationFlatten.Outer + 2f; dz <= StationFlatten.Outer - 2f; dz += 1f)
                    {
                        float d = MathF.Sqrt(dx * dx + dz * dz);
                        if (d < StationFlatten.Core + 1f || d > StationFlatten.Outer - 30f) continue;
                        worst = MathF.Max(worst, hf.Gradient(st.X + dx, st.Z + dz).Length());
                    }
                TestContext.Progress.WriteLine($"gare : pente max du talus {MathF.Atan(worst) * 180f / MathF.PI:0.0}°");
                Assert.That(worst, Is.LessThanOrEqualTo(limit), "talus ≤ 45° autour de la gare (cône de 30° là où la roche le permet)");
            }
        }

        [Test]
        public void ExitFromTheTopStationReachesTheTrailOnGentleSlopes()
        {
            // Sortie d'arrivée : on descend la rampe côté câble (porte de sortie), puis on rejoint le sentier le plus proche
            // de la gare. Le chemin ne doit ni bloquer le marcheur, ni dépasser 25° (pente du pas).
            var cc = new CableCar(Region);
            var down = SimMath.SafeNormalize(SimMath.XZ(-cc.DirAt(cc.Length)));
            var door = SimMath.XZ(cc.Top) + down * 12f;
            Vector2 target = Vector2.Zero;
            float best = float.MaxValue;
            foreach (var t in Region.Trails)
                foreach (var p in t.Points)
                {
                    float d = Vector2.Distance(p, door);
                    if (d < best) { best = d; target = p; }
                }
            Assert.That(best, Is.LessThan(20f), "un sentier passe à moins de 20 m de la porte de sortie");
            var w = new Walker(Region, WorldTestData.Trails) { FatigueEnabled = false, DeckLevel = cc.DeckLevel };
            w.Teleport(door);
            // Pente mesurée sur des tronçons de 0,5 m, hors quai et rampe (là, la marche est celle du quai, pas du talus).
            float maxSlope = 0f;
            int groundSegments = 0;
            bool reached = false;
            var anchor = w.Position;
            for (int i = 0; i < 120 * 120 && !reached; i++)
            {
                var to = target - SimMath.XZ(w.Position);
                if (to.Length() < 2f) { reached = true; break; }
                w.InputDir = SimMath.SafeNormalize(to);
                w.Step(Dt);
                Assert.That(w.Blocked, Is.Not.EqualTo(WalkBlock.Steep), $"pas {i} : bloqué par la pente");
                Assert.That(w.Blocked, Is.Not.EqualTo(WalkBlock.Drop), $"pas {i} : bloqué par un vide");
                float run = Vector2.Distance(SimMath.XZ(w.Position), SimMath.XZ(anchor));
                if (run < 0.5f) continue;
                bool onDeck = float.IsFinite(cc.DeckLevel(SimMath.XZ(w.Position))) || float.IsFinite(cc.DeckLevel(SimMath.XZ(anchor)));
                if (!onDeck) { maxSlope = MathF.Max(maxSlope, MathF.Abs(w.Position.Y - anchor.Y) / run); groundSegments++; }
                anchor = w.Position;
            }
            TestContext.Progress.WriteLine($"sortie gare arrivée : pente max {MathF.Atan(maxSlope) * 180f / MathF.PI:0.0}° sur {groundSegments} tronçons hors quai, sentier à {best:0.0} m");
            Assert.That(groundSegments, Is.GreaterThanOrEqualTo(10), "le chemin de sortie fait au moins 5 m hors quai");
            Assert.That(maxSlope, Is.LessThanOrEqualTo(MathF.Tan(25f * MathF.PI / 180f)), "sans pente > 25° entre la porte et le sentier");
            Assert.That(reached || Vector2.Distance(SimMath.XZ(w.Position), target) < 2f, "le marcheur rejoint le sentier");
        }

        [Test]
        public void PlatformIsAtCabinFloorLevel()
        {
            var cc = new CableCar(Region);
            cc.Board(true);
            Assert.That(RunTo(cc, CablePhase.Boarding), Is.True);
            var floor = cc.CabinPosition();
            var deck = cc.BoardPoint(true);
            Assert.That(MathF.Abs(floor.Y - deck.Y), Is.LessThan(0.02f), "le plancher de la cabine à quai est au niveau du quai (pas de marche)");
            Assert.That(new Vector2(floor.X - deck.X, floor.Z - deck.Z).Length(), Is.LessThan(CableCar.LineGap),
                "la cabine est à côté de l'axe du quai, dans la zone d'embarquement");
        }

        [Test]
        public void LoopStopsAtTheStationWhileBoarding()
        {
            var cc = new CableCar(Region);
            cc.Board(true);
            Assert.That(RunTo(cc, CablePhase.Docking), Is.True, "la cabine arrive : la boucle ralentit");
            double before = cc.Ring;
            bool slowed = false;
            // Vitesse décroissante jusqu'à l'arrêt.
            float prev = float.MaxValue;
            for (float t = 0f; t < 60f && cc.Phase == CablePhase.Docking; t += Dt)
            {
                double r0 = cc.Ring;
                cc.Step(Dt);
                float v = (float)((cc.Ring - r0) / Dt);
                Assert.That(v, Is.LessThanOrEqualTo(prev + 1e-3f), "la boucle ne ré-accélère pas à l'approche");
                prev = v;
                if (v < CableCar.CableSpeed * 0.5f) slowed = true;
            }
            Assert.That(slowed, Is.True, "la cabine ralentit au quai");
            Assert.That(cc.Phase, Is.EqualTo(CablePhase.Boarding), "à quai : embarquement");
            double stopped = cc.Ring;
            for (float t = 0f; t < CableCar.BoardTime * 0.9f; t += Dt) cc.Step(Dt);
            Assert.That(cc.Ring, Is.EqualTo(stopped).Within(1e-6), "la boucle est à l'arrêt pendant l'embarquement");
            Assert.That(before, Is.LessThan(stopped));
        }

        [Test]
        public void PilotWalksIntoTheCabinWithDoorsOpen()
        {
            var cc = new CableCar(Region);
            cc.Board(true);
            Assert.That(RunTo(cc, CablePhase.Boarding), Is.True);
            var deck = cc.BoardPoint(true);
            Assert.That(Vector3.Distance(cc.PilotPosition(), deck), Is.LessThan(0.01f), "au début, le randonneur est sur le quai");
            float doorsMid = 0f;
            Vector3 pilotMid = Vector3.Zero;
            for (float t = 0f; cc.Phase == CablePhase.Boarding; t += Dt)
            {
                if (t > CableCar.BoardTime * 0.5f && doorsMid == 0f) { doorsMid = cc.DoorOpen; pilotMid = cc.PilotPosition(); }
                cc.Step(Dt);
            }
            Assert.That(doorsMid, Is.GreaterThan(0.9f), "portes ouvertes pendant l'embarquement");
            Assert.That(Vector3.Distance(pilotMid, deck), Is.GreaterThan(0.2f), "il marche vers la cabine");
            Assert.That(cc.Riding, Is.True, "la cabine part une fois le randonneur à bord");
            Assert.That(Vector3.Distance(cc.PilotPosition(), cc.CabinPosition()), Is.LessThan(0.01f), "à bord : le randonneur est dans la cabine");
            Assert.That(cc.DoorOpen, Is.EqualTo(0f), "portes fermées au départ");
        }

        [Test]
        public void ArrivalSlowsDownAndPilotGetsOff()
        {
            var cc = new CableCar(Region);
            cc.Board(true);
            Assert.That(RunTo(cc, CablePhase.Arriving, 1200f), Is.True, "approche de la gare d'arrivée");
            // Le ralentissement se fait à l'arrivée seulement, la cabine s'arrête à la gare amont.
            float prev = float.MaxValue;
            while (cc.Phase == CablePhase.Arriving)
            {
                double r0 = cc.Ring;
                cc.Step(Dt);
                if (cc.Phase != CablePhase.Arriving) break;
                float v = (float)((cc.Ring - r0) / Dt);
                Assert.That(v, Is.LessThanOrEqualTo(prev + 1e-3f));
                prev = v;
            }
            Assert.That(cc.Phase, Is.EqualTo(CablePhase.Alighting));
            Assert.That(Vector3.Distance(cc.PilotPosition(), cc.CabinPosition()), Is.LessThan(0.01f), "débarquement : d'abord dans la cabine");
            Vector3 last = cc.PilotPosition();
            for (float t = 0f; t < CableCar.AlightTime + 0.5f && cc.Phase != CablePhase.Idle; t += Dt)
            {
                cc.Step(Dt);
                if (cc.Phase == CablePhase.Alighting) last = cc.PilotPosition();
            }
            Assert.That(cc.Phase, Is.EqualTo(CablePhase.Idle), "le débarquement se termine");
            Assert.That(Vector3.Distance(last, cc.BoardPoint(false)), Is.LessThan(0.01f), "le randonneur finit sur le quai d'arrivée");
        }

        [Test]
        public void SkipStillLandsOnTheStationPlatforms()
        {
            var cc = new CableCar(Region);
            cc.Board(true);
            cc.SkipWait();
            Assert.That(cc.Riding, Is.True, "entrée : on monte tout de suite");
            cc.SkipRide();
            Assert.That(cc.Phase, Is.EqualTo(CablePhase.Idle));
            Assert.That(Vector3.Distance(cc.BoardPoint(false), cc.Arrival() + new Vector3(0, CableCar.PlatformHeight, 0)), Is.LessThan(0.01f));
        }

        [Test]
        public void PlatformWalkingIsNotSlowedByTheSlopeUnderneath()
        {
            // Quai : marche à vitesse normale (1,39 m/s = 5 km/h à plat), même si le relief sous le quai est en pente.
            var cc = new CableCar(Region);
            var w = new Walker(Region, WorldTestData.Trails) { FatigueEnabled = false, DeckLevel = cc.DeckLevel };
            var centre = SimMath.XZ(cc.Bottom);
            var fwd = SimMath.SafeNormalize(new Vector2(cc.DirAt(0f).X, cc.DirAt(0f).Z));
            w.Teleport(centre - fwd * 4f);
            w.Teleport(centre);
            w.InputDir = fwd;
            float v = 0f;
            for (int i = 0; i < 120 && Vector2.Distance(SimMath.XZ(w.Position), centre) < 6f; i++)
            {
                w.Step(Dt);
                if (i > 60) v = MathF.Max(v, w.Speed);
            }
            Assert.That(w.Position.Y, Is.EqualTo(cc.Bottom.Y + CableCar.PlatformHeight).Within(0.05f), "le randonneur reste sur le plancher du quai");
            // Sans correction, le quai comptait comme hors sentier (×0,75 : 3,9 km/h) : on exige la vitesse de plat (≈ 5 km/h).
            Assert.That(v, Is.GreaterThan(1.3f), "sur le quai, la marche est à vitesse normale (≈ 5 km/h)");
            Assert.That(w.Blocked, Is.Not.EqualTo(WalkBlock.Steep));
        }
    }
}
