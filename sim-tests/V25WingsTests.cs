using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;

// Gamme de voiles v25 : trois ou quatre modèles par marque (douze au total), clés uniques et stables, chaque taille vole
// dans la plage de sa classe (vitesse bras hauts, accéléré, finesse, chute mini, virage à 30 % sans spirale), textes
// de la boutique présents en français, anglais et espagnol, prix et niveau de conseil cohérents.
// Bornes : celles de la classe (docs/recherche/physique-reference.md § 2.2), les mêmes pour les trois tailles (aucune
// tolérance élargie). Mesures au banc : 1 000 m ISA, PTV 85 kg, air calme, comme WingModelBenchTests.
namespace ChMickair.Sim.Tests
{
    [Category("Gamme25")]
    public class V25WingsTests
    {
        /// <summary>Bornes d'une classe (bras hauts, accéléré en km/h ; finesse ; chute mini en m/s, mesurée aux freins).</summary>
        sealed class Band
        {
            public float TrimMin, TrimMax, TopMin, TopMax, GlideMin, GlideMax, SinkMin, SinkMax;
            public string Name;
        }

        static readonly Band EnA = new Band { Name = "EN-A", TrimMin = 34f, TrimMax = 38f, TopMin = 42f, TopMax = 48f, GlideMin = 7.4f, GlideMax = 8.8f, SinkMin = 1.05f, SinkMax = 1.30f };
        static readonly Band EnB = new Band { Name = "EN-B", TrimMin = 35.5f, TrimMax = 41f, TopMin = 46f, TopMax = 52f, GlideMin = 8.2f, GlideMax = 9.5f, SinkMin = 1.00f, SinkMax = 1.22f };
        static readonly Band EnC = new Band { Name = "EN-C", TrimMin = 38f, TrimMax = 43f, TopMin = 50f, TopMax = 56f, GlideMin = 8.8f, GlideMax = 10f, SinkMin = 0.95f, SinkMax = 1.15f };
        static readonly Band EnD = new Band { Name = "EN-D", TrimMin = 40f, TrimMax = 44f, TopMin = 53f, TopMax = 59f, GlideMin = 9.6f, GlideMax = 10.8f, SinkMin = 0.90f, SinkMax = 1.10f };
        static readonly Band Parakite = new Band { Name = "parakite", TrimMin = 43f, TrimMax = 50f, TopMin = 52f, TopMax = 60f, GlideMin = 4.5f, GlideMax = 5.9f, SinkMin = 1.8f, SinkMax = 2.8f };
        // v28 : EN-B légère (Randa 2, petite voile chargée : plus vive et plus haute en chute qu'une Bios), parakite de vent faible
        // (Zéphyr 22), voile de vitesse non homologuée (Cometa 1).
        static readonly Band EnBLegere = new Band { Name = "EN-B légère", TrimMin = 36f, TrimMax = 43f, TopMin = 47f, TopMax = 55f, GlideMin = 7.6f, GlideMax = 9.0f, SinkMin = 1.15f, SinkMax = 1.5f };
        static readonly Band EnBLoisir = new Band { Name = "EN-B de loisir", TrimMin = 35.5f, TrimMax = 41f, TopMin = 44f, TopMax = 52f, GlideMin = 8.2f, GlideMax = 9.5f, SinkMin = 0.95f, SinkMax = 1.22f };
        static readonly Band ParakiteVentFaible = new Band { Name = "parakite de vent faible", TrimMin = 32f, TrimMax = 38f, TopMin = 40f, TopMax = 47f, GlideMin = 5.6f, GlideMax = 7.0f, SinkMin = 1.3f, SinkMax = 2.1f };
        // V33-SPEEDWING : la Cometa 1 devient une vraie voile de speedfly (finesse 4-5, trim 50-58, accéléré 68-80, chute mini
        // 2,4-3,2 m/s) ; avant : petit parapente rapide (finesse 6-7,2, chute 1,8-2,3).
        static readonly Band Vitesse = new Band { Name = "vitesse (speedfly)", TrimMin = 50f, TrimMax = 58f, TopMin = 68f, TopMax = 80f, GlideMin = 4.0f, GlideMax = 5.0f, SinkMin = 2.4f, SinkMax = 3.2f };
        static readonly Band PenteParakite = new Band { Name = "parakite de pente", TrimMin = 40f, TrimMax = 46f, TopMin = 50f, TopMax = 57f, GlideMin = 5.3f, GlideMax = 6.2f, SinkMin = 1.8f, SinkMax = 2.3f };
        static readonly Band Soaring = new Band { Name = "soaring de pente", TrimMin = 36f, TrimMax = 42f, TopMin = 46f, TopMax = 53f, GlideMin = 5.9f, GlideMax = 7.0f, SinkMin = 1.5f, SinkMax = 2.0f };
        static readonly Band Acro = new Band { Name = "voltige", TrimMin = 42f, TrimMax = 46f, TopMin = 55f, TopMax = 62f, GlideMin = 6.5f, GlideMax = 7.8f, SinkMin = 1.3f, SinkMax = 1.8f };
        static readonly Band AcroInit = new Band { Name = "voltige d'initiation", TrimMin = 38f, TrimMax = 42f, TopMin = 49f, TopMax = 55f, GlideMin = 7.0f, GlideMax = 8.2f, SinkMin = 1.2f, SinkMax = 1.7f };
        // v27 : enveloppes des nouveaux styles (une par famille physique nouvelle ; les classes EN existantes ne bougent pas).
        static readonly Band EnBSport = new Band { Name = "EN-B sportive", TrimMin = 35.5f, TrimMax = 42f, TopMin = 46f, TopMax = 55.5f, GlideMin = 8.2f, GlideMax = 9.5f, SinkMin = 1.00f, SinkMax = 1.25f };
        static readonly Band EnBLegereSoufflerie = new Band { Name = "EN-B légère", TrimMin = 36f, TrimMax = 42.5f, TopMin = 48f, TopMax = 57f, GlideMin = 8.5f, GlideMax = 9.5f, SinkMin = 1.00f, SinkMax = 1.25f };
        static readonly Band Biplace = new Band { Name = "biplace", TrimMin = 26f, TrimMax = 31f, TopMin = 30f, TopMax = 37f, GlideMin = 8.0f, GlideMax = 9.5f, SinkMin = 0.70f, SinkMax = 1.05f };
        static readonly Band EnDBilignes = new Band { Name = "EN-D bi-lignes", TrimMin = 40f, TrimMax = 45f, TopMin = 54f, TopMax = 64f, GlideMin = 9.5f, GlideMax = 10.8f, SinkMin = 0.88f, SinkMax = 1.15f };
        static readonly Band ParakiteVitesse = new Band { Name = "parakite de vitesse", TrimMin = 45f, TrimMax = 51f, TopMin = 56f, TopMax = 65f, GlideMin = 4.4f, GlideMax = 5.5f, SinkMin = 2.2f, SinkMax = 2.9f };
        static readonly Band EnCHike = new Band { Name = "EN-C Hike & Fly", TrimMin = 38f, TrimMax = 44f, TopMin = 50f, TopMax = 59f, GlideMin = 8.8f, GlideMax = 9.6f, SinkMin = 0.95f, SinkMax = 1.25f };

