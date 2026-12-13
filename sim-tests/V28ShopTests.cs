using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

// v28 : boutique. Quatre voiles de plus (une par marque, seize au total), quatre accessoires (boussole à pied, sac léger
// hike & fly, lampe, sifflet), boussole sans GPS, sac qui accélère un peu la marche, sauvegarde des nouveaux articles.
// Logique pure, sans Unity. Les bornes de physique (banc de vol) sont dans WingModelBenchTests.
namespace ChMickair.Sim.Tests
{
    public class V28ShopTests
    {
        static readonly string[] NewModels = { "niko_prado", "piej_randa", "nanard_zephyr", "chmick_cometa" };
        static readonly string[] NewAccessories = { "acc_boussole", "acc_sac", "acc_lampe", "acc_sifflet" };

        // ------------------------------------------------------------------ voiles

        [Test]
        public void Gamme_QuatreModelesParMarque()
        {
            foreach (var g in new[] { "Niko", "Piej", "Nanard", "Ch'Mick" })
                Assert.That(WingRange.Models.Count(m => m.Gamme == g), Is.InRange(5, 7), g + " : cinq à sept modèles (concordance v33 : v28 + soufflerie)");
            Assert.That(WingRange.Models.Count, Is.EqualTo(24));
        }

        [Test]
        public void NouvellesVoiles_TroisColorisEtExemplairesDansLeCatalogue()
        {
            foreach (var key in NewModels)
            {
                var m = WingRange.Find(key);
                Assert.That(m, Is.Not.Null, key);
                Assert.That(m.Unique.Length, Is.EqualTo(3), key + " : trois coloris propres");
                Assert.That(m.Colours.Length, Is.EqualTo(10), key + " : trois propres, six communs, un secret");
                foreach (var size in WingRange.Sizes)
                    foreach (var c in m.Colours)
                        Assert.That(ShopCatalog.Exists(ShopCatalog.WingId(key, size, c.Key)), Is.True, $"{key} {size} {c.Key}");
            }
        }

        [Test]
        public void NouvellesVoiles_PrixDansLaFourchetteDeLeurMarque()
        {
            var bornes = new Dictionary<string, (int Min, int Max)>
            {
                ["niko_prado"] = (20, 30), ["piej_randa"] = (40, 65), ["nanard_zephyr"] = (70, 110), ["chmick_cometa"] = (90, 120),
            };
            foreach (var kv in bornes)
            {
                var m = WingRange.Find(kv.Key);
                Assert.That(m.Price, Is.InRange(kv.Value.Min, kv.Value.Max), kv.Key + " : prix");
                Assert.That(m.WindMinKmh, Is.LessThan(m.WindMaxKmh), kv.Key + " : plage de vent");
                Assert.That(m.Ease, Is.InRange(1, 5), kv.Key + " : facilité");
                Assert.That(m.Tier, Is.InRange(0, 3), kv.Key + " : niveau");
                Assert.That(ShopCatalog.Get(ShopCatalog.WingId(kv.Key, "M", "origine")).Price, Is.EqualTo(m.Price), kv.Key + " : prix de la liste");
            }
        }

        [Test]
        public void NouvellesVoiles_CaracteresDeVolDistincts()
        {
            var prado = WingRange.Find("niko_prado").Spec("M");
            var randa = WingRange.Find("piej_randa").Spec("M");
            var zephyr = WingRange.Find("nanard_zephyr").Spec("M");
            var cometa = WingRange.Find("chmick_cometa").Spec("M");
            var ecole = WingRange.Find("niko_ecole").Spec("M");

            // Randa 2 : la voile EN-B la plus légère de la gamme (le sac du Hike & Fly).
            var enB = WingRange.Models.Where(m => m.Spec("M").Certification == "EN-B").ToList();
            Assert.That(enB.Min(m => m.Spec("M").CanopyMass), Is.EqualTo(randa.CanopyMass).Within(1e-4f), "Randa : la plus légère des EN-B");
            Assert.That(randa.CanopyMass, Is.LessThan(prado.CanopyMass));

            // Prado 2 : plus vive que l'École (vitesse accélérée), la suite de l'école.
            Assert.That(prado.TargetTopKmh, Is.GreaterThan(ecole.TargetTopKmh), "Prado plus vive que l'École");
            Assert.That(prado.Certification, Is.EqualTo("EN-B"));

            // Zéphyr 22 : la plus lente de la marque Nanard (parakite de vent faible).
            foreach (var other in WingRange.Models.Where(m => m.Gamme == "Nanard" && m.Key != "nanard_zephyr"))
                Assert.That(zephyr.TargetTrimKmh, Is.LessThan(other.Spec("M").TargetTrimKmh), "Zéphyr plus lente que " + other.Key);
            Assert.That(zephyr.Certification, Is.EqualTo("Hors EN"));

            // Cometa 1 : la voile la plus rapide de toute la gamme (accéléré le plus haut).
            float fastest = WingRange.Models.Max(m => m.Spec("M").TargetTopKmh);
            Assert.That(cometa.TargetTopKmh, Is.EqualTo(fastest), "Cometa : accéléré le plus haut");
            Assert.That(cometa.Certification, Is.EqualTo("Non homologuée"));
        }

