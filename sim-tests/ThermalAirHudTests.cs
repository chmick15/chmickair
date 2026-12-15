using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ChMickair.Sim.Audio;
using ChMickair.Sim.Hud;
using NUnit.Framework;

namespace ChMickair.Sim.Tests
{
    /// Chantier 5 : P3 (zone HUD de la sonde, sans chevauchement) et P7 (réglage local, persistant, sans effet sur la musique).
    public class ThermalAirHudTests
    {
        static string Scripts => Path.Combine(Path.GetFullPath(Path.Combine(TestData.RegionDir, "..", "..", "..")), "Scripts");
        static string Read(string rel) => File.ReadAllText(Path.Combine(Scripts, rel));

        // ------------------------------------------------------------------ P3 : zone « Sonde »

        [Test]
        public void ProbeZone_ExistsInFlight_AndOverlapsNothing()
        {
            var zones = MessageZones.Flight();
            var probe = zones.Single(z => z.Name == "Sonde");
            Assert.AreEqual(MessageRole.Probe, probe.Role);
            foreach (var z in zones.Where(z => z.Name != "Sonde"))
                Assert.IsFalse(HudLayout.Overlaps(probe.Box, z.Box, 0f), "la sonde recouvre la zone " + z.Name);
            Assert.IsFalse(HudLayout.Overlaps(probe.Box, MessageZones.Bilan(), 0f), "la sonde recouvre le bilan de vol");
            Assert.That(MessageZones.Conflicts(zones), Is.Empty);
        }

        [Test]
        public void ProbeZone_IsOnTheEightPixelGrid_AndInsideTheScreen()
        {
            var b = MessageZones.Probe();
            foreach (float v in new[] { b.X, b.Y, b.W, b.H }) Assert.AreEqual(0f, v % 8f, 0.001f);
            Assert.GreaterOrEqual(b.X, 0f); Assert.GreaterOrEqual(b.Y, 0f);
            Assert.LessOrEqual(b.Right, MessageZones.RefW); Assert.LessOrEqual(b.Bottom, MessageZones.RefH);
        }

        [Test]
        public void ProbeRole_SilencesNothing_AndIsSilencedByNothing()
        {
            foreach (MessageRole other in Enum.GetValues(typeof(MessageRole)))
            {
                if (other == MessageRole.Probe) continue;
                Assert.IsFalse(MessageArbiter.Suppresses(MessageRole.Probe, other));
                Assert.IsFalse(MessageArbiter.Suppresses(other, MessageRole.Probe), other + " ne doit pas faire taire la sonde");
            }
            Assert.IsTrue(MessageArbiter.Resolve(ActiveRoles.Probe | ActiveRoles.Safety | ActiveRoles.Progress).HasFlag(ActiveRoles.Probe));
        }

        // ------------------------------------------------------------------ P7 : réglage et musique

        [Test]
        public void ChangingTheThermalVizSetting_NeverRestartsTheMusic()
        {
            // Le réglage n'est ni l'interrupteur ni le volume de la musique : la différence vue par la politique est « sans rapport ».
            var change = MusicPolicy.Diff(true, 0.5f, true, 0.5f);
            Assert.AreEqual(MusicChange.Unrelated, change);
            foreach (bool playing in new[] { true, false })
            {
                Assert.AreEqual(MusicAction.None, MusicPolicy.Reaction(change, playing));
                Assert.IsFalse(MusicPolicy.ShouldRestart(change, playing));
            }
            // Musique des Réglages : reconstruire la page (nouveau libellé du sélecteur) alors qu'elle joue ne la relance pas.
            Assert.AreEqual(MusicAction.None, MusicPolicy.ForOptionsMusic(true, true));
        }

        [Test]
        public void ThermalVizSetting_IsPersisted_LocalOnly_AndTouchesNoMusicOrFlightCode()
        {
            string gs = Read("Game/UI/GameSettings.cs");
            Assert.That(gs, Does.Contain("ThermalVizPolicy.PrefKey"));
            Assert.That(gs, Does.Contain("SetThermalViz"));
            Assert.That(gs, Does.Contain("PlayerPrefs.GetInt(ChMickair.Sim.ThermalVizPolicy.PrefKey"), "relu au chargement");
            Assert.That(ChMickair.Sim.ThermalVizPolicy.PrefKey, Is.EqualTo("cm.thermviz"));
            // Local : aucune trace du réglage dans le réseau, la musique ni le modèle de vol.
            foreach (var f in Directory.GetFiles(Scripts, "*.cs", SearchOption.AllDirectories))
            {
                string rel = f.Substring(Scripts.Length + 1).Replace('\\', '/');
                string src = File.ReadAllText(f);
                bool mentions = src.Contains("ThermalViz") || src.Contains("SetThermalViz");
                if (!mentions) continue;
                Assert.IsFalse(rel.StartsWith("Sim/Flight/"), rel + " : le modèle de vol ne change pas");
                Assert.IsFalse(rel.StartsWith("Game/Audio/"), rel + " : la musique n'a pas à connaître ce réglage");
                Assert.IsFalse(rel.Contains("Net"), rel + " : réglage local, jamais transmis");
            }
            // Le sélecteur des Réglages ne touche que ce réglage (aucun appel à la musique).
            string menu = Read("Game/UI/MainMenu.Settings.cs");
            var line = menu.Split('\n').Single(l => l.Contains("SetThermalViz"));
            Assert.That(line, Does.Not.Contain("Music"));
        }

        [Test]
        public void ThermalViz_RendersFromTheFieldOnly_AndHasBoundedCost()
        {
            foreach (var rel in new[] { "Game/World/ThermalViz.cs", "Game/World/ThermalBirdsView.cs" })
            {
                string src = Read(rel);
                Assert.That(src, Does.Not.Match(@"\.Active\.(Add|Remove|Clear)\("), rel + " : aucune écriture dans la simulation");
                Assert.That(src, Does.Not.Contain("Update("), rel + " : n'avance pas la météo");
                foreach (Match m in Regex.Matches(src, @"fontSize\s*=\s*(\d+)")) Assert.LessOrEqual(int.Parse(m.Groups[1].Value), 48);
            }
            Assert.LessOrEqual(ThermalVizPolicy.MaxColumns, 8);
            Assert.LessOrEqual(ThermalBirds.MaxColumns * ThermalBirds.MaxBirdsPerColumn, 40);
        }

        [Test]
        public void ThermalAirStrings_ExistInThreeLanguages()
        {
            string csv = File.ReadAllText(Path.Combine(TestData.RegionDir, "..", "..", "i18n", "strings.csv"));
            foreach (var key in new[] { "THERMIVIZ_LABEL", "THERMIVIZ_OFF", "THERMIVIZ_MARKERS", "THERMIVIZ_COLUMNS", "THERMIVIZ_FULL",
                                        "THERMIVIZ_MARK_M", "THERMIVIZ_MARK_KM", "THERMMAP_LEGEND", "PROBE_TITLE", "PROBE_FRONT", "PROBE_BACK",
                                        "PROBE_LEFT", "PROBE_RIGHT", "PROBE_VAL", "PROBE_BEST", "PROBE_NONE" })
                Assert.That(csv, Does.Contain("\n" + key + ","), key);
            // « Aucune aide thermique » / « No thermal aid » / « Sin ayuda térmica » (spécification P7).
            Assert.That(csv, Does.Contain("THERMIVIZ_OFF,Aucune aide thermique,No thermal aid,Sin ayuda térmica"));
        }
    }
}