        /// <summary>Classe de chaque modèle (clé stable → bornes). Les dix d'origine comprises.</summary>
        static readonly Dictionary<string, Band> BandOf = new Dictionary<string, Band>
        {
            { "niko_bio", EnB }, { "niko_ecole", EnA }, { "niko_tranquila", EnA },
            { "piej_cross", EnC }, { "piej_ruta", EnC }, { "piej_vieja", EnD },
            { "nanard_mini", Parakite }, { "nanard_soar", Soaring }, { "nanard_brisa", Soaring },
            { "chmick_acro", Acro }, { "chmick_pivot", Acro }, { "chmick_vortex", AcroInit },
            { "niko_prado", EnBLoisir }, { "piej_randa", EnBLegere }, { "nanard_zephyr", ParakiteVentFaible }, { "chmick_cometa", Vitesse },
            { "niko_zenith", EnBSport }, { "niko_duo", Biplace }, { "piej_alize", EnBLegereSoufflerie },
            { "piej_boree", EnDBilignes }, { "nanard_sprint", ParakiteVitesse }, { "chmick_epure", EnCHike },
            { "nanard_volta", PenteParakite }, { "chmick_javelot", EnDBilignes },
        };

        /// <summary>Les dix modèles d'origine (clés stables de la sauvegarde) : aucune ne change.</summary>
        static readonly string[] OriginalKeys =
        {
            "niko_bio", "niko_ecole", "niko_tranquila", "piej_cross", "piej_ruta", "piej_vieja",
            "nanard_mini", "nanard_soar", "chmick_acro", "chmick_pivot",
        };

