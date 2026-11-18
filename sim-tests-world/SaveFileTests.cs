using System;
using System.Collections.Generic;
using System.IO;
using ChMickair.Sim;
using NUnit.Framework;

// Sauvegarde sûre (v19, recommandations 1 à 5) : écriture atomique avec copie de secours, fichier illisible mis de côté
// et jamais écrasé, copie de secours chargée, archive au lieu de suppression, export et import validés, reprise à pied.
namespace ChMickair.Sim.Tests
{
    [Category("Sauvegarde")]
    public class SaveFileTests
    {
        static readonly DateTime Now = new DateTime(2026, 11, 17, 14, 32, 5);
        string _dir, _exports;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "chm-save-" + Guid.NewGuid().ToString("N"));
            _exports = Path.Combine(_dir, "Sauvegardes");
            Directory.CreateDirectory(_dir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        static string JsonWithCoins(int coins)
        {
            var inv = new Inventory { Coins = coins };
            return inv.ToJson();
        }

        static int CoinsOf(string json)
        {
            Assert.IsTrue(SaveFile.TryParse(json, out var inv), "JSON de progression invalide");
            return inv.Coins;
        }

        [Test]
        public void Write_LeavesNoTmpFile_AndLoadsBack()
        {
            SaveFile.Write(_dir, JsonWithCoins(12), Now);
            Assert.IsTrue(File.Exists(Path.Combine(_dir, SaveFile.FileName)));
            Assert.IsFalse(File.Exists(Path.Combine(_dir, SaveFile.TempName)), "le fichier .tmp ne doit pas rester");
            var r = SaveFile.Load(_dir, Now);
            Assert.AreEqual(LoadStatus.Loaded, r.Status);
            Assert.AreEqual(12, r.Inventory.Coins);
        }

        [Test]
        public void Write_KeepsThePreviousValidVersionAsBackup()
        {
            SaveFile.Write(_dir, JsonWithCoins(10), Now);
            SaveFile.Write(_dir, JsonWithCoins(20), Now);
            Assert.AreEqual(20, CoinsOf(File.ReadAllText(Path.Combine(_dir, SaveFile.FileName))));
            Assert.AreEqual(10, CoinsOf(File.ReadAllText(Path.Combine(_dir, SaveFile.BackupName))));
        }

        [Test]
        public void Write_RefusesInvalidJson_AndLeavesTheSaveUntouched()
        {
            SaveFile.Write(_dir, JsonWithCoins(10), Now);
            Assert.Throws<InvalidDataException>(() => SaveFile.Write(_dir, "pas du json", Now));
            Assert.AreEqual(10, CoinsOf(File.ReadAllText(Path.Combine(_dir, SaveFile.FileName))));
            Assert.IsFalse(File.Exists(Path.Combine(_dir, SaveFile.TempName)));
        }

        [Test]
        public void Load_UnreadableFile_IsSetAsideAndNeverOverwritten()
        {
            const string garbage = "{ \"coins\": 9, <<< cassé";
            File.WriteAllText(Path.Combine(_dir, SaveFile.FileName), garbage);
            var r = SaveFile.Load(_dir, Now);
            Assert.AreEqual(LoadStatus.UnreadableFresh, r.Status, "pas de copie de secours : partie neuve");
            Assert.AreEqual(0, r.Inventory.Coins);
            Assert.IsFalse(File.Exists(Path.Combine(_dir, SaveFile.FileName)), "le fichier illisible ne reste pas à sa place");
            Assert.AreEqual("progress.corrompu-2026-11-17_143205.json", r.SetAside);
            Assert.AreEqual(garbage, File.ReadAllText(Path.Combine(_dir, r.SetAside)), "le contenu d'origine est gardé à l'identique");

            // Une nouvelle écriture ne touche pas au fichier mis de côté.
            SaveFile.Write(_dir, JsonWithCoins(3), Now);
            Assert.AreEqual(garbage, File.ReadAllText(Path.Combine(_dir, r.SetAside)));
        }

        [Test]
        public void Load_UnreadableFileWithValidBackup_RecoversTheBackup()
        {
            SaveFile.Write(_dir, JsonWithCoins(10), Now);
            SaveFile.Write(_dir, JsonWithCoins(20), Now);   // la copie de secours contient 10 pièces
            File.WriteAllText(Path.Combine(_dir, SaveFile.FileName), "{ corrompu");

            var r = SaveFile.Load(_dir, Now);
            Assert.AreEqual(LoadStatus.RecoveredFromBackup, r.Status);
            Assert.AreEqual(10, r.Inventory.Coins, "la copie de secours est chargée");
            Assert.AreEqual("{ corrompu", File.ReadAllText(Path.Combine(_dir, r.SetAside)));
            // La progression réécrite est la copie, lisible à la prochaine ouverture.
            Assert.AreEqual(10, CoinsOf(File.ReadAllText(Path.Combine(_dir, SaveFile.FileName))));
            Assert.AreEqual(LoadStatus.Loaded, SaveFile.Load(_dir, Now).Status);
        }

        [Test]
        public void Write_OverFreshlyCorruptedFile_SetsItAsideFirst()
        {
            SaveFile.Write(_dir, JsonWithCoins(10), Now);
            File.WriteAllText(Path.Combine(_dir, SaveFile.FileName), "{ abîmé");
            SaveFile.Write(_dir, JsonWithCoins(11), Now);
            Assert.AreEqual(11, CoinsOf(File.ReadAllText(Path.Combine(_dir, SaveFile.FileName))));
            Assert.AreEqual("{ abîmé", File.ReadAllText(Path.Combine(_dir, "progress.corrompu-2026-11-17_143205.json")),
                "un fichier illisible au moment d'écrire est gardé, pas écrasé");
        }

        [Test]
        public void Archive_MovesProgressAway_WithoutDeletingIt()
        {
            SaveFile.Write(_dir, JsonWithCoins(30), Now);
            SaveFile.Write(_dir, JsonWithCoins(31), Now);
            string archived = SaveFile.Archive(_dir, Now);
            Assert.AreEqual("progress.archive-2026-11-17_143205.json", archived);
            Assert.IsFalse(File.Exists(Path.Combine(_dir, SaveFile.FileName)));
            Assert.IsFalse(File.Exists(Path.Combine(_dir, SaveFile.BackupName)), "la copie de secours part avec elle");
            Assert.AreEqual(31, CoinsOf(File.ReadAllText(Path.Combine(_dir, archived))));
            Assert.IsTrue(File.Exists(Path.Combine(_dir, "progress.archive-2026-11-17_143205.bak.json")));
            // Après l'archivage, le jeu repart comme un premier lancement.
            var r = SaveFile.Load(_dir, Now);
            Assert.AreEqual(LoadStatus.Fresh, r.Status);
            Assert.AreEqual(0, r.Inventory.Coins);
        }

        [Test]
        public void Summarize_CountsCoinsBoughtArticlesAndLicences()
        {
            var inv = new Inventory { Coins = 42 };
            Assert.AreEqual(0, SaveFile.Summarize(inv).Articles, "le matériel de départ ne compte pas");
            string bought = null;
            foreach (var a in ShopCatalog.All)
                if (!inv.Articles.Contains(a.Id)) { bought = a.Id; break; }
            inv.Articles.Add(bought);
            new MissionProgress(inv.Flags).GrantLicence("decollage", "2026-11-01");
            var s = SaveFile.Summarize(inv);
            Assert.AreEqual(42, s.Coins);
            Assert.AreEqual(1, s.Articles);
            Assert.AreEqual(1, s.Licences);
        }

        [Test]
        public void Export_Then_Import_RoundTrips_AndKeepsThePreviousSaveAsBackup()
        {
            SaveFile.Write(_dir, JsonWithCoins(5), Now);
            string copy = SaveFile.Export(JsonWithCoins(77), _exports, Now);
            Assert.AreEqual(Path.Combine(_exports, "progress-export-2026-11-17_143205.json"), copy);
            Assert.AreEqual(copy, SaveFile.LatestExport(_exports));

            var summary = SaveFile.Import(SaveFile.LatestExport(_exports), _dir, Now);
            Assert.AreEqual(77, summary.Coins);
            Assert.AreEqual(77, CoinsOf(File.ReadAllText(Path.Combine(_dir, SaveFile.FileName))));
            Assert.AreEqual(5, CoinsOf(File.ReadAllText(Path.Combine(_dir, SaveFile.BackupName))), "l'ancienne progression reste en copie");
        }

        [Test]
        public void Import_InvalidCopy_IsRefused_AndNothingIsReplaced()
        {
            SaveFile.Write(_dir, JsonWithCoins(5), Now);
            Directory.CreateDirectory(_exports);
            string bad = Path.Combine(_exports, "progress-export-2026-11-16_100000.json");
            File.WriteAllText(bad, "{ \"autre\": true }");
            Assert.Throws<InvalidDataException>(() => SaveFile.Import(bad, _dir, Now));
            Assert.AreEqual(5, CoinsOf(File.ReadAllText(Path.Combine(_dir, SaveFile.FileName))));
            Assert.IsFalse(File.Exists(Path.Combine(_dir, SaveFile.BackupName)));
        }

        [Test]
        public void Export_RefusesInvalidProgress_AndLatestIsNullWhenNone()
        {
            Assert.IsNull(SaveFile.LatestExport(_exports));
            Assert.Throws<InvalidDataException>(() => SaveFile.Export("[1,2]", _exports, Now));
            Assert.IsNull(SaveFile.LatestExport(_exports));
        }

        [Test]
        public void ResumePoint_SurvivesTheSaveFile_AndNearestPoiIsChosen()
        {
            var inv = new Inventory { Coins = 1 };
            Assert.IsFalse(ResumePoint.TryRead(inv, out _));
            ResumePoint.Record(inv, 1234.5f, -678.25f, "vallee_mickair", "lac");
            var back = new Inventory();
            Assert.IsTrue(back.FromJson(inv.ToJson()));
            Assert.IsTrue(ResumePoint.TryRead(back, out var spot));
            Assert.AreEqual(1234.5f, spot.X, 1e-3f);
            Assert.AreEqual(-678.25f, spot.Z, 1e-3f);
            Assert.AreEqual("vallee_mickair", spot.Region);
            Assert.AreEqual("lac", spot.Poi);

            var pois = new List<Poi>
            {
                new Poi { Id = "loin", X = 0f, Z = 0f },
                new Poi { Id = "pres", X = 1000f, Z = -650f },
            };
            Assert.AreEqual("pres", ResumePoint.Nearest(pois, spot.X, spot.Z).Id);
            Assert.IsNull(ResumePoint.Nearest(new List<Poi>(), 0f, 0f));
        }

        [Test]
        public void ResumePoint_ResumeAfterRoundTrip_KeepsTheLastRecordedSpot()
        {
            var inv = new Inventory();
            ResumePoint.Record(inv, 10f, 20f, "vallee_mickair", "a");
            ResumePoint.Record(inv, 30f, 40f, "vallee_mickair", "b");   // la dernière position à pied remplace la précédente
            Assert.IsTrue(ResumePoint.TryRead(inv, out var spot));
            Assert.AreEqual(30f, spot.X, 1e-3f);
            Assert.AreEqual("b", spot.Poi);
        }
    }
}
