using System.Linq;
using ChMickair.Sim.Audio;
using ChMickair.Sim.Hud;
using NUnit.Framework;

// Retour client du 14/12/2026 : menus plus grands et lisibles, palette 60 / 30 / 10, boutique à filtres et à tri, musique qui
// ne redémarre plus au changement d'une option.
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class MenuRedesignTests
    {
        // ------------------------------------------------------------------ palette et tailles

        [Test]
        public void Palette_parts_60_30_10()
        {
            Assert.AreEqual(1.0, MenuPalette.ShareDominant + MenuPalette.ShareSecondary + MenuPalette.ShareAccent, 1e-9);
            Assert.Greater(MenuPalette.ShareDominant, MenuPalette.ShareSecondary);
            Assert.Greater(MenuPalette.ShareSecondary, MenuPalette.ShareAccent);
        }

        [Test]
        public void Accent_lisible_avec_encre_et_sur_fond()
        {
            Assert.GreaterOrEqual(ItemStatuses.Contrast(MenuPalette.Ink, MenuPalette.Accent), 7.0, "encre sur accent");
            Assert.GreaterOrEqual(ItemStatuses.Contrast(MenuPalette.Accent, MenuPalette.Dominant), 7.0, "accent sur panneau");
        }

        [Test]
        public void Texte_blanc_lisible_sur_les_cartes()
        {
            Assert.GreaterOrEqual(MenuPalette.WorstTextOnSecondary(), 4.5);
        }

        [Test]
        public void Etats_lisibles_sur_le_fond_dominant()
        {
            foreach (var c in new[] { MenuPalette.Success, MenuPalette.Warning, MenuPalette.Danger })
                Assert.GreaterOrEqual(ItemStatuses.Contrast(c, MenuPalette.Dominant), 4.5);
        }

        [Test]
        public void Menus_occupent_80_a_90_pour_cent_de_la_hauteur()
        {
            Assert.That(MenuMetrics.HeightShare(MenuMetrics.MainH), Is.InRange(0.80f, 0.90f));
            Assert.That(MenuMetrics.HeightShare(MenuMetrics.ShopH), Is.InRange(0.80f, 0.90f));
            Assert.LessOrEqual(MenuMetrics.WidthShare(MenuMetrics.ShopW), 0.96f);
        }

        [Test]
        public void Corps_au_moins_22_px_au_repere_1600()
        {
            Assert.GreaterOrEqual(MenuMetrics.Effective(18f), 22f);
        }

        // ------------------------------------------------------------------ boutique : filtres et tri

        static ShopRow R(string key, string name, string gamme, int level, int price, bool owned = false, bool equipped = false)
            => new ShopRow { Key = key, Name = name, Gamme = gamme, Level = level, Price = price, Owned = owned, Equipped = equipped };

        static ShopRow[] Rows() => new[]
        {
            R("niko_bio", "Niko Bio", "Niko", 0, 0, true, true),
            R("nanard_soar", "Nanard Soar", "Nanard", 3, 95),
            R("nanard_brisa", "Nanard Brisa", "Nanard", 2, 80),
            R("piej_cross", "Piej Cross", "Piej", 2, 60),
            R("chmick_acro", "Ch'Mick Acro", "Ch'Mick", 3, 120),
        };

        [Test]
        public void Filtre_par_gamme()
        {
            var l = ShopListing.Apply(Rows(), "Nanard", ShopListing.AllLevels, ShopSort.Default);
            Assert.AreEqual(new[] { "nanard_soar", "nanard_brisa" }, l.Select(r => r.Key).ToArray());
        }

        [Test]
        public void Filtre_par_niveau_et_gamme_ensemble()
        {
            var l = ShopListing.Apply(Rows(), "Nanard", 3, ShopSort.Default);
            Assert.AreEqual(new[] { "nanard_soar" }, l.Select(r => r.Key).ToArray());
            Assert.AreEqual(0, ShopListing.Apply(Rows(), "Niko", 2, ShopSort.Default).Count);
        }

        [Test]
        public void Tri_par_prix_niveau_et_nom()
        {
            Assert.AreEqual(new[] { "niko_bio", "piej_cross", "nanard_brisa", "nanard_soar", "chmick_acro" },
                            ShopListing.Apply(Rows(), null, ShopListing.AllLevels, ShopSort.PriceAsc).Select(r => r.Key).ToArray());
            Assert.AreEqual("chmick_acro", ShopListing.Apply(Rows(), null, ShopListing.AllLevels, ShopSort.PriceDesc).First().Key);
            var byLevel = ShopListing.Apply(Rows(), null, ShopListing.AllLevels, ShopSort.LevelAsc).Select(r => r.Level).ToArray();
            CollectionAssert.AreEqual(byLevel.OrderBy(x => x).ToArray(), byLevel);
            Assert.AreEqual("Ch'Mick Acro", ShopListing.Apply(Rows(), null, ShopListing.AllLevels, ShopSort.Name).First().Name);
        }

        [Test]
        public void Tri_stable_a_egalite()
        {
            var rows = new[] { R("a", "A", "G", 1, 10), R("b", "B", "G", 1, 10), R("c", "C", "G", 1, 10) };
            Assert.AreEqual(new[] { "a", "b", "c" }, ShopListing.Apply(rows, null, ShopListing.AllLevels, ShopSort.PriceAsc).Select(r => r.Key).ToArray());
        }

        [Test]
        public void Gammes_niveaux_et_boucles_de_filtre()
        {
            var g = ShopListing.Gammes(Rows());
            Assert.AreEqual(new[] { "Niko", "Nanard", "Piej", "Ch'Mick" }, g.ToArray());
            Assert.AreEqual("Niko", ShopListing.NextGamme(g, null));
            Assert.AreEqual("Nanard", ShopListing.NextGamme(g, "Niko"));
            Assert.IsNull(ShopListing.NextGamme(g, "Ch'Mick"));
            var lv = ShopListing.Levels(Rows());
            Assert.AreEqual(new[] { 0, 2, 3 }, lv.ToArray());
            Assert.AreEqual(0, ShopListing.NextLevel(lv, ShopListing.AllLevels));
            Assert.AreEqual(ShopListing.AllLevels, ShopListing.NextLevel(lv, 3));
        }

        [Test]
        public void Tri_suivant_fait_le_tour()
        {
            var s = ShopSort.Default;
            for (int i = 0; i < 6; i++) s = ShopListing.Next(s);
            Assert.AreEqual(ShopSort.Default, s);
        }

        [Test]
        public void Clavier_reste_dans_la_liste()
        {
            Assert.AreEqual(0, ShopListing.Step(0, -1, 5));
            Assert.AreEqual(4, ShopListing.Step(4, 1, 5));
            Assert.AreEqual(2, ShopListing.Step(1, 1, 5));
            Assert.AreEqual(-1, ShopListing.Step(0, 1, 0));
        }

        // ------------------------------------------------------------------ musique

        [Test]
        public void Option_sans_rapport_ne_redemarre_pas_la_musique()
        {
            Assert.IsFalse(MusicPolicy.ShouldRestart(MusicChange.Unrelated, true));
            Assert.IsFalse(MusicPolicy.ShouldRestart(MusicChange.Unrelated, false));
            Assert.AreEqual(MusicAction.None, MusicPolicy.Reaction(MusicChange.Unrelated, true));
        }

        [Test]
        public void Curseur_de_volume_ne_change_que_le_volume()
        {
            Assert.AreEqual(MusicAction.SetVolume, MusicPolicy.Reaction(MusicChange.Volume, true));
            Assert.IsFalse(MusicPolicy.ShouldRestart(MusicChange.Volume, true));
        }

        [Test]
        public void Allumer_demarre_eteindre_arrete_et_deja_allumee_ne_relance_pas()
        {
            Assert.AreEqual(MusicAction.Start, MusicPolicy.Reaction(MusicChange.Enabled, false));
            Assert.AreEqual(MusicAction.None, MusicPolicy.Reaction(MusicChange.Enabled, true));
            Assert.AreEqual(MusicAction.Stop, MusicPolicy.Reaction(MusicChange.Disabled, true));
        }

        [Test]
        public void Musique_des_reglages_survit_a_la_reconstruction_du_menu()
        {
            Assert.AreEqual(MusicAction.None, MusicPolicy.ForOptionsMusic(true, true), "menu reconstruit pendant la musique");
            Assert.AreEqual(MusicAction.Start, MusicPolicy.ForOptionsMusic(false, true));
            Assert.AreEqual(MusicAction.Stop, MusicPolicy.ForOptionsMusic(true, false));
            Assert.AreEqual(MusicAction.None, MusicPolicy.ForOptionsMusic(false, false));
        }

        [Test]
        public void Diff_des_reglages_de_musique()
        {
            Assert.AreEqual(MusicChange.Unrelated, MusicPolicy.Diff(true, 0.5f, true, 0.5f));
            Assert.AreEqual(MusicChange.Volume, MusicPolicy.Diff(true, 0.5f, true, 0.6f));
            Assert.AreEqual(MusicChange.Enabled, MusicPolicy.Diff(false, 0.5f, true, 0.5f));
            Assert.AreEqual(MusicChange.Disabled, MusicPolicy.Diff(true, 0.5f, false, 0.5f));
        }
    }
}