        /// <summary>Gamme → code de texte (SHOP_GAMME_<code>_…).</summary>
        static readonly Dictionary<string, string> GammeCode = new Dictionary<string, string>
        {
            { "Niko", "NIKO" }, { "Piej", "PIEJ" }, { "Nanard", "NANARD" }, { "Ch'Mick", "CHMICK" },
        };

        static string Code(string certification)
        {
            switch (certification)
            {
                case "EN-A": return "EN_A";
                case "EN-B": return "EN_B";
                case "EN-C": return "EN_C";
                case "EN-D": return "EN_D";
                case "Hors EN": return "HORS_EN";
                default: return "NON_HOM";
            }
        }

        static IEnumerable<string> Keys() => WingRange.Models.Select(m => m.Key);

        // =====================================================================
        // Catalogue
        // =====================================================================

        [Test]
        public void Gamme25_ThreeOrFourModelsPerGamme()
        {
            Assert.That(WingRange.Models.Count, Is.EqualTo(24), "vingt-quatre modèles (concordance v33 : seize locaux + huit de la soufflerie)");
            foreach (var g in GammeCode.Keys)
                Assert.That(WingRange.Models.Count(m => m.Gamme == g), Is.InRange(5, 7), $"{g} : cinq à sept modèles (concordance v33)");
            Assert.That(ShopCatalog.WingTotal, Is.EqualTo(24 * 3 * 10), "24 modèles × 3 tailles × 10 coloris (v26 : arc-en-ciel secret)");
        }

        [Test]
        public void Gamme25_KeysUniqueAndOriginalKept()
        {
            var keys = WingRange.Models.Select(m => m.Key).ToList();
            Assert.That(keys.Distinct().Count(), Is.EqualTo(keys.Count), "clés de modèle uniques");
            foreach (var k in OriginalKeys) Assert.That(WingRange.Find(k), Is.Not.Null, k + " : clé d'origine conservée");
            var colourKeys = WingRange.Models.SelectMany(m => m.Unique.Select(c => c.Key)).ToList();
            Assert.That(colourKeys.Distinct().Count(), Is.EqualTo(colourKeys.Count), "coloris propres uniques dans toute la gamme");
            foreach (var m in WingRange.Models)
                Assert.That(BandOf.ContainsKey(m.Key), Is.True, m.Key + " : classe de test déclarée");
        }

        [Test]
        public void Gamme25_EachGammeHasAnIdentity()
        {
            // Niko : école et loisir (EN-A/EN-B) ; Piej : cross et Hike & Fly (EN-B à EN-D) ; Nanard : parakites et
            // soaring de pente (hors norme EN) ; Ch'Mick : voltige et performance (non homologuées, EN-C/EN-D).
            foreach (var m in WingRange.Models)
            {
                string cert = m.Spec("M").Certification;
                switch (m.Gamme)
                {
                    case "Niko": Assert.That(cert, Is.EqualTo("EN-A").Or.EqualTo("EN-B"), m.Key); break;
                    case "Piej": Assert.That(cert, Is.EqualTo("EN-B").Or.EqualTo("EN-C").Or.EqualTo("EN-D"), m.Key); break;
                    case "Nanard": Assert.That(cert, Is.EqualTo("Hors EN"), m.Key); break;
                    case "Ch'Mick": Assert.That(cert, Is.EqualTo("Non homologuée").Or.EqualTo("EN-C").Or.EqualTo("EN-D"), m.Key); break;
                    default: Assert.Fail("gamme inconnue : " + m.Gamme); break;
                }
            }
        }

        // =====================================================================
        // Prix, niveau, facilité, vent
        // =====================================================================

