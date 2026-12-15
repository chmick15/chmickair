using System;
using System.Linq;
using ChMickair.Sim.Hud;
using NUnit.Framework;

// Charte graphique (identité visuelle, bloc 1) : contrastes prouvés de chaque paire texte / fond (sombre ET clair), palette
// nommée cohérente, tokens sur la grille de 8, couleurs d'état distinctes, chiffres tabulaires.
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class BrandPaletteTests
    {
        [Test]
        public void Chaque_paire_atteint_son_niveau_WCAG()
        {
            var fails = BrandPalette.Pairs().Where(p => p.Worst() < p.Required)
                                            .Select(p => $"{p.Name} : {p.Worst():0.00} < {p.Required}").ToList();
            foreach (var p in BrandPalette.Pairs()) TestContext.WriteLine($"{p.Name} | {p.Level} | {p.Worst():0.00}");
            Assert.That(fails, Is.Empty);
        }

        [Test]
        public void Paires_couvrent_fond_sombre_et_clair()
        {
            var pairs = BrandPalette.Pairs();
            Assert.That(pairs.Count(p => p.Light), Is.GreaterThanOrEqualTo(8), "paires sur fond clair");
            Assert.That(pairs.Count(p => !p.Light), Is.GreaterThanOrEqualTo(20), "paires sur fond sombre");
            Assert.That(pairs.Count(p => p.Name.StartsWith("HUD") || p.Name.StartsWith("Message")), Is.GreaterThanOrEqualTo(10));
            Assert.That(pairs.Select(p => p.Name).Distinct().Count(), Is.EqualTo(pairs.Count), "un nom par paire");
        }

        [Test]
        public void HUD_et_messages_AAA_jusqu_au_gris_moyen()
        {
            foreach (var p in BrandPalette.Pairs().Where(p => p.Name.StartsWith("HUD") || p.Name.StartsWith("Message")))
            {
                if (p.Scenes == BrandPalette.SnowOnly) Assert.That(p.Worst(), Is.GreaterThanOrEqualTo(BrandPalette.AA), p.Name);
                else Assert.That(p.Level, Is.EqualTo(WcagLevel.AAA), p.Name);
            }
        }

        [Test]
        public void Palette_nommee_coherente()
        {
            var sw = BrandPalette.Swatches;
            Assert.That(sw.Select(s => s.Name).Distinct().Count(), Is.EqualTo(sw.Length), "un nom par couleur");
            Assert.That(sw.Select(s => s.Hex).Distinct().Count(), Is.EqualTo(sw.Length), "un hex par couleur");
            foreach (var s in sw)
            {
                StringAssert.IsMatch("^#[0-9A-F]{6}$", s.Hex, s.Name);
                Assert.That(BrandPalette.ToHex(s.Rgb), Is.EqualTo(s.Hex), "aller-retour hex " + s.Name);
                Assert.That(s.Usage, Is.Not.Empty, s.Name);
            }
            foreach (PaletteGroup g in Enum.GetValues(typeof(PaletteGroup)))
                Assert.That(BrandPalette.InGroup(g).Any(), g.ToString());
            // Les champs nommés sont bien dans le tableau (une seule source).
            foreach (var c in new[] { BrandPalette.Night, BrandPalette.Ridge, BrandPalette.Gold, BrandPalette.Teal, BrandPalette.Brick,
                                      BrandPalette.Ink, BrandPalette.Snow, BrandPalette.Success, BrandPalette.AlertFill })
                Assert.That(sw.Any(s => s.Hex == BrandPalette.ToHex(c)), BrandPalette.ToHex(c));
        }

        [Test]
        public void Regle_60_30_10_et_roles_separes()
        {
            // Dominante plus sombre que la secondaire, elle-même plus sombre que l'accent.
            Assert.Less(ItemStatuses.Luminance(BrandPalette.Night), ItemStatuses.Luminance(BrandPalette.Ridge));
            Assert.Less(ItemStatuses.Luminance(BrandPalette.Ridge), ItemStatuses.Luminance(BrandPalette.Gold));
            // L'action (teal), l'or (événement) et le destructif (brique) se distinguent nettement, y compris en daltonisme.
            foreach (Cvd cvd in Enum.GetValues(typeof(Cvd)))
            {
                Rgb S(Rgb c) => ItemStatuses.Simulate(c, cvd);
                Assert.That(ItemStatuses.DeltaE(S(BrandPalette.Teal), S(BrandPalette.Gold)), Is.GreaterThanOrEqualTo(20), "teal / or " + cvd);
                Assert.That(ItemStatuses.DeltaE(S(BrandPalette.Teal), S(BrandPalette.Brick)), Is.GreaterThanOrEqualTo(20), "teal / brique " + cvd);
                Assert.That(ItemStatuses.DeltaE(S(BrandPalette.Gold), S(BrandPalette.Brick)), Is.GreaterThanOrEqualTo(20), "or / brique " + cvd);
            }
            // Le kit et les menus lisent la charte (une seule source de vérité).
            Assert.That(MenuPalette.Accent, Is.EqualTo(BrandPalette.Gold));
            Assert.That(ItemStatuses.PanelRgb, Is.EqualTo(BrandPalette.Night));
            Assert.That(ItemStatuses.CardRgb, Is.EqualTo(BrandPalette.Ridge));
            Assert.That(ItemStatuses.Ink, Is.EqualTo(BrandPalette.Ink));
            Assert.That(ItemStatuses.Color(ItemStatus.Equipped), Is.EqualTo(BrandPalette.Gold));
        }

        [Test]
        public void Etats_distincts_et_lisibles_dans_la_charte()
        {
            // Les couleurs d'état restent conformes (contraste sur carte, daltonisme) avec les fonds de la charte.
            foreach (var s in ItemStatuses.All)
                foreach (Cvd cvd in Enum.GetValues(typeof(Cvd)))
                    Assert.That(ItemStatuses.WorstContrastOnCard(s, cvd), Is.GreaterThanOrEqualTo(4.5), s + " / " + cvd);
            var states = new[] { BrandPalette.Success, BrandPalette.Warning, BrandPalette.Danger, BrandPalette.Objective };
            for (int i = 0; i < states.Length; i++)
                for (int j = i + 1; j < states.Length; j++)
                    Assert.That(ItemStatuses.DeltaE(states[i], states[j]), Is.GreaterThanOrEqualTo(20), $"{i} / {j}");
        }

        [Test]
        public void Degrades_doux_et_lisibles()
        {
            foreach (var g in BrandPalette.Gradients)
            {
                Assert.That(BrandPalette.GradientSpread(g), Is.LessThanOrEqualTo(BrandPalette.MaxGradientSpread), g.Name);
                double need = g.Level == WcagLevel.AAA ? BrandPalette.AAA : BrandPalette.AA;
                Assert.That(ItemStatuses.Contrast(g.Text, g.From), Is.GreaterThanOrEqualTo(need), g.Name + " (haut)");
                Assert.That(ItemStatuses.Contrast(g.Text, g.To), Is.GreaterThanOrEqualTo(need), g.Name + " (bas)");
            }
        }

        [Test]
        public void Composants_bloc3_etats_lisibles()
        {
            // Interrupteur éteint : la piste se distingue du fond de carte (non-texte, 3:1) et le bouton blanc reste visible sur elle.
            var card = BrandPalette.Ridge;
            Assert.That(ItemStatuses.Contrast(BrandPalette.SwitchOff, card), Is.GreaterThanOrEqualTo(1.5), "piste éteinte / carte");
            Assert.That(ItemStatuses.Contrast(BrandPalette.White, BrandPalette.SwitchOff), Is.GreaterThanOrEqualTo(3.0), "bouton / piste éteinte");
            // Bouton désactivé : libellé lisible (AA) sur le fond éteint, même au bas du dégradé (plus sombre : meilleur).
            Assert.That(BrandPalette.Pairs().Single(p => p.Name == "Texte désactivé / bouton désactivé").Worst(), Is.GreaterThanOrEqualTo(BrandPalette.AA));
            // Dégradé de fond sombre : doux (bas à 80-90 % du haut) ; le texte blanc d'un bouton courant garde l'AA sur le haut (le plus clair).
            Assert.That(BrandPalette.GradientBottom, Is.InRange(0.8, 0.9));
        }

        [Test]
        public void Composants_bloc3_lots2_3_paires_lisibles()
        {
            var pairs = InstrumentPalette.Pairs();
            foreach (var p in pairs) TestContext.WriteLine($"{p.Name} | {p.Level} | {p.Worst():0.00}");
            var fails = pairs.Where(p => p.Worst() < p.Required).Select(p => $"{p.Name} : {p.Worst():0.00} < {p.Required}").ToList();
            Assert.That(fails, Is.Empty);
            var all = BrandPalette.Pairs().Concat(pairs).Select(p => p.Name).ToList();
            Assert.That(all.Distinct().Count(), Is.EqualTo(all.Count), "un nom par paire");
            // Les jauges ne dépendent plus d'un fond à 50 % : la plaque est celle du HUD (96 %).
            Assert.That(BrandPalette.HudAlpha, Is.GreaterThanOrEqualTo(0.96));
            Assert.That(InstrumentPalette.FieldEdgeAlpha, Is.InRange(0.3, 0.6), "contour fin mais visible");
        }

        [Test]
        public void Tokens_sur_la_grille_de_8()
        {
            Assert.That(BrandTokens.SpaceTight, Is.EqualTo(UiGrid.Tight));
            Assert.That(BrandTokens.SpaceDefault, Is.EqualTo(UiGrid.Default));
            Assert.That(BrandTokens.SpaceSection, Is.EqualTo(UiGrid.Section));
            foreach (var v in new[] { BrandTokens.SpaceTight, BrandTokens.SpaceDefault, BrandTokens.SpaceSection, BrandTokens.BackingPadX,
                                      BrandTokens.PanelShadowOffset, BrandTokens.PanelShadowBlur, BrandTokens.TargetMin })
                Assert.That(v % 8f, Is.EqualTo(0f), v.ToString());
            Assert.That(BrandTokens.Radius, Is.EqualTo(12f), "rayon de la charte");
            // Exceptions justifiées (bordures fines, 1 à 4 px).
            foreach (var v in new[] { BrandTokens.AccentBar, BrandTokens.FocusWidth, BrandTokens.OutlineWidth, BrandTokens.RuleWidth, BrandTokens.BackingPadY })
                Assert.That(v, Is.InRange(1f, 4f));
        }

        [Test]
        public void ForTint_inverse_Shown()
        {
            foreach (var c in new[] { BrandPalette.Teal, BrandPalette.GoldMuted, BrandPalette.Ridge })
            {
                var t = BrandPalette.ForTint(c);
                Assert.That(BrandPalette.ToHex(BrandPalette.Shown(t, t)), Is.EqualTo(BrandPalette.ToHex(c)));
            }
        }

        [Test]
        public void Chiffres_tabulaires_enveloppent_les_chiffres_seulement()
        {
            Assert.That(TabularDigits.Wrap("1 834 m"), Is.EqualTo("<mspace=0.676em>1</mspace> <mspace=0.676em>834</mspace> m"));
            Assert.That(TabularDigits.Wrap("+2,5 m/s"), Is.EqualTo("+<mspace=0.676em>2</mspace>,<mspace=0.676em>5</mspace> m/s"));
            Assert.That(TabularDigits.Wrap("<color=#12AB34>42</color>"), Is.EqualTo("<color=#12AB34><mspace=0.676em>42</mspace></color>"));
            Assert.That(TabularDigits.Wrap("<size=80%>km</size>"), Is.EqualTo("<size=80%>km</size>"));
            Assert.That(TabularDigits.Wrap(""), Is.EqualTo(""));
            Assert.That(TabularDigits.Wrap(null), Is.Null);
            Assert.That(TabularDigits.Wrap("N"), Is.EqualTo("N"));
            string once = TabularDigits.Wrap("12:05");
            Assert.That(TabularDigits.Wrap(once), Is.EqualTo(once), "idempotent");
        }
    }
}
