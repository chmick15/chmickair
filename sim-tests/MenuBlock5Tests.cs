using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ChMickair.Sim.Audio;
using ChMickair.Sim.Hud;
using NUnit.Framework;

// Bloc 5 de l'identité visuelle (menus) : aide du pied contextuelle par onglet, limiteur et rendu du tick de focus, vignettes des
// six onglets (présentes, dans la palette, l'or reste un détail).
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    [Category("Bloc5")]
    public class MenuBlock5Tests
    {
        static string CsvPath => Path.Combine(TestData.RegionDir, "..", "..", "i18n", "strings.csv");
        static readonly string[] Langs = { "fr", "en", "es" };

        static Dictionary<string, string[]> Table()
        {
            var t = new Dictionary<string, string[]>(StringComparer.Ordinal);
            foreach (var r in ParseCsv(File.ReadAllText(CsvPath, Encoding.UTF8)))
                if (r.Count >= 4 && r[0] != "keys") t[r[0]] = new[] { r[1], r[2], r[3] };
            return t;
        }

        static string Show(string key, int lang, bool pad) =>
            ControlLabels.Resolve(Table()[key][lang], pad, Langs[lang], c => char.ToUpperInvariant(c).ToString());

        // ---------------------------------------------------------------- aide du pied contextuelle

        [Test]
        public void Chaque_onglet_a_sa_ligne_complete_et_sa_ligne_courte_dans_les_trois_langues()
        {
            var table = Table();
            Assert.That(MenuHelp.AllKeys().Distinct().Count(), Is.EqualTo(MenuHelp.TabCount * 2), "12 clés distinctes");
            foreach (var key in MenuHelp.AllKeys())
            {
                Assert.That(table.ContainsKey(key), key);
                foreach (var l in table[key]) Assert.That(l.Trim(), Is.Not.Empty, key);
            }
        }

        [Test]
        public void Les_lignes_courtes_different_d_un_onglet_a_l_autre_et_tiennent_sur_une_ligne()
        {
            foreach (int lang in new[] { 0, 1, 2 })
                foreach (bool pad in new[] { false, true })
                {
                    var shorts = Enumerable.Range(0, MenuHelp.TabCount).Select(t => Show(MenuHelp.ShortKey(t), lang, pad)).ToList();
                    Assert.That(shorts.Distinct().Count(), Is.EqualTo(MenuHelp.TabCount), $"lignes courtes distinctes ({Langs[lang]}, pad={pad})");
                    foreach (var s in shorts)
                    {
                        Assert.That(s, Does.Not.Contain("{"), "jeton non résolu : " + s);
                        Assert.That(s, Does.Not.Contain("\n"));
                        Assert.That(s.Length, Is.LessThanOrEqualTo(72), $"courte trop longue ({Langs[lang]}, pad={pad}) : {s}");
                    }
                }
        }

        [Test]
        public void Les_lignes_completes_au_clavier_tiennent_dans_la_limite_de_cent_vingt_cinq_caracteres()
        {
            foreach (int lang in new[] { 0, 1, 2 })
                for (int t = 0; t < MenuHelp.TabCount; t++)
                {
                    string s = Show(MenuHelp.FullKey(t), lang, false);
                    Assert.That(s.Length, Is.LessThanOrEqualTo(MenuHelp.MaxChars), $"{Langs[lang]} onglet {t} : {s}");
                    Assert.That(s.Length, Is.GreaterThan(Show(MenuHelp.ShortKey(t), lang, false).Length), "la complète en dit plus que la courte");
                }
        }

        [Test]
        public void Choix_de_la_version_complete_ou_courte()
        {
            Assert.That(MenuHelp.KeyFor(2, 0, 100), Is.EqualTo("MENU_HELP_GEAR"), "100 % et ça tient : complète");
            Assert.That(MenuHelp.KeyFor(2, 0, MenuHelp.MaxChars + 1), Is.EqualTo("MENU_HELPS_GEAR"), "trop longue : courte");
            Assert.That(MenuHelp.KeyFor(2, 1, 60), Is.EqualTo("MENU_HELPS_GEAR"), "125 % : courte");
            Assert.That(MenuHelp.KeyFor(5, 2, 60), Is.EqualTo("MENU_HELPS_SETTINGS"), "150 % : courte");
            Assert.Throws<ArgumentOutOfRangeException>(() => MenuHelp.FullKey(6));
            Assert.Throws<ArgumentOutOfRangeException>(() => MenuHelp.ShortKey(-1));
        }

        // ---------------------------------------------------------------- tick du focus

        [Test]
        public void Le_limiteur_refuse_une_rafale_et_laisse_passer_un_rythme_humain()
        {
            var l = new FocusTick();
            Assert.That(l.TryFire(10.0), Is.True);
            Assert.That(l.TryFire(10.02), Is.False, "trop proche");
            Assert.That(l.TryFire(10.069), Is.False, "toujours sous l'écart minimal");
            Assert.That(l.TryFire(10.08), Is.True, "écart respecté");
            // Une flèche maintenue (une image par 8 ms pendant une seconde) : jamais plus que le plafond.
            var held = new FocusTick();
            int played = 0;
            for (double t = 50.0; t < 51.0; t += 0.008) if (held.TryFire(t)) played++;
            Assert.That(played, Is.LessThanOrEqualTo(FocusTick.MaxPerSecond));
            Assert.That(played, Is.GreaterThan(0));
        }

        [Test]
        public void Le_plafond_par_seconde_se_libere_apres_une_seconde()
        {
            var l = new FocusTick();
            int n = 0;
            for (int i = 0; i < 40; i++) if (l.TryFire(100.0 + i * FocusTick.MinGapS)) n++;   // ~2,8 s à l'écart minimal
            Assert.That(n, Is.LessThanOrEqualTo(3 * FocusTick.MaxPerSecond));
            Assert.That(l.TryFire(200.0), Is.True, "après une pause tout repart");
            Assert.That(l.TryFire(5.0), Is.True, "horloge remise à zéro : on repart propre");
        }

        [Test]
        public void Le_tick_est_muet_si_les_effets_sont_reduits_ou_le_volume_nul_et_suit_le_volume()
        {
            Assert.That(FocusTick.Enabled(false, 1f), Is.True);
            Assert.That(FocusTick.Enabled(true, 1f), Is.False, "Réduire les effets");
            Assert.That(FocusTick.Enabled(false, 0f), Is.False, "volume nul");
            Assert.That(FocusTick.Level(0.5f), Is.LessThan(FocusTick.Level(1f)));
            Assert.That(FocusTick.Level(2f), Is.EqualTo(FocusTick.Level(1f)), "borné");
            Assert.That(FocusTick.Level(-1f), Is.EqualTo(0f));
            Assert.That(FocusTick.Level(1f), Is.LessThanOrEqualTo(0.2f), "très discret (le clic d'interface vaut 0,8)");
        }

        [Test]
        public void Le_tick_rendu_est_bref_borne_et_sans_clic()
        {
            var s = FocusTick.Render(44100);
            Assert.That(s.Length / 44100.0, Is.LessThan(0.04), "moins de 40 ms");
            Assert.That(s.Max(Math.Abs), Is.InRange(0.3f, 1.01f), "audible mais borné");
            Assert.That(Math.Abs(s[0]), Is.LessThan(0.05f), "attaque sans clic");
            Assert.That(Math.Abs(s[s.Length - 1]), Is.LessThan(0.02f), "relâchement sans clic");
            Assert.That(s.All(v => !float.IsNaN(v)), Is.True);
        }

        // ---------------------------------------------------------------- vignettes des onglets

        [Test]
        public void Chaque_onglet_a_sa_vignette_non_vide_et_distincte()
        {
            Assert.That(TabVignettes.Count, Is.EqualTo(MenuHelp.TabCount), "une vignette par onglet");
            var signatures = new HashSet<string>();
            for (int t = 0; t < TabVignettes.Count; t++)
            {
                Assert.That(TabVignettes.For(t).Count, Is.GreaterThanOrEqualTo(4), $"onglet {t}");
                TabVignettes.Coverage(t, 48, out double covered, out double gold);
                Assert.That(covered, Is.InRange(0.12, 0.85), $"onglet {t} : surface couverte {covered:0.00}");
                var sb = new StringBuilder();
                for (int y = 0; y < 12; y++) for (int x = 0; x < 12; x++) sb.Append((int)TabVignettes.ToneAt(t, (x + 0.5f) / 12, (y + 0.5f) / 12));
                Assert.That(signatures.Add(sb.ToString()), Is.True, $"onglet {t} : même dessin qu'un autre");
            }
            Assert.Throws<ArgumentOutOfRangeException>(() => TabVignettes.For(6));
        }

        [Test]
        public void L_or_d_une_vignette_reste_un_detail_et_les_couleurs_sont_celles_de_la_charte()
        {
            for (int t = 0; t < TabVignettes.Count; t++)
            {
                TabVignettes.Coverage(t, 64, out _, out double gold);
                Assert.That(gold, Is.GreaterThan(0.0), $"onglet {t} : un détail or (comme le logo)");
                Assert.That(gold, Is.LessThanOrEqualTo(TabVignettes.MaxGoldShare), $"onglet {t} : l'or est un détail, pas un aplat ({gold:0.00})");
            }
            Assert.That(TabVignettes.ColorOf(VignetteTone.Gold), Is.EqualTo(BrandPalette.Gold));
            Assert.That(TabVignettes.ColorOf(VignetteTone.Mist), Is.EqualTo(BrandPalette.Mist));
            Assert.That(TabVignettes.ColorOf(VignetteTone.Slate), Is.EqualTo(BrandPalette.Slate));
        }

        [Test]
        public void Les_tons_des_vignettes_se_lisent_sur_la_pastille_nuit()
        {
            // Forme graphique : 3:1 minimum (WCAG 1.4.11) sur la pastille nuit posée sous la vignette.
            foreach (var tone in new[] { VignetteTone.Mist, VignetteTone.Slate, VignetteTone.Gold })
                Assert.That(ItemStatuses.Contrast(TabVignettes.ColorOf(tone), BrandPalette.Night), Is.GreaterThanOrEqualTo(3.0), tone.ToString());
        }

        static List<List<string>> ParseCsv(string text)
        {
            var rows = new List<List<string>>();
            var fields = new List<string>();
            var cur = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"') { cur.Append('"'); i++; }
                        else quoted = false;
                    }
                    else cur.Append(c);
                    continue;
                }
                if (c == '"') { quoted = true; continue; }
                if (c == ',') { fields.Add(cur.ToString()); cur.Clear(); continue; }
                if (c == '\n' || c == '\r')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    fields.Add(cur.ToString());
                    cur.Clear();
                    rows.Add(new List<string>(fields));
                    fields.Clear();
                    continue;
                }
                cur.Append(c);
            }
            if (cur.Length > 0 || fields.Count > 0) { fields.Add(cur.ToString()); rows.Add(new List<string>(fields)); }
            return rows;
        }
    }
}
