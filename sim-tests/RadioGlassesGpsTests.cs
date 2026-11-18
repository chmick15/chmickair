using System;
using NUnit.Framework;

// Effets des accessoires achetés (GPS, radio, lunettes de soleil) : logique pure, sans Unity.
// Disponibilité selon l'équipement emporté (GearLoadout), règles de déclenchement et de fréquence des messages radio
// (RadioFeed), éblouissement du soleil (SunGlareRules).
namespace ChMickair.Sim.Tests
{
    public class RadioGlassesGpsTests
    {
        static RadioSnapshot Snap(double t, float kmh = 8f, bool storm = false, bool overdev = false, string race = "", bool flying = true)
            => new RadioSnapshot { T = t, InFlight = flying, GroundKmh = kmh, StormRisk = storm, OverdevRisk = overdev, RaceObjectiveKey = race };

        static RadioFeed Radio(bool equipped = true) => new RadioFeed { Equipped = equipped };

        // ---------------------------------------------------------------- équipement emporté

        [Test]
        public void Equipement_GpsRadioLunettes_selonLEquipementEmporte()
        {
            var inv = new Inventory();
            Assert.IsFalse(GearLoadout.HasGps(inv), "sans GPS achetée : pas de GPS en vol");
            Assert.IsFalse(GearLoadout.HasRadio(inv), "sans radio achetée : pas de radio");
            Assert.IsFalse(GearLoadout.HasSunglasses(inv), "sans lunettes achetées : pas de lunettes");

            inv.Articles.Add("acc_gps");
            Assert.IsTrue(GearLoadout.HasGps(inv), "GPS achetée : GPS emporté");
            Assert.IsFalse(GearLoadout.HasRadio(inv), "le GPS n'active pas la radio");
            Assert.IsFalse(GearLoadout.HasSunglasses(inv), "le GPS n'active pas les lunettes");

            inv.Articles.Add("acc_radio");
            inv.Articles.Add("acc_glasses");
            Assert.IsTrue(GearLoadout.HasRadio(inv) && GearLoadout.HasSunglasses(inv), "radio et lunettes emportées");
        }

        [Test]
        public void Equipement_MemeSourceQueLaListeDesAccessoires()
        {
            var inv = new Inventory();
            inv.Articles.Add("acc_gps");
            inv.Articles.Add("acc_glasses");
            foreach (var id in new[] { "acc_gps", "acc_radio", "acc_glasses", "acc_vario", "acc_anemo", "acc_flask" })
                Assert.AreEqual(GearLoadout.OwnedAccessories(inv).Contains(id), GearLoadout.Carries(inv, id), "Carries = OwnedAccessories : " + id);
            Assert.IsFalse(GearLoadout.Carries(null, "acc_gps"), "sans inventaire : rien d'emporté");
        }

        [Test]
        public void Boutique_RadioGpsLunettesOntPrixEtPoids()
        {
            Assert.AreEqual(45, ShopCatalog.Get("acc_radio").Price);
            Assert.AreEqual(0.35f, ShopCatalog.Get("acc_radio").WeightKg, 0.001f);
            Assert.AreEqual(40, ShopCatalog.Get("acc_gps").Price);
            Assert.AreEqual(0.25f, ShopCatalog.Get("acc_gps").WeightKg, 0.001f);
            Assert.AreEqual(12, ShopCatalog.Get("acc_glasses").Price);
            Assert.AreEqual(0.05f, ShopCatalog.Get("acc_glasses").WeightKg, 0.001f);
            Assert.IsTrue(ShopCatalog.Get("acc_gps").IsAccessory && ShopCatalog.Get("acc_radio").IsAccessory && ShopCatalog.Get("acc_glasses").IsAccessory);
        }

        // ---------------------------------------------------------------- radio : disponibilité et silence

        [Test]
        public void Radio_SansRadio_AucunMessageEnVol()
        {
            var r = Radio(equipped: false);
            for (double t = 0; t < 900; t += 1)
                Assert.IsNull(r.Update(Snap(t, kmh: 40f, storm: true, overdev: true, race: "race_gate_1")), "sans radio : silence à t=" + t);
        }

