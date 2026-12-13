using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

// Gamme de voiles en exemplaires (modèle × taille × coloris) : catalogue (dix modèles, quatre marques, classes EN),
// cohérence des fiches (tailles, PTV, vitesses, finesse), coloris propres à chaque modèle avec leur motif, achat par
// coloris (plus de recoloration libre) et migration des anciennes sauvegardes (Bios → Niko Bio, etc.).
namespace ChMickair.Sim.Tests
{
    [Category("Gamme")]
    public class WingCatalogTests
    {
        static readonly Dictionary<string, string> GammeClasses = new Dictionary<string, string>
        {
            { "Niko", "EN-A,EN-B" }, { "Piej", "EN-B,EN-C,EN-D" }, { "Nanard", "Hors EN" }, { "Ch'Mick", "Non homologuée,EN-C,EN-D" },
        };

        [Test]
        public void Catalog_EveryModelHasThreeSizesAndTenColours()
        {
            Assert.That(WingRange.Models.Count, Is.EqualTo(24), "vingt-quatre modèles (concordance v33)");
            foreach (var m in WingRange.Models)
            {
                Assert.That(WingRange.Sizes, Is.EqualTo(new[] { "S", "M", "L" }));
                Assert.That(m.Unique.Length, Is.EqualTo(3), $"{m.Key} : trois coloris propres");
                Assert.That(m.Colours.Length, Is.EqualTo(10), $"{m.Key} : trois propres, six communs et l'arc-en-ciel secret (v26)");
                Assert.That(m.Colours.Count(c => c.Common), Is.EqualTo(6));
            }
            Assert.That(ShopCatalog.All.Count(a => a.IsWing), Is.EqualTo(24 * 3 * 10));
        }

        [Test]
        public void Catalog_ClassesFollowTheGamme()
        {
            foreach (var m in WingRange.Models)
                foreach (var size in WingRange.Sizes)
                {
                    var spec = m.Spec(size);
                    string allowed = GammeClasses[m.Gamme];
                    Assert.That(allowed.Split(',').Any(c => c == spec.Certification), Is.True,
                        $"{m.Key} {size} : classe {spec.Certification} hors de la gamme {m.Gamme} ({allowed})");
                    Assert.That(spec.Brand, Is.EqualTo(m.Gamme), $"{m.Key} : la marque de la fiche est la gamme");
                }
            Assert.That(WingRange.Models.Count(m => m.Spec("M").Certification == "EN-A"), Is.EqualTo(2), "école, Tranquila");
            Assert.That(WingRange.Models.Count(m => m.Spec("M").Certification == "EN-D"), Is.EqualTo(3), "Vieja 4, Borée 2 (Piej) et Javelot 2 (Ch'Mick, v27)");
        }

        [Test]
        public void Models_AreNamedAndDescribed()
        {
            foreach (var m in WingRange.Models)
            {
                Assert.That(m.Spec("M").Model, Is.Not.Empty, m.Key);
                Assert.That(m.NameKey, Is.EqualTo("SHOP_WING_" + m.Key.ToUpperInvariant()));
                Assert.That(m.Ease, Is.InRange(1, 5), $"{m.Key} : facilité 1 à 5");
                Assert.That(m.Price, Is.GreaterThan(0), $"{m.Key} : prix");
                Assert.That(m.WindMinKmh, Is.LessThan(m.WindMaxKmh), $"{m.Key} : plage de vent");
            }
        }

        [Test]
        public void Sizes_AreOrderedByAreaAndPtv()     // le PTV influe sur la vitesse et la charge alaire via la fiche
        {
            foreach (var m in WingRange.Models)
            {
                var s = m.Spec("S");
                var mid = m.Spec("M");
                var l = m.Spec("L");
                Assert.That(s.FlatArea, Is.LessThan(mid.FlatArea), m.Key);
                Assert.That(mid.FlatArea, Is.LessThan(l.FlatArea), m.Key);
                Assert.That(s.PtvMax, Is.LessThan(mid.PtvMax), $"{m.Key} : la petite taille va à un PTV plus bas");
                Assert.That(mid.PtvMax, Is.LessThan(l.PtvMax), $"{m.Key} : la grande taille va à un PTV plus haut");
                Assert.That(s.CanopyMass, Is.LessThan(l.CanopyMass), m.Key);
            }
        }