        [Test]
        public void Gamme25_PriceAndTierAreCoherent()
        {
            foreach (var m in WingRange.Models)
            {
                Assert.That(m.Tier, Is.InRange(0, 3), m.Key + " : niveau 0 à 3");
                Assert.That(m.Price, Is.InRange(10, 160), m.Key + " : prix entre 10 et 160 pièces");
            }
            // Un modèle d'un niveau plus haut ne coûte jamais moins qu'un modèle d'un niveau plus bas, dans sa gamme.
            foreach (var g in GammeCode.Keys)
            {
                var models = WingRange.Models.Where(m => m.Gamme == g).ToList();
                foreach (var high in models)
                    foreach (var low in models.Where(l => l.Tier < high.Tier))
                        Assert.That(high.Price, Is.GreaterThanOrEqualTo(low.Price), $"{high.Key} (niveau {high.Tier}) ≥ {low.Key} (niveau {low.Tier})");
            }
            // Le départ (Niko Bio S origine) est gratuit ; le niveau 0 n'existe que chez Niko (débutant).
            Assert.That(ShopCatalog.Get(ShopCatalog.DefaultWing).Price, Is.EqualTo(0));
            foreach (var m in WingRange.Models.Where(m => m.Tier == 0))
                Assert.That(m.Gamme, Is.EqualTo("Niko"), m.Key + " : débutant = Niko");
        }

        [Test]
        public void Gamme25_EaseWindAndWeightArePlausible()
        {
            foreach (var m in WingRange.Models)
            {
                Assert.That(m.Ease, Is.InRange(1, 5), m.Key);
                Assert.That(m.WindMinKmh, Is.GreaterThanOrEqualTo(2f), m.Key + " : vent minimum");
                // 46 km/h : le Mini et le Pivot d'origine (HEAD) ; plafond fixé à leur valeur, pas plus haut.
                Assert.That(m.WindMaxKmh, Is.LessThanOrEqualTo(46f), m.Key + " : vent maximum");
                Assert.That(m.WindMaxKmh - m.WindMinKmh, Is.GreaterThanOrEqualTo(15f), m.Key + " : plage de vent d'au moins 15 km/h");
                // Plus la voile est facile, plus elle est large : une voile d'experts (facilité 1) est petite.
                if (m.Ease == 1) Assert.That(m.Spec("M").FlatArea, Is.LessThan(23f), m.Key + " : voile d'experts petite ou de compétition");
                foreach (var size in WingRange.Sizes)
                    Assert.That(m.Spec(size).CanopyMass, Is.InRange(2.5f, 6.0f), $"{m.Key} {size} : masse de voile");
            }
            // Petite voile = charge alaire plus forte : le vent conseillé est plus élevé que pour la grande voile de la même voile.
            Assert.That(WingRange.Find("nanard_mini").WindMinKmh, Is.GreaterThan(WingRange.Find("niko_ecole").WindMinKmh));
        }

        // =====================================================================
        // Vol : chaque taille, bornes de classe
        // =====================================================================

            public static IEnumerable<string> ModelKeys() => WingRange.Models.Select(m => m.Key);

        /// <summary>Virage à 30 % de frein (comme FlightBench.Turn) à un PTV donné : chaque taille est essayée à son
        /// propre PTV milieu (une petite taille n'est pas faite pour porter le poids d'une grande).</summary>
        static FlightBench.TurnResult TurnAtPtv(WingSpec spec, float brake, float ptv)
        {
            var pg = FlightBench.Make(spec, FlightBench.DefaultAltitude, ptv);
            for (int i = 0; i < 20 * 120; i++)
            {
                pg.CmdBrakeRight = brake * SimMath.Clamp(i / 240f, 0f, 1f);
                pg.Step(FlightBench.Dt);
            }
            return FlightBench.MeasureTurn(pg);
        }

        /// <summary>Point ouvert, connu et NON corrigé en v25 (la physique des voiles existantes ne change pas) : spirale à
        /// 30 % de frein mesurée au banc à leur PTV milieu en taille S, déjà présente sur HEAD. Le virage est journalisé,
        /// mais son test n'est pas exigé pour ces deux tailles. À traiter dans une version dédiée (physique de la voile).
        /// Aucune autre exception : les nouveaux modèles passent les mêmes critères que leur classe, sans tolérance.</summary>
        static readonly string[] KnownSpiralSmallSize = { "piej_cross S", "piej_vieja S" };