        [Test]
        public void Radio_HorsVol_AucunMessage()
        {
            var r = Radio();
            for (double t = 0; t < 600; t += 1)
                Assert.IsNull(r.Update(Snap(t, kmh: 40f, storm: true, flying: false)), "au sol : silence à t=" + t);
        }

        // ---------------------------------------------------------------- radio : bulletin et cadence

        [Test]
        public void Radio_BulletinPremierePuisCadence()
        {
            var r = Radio();
            RadioLine? first = null; double firstT = -1;
            for (double t = 0; t < 400 && first == null; t += 1)
            {
                first = r.Update(Snap(t));
                firstT = t;
            }
            Assert.IsNotNull(first, "un bulletin est émis en vol");
            Assert.AreEqual(RadioKind.Bulletin, first.Value.Kind);
            Assert.That(firstT >= RadioFeed.FirstBulletinDelayS, "le premier bulletin attend 20 s après le décollage (t=" + firstT + ")");

            var seen = new System.Collections.Generic.List<double>();
            for (double t = firstT + 1; t < firstT + 700; t += 1)
                if (r.Update(Snap(t)) is RadioLine l && l.Kind == RadioKind.Bulletin) seen.Add(t);
            Assert.AreEqual(4, seen.Count, "un bulletin toutes les 150 s environ (700 s : 4 bulletins suivants)");
            for (int i = 1; i < seen.Count; i++)
                Assert.That(seen[i] - seen[i - 1] >= RadioFeed.BulletinEveryS - 1, "cadence des bulletins : " + (seen[i] - seen[i - 1]));
        }

        [Test]
        public void Radio_AucunMessageEnRafale_ecartMinimal()
        {
            // Vent au sol qui forcit ET risque d'orage au même instant : un seul message, puis au moins MinGapS avant le suivant.
            var r = Radio();
            double last = double.NegativeInfinity;
            int count = 0;
            for (double t = 0; t < 1200; t += 0.5)
            {
                float kmh = (t % 70 < 35) ? 20f : 5f;   // vent qui va et vient
                var line = r.Update(Snap(t, kmh: kmh, storm: t > 300));
                if (line == null) continue;
                count++;
                Assert.That(t - last >= RadioFeed.MinGapS - 0.01, "écart mini entre deux messages à t=" + t);
                last = t;
            }
            Assert.That(count > 3 && count < 40, "fréquence raisonnable, pas de spam : " + count + " messages en 20 min");
        }

        [Test]
        public void Radio_Tendance_hausseBaisseStable()
        {
            // Vent au sol SOUS le seuil d'alerte (14 km/h) : 5, puis 12, 9, 10 km/h. Bulletins à t = 20, 170, 320, 470 s.
            var r = Radio();
            var trends = new System.Collections.Generic.List<int>();
            for (double t = 0; t < 480; t += 1)
            {
                float kmh = t < 170 ? 5f : t < 320 ? 12f : t < 470 ? 9f : 10f;
                if (r.Update(Snap(t, kmh: kmh)) is RadioLine l && l.Kind == RadioKind.Bulletin) trends.Add(l.Trend);
            }
            Assert.AreEqual(4, trends.Count, "quatre bulletins");
            Assert.AreEqual(0, trends[0], "premier bulletin : stable (pas de référence)");
            Assert.AreEqual(1, trends[1], "de 5 à 12 km/h : en hausse");
            Assert.AreEqual(-1, trends[2], "de 12 à 9 km/h : en baisse");
            Assert.AreEqual(0, trends[3], "de 9 à 10 km/h : stable (moins de 2 km/h)");
        }

        [Test]
        public void Radio_AlerteDecaleLeBulletin_sansDoublon()
        {
            // Le vent passe de 5 à 20 km/h à t = 170 : l'alerte part d'abord, le bulletin attend le délai minimal.
            var r = Radio();
            var kinds = new System.Collections.Generic.List<(double t, RadioKind k)>();
            for (double t = 0; t < 400; t += 1)
            {
                var line = r.Update(Snap(t, kmh: t < 170 ? 5f : 20f));
                if (line is RadioLine l) kinds.Add((t, l.Kind));
            }
            Assert.AreEqual(RadioKind.WindUp, kinds[1].k, "l'alerte de vent suit le premier bulletin");
            Assert.AreEqual(170.0, kinds[1].t, 0.001);
            Assert.AreEqual(RadioKind.Bulletin, kinds[2].k, "le bulletin suivant attend le délai minimal");
            Assert.That(kinds[2].t - kinds[1].t >= RadioFeed.MinGapS, "écart minimal respecté : " + (kinds[2].t - kinds[1].t));
        }