        [Test]
        public void Specs_AreInternallyConsistent()
        {
            foreach (var m in WingRange.Models)
                foreach (var size in WingRange.Sizes)
                {
                    var s = m.Spec(size);
                    string id = $"{m.Key} {size}";
                    Assert.That(s.PtvMin, Is.LessThan(s.PtvMax), id);
                    Assert.That(s.TargetTopKmh, Is.GreaterThan(s.TargetTrimKmh), id + " : accéléré > trim");
                    Assert.That(s.TargetGlide, Is.InRange(4f, 11f), id + " : finesse plausible");
                    // V33-SPEEDWING : la Cometa 1 est une voile de speedfly (chute mini 2,5-3,5 m/s) ; v27 soufflerie : une
                    // mini-voile très chargée chute fort (Sprint 2,4 m/s).
                    if (m.Key == "chmick_cometa") Assert.That(s.TargetMinSink, Is.InRange(2.5f, 3.5f), id + " : chute mini d'une voile de speed");
                    else Assert.That(s.TargetMinSink, Is.InRange(0.9f, 2.6f), id + " : chute mini plausible");
                    // v27 soufflerie : les 2-lignes de compétition dépassent 7 (Borée 7,45).
                    Assert.That(s.FlatAspectRatio(), Is.InRange(4.0f, 7.6f), id + " : allongement");
                    Assert.That(s.FlatSpan * s.FlatSpan / s.FlatArea, Is.EqualTo(s.FlatAspectRatio()).Within(1e-4f));
                    Assert.That(s.ProjectedArea, Is.LessThan(s.FlatArea), id);
                    Assert.That(s.CanopyMass, Is.InRange(2.5f, 6.0f), id + " : masse de voile");
                }
        }

        [Test]
        public void Classes_GlideAndSpeedOrderWithinTheGamme()    // la fiche suit la classe : EN-D > EN-C > EN-A
        {
            float Glide(string key) => WingRange.SpecOf(key, "M").TargetGlide;
            float Trim(string key) => WingRange.SpecOf(key, "M").TargetTrimKmh;
            Assert.That(Glide("piej_vieja"), Is.GreaterThan(Glide("piej_cross")), "EN-D plus fine qu'une EN-C");
            Assert.That(Glide("piej_cross"), Is.GreaterThan(Glide("piej_ruta")), "Cross plus fine que la Ruta (ancienne génération)");
            Assert.That(Glide("niko_ecole"), Is.LessThan(Glide("niko_bio")), "EN-A moins fine que la Bio");
            Assert.That(Glide("niko_tranquila"), Is.LessThan(Glide("niko_ecole")), "la Tranquila est la plus douce des EN-A");
            Assert.That(Glide("nanard_mini"), Is.LessThan(Glide("nanard_soar")), "la mini est la moins fine de la gamme");
            Assert.That(Trim("niko_tranquila"), Is.LessThan(Trim("niko_ecole")));
            Assert.That(Trim("piej_ruta"), Is.LessThan(Trim("piej_cross")));
            Assert.That(Trim("piej_cross"), Is.LessThan(Trim("piej_vieja")));
            Assert.That(Trim("chmick_acro"), Is.GreaterThan(Trim("piej_cross")), "la voltige va plus vite qu'une EN-C");
        }

        [Test]
        public void Colours_AreUniqueWithinEachModel_AndTheirMotifsAreUniqueAcrossTheGamme()
        {
            var seen = new HashSet<string>();
            foreach (var m in WingRange.Models)
            {
                var keys = m.Unique.Select(c => c.Key).ToList();
                Assert.That(keys.Distinct().Count(), Is.EqualTo(keys.Count), m.Key);
                foreach (var c in m.Unique)
                {
                    Assert.That(c.Pattern, Is.Not.EqualTo(WingPattern.Classic), $"{m.Key}/{c.Key} : un motif, pas le dessin d'origine");
                    Assert.That(c.Rep, Is.InRange(1, 9), $"{m.Key}/{c.Key} : répétitions (1 pour un dégradé)");
                    Assert.That(c.Main.Equals(c.Accent), Is.False, $"{m.Key}/{c.Key} : le motif contraste avec le fond");
                    string motif = $"{c.Main.X:F2},{c.Main.Y:F2},{c.Main.Z:F2}|{c.Accent.X:F2},{c.Accent.Y:F2},{c.Accent.Z:F2}|{c.Pattern}|{c.Rep}";
                    Assert.That(seen.Add(motif), Is.True, $"{m.Key}/{c.Key} : même coloris et motif qu'un autre modèle");
                }
            }
            // Les communs : le dessin d'origine et cinq coloris unis, identiques pour tous les modèles.
            var common = WingRange.Common;
            Assert.That(common.Length, Is.EqualTo(6));
            Assert.That(common[0].Key, Is.EqualTo("origine"));
            Assert.That(common.All(c => c.Common && c.Pattern == WingPattern.Classic), Is.True);
            Assert.That(common.Select(c => c.Key).Distinct().Count(), Is.EqualTo(6));
        }

