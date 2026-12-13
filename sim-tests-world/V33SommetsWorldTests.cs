using System.Numerics;
using NUnit.Framework;

// v33 « sommets » (monde, révisé) : chaque défi sommet part d'un parking, arrêt de la navette posé exactement sur la dalle, au
// bout de la route ou de la piste (ou au bord du sentier). Le minibus y va (trajet calculé sur le réseau des sentiers, piste
// comprise) et le joueur y descend à pied de la navette.
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class V33SommetsWorldTests
    {
        [Test]
        public void EverySummitHasAParkingStopReachableByTheShuttle()
        {
            var region = TestData.Region;
            var npcs = new Npcs(region);
            var hamlets = new Hamlets(region, npcs);
            var trails = new TrailNetwork(region);
            var shuttle = new Shuttle(region, trails, hamlets);
            foreach (var c in SummitChallenges.All())
            {
                Assert.IsTrue(shuttle.Stops.ContainsKey(c.Start), c.Id + " : parking " + c.Start + " dans la navette");
                var stop = shuttle.Stops[c.Start];
                Assert.Less(Vector2.Distance(new Vector2(stop.Pos.X, stop.Pos.Z), SummitChallenges.StartPos(c)), 0.5f, c.Id + " : parking posé là où prévu");
                Assert.Less(region.TrailDistance(stop.Pos.X, stop.Pos.Z), 12f, c.Id + " : parking au bord de la route ou du sentier");
                var nodeA = trails.NearestNode(region.PoiPosition("saint_aile"));
                var nodeB = trails.NearestNode(stop.Pos);
                Assert.Greater(trails.GetIdPath(nodeA, nodeB).Count, 0, c.Id + " : le réseau relie Saint-Aile au parking");
                Assert.IsNull(region.Poi(c.Start), c.Id + " : pas de lieu en double");
            }
        }

        [Test]
        public void TheMinibusReachesEverySummitParkingInAReasonableTime()
        {
            var region = TestData.Region;
            var npcs = new Npcs(region);
            var hamlets = new Hamlets(region, npcs);
            var trails = new TrailNetwork(region);
            var shuttle = new Shuttle(region, trails, hamlets);
            foreach (var c in SummitChallenges.All())
            {
                var route = shuttle.Route("saint_aile", c.Start);
                Assert.Greater(route.Count, 2, c.Id + " : un vrai trajet depuis Saint-Aile");
                Assert.Less(Vector3.Distance(route[route.Count - 1], shuttle.Stops[c.Start].Pos), 0.5f, c.Id + " : le trajet arrive au parking");
                var list = shuttle.StopList;
                int from = list.FindIndex(s => s.Id == "saint_aile"), to = list.FindIndex(s => s.Id == c.Start);
                var pos = new Vector3[list.Count];
                for (int i = 0; i < list.Count; i++) pos[i] = list[i].Pos;
                var bus = new ShuttleBus(pos, from, (a, b) => shuttle.Route(list[a].Id, list[b].Id), (x, z) => region.Hf.HeightAt(x, z));
                double d = bus.Duration(from, to);
                TestContext.Out.WriteLine($"[v33] navette Saint-Aile → {c.Start} : {d / 60:0.0} min ; à pied ensuite {c.Id}");
                Assert.Less(d, 60 * 60.0, c.Id + " : navette en moins d'une heure depuis Saint-Aile (la vallée est longue)");
            }
        }
    }
}