        [Test]
        public void Radio_BulletinSurdeveloppement()
        {
            Assert.IsTrue(RadioFeed.OverdevRisk(0.3f), "surdéveloppement marqué : risque signalé");
            Assert.IsFalse(RadioFeed.OverdevRisk(0.15f), "cross_day : pas de risque signalé");
            var r = Radio();
            RadioLine? line = null;
            for (double t = 0; t < 60 && line == null; t += 1) line = r.Update(Snap(t, overdev: true));
            Assert.IsNotNull(line);
            Assert.AreEqual(RadioKind.BulletinOverdev, line.Value.Kind, "le bulletin mentionne le surdéveloppement");
        }

        // ---------------------------------------------------------------- radio : alertes sur front

        [Test]
        public void Radio_VentQuiForcit_UneSeuleFoisParFront()
        {
            var r = Radio();
            // Vent faible, puis fort, puis fort longtemps : une alerte au franchissement, pas de répétition tant que le vent reste fort.
            int alerts = 0;
            for (double t = 0; t < 200; t += 1)
                if (r.Update(Snap(t, kmh: 5f)) is RadioLine a && a.Kind == RadioKind.WindUp) alerts++;
            for (double t = 200; t < 260; t += 1)
                if (r.Update(Snap(t, kmh: 25f)) is RadioLine a && a.Kind == RadioKind.WindUp) alerts++;
            Assert.AreEqual(1, alerts, "une alerte au franchissement, rien tant que le vent reste fort");
        }

        [Test]
        public void Radio_VentQuiForcit_ReprendApresRetombeeEtDelai()
        {
            var r = Radio();
            var fired = new System.Collections.Generic.List<double>();
            // Hausse à t=60, retombée à t=120, nouvelle hausse à t=200 (délai de 300 s non écoulé) : pas d'alerte avant t=360.
            float[] profile = new float[1000];
            for (int i = 0; i < profile.Length; i++)
            {
                double t = i * 1.0;
                profile[i] = (t >= 60 && t < 120) || t >= 200 ? 25f : 5f;
            }
            for (int i = 0; i < profile.Length; i++)
                if (r.Update(Snap(i * 1.0, kmh: profile[i])) is RadioLine a && a.Kind == RadioKind.WindUp)
                    fired.Add(i);
            Assert.AreEqual(2, fired.Count, "deux alertes : à 60 s puis après le délai");
            Assert.That(fired[1] - fired[0] >= RadioFeed.WindUpRepeatS, "délai de répétition respecté : " + (fired[1] - fired[0]));
        }

        [Test]
        public void Radio_OrageUneFoisParFront()
        {
            var r = Radio();
            int storms = 0;
            for (double t = 0; t < 300; t += 1)
                if (r.Update(Snap(t, storm: t >= 100 && t < 300)) is RadioLine a && a.Kind == RadioKind.Storm) storms++;
            Assert.AreEqual(1, storms, "risque d'orage annoncé une fois au front");
        }

        [Test]
        public void Radio_RisqueOrage_regles()
        {
            Assert.IsTrue(RadioFeed.StormRisk(0.3f, true, 17f), "post-frontal à 17 h : orage possible");
            Assert.IsFalse(RadioFeed.StormRisk(0.3f, true, 15f), "avant 16 h : pas d'alerte d'orage");
            Assert.IsFalse(RadioFeed.StormRisk(0.15f, true, 17f), "cross_day : pas de surdéveloppement marqué");
            Assert.IsFalse(RadioFeed.StormRisk(0.3f, false, 17f), "thermiques bleus : pas de cumulus, pas d'orage");
        }