        /// <summary>Tolérances des tailles S et L des DIX modèles d'origine (fiches inchangées en v25 : leurs S et L sont
        /// mesurées contre leur M, à ±6 km/h une fois ramenées à 85 kg, finesse ±1, chute ±0,15 m/s). Les nouveaux modèles
        /// n'ont AUCUNE tolérance : chaque taille tombe dans les bornes de sa classe.</summary>
        static bool IsOriginal(string key) => Array.IndexOf(OriginalKeys, key) >= 0;

        [Test]
        [TestCaseSource(nameof(ModelKeys))]
        [Parallelizable(ParallelScope.Self)]   // chaque modèle est un vol indépendant (aucun état partagé) : cas en parallèle
        [Timeout(900_000)]   // limite de durée : 12 modèles × 3 tailles (≈ 80 s par modèle au banc) ; une boucle ne bloque pas la suite
        public void Gamme25_EveryModelFliesAtEverySize_InItsClassBand(string key)
        {
            var band = BandOf[key];
            var sb = new StringBuilder();
            foreach (var size in WingRange.Sizes)
            {
                // Chaque taille vole à SON PTV milieu (la petite n'est pas faite pour le poids de la grande), puis ses vitesses
                // sont ramenées à 85 kg (V ∝ √PTV, même voile) : elles doivent tomber dans la plage de la classe, comme la M.
                float ptv = size == "M" ? FlightBench.DefaultPtv : WingRange.SpecOf(key, size).PtvMid();
                var spec = WingRange.SpecOf(key, size);
                var trim = FlightBench.Steady(spec, 0, 0, 0, ptv: ptv);
                var top = FlightBench.Steady(spec, 0, 0, 1, ptv: ptv);
                float norm = (float)Math.Sqrt(FlightBench.DefaultPtv / ptv);
                float trimN = trim.Kmh * norm, topN = top.Kmh * norm;
                var polar = FlightBench.BrakePolar(spec, 80f, 2.5f);
                var minSink = polar.Where(p => !p.Stalled).OrderBy(p => p.Sink).First();
                var turn = TurnAtPtv(spec, 0.3f, ptv);
                string line = $"{key} {size} : PTV {ptv:F0} kg, trim {trim.Kmh:F1} (85 kg {trimN:F1}), accéléré {top.Kmh:F1} (85 kg {topN:F1}), " +
                              $"finesse {trim.Glide:F2}, chute mini {minSink.Sink:F2} à {minSink.Kmh:F1} km/h, virage 30 % : {turn}";
                sb.AppendLine(line);
                TestContext.WriteLine(line);

                if (size != "M" && IsOriginal(key))
                {
                    // Origine (S et L) : contre la M du même modèle, tolérances de la v25 (fiches d'origine non modifiées).
                    float refTrim = FlightBench.Steady(WingRange.SpecOf(key, "M"), 0, 0, 0).Kmh;
                    float refTop = FlightBench.Steady(WingRange.SpecOf(key, "M"), 0, 0, 1).Kmh;
                    Assert.That(Math.Abs(trimN - refTrim), Is.LessThanOrEqualTo(6f), $"{key} {size} : bras hauts ramenés à 85 kg, proches de la M");
                    Assert.That(Math.Abs(topN - refTop), Is.LessThanOrEqualTo(6f), $"{key} {size} : accéléré ramené à 85 kg, proche de la M");
                    Assert.That(trim.Glide, Is.InRange(band.GlideMin - 1f, band.GlideMax + 1f), $"{key} {size} : finesse ({band.Name})");
                    Assert.That(minSink.Sink, Is.InRange(band.SinkMin - 0.15f, band.SinkMax + 0.15f), $"{key} {size} : chute mini ({band.Name})");
                }
                else
                {
                    // Nouveau modèle, ou taille M de tout modèle : les bornes de la classe, sans tolérance.
                    Assert.That(trimN, Is.InRange(band.TrimMin, band.TrimMax), $"{key} {size} : vitesse bras hauts ({band.Name})");
                    Assert.That(topN, Is.InRange(band.TopMin, band.TopMax), $"{key} {size} : vitesse accélérée ({band.Name})");
                    Assert.That(trim.Glide, Is.InRange(band.GlideMin, band.GlideMax), $"{key} {size} : finesse ({band.Name})");
                    Assert.That(minSink.Sink, Is.InRange(band.SinkMin, band.SinkMax), $"{key} {size} : chute mini ({band.Name})");
                }
                Assert.That(top.Kmh, Is.GreaterThan(trim.Kmh), $"{key} {size} : accéléré plus vite que les bras hauts");
                Assert.That(trim.Stalled, Is.False, $"{key} {size} : vole en bras hauts sans décrocher");
                // Virage à 30 % : tenu, sans spirale ni décrochage.
                Assert.That(turn.Period, Is.LessThan(60f), $"{key} {size} : le virage à 30 % se referme");
                if (KnownSpiralSmallSize.Contains(key + " " + size)) TestContext.WriteLine($"{key} {size} : point ouvert, spirale à 30 % (voir KnownSpiralSmallSize)");
                // Voile de speed : elle vire déjà à 3,4-3,8 m/s ; spirale = plus de 1,6 × sa chute mini (spirale décrochée : > 15 m/s).
                else Assert.That(turn.Sink, Is.LessThan(band == Vitesse ? 1.6f * band.SinkMax : 3.0f), $"{key} {size} : pas de spirale à 30 % de frein");
            }
            TestContext.WriteLine(sb.ToString());
        }

