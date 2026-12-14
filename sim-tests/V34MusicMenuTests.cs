using ChMickair.Sim.Audio;
using ChMickair.Sim.Hud;
using NUnit.Framework;

// Retours client du 2026-12-14 : musiques entendues (menu en rotation, choix de piste, allumée par défaut) et menus qui ne perdent
// jamais la place du joueur (curseur, reconstruction).
namespace ChMickair.Sim.Tests
{
    public class V34MusicMenuTests
    {
        // --- Rotation du menu ---
        [Test]
        public void Rotation_NeverRepeatsTwiceInARow_AndCoversTheFourTracks()
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            string prev = null;
            for (int i = 0; i < 40; i++)
            {
                string t = MusicRotation.Next(i, 1);
                Assert.AreNotEqual(prev, t, "ouverture " + i);
                Assert.Contains(t, MusicRotation.MenuTracks);
                seen.Add(t); prev = t;
            }
            CollectionAssert.AreEquivalent(new[] { "ciel-bemol", "veridis", "dale", "volt" }, seen);
        }

        [Test]
        public void Rotation_NegativeIndexAndStartAreSafe()
        {
            Assert.Contains(MusicRotation.Next(-5, -3), MusicRotation.MenuTracks);
            for (int s = -9; s < 9; s++) Assert.That(MusicRotation.StartFor(s), Is.InRange(0, 3));
        }

        [Test]
        public void Rotation_TracksAreAllPlayable()
        {
            foreach (var t in MusicRotation.MenuTracks) Assert.IsTrue(MusicTracks.Available.Contains(t), t);
        }

        // --- Routeur : rotation au menu, piste imposée ---
        [Test]
        public void Router_Menu_PlaysTheRotationTrack_AndCielBemolWhenNone()
        {
            var r = new MusicRouter();
            var c = new MusicContext { InMenu = true, MenuTrack = "dale" };
            Assert.AreEqual("dale", r.Update(0.1f, c));
            var r2 = new MusicRouter();
            Assert.AreEqual("ciel-bemol", r2.Update(0.1f, new MusicContext { InMenu = true }));
        }

        [Test]
        public void Router_Menu_ThenFlight_ReturnsToValleeAfterTheDwell()
        {
            var r = new MusicRouter();
            r.Update(0.1f, new MusicContext { InMenu = true, MenuTrack = "volt" });
            var flight = new MusicContext { InFlight = true, AirspeedMs = 9f };
            Assert.AreEqual("volt", r.Update(1f, flight), "pas de changement avant le délai");
            Assert.AreEqual("vallee", r.Update(8f, flight));
        }

        [Test]
        public void Router_Forced_WinsOverEverything_AndIsImmediate()
        {
            var r = new MusicRouter();
            Assert.AreEqual("vallee", r.Update(0.1f, new MusicContext()));
            var c = new MusicContext { InMenu = true, MenuTrack = "dale", CompetitionRound = true, Forced = "Veridis" };
            Assert.AreEqual("veridis", r.Update(0.016f, c), "choisie : on l'entend tout de suite, sans délai");
            c.Forced = "volt"; c.InMenu = false;
            Assert.AreEqual("volt", r.Update(0.016f, c));
        }

        [Test]
        public void Router_Forced_EmptyMeansAutomatic()
        {
            var r = new MusicRouter();
            Assert.AreEqual("ciel-bemol", r.Update(0.1f, new MusicContext { InMenu = true, Forced = "" }));
        }

        // --- Choix de piste et migration ---
        [Test]
        public void Choice_RoundTrip_AndUnknownMeansAutomatic()
        {
            Assert.IsNull(MusicChoice.TrackOf(0));
            Assert.IsNull(MusicChoice.TrackOf(99));
            Assert.IsNull(MusicChoice.TrackOf(-1));
            for (int i = 1; i < MusicChoice.Count; i++)
            {
                Assert.AreEqual(i, MusicChoice.IndexOf(MusicChoice.TrackOf(i)));
                Assert.IsTrue(MusicTracks.Available.Contains(MusicChoice.TrackOf(i)));
            }
            Assert.AreEqual(0, MusicChoice.IndexOf("inconnue"));
            Assert.AreEqual(0, MusicChoice.IndexOf(null));
        }

