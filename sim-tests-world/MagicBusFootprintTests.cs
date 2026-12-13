using System;
using System.Collections.Generic;
using System.Numerics;
using ChMickair.Sim;
using NUnit.Framework;

// v33 : empreinte du bus magique contre le décor (BusFootprint) sur la vraie région : le bus posé au bord d'un talus
// (vallée du Mickair, pente grimpable) doit pouvoir avancer ; sinon il reste bloqué au premier pas.
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class MagicBusFootprintTests
    {
        static RegionData Region => TestData.Region;
        static WorldLayout _layout;
        static CableCar _cable;
        static WorldLayout Layout
        {
            get
            {
                if (_layout != null) return _layout;
                var npcs = new Npcs(Region);
                var hamlets = new Hamlets(Region, npcs);
                _cable = new CableCar(Region);
                var shuttle = new Shuttle(Region, WorldTestData.Trails, hamlets);
                _layout = new WorldLayout(Region, WorldTestData.Trails, npcs, hamlets, _cable, shuttle);
                return _layout;
            }
        }

        [Test]
        public void V33BusSetOffFromTheSpawnOnTheRealSlope()
        {
            // Régression : à 4,5 km du centre, un pas de 0,15 mm est arrondi à zéro en float ; le bus ne prenait jamais de
            // vitesse (il se croyait arrêté par un obstacle). Il doit partir et monter la pente.
            var w = new Walker(Region, WorldTestData.Trails) { Obstacles = Layout.Obstacles, DeckLevel = _cable.DeckLevel, FatigueEnabled = false };
            var at = new Vector2(-4542.029f, -2100.591f);
            var up = new Vector2(-0.8544319f, -0.5195635f);
            float h = MathF.Atan2(up.X, -up.Y);
            w.Teleport(at);
            var spot = at + new Vector2(MathF.Cos(h), MathF.Sin(h)) * 3.5f;
            var bus = new MagicBus();
            bus.Summon(spot, h);
            Assert.That(bus.Board(), Is.True);
            var start = bus.Pos;
            for (int i = 0; i < 6 * 120; i++)
                bus.Drive(1f / 120f, 1f, 0f, false, (x, z) => w.Ground(new Vector2(x, z)),
                          (a, b) => BusFootprint.Move(w, a, b, bus.Dir));
            Assert.That(Vector2.Distance(start, bus.Pos), Is.GreaterThan(5f), "le bus avance sur la pente (6 s de gaz)");
            Assert.That(bus.Speed, Is.GreaterThan(1f), "il prend de la vitesse");
        }
    }
}