        [Test]
        public void NouvellesVoiles_PremierExemplaireEtAutresTailles()
        {
            var inv = new Inventory();
            Assert.That(inv.PriceOf("wing_piej_randa_m_azur"), Is.EqualTo(44), "premier exemplaire : prix du modèle");
            inv.Articles.Add("wing_piej_randa_m_azur");
            Assert.That(inv.PriceOf("wing_piej_randa_l_charbon"), Is.EqualTo(9), "une autre taille : 20 % du prix du modèle");
            Assert.That(inv.PriceOf("wing_piej_randa_m_charbon"), Is.EqualTo(ShopCatalog.ColourFloorPrice), "un coloris de plus : au moins le minimum");
        }

        // ------------------------------------------------------------------ accessoires

        [Test]
        public void Accessoires_QuatreNouveauxAvecPrixPoidsEtEffet()
        {
            Assert.That(ShopCatalog.Of(ShopSlot.Accessory).Count, Is.EqualTo(10), "six d'origine et quatre (v28)");
            foreach (var id in NewAccessories)
                Assert.That(ShopCatalog.Get(id).IsAccessory, Is.True, id);

            var b = ShopCatalog.Get("acc_boussole");
            Assert.That(b.Price, Is.EqualTo(8));
            Assert.That(b.WeightKg, Is.EqualTo(0.1f).Within(1e-4f));
            Assert.That(b.Effect, Is.EqualTo(ArticleEffect.Compass));

            var s = ShopCatalog.Get("acc_sac");
            Assert.That(s.Price, Is.EqualTo(30));
            Assert.That(s.WeightKg, Is.EqualTo(0.4f).Within(1e-4f));
            Assert.That(s.Effect, Is.EqualTo(ArticleEffect.LightPack));

            Assert.That(ShopCatalog.Get("acc_lampe").Effect, Is.EqualTo(ArticleEffect.None), "lampe : sans effet de jeu");
            Assert.That(ShopCatalog.Get("acc_sifflet").Effect, Is.EqualTo(ArticleEffect.None), "sifflet : sans effet de jeu");
        }

        [Test]
        public void Accessoires_PesentDansLaMasseEmportee()
        {
            var inv = new Inventory();
            float before = GearLoadout.FlightMass(inv);
            inv.Articles.Add("acc_sac");
            Assert.That(GearLoadout.FlightMass(inv) - before, Is.EqualTo(ShopCatalog.WeightOf("acc_sac")).Within(1e-4f));
        }

        [Test]
        public void Boussole_SeulementSiAchetee_SansGps()
        {
            var inv = new Inventory();
            Assert.That(GearLoadout.HasCompass(inv), Is.False, "sans boussole achetée : pas de cap à pied");
            Assert.That(GearLoadout.HasCompass(null), Is.False, "sans inventaire : pas de boussole");
            inv.Articles.Add("acc_boussole");
            Assert.That(GearLoadout.HasCompass(inv), Is.True, "boussole achetée : cap à pied");
            Assert.That(GearLoadout.HasGps(inv), Is.False, "la boussole n'active pas le GPS");
            Assert.That(GearLoadout.HasRadio(inv), Is.False, "la boussole n'active pas la radio");
            Assert.That(GearLoadout.OwnedAccessories(inv), Does.Contain("acc_boussole"));
        }

        [Test]
        public void SacLeger_AccelereLaMarcheSeulementSiAchete()
        {
            var w = new Walker(TestData.Region, WorldTestData.Trails);
            var inv = new Inventory();
            inv.ApplyToWalker(w);
            Assert.That(w.PackSpeedMult, Is.EqualTo(1f), "sans sac léger : marche d'origine");

            inv.Articles.Add("acc_sac");
            inv.ApplyToWalker(w);
            Assert.That(w.PackSpeedMult, Is.EqualTo(GearLoadout.LightPackSpeedMult).Within(1e-6f), "sac léger : marche accélérée");
            Assert.That(w.PackSpeedMult, Is.GreaterThan(1f).And.LessThan(1.1f), "un peu plus vite, pas davantage");
        }

        // ------------------------------------------------------------------ sauvegarde et textes

        [Test]
        public void Sauvegarde_NouveauxArticlesAllerRetour()
        {
            var inv = new Inventory();
            inv.Articles.Add("wing_nanard_zephyr_l_aube");
            inv.Articles.Add("acc_boussole");
            inv.Articles.Add("acc_sac");
            var back = new Inventory();
            Assert.That(back.FromJson(inv.ToJson()), Is.True, "la sauvegarde se relit");
            Assert.That(back.Owns("wing_nanard_zephyr_l_aube"), Is.True);
            Assert.That(back.HasAccessory("acc_boussole"), Is.True);
            Assert.That(back.HasAccessory("acc_sac"), Is.True);
        }

        [Test]
        public void Textes_NomsDescriptionsEtEffetsDansStringsCsv()
        {
            string root = Path.GetFullPath(Path.Combine(TestData.RegionDir, "..", ".."));
            string text = File.ReadAllText(Path.Combine(root, "i18n", "strings.csv"), Encoding.UTF8);
            var keys = new List<string>();
            foreach (var id in NewAccessories)
            {
                keys.Add("SHOP_" + id.ToUpperInvariant());
                keys.Add("SHOP_" + id.ToUpperInvariant() + "_DESC");
            }
            keys.Add("SHOP_EFFECT_COMPASS");
            keys.Add("SHOP_EFFECT_PACK");
            foreach (var key in NewModels)
            {
                keys.Add("SHOP_WING_" + key.ToUpperInvariant());
                keys.Add("SHOP_WING_" + key.ToUpperInvariant() + "_DESC");
            }
            foreach (var k in keys)
                Assert.That(Regex.IsMatch(text, "(?m)^" + Regex.Escape(k) + ","), Is.True, "texte absent : " + k);
        }
    }
}