        // ---------------------------------------------------------------- radio : direction de course

        [Test]
        public void Radio_DirectionDeCourse_surChangementDeConsigne()
        {
            var r = Radio();
            var lines = new System.Collections.Generic.List<RadioLine>();
            for (double t = 0; t < 400; t += 1)
            {
                string key = t < 100 ? "" : (t < 250 ? "MS_OBJ_GATE_1" : "MS_OBJ_GATE_2");
                if (r.Update(Snap(t, race: key)) is RadioLine l && l.Kind == RadioKind.Race) lines.Add(l);
            }
            Assert.AreEqual(2, lines.Count, "une annonce par nouvelle consigne (pas de répétition)");
            Assert.AreEqual("MS_OBJ_GATE_1", lines[0].ArgKey);
            Assert.AreEqual("MS_OBJ_GATE_2", lines[1].ArgKey);
        }

        [Test]
        public void Radio_HorsCompetition_PasDeDirection()
        {
            var r = Radio();
            for (double t = 0; t < 300; t += 1)
                if (r.Update(Snap(t, race: "")) is RadioLine l)
                    Assert.AreNotEqual(RadioKind.Race, l.Kind, "sans consigne : pas de direction de course");
        }

        // ---------------------------------------------------------------- éblouissement du soleil

        [Test]
        public void Eblouissement_SansLunettes_fortPresDuSoleil()
        {
            float near = SunGlareRules.Level(angleDeg: 5f, sunElevationDeg: 30f, sunglasses: false, firstPerson: true);
            Assert.That(near > 0.95f, "regard à 5° du soleil, 1re personne, sans lunettes : éblouissement plein (" + near + ")");
            float far = SunGlareRules.Level(angleDeg: 90f, sunElevationDeg: 30f, sunglasses: false, firstPerson: true);
            Assert.AreEqual(0f, far, 0.001f, "regard à 90° : aucun éblouissement");
            float mid = SunGlareRules.Level(angleDeg: 30f, sunElevationDeg: 30f, sunglasses: false, firstPerson: true);
            Assert.That(mid > 0f && mid < near, "éblouissement décroît avec l'angle");
        }

        [Test]
        public void Eblouissement_AvecLunettes_reduit()
        {
            float bare = SunGlareRules.Level(5f, 30f, false, true);
            float glasses = SunGlareRules.Level(5f, 30f, true, true);
            Assert.That(glasses < bare * 0.5f, "avec lunettes, éblouissement nettement réduit (" + glasses + " contre " + bare + ")");
            Assert.That(glasses > 0f, "les lunettes ne suppriment pas tout");
        }

        [Test]
        public void Eblouissement_TroisiemePersonneDiscret_etSoleilCouche()
        {
            float fp = SunGlareRules.Level(5f, 30f, false, true);
            float tp = SunGlareRules.Level(5f, 30f, false, false);
            Assert.That(tp < fp * 0.5f, "3e personne : discret (" + tp + " contre " + fp + ")");
            Assert.AreEqual(0f, SunGlareRules.Level(5f, -4f, false, true), 0.001f, "soleil couché : aucun éblouissement");
        }

        [Test]
        public void Eblouissement_TeinteEtGainsDuVolume()
        {
            var none = SunGlareRules.Tint(false, true);
            Assert.AreEqual(1f, none.X, 0.001f); Assert.AreEqual(1f, none.Z, 0.001f);
            var glasses = SunGlareRules.Tint(true, true);
            Assert.That(glasses.Z < glasses.X, "lunettes : teinte ambrée (moins de bleu)");
            Assert.That(SunGlareRules.Tint(true, false).Z > glasses.Z, "3e personne : teinte plus discrète");
            Assert.AreEqual(SunGlareRules.BloomBase, SunGlareRules.BloomIntensity(0f), 0.0001f, "sans éblouissement : bloom de base du ciel");
            Assert.That(SunGlareRules.BloomIntensity(1f) > SunGlareRules.BloomIntensity(0.2f), "bloom croît avec l'éblouissement");
            Assert.AreEqual(0f, SunGlareRules.PostExposure(0f), 0.0001f);
        }
    }
}