        [Test]
        public void Migration_DefaultOn_ExplicitOffKept()
        {
            Assert.IsTrue(MusicChoice.MusicOn(false, false, false, false), "rien d'enregistré : allumée");
            Assert.IsFalse(MusicChoice.MusicOn(false, true, true, false), "ancienne clé éteinte explicitement : éteinte");
            Assert.IsTrue(MusicChoice.MusicOn(false, false, true, true), "ancienne clé allumée");
            Assert.IsFalse(MusicChoice.MusicOn(true, false, true, true), "nouvelle clé prioritaire");
            Assert.IsTrue(MusicChoice.MusicOn(true, true, true, false));
        }

        // --- Musique des Réglages ---
        [Test]
        public void OptionsMusic_PreviewWhenOn_TitleOnlyWhenOff_NeverRestarts()
        {
            Assert.AreEqual(MusicAction.None, MusicPolicy.ForOptionsMusic(false, true, true), "musique allumée : l'aperçu est la piste du jeu");
            Assert.AreEqual(MusicAction.Start, MusicPolicy.ForOptionsMusic(false, true, false));
            Assert.AreEqual(MusicAction.None, MusicPolicy.ForOptionsMusic(true, true, false), "déjà lancée : pas de relance");
            Assert.AreEqual(MusicAction.Stop, MusicPolicy.ForOptionsMusic(true, true, true), "on allume la musique : le générique s'arrête");
            Assert.AreEqual(MusicAction.Stop, MusicPolicy.ForOptionsMusic(true, false, false));
            Assert.AreEqual(MusicChange.Volume, MusicPolicy.Diff(true, 0.5f, true, 0.6f));
        }

        // --- Menus : jamais perdre sa place ---
        [Test]
        public void TextScale_RebuildOnlyWhenTheScaleChanged()
        {
            for (int s = 0; s < 3; s++) Assert.IsFalse(TextScaleRebuild.Needed(s, s), "taille " + s + " : un curseur ne reconstruit rien");
            Assert.IsTrue(TextScaleRebuild.Needed(0, 2));
            Assert.IsTrue(TextScaleRebuild.Needed(2, 1));
        }

        [Test]
        public void ViewMemory_ScrollTabAndFocusSurvive()
        {
            var m = new MenuViewMemory();
            m.Capture(5, "Panneau#3/Page#5/Zone#0/Curseur#7");
            m.SetScroll("Zone", 312f);
            Assert.AreEqual(5, m.Tab);
            Assert.IsTrue(m.TryGetScroll("Zone", out var off));
            Assert.AreEqual(312f, off);
            Assert.AreEqual("Panneau#3/Page#5/Zone#0/Curseur#7", m.Focus);
            Assert.IsFalse(m.TryGetScroll("autre", out _));
        }

        [Test]
        public void ViewMemory_KeepOffset_ClampsToNewContentHeight()
        {
            Assert.AreEqual(312f, MenuViewMemory.KeepOffset(312f, 852f, 298f));
            Assert.AreEqual(554f, MenuViewMemory.KeepOffset(900f, 852f, 298f));
            Assert.AreEqual(0f, MenuViewMemory.KeepOffset(-4f, 852f, 298f));
            Assert.AreEqual(0f, MenuViewMemory.KeepOffset(50f, 200f, 298f), "contenu plus court que la zone");
        }

        [Test]
        public void SettingChange_NeverMovesTheScroll_AtAnyTextSize()
        {
            // Modèle : à chaque taille de texte, 200 changements de réglage successifs ; ni reconstruction, ni défilement modifié.
            for (int scale = 0; scale < 3; scale++)
            {
                int built = scale; float scroll = 437f; bool rebuilt = false;
                for (int i = 0; i < 200; i++)
                {
                    if (TextScaleRebuild.Needed(built, scale)) rebuilt = true;
                    scroll = MenuViewMemory.AfterSettingChange(scroll);
                }
                Assert.IsFalse(rebuilt, "taille " + scale);
                Assert.AreEqual(437f, scroll);
            }
        }

        [Test]
        public void ScrollFollow_OnlyForKeyboardOrPad_NeverForTheMouse()
        {
            Assert.IsTrue(MenuNavigation.ShouldRevealOnSelect(true, false));
            Assert.IsFalse(MenuNavigation.ShouldRevealOnSelect(false, false), "sélection à la souris");
            Assert.IsFalse(MenuNavigation.ShouldRevealOnSelect(true, true), "bouton de souris enfoncé : glissement d'un curseur");
            Assert.IsFalse(MenuNavigation.ShouldRevealOnSelect(false, true));
        }
    }
}