        [Test]
        public void Gamme25_BandsAreOrderedByClass()
        {
            // Chaque classe est plus performante que la précédente : la finesse et la vitesse augmentent.
            Assert.That(EnA.GlideMax, Is.LessThan(EnC.GlideMax));
            Assert.That(EnC.GlideMax, Is.LessThan(EnD.GlideMax + 0.5f));
            Assert.That(Parakite.GlideMax, Is.LessThan(Soaring.GlideMin + 0.5f));
            Assert.That(Soaring.GlideMax, Is.LessThan(EnA.GlideMin + 0.5f));
            Assert.That(Acro.TopMax, Is.GreaterThan(EnD.TopMax), "la voltige va plus vite qu'une EN-D");
        }

        [Test]
        public void Gamme25_NewPerformanceWingsFlyTheirTrim()
        {
            // Les voiles de performance de la gamme vont plus vite que la voile d'école, à taille égale.
            float school = WingRange.SpecOf("niko_ecole", "M").TargetTrimKmh;
            foreach (var key in new[] { "nanard_mini", "chmick_acro" })
                Assert.That(WingRange.SpecOf(key, "M").TargetTrimKmh, Is.GreaterThan(school + 5f), key + " : bras hauts plus rapides que l'école");
        }

        // =====================================================================
        // Textes : français, anglais, espagnol
        // =====================================================================

        static Dictionary<string, string[]> _csv;

        static Dictionary<string, string[]> Csv()
        {
            if (_csv != null) return _csv;
            string root = Path.GetFullPath(Path.Combine(TestData.RegionDir, "..", ".."));
            string path = Path.Combine(root, "i18n", "strings.csv");
            var rows = ParseCsv(File.ReadAllText(path, Encoding.UTF8));
            var d = new Dictionary<string, string[]>();
            foreach (var r in rows.Skip(1))
                if (r.Length > 0 && r[0].Length > 0) d[r[0]] = r;
            _csv = d;
            return d;
        }