        [Test]
        public void Articles_CarryTheirModelSizeAndColour()
        {
            var a = ShopCatalog.Get("wing_piej_cross_m_neon");
            Assert.That(a.Model.Key, Is.EqualTo("piej_cross"));
            Assert.That(a.WingSize, Is.EqualTo("M"));
            Assert.That(a.Colour.Key, Is.EqualTo("neon"));
            Assert.That(a.Colors.Length, Is.EqualTo(1));
            Assert.That(a.NameKey, Is.EqualTo("SHOP_WING_PIEJ_CROSS"), "un modèle, un nom : la taille et le coloris s'ajoutent à l'affichage");
            Assert.That(a.ColourNameKey, Is.EqualTo("SHOP_WCOL_NEON"));
            Assert.That(ShopCatalog.WingSpecOf(a.Id).Model, Is.EqualTo("Cross 5"));
            Assert.That(ShopCatalog.WingSpecOf(a.Id).Size, Is.EqualTo("M"));
            Assert.That(ShopCatalog.WingSpecOf("wing_piej_cross_l_neon").FlatArea, Is.GreaterThan(ShopCatalog.WingSpecOf(a.Id).FlatArea));
            Assert.That(ShopCatalog.WingId("niko_bio", "S", "origine"), Is.EqualTo(ShopCatalog.DefaultWing));
        }

        [Test]
        public void Purchase_IsPerColour_AndOnlyOnce()
        {
            var inv = new Inventory { Coins = 1000 };
            const string neon = "wing_piej_cross_m_neon";
            const string corail = "wing_piej_cross_m_corail";
            Assert.That(inv.Buy(neon), Is.EqualTo(Inventory.BuyResult.Ok));
            Assert.That(inv.Coins, Is.EqualTo(1000 - ShopCatalog.Get(neon).Price));
            Assert.That(inv.Buy(neon), Is.EqualTo(Inventory.BuyResult.Owned));
            Assert.That(inv.Buy(corail), Is.EqualTo(Inventory.BuyResult.Ok), "un autre coloris du même modèle : un autre achat");
            Assert.That(inv.Owns(neon) && inv.Owns(corail), Is.True);
            Assert.That(GearLoadout.OwnedOf(inv, ShopSlot.Wing), Does.Contain(neon).And.Contain(corail));
        }

        [Test]
        public void Owned_WingCanOnlyBeWornInItsColour()
        {
            var inv = new Inventory { Coins = 1000 };
            const string neon = "wing_piej_cross_m_neon";
            inv.Buy(neon);
            Assert.That(GearLoadout.Equip(inv, neon, true), Is.EqualTo(EquipResult.Ok));
            Assert.That(ShopCatalog.EquippedWing(inv).Model, Is.EqualTo("Cross 5"));
            Assert.That(inv.Owns("wing_piej_cross_m_corail"), Is.False, "un autre coloris n'est pas porté sans achat");
            Assert.That(inv.Worn(ShopSlot.Wing), Is.EqualTo(neon));
        }

        [Test]
        public void SellingAnExemplar_LeavesTheOtherColours()
        {
            var inv = new Inventory { Coins = 1000 };
            inv.Buy("wing_piej_cross_m_neon");
            inv.Buy("wing_piej_cross_m_corail");
            inv.Equip("wing_piej_cross_m_corail");
            Assert.That(inv.Sell("wing_piej_cross_m_neon"), Is.EqualTo(Inventory.SellResult.Ok));
            Assert.That(inv.Owns("wing_piej_cross_m_neon"), Is.False);
            Assert.That(inv.Owns("wing_piej_cross_m_corail"), Is.True);
        }

        [Test]
        public void Resized_ScalesAreaMassAndPtv_KeepsTheProfile()
        {
            var m = WingSpec.Cross();
            var l = m.Resized("L", 1.08f);
            Assert.That(l.FlatArea, Is.EqualTo(m.FlatArea * 1.08f).Within(1e-4f));
            Assert.That(l.FlatAspectRatio(), Is.EqualTo(m.FlatAspectRatio()).Within(1e-3f), "même allongement");
            Assert.That(l.CanopyMass, Is.EqualTo(m.CanopyMass * 1.08f).Within(1e-4f));
            Assert.That(l.PtvMax, Is.EqualTo(m.PtvMax * 1.08f).Within(1e-3f));
            Assert.That(l.TargetGlide, Is.EqualTo(m.TargetGlide), "la copie garde le profil et la finesse de la fiche");
            Assert.That(m.Size, Is.EqualTo("M"), "la fiche d'origine n'est pas modifiée");
            Assert.That(l.Size, Is.EqualTo("L"));
        }

        // ---------------------------------------------------------------- migration

        static Inventory Load(string json)
        {
            var inv = new Inventory();
            Assert.That(inv.FromJson(json), Is.True, "sauvegarde lisible");
            return inv;
        }

