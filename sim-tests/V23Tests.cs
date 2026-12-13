using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using NUnit.Framework;
using ChMickair.Sim;

// v23 : code secret « bicicleta » saisi dans Réglages (sans casse ni accents), navette à vitesse réelle (profil de vitesse,
// rampes, temps accéléré explicite), textes FR/EN/ES des nouveaux écrans.
namespace ChMickair.Sim.Tests
{
    [Category("V23")]
    public class V23Tests
    {
        const float Dt = WorldTestData.Dt;

        // ---------------------------------------------------------------- code secret

        [TestCase("bicicleta")]
        [TestCase("BICICLETA")]
        [TestCase("Bicicleta")]
        [TestCase("  bicicleta  ")]
        [TestCase("bicícletà")]
        [TestCase("BICICLÉTA")]
        [TestCase("bicicleta!")]   // v27 : la ponctuation en bordure ne compte pas
        public void TheBikeCodeIgnoresCaseAndAccents(string typed)
        {
            Assert.That(SecretCode.Check(typed), Is.EqualTo(SecretCodeResult.Bicycle), $"« {typed} » débloque le vélo");
        }

        [TestCase("")]
        [TestCase(null)]
        [TestCase("bicycle")]
        [TestCase("bicicletas")]
        [TestCase("bici cleta")]
        [TestCase("bici-cleta")]
        [TestCase("vélo")]
        [TestCase("e")]
        public void AnyOtherTextIsAnUnknownCode(string typed)
        {
            Assert.That(SecretCode.Check(typed), Is.EqualTo(SecretCodeResult.Unknown), $"« {typed} » : code inconnu");
        }

        [Test]
        public void NormalizeFoldsFrenchAndSpanishAccents()
        {
            Assert.AreEqual("aeiouc n", SecretCode.Normalize("àéîôùç ñ"), "lettres accentuées ramenées aux lettres simples");
            Assert.AreEqual("bicicleta", SecretCode.Normalize("  BiCiClEtA "));
        }

        // ---------------------------------------------------------------- navette : conduite réelle

        static Walker Drive(out Shuttle shuttle, out List<Vector3> path, int from, int to)
        {
            shuttle = LayoutTestData.Shuttle;
            var a = shuttle.StopList[from];
            var b = shuttle.StopList[to];
            path = shuttle.Route(a.Id, b.Id);
            var w = LayoutTestData.Walker(SimMath.XZ(a.Pos));
            w.VehicleSpeed = Shuttle.Speed;
            w.FollowRoute(path, "shuttle:" + b.Id);
            return w;
        }

        [Test]
        public void ShuttleAccelerationIsProgressiveAndSpeedIsRealOnARealRoute()
        {
            // Un trajet réel entre deux arrêts : vitesse réelle plafonnée à 50 km/h, rampes limitées, arrêt en douceur.
            var w = Drive(out var shuttle, out _, 0, 1);
            float prev = 0f, maxSpeed = 0f, maxAccel = 0f, maxBrake = 0f;
            bool arrived = false;
            string id = "";
            w.Arrived += x => { arrived = true; id = x; };
            int ticks = 0;
            while (!arrived && ticks < 400000)
            {
                bool before = w.IsFollowing;
                w.Step(Dt);
                ticks++;
                if (!before || !w.IsFollowing) { prev = w.Speed; continue; }   // pas de saut au départ ni à l'arrivée
                float a = (w.Speed - prev) / Dt;
                maxAccel = MathF.Max(maxAccel, a);
                maxBrake = MathF.Max(maxBrake, -a);
                maxSpeed = MathF.Max(maxSpeed, w.Speed);
                prev = w.Speed;
            }
            Assert.That(arrived, "le minibus arrive à son arrêt");
            Assert.That(id, Is.EqualTo("shuttle:" + shuttle.StopList[1].Id));
            Assert.That(maxSpeed, Is.LessThanOrEqualTo(ShuttleProfile.Cruise + 0.05f), "pas plus vite que 50 km/h affichés");
            Assert.That(maxSpeed, Is.GreaterThan(ShuttleProfile.Cruise * 0.5f), "le minibus roule vraiment");
            Assert.That(maxAccel, Is.LessThanOrEqualTo(ShuttleProfile.Accel + 0.1f), "accélération progressive (≈ 1,8 m/s²)");
            Assert.That(maxBrake, Is.LessThanOrEqualTo(ShuttleProfile.Brake + 0.2f), "freinage progressif");
            Assert.That(w.Speed, Is.LessThan(0.5f), "arrêt en douceur à l'arrivée");
        }