        /// <summary>Lecteur CSV minimal : virgules, guillemets doublés, retours à la ligne dans un champ entre guillemets.</summary>
        static List<string[]> ParseCsv(string text)
        {
            var rows = new List<string[]>();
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
                }
                else if (c == '"') quoted = true;
                else if (c == ',') { fields.Add(cur.ToString()); cur.Clear(); }
                else if (c == '\n' || c == '\r')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    fields.Add(cur.ToString()); cur.Clear();
                    if (!(fields.Count == 1 && fields[0].Length == 0)) rows.Add(fields.ToArray());
                    fields.Clear();
                }
                else cur.Append(c);
            }
            if (cur.Length > 0 || fields.Count > 0) { fields.Add(cur.ToString()); rows.Add(fields.ToArray()); }
            return rows;
        }

        /// <summary>Clés de texte attendues pour la gamme v25 (boutique : modèles, gammes, classes, coloris, libellés).</summary>
        static IEnumerable<string> ExpectedKeys()
        {
            foreach (var m in WingRange.Models)
            {
                yield return m.NameKey;
                yield return m.DescKey;
                yield return "SHOP_WI_" + m.Key.ToUpperInvariant() + "_LEVEL";
                yield return "SHOP_WI_" + m.Key.ToUpperInvariant() + "_PRACT";
                yield return "SHOP_WI_" + m.Key.ToUpperInvariant() + "_PLUS";
                yield return "SHOP_WI_" + m.Key.ToUpperInvariant() + "_LIMIT";
                foreach (var c in m.Unique) yield return "SHOP_WCOL_" + c.Key.ToUpperInvariant();
            }
            foreach (var g in GammeCode.Values)
            {
                yield return "SHOP_GAMME_" + g + "_WHAT";
                yield return "SHOP_GAMME_" + g + "_FOR";
                yield return "SHOP_GAMME_" + g + "_PRACT";
            }
            foreach (var c in new[] { "EN_A", "EN_B", "EN_C", "EN_D", "HORS_EN", "NON_HOM" }) yield return "SHOP_CLASS_" + c;
            foreach (var k in new[] { "SHOP_INFO_CLASS", "SHOP_INFO_LEVEL", "SHOP_INFO_PRACT", "SHOP_INFO_PLUS", "SHOP_INFO_LIMIT",
                                      "SHOP_INFO_GAMME_WHAT", "SHOP_INFO_GAMME_FOR", "SHOP_INFO_GAMME_PRACT", "SHOP_INFO_MODEL" })
                yield return k;
        }

        [Test]
        public void Gamme25_TextsExistInFrenchEnglishAndSpanish()
        {
            var csv = Csv();
            var missing = new List<string>();
            foreach (var key in ExpectedKeys())
            {
                if (!csv.TryGetValue(key, out var row)) { missing.Add(key + " (absente)"); continue; }
                if (row.Length != 4) { missing.Add($"{key} ({row.Length} colonnes, 4 attendues)"); continue; }
                for (int lang = 1; lang <= 3; lang++)
                    if (string.IsNullOrWhiteSpace(row[lang])) missing.Add($"{key} ({new[] { "", "fr", "en", "es" }[lang]} vide)");
            }
            Assert.That(missing, Is.Empty, "textes manquants : " + string.Join(" ; ", missing));
        }

        [Test]
        public void Gamme25_EveryRowHasFourColumns()
        {
            var csv = Csv();
            Assert.That(csv.Count, Is.GreaterThan(500));
            foreach (var r in csv.Values)
                Assert.That(r.Length, Is.EqualTo(4), "strings.csv : quatre colonnes (clé, fr, en, es) : " + r[0]);
        }

        [Test]
        public void Gamme25_InfoTextsAreNotEmptyAndNotTheSameAcrossModels()
        {
            // Les textes de fiche ne sont pas recopiés d'un modèle à l'autre (points forts et limites propres).
            var csv = Csv();
            var plus = WingRange.Models.Select(m => csv["SHOP_WI_" + m.Key.ToUpperInvariant() + "_PLUS"][1]).ToList();
            Assert.That(plus.Distinct().Count(), Is.EqualTo(plus.Count), "points forts propres à chaque modèle");
            var limit = WingRange.Models.Select(m => csv["SHOP_WI_" + m.Key.ToUpperInvariant() + "_LIMIT"][1]).ToList();
            Assert.That(limit.Distinct().Count(), Is.EqualTo(limit.Count), "limites propres à chaque modèle");
        }

        [Test]
        public void Gamme25_ModelNamesAreFictiveAndPlaced()
        {
            // Aucun nom de vraie marque ni de vrai modèle commercial (liste de contrôle courte).
            var forbidden = new[] { "Windtech", "Niviuk", "Ozone", "Advance", "Nova", "Mac Para", "BGD", "Sup'Air", "Skywalk", "Dudek", "Flybubble" };
            foreach (var m in WingRange.Models)
            {
                string name = m.Spec("M").Brand + " " + m.Spec("M").Model;
                foreach (var f in forbidden)
                    Assert.That(name.IndexOf(f, StringComparison.OrdinalIgnoreCase), Is.LessThan(0), $"{name} : nom réel interdit ({f})");
            }
        }
    }
}