        [Test]
        public void Migration_BiosKeepsItsColourAsNikoBio()
        {
            // Ancienne sauvegarde : la Bios portée, coloris 2 (jaune soleil) ; la Cross possédée, coloris 1 (vert sapin).
            var inv = Load("{\"version\":2,\"mode\":0,\"items\":{},\"gear\":{},\"coins\":40,\"flags\":{}," +
                           "\"articles\":{\"wing_bios\":true,\"wing_cross\":true,\"jacket_std\":true}," +
                           "\"colors\":{\"wing_bios\":2,\"wing_cross\":1}," +
                           "\"worn\":{\"wing\":\"wing_bios\",\"jacket\":\"jacket_std\"},\"dropped\":[]}");
            Assert.That(inv.Owns("wing_niko_bio_s_jaune_soleil"), Is.True, "la Bios devient la Niko Bio S, couleur gardée");
            Assert.That(inv.Worn(ShopSlot.Wing), Is.EqualTo("wing_niko_bio_s_jaune_soleil"), "la voile portée reste portée");
            Assert.That(inv.Owns("wing_piej_cross_m_vert_sapin"), Is.True, "la Cross possédée devient la Piej Cross 5 M");
            Assert.That(inv.Owns("wing_bios") || inv.Owns("wing_cross"), Is.False, "plus d'anciens identifiants");
            Assert.That(ShopCatalog.EquippedWing(inv).Model, Is.EqualTo("Bio"));
            Assert.That(inv.Coins, Is.EqualTo(40));
            Assert.That(inv.Worn(ShopSlot.Jacket), Is.EqualTo("jacket_std_bleu"));
        }

        [Test]
        public void Migration_IsStableAcrossSaves()
        {
            var inv = Load("{\"version\":2,\"mode\":0,\"items\":{},\"gear\":{},\"coins\":0,\"flags\":{}," +
                           "\"articles\":{\"wing_mini\":true},\"colors\":{\"wing_mini\":5},\"worn\":{\"wing\":\"wing_mini\"}}");
            Assert.That(inv.Owns("wing_nanard_mini_m_gris_anthracite"), Is.True, "coloris 5 : gris anthracite");
            Assert.That(inv.Worn(ShopSlot.Wing), Is.EqualTo("wing_nanard_mini_m_gris_anthracite"));
            var back = new Inventory();
            Assert.That(back.FromJson(inv.ToJson()), Is.True);
            Assert.That(back.Owns("wing_nanard_mini_m_gris_anthracite") && back.Worn(ShopSlot.Wing) == "wing_nanard_mini_m_gris_anthracite", Is.True);
            Assert.That(back.Owns("wing_niko_bio_s_origine"), Is.True, "le départ reste possédé");
        }

        [Test]
        public void Migration_UnknownColourIndexIsClamped_AndNoWingIsLost()
        {
            var inv = Load("{\"version\":2,\"mode\":0,\"items\":{},\"gear\":{},\"coins\":0,\"flags\":{}," +
                           "\"articles\":{\"wing_ecole\":true},\"colors\":{\"wing_ecole\":42},\"worn\":{\"wing\":\"wing_bios\"}}");
            Assert.That(inv.Owns("wing_niko_ecole_m_gris_anthracite"), Is.True, "coloris hors plage : le dernier");
            Assert.That(inv.Owns("wing_niko_bio_s_origine"), Is.True, "départ toujours possédé");
            Assert.That(inv.Worn(ShopSlot.Wing), Is.EqualTo("wing_niko_bio_s_origine"), "voile portée d'origine");
        }

        [Test]
        public void LegacyWingIds_MapToTheRightModelAndSize()
        {
            Assert.That(ShopCatalog.LegacyWingId("wing_bios", 0), Is.EqualTo("wing_niko_bio_s_origine"));
            Assert.That(ShopCatalog.LegacyWingId("wing_ecole", 0), Is.EqualTo("wing_niko_ecole_m_origine"));
            Assert.That(ShopCatalog.LegacyWingId("wing_cross", 3), Is.EqualTo("wing_piej_cross_m_bleu_glacier"));
            Assert.That(ShopCatalog.LegacyWingId("wing_mini", 4), Is.EqualTo("wing_nanard_mini_m_violet_alpin"));
            Assert.That(ShopCatalog.LegacyWingId("wing_acro", 0), Is.Null, "pas une ancienne voile");
            foreach (var old in new[] { "wing_bios", "wing_ecole", "wing_cross", "wing_mini" })
                for (int c = 0; c < 6; c++)
                    Assert.That(ShopCatalog.Exists(ShopCatalog.LegacyWingId(old, c)), Is.True, old + " " + c);
        }
    }
}