        [Test]
        public void TimeAccelerationOnlyChangesTheClockNotTheVisibleSpeed()
        {
            // Temps ×4 choisi par le joueur : par tick, le minibus avance de 4 fois sa vitesse réelle, sans jamais afficher plus.
            var w = Drive(out _, out _, 0, 1);
            w.TravelMult = 4f;
            Assert.AreEqual(4f, w.VehicleTimeScale, 1e-6f);
            for (int i = 0; i < 20000 && w.IsFollowing; i++)
            {
                var before = w.Position;
                w.Step(Dt);
                if (!w.IsFollowing) break;
                Assert.That(w.Speed, Is.LessThanOrEqualTo(ShuttleProfile.Cruise + 0.05f), "vitesse affichée réelle");
                float moved = Vector2.Distance(SimMath.XZ(before), SimMath.XZ(w.Position));
                Assert.That(moved, Is.LessThanOrEqualTo(ShuttleProfile.Cruise * 4f * Dt + 0.2f), "avance au plus au temps ×4");
            }
        }

        [Test]
        public void SkippingAShuttleRideTakesTheProfileDuration()
        {
            var w = Drive(out _, out var path, 0, 1);
            // Longueur du tracé depuis la position de départ : au moins le temps à 14 m/s pleins ; au plus à 0,4 × la vitesse.
            float length = 0f;
            var p = SimMath.XZ(w.Position);
            foreach (var q in path)
            {
                length += Vector2.Distance(p, new Vector2(q.X, q.Z));
                p = new Vector2(q.X, q.Z);
            }
            double t = w.SkipRoute();
            Assert.That(t, Is.GreaterThanOrEqualTo(length / ShuttleProfile.Cruise), "pas plus vite que la croisière");
            Assert.That(t, Is.LessThanOrEqualTo(length / (0.4 * ShuttleProfile.Cruise) + 10.0), "temps réel du trajet (rampes, virages et pentes comprises)");
            Assert.That(w.IsFollowing, Is.False);
        }

        // ---------------------------------------------------------------- textes

        static Dictionary<string, string[]> Table()
        {
            var dir = TestData.RegionDir;
            var csv = Path.GetFullPath(Path.Combine(dir, "..", "..", "i18n", "strings.csv"));
            var t = new Dictionary<string, string[]>(StringComparer.Ordinal);
            foreach (var line in File.ReadAllLines(csv, Encoding.UTF8).Skip(1))
            {
                var c = line.Split(',');
                if (c.Length >= 4 && c[0].Length > 0 && !t.ContainsKey(c[0])) t[c[0]] = new[] { c[1], c[2], c[3] };
            }
            return t;
        }

        [Test]
        public void SecretCodeScreenHasTextInEveryLanguage()
        {
            var t = Table();
            foreach (var key in new[] { "SECRET_CODE", "SECRET_CODE_PLACEHOLDER", "SECRET_CODE_OK", "SECRET_CODE_HINT",
                                        "SECRET_CODE_UNKNOWN", "SECRET_CODE_USED", "SECRET_CODE_BIKE" })
            {
                Assert.That(t.ContainsKey(key), $"clé {key} présente");
                Assert.That(t[key].All(x => x.Trim().Length > 0), $"{key} : FR, EN et ES non vides");
            }
            Assert.AreEqual("Code inconnu", t["SECRET_CODE_UNKNOWN"][0]);
        }

        [Test]
        public void HintDoesNotRevealTheCode()
        {
            var t = Table();
            foreach (var text in t["SECRET_CODE_HINT"].Concat(t["SECRET_CODE"]).Concat(t["SECRET_CODE_PLACEHOLDER"]))
                Assert.That(text.ToLowerInvariant().Contains("bici"), Is.False, "l'aide ne donne pas le mot");
            Assert.AreEqual("Il existe des codes secrets…", t["SECRET_CODE_HINT"][0]);
        }

        [Test]
        public void TimeScaleLabelNamesAcceleratedTime()
        {
            var t = Table();
            Assert.That(t["HUD_TIME_SCALE"][0], Does.Contain("accéléré"), "FR : temps accéléré ×N");
            Assert.That(t["HUD_TIME_SCALE"][1], Does.Contain("accelerated"), "EN : accelerated time ×N");
            Assert.That(t["HUD_TIME_SCALE"][2], Does.Contain("acelerado"), "ES : tiempo acelerado ×N");
        }
    }
}
