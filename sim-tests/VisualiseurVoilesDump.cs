using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;

// Outil (v27) : génère docs/fr/voiles-data.js, les données du visualiseur interactif
// (docs/fr/visualiseur-voiles.html). Tout vient du banc (FlightBench), rien de la fiche :
// polaire de frein (0 à 60 cm, pas de 5 cm), point accéléré, virage à 30 %, plus la
// géométrie et les coloris pour le dessin. Test [Explicit] : se lance à la main,
//   dotnet test --filter "FullyQualifiedName~VisualiseurVoilesDump"
// et réécrit le fichier. Le document HTML lit ce fichier tel quel.
namespace ChMickair.Sim.Tests
{
    [Category("Outil")]
    public class VisualiseurVoilesDump
    {
        [Test]
        [Explicit("génère docs/fr/voiles-data.js pour le visualiseur (lancé à la main uniquement)")]
        public void DumpVoilesData()
        {
            string root = AppContext.BaseDirectory;
            while (root != null && !Directory.Exists(Path.Combine(root, "docs")))
                root = Path.GetDirectoryName(root.TrimEnd(Path.DirectorySeparatorChar));
            Assert.That(root, Is.Not.Null, "racine du dépôt introuvable");

            var models = new object[0];
            var list = new System.Collections.Generic.List<object>();
            foreach (var m in WingRange.Models)
            {
                var specM = m.Spec("M");
                var sizes = new System.Collections.Generic.Dictionary<string, object>();
                foreach (var size in WingRange.Sizes)
                {
                    var spec = m.Spec(size);
                    var polar = FlightBench.BrakePolar(spec, 60f, 5f)
                        .Select(p => new
                        {
                            cm = p.BrakeCm, kmh = Round(p.Kmh), sink = Round(p.Sink),
                            glide = Round(p.Glide), stalled = p.Stalled, alpha = Round(p.Alpha),
                        }).ToList();
                    var top = FlightBench.Steady(spec, 0, 0, 1);
                    var turn = FlightBench.Turn(spec, 0.3f);
                    // v34 : frein de décrochage EXACT, celui du jeu (table cuite WingStall, mesurée au cm), au lieu du
                    // premier pas de 5 cm décroché de la polaire ; plafonds clavier exportés tels que le jeu les applique.
                    var stallCm = Round(WingStall.StallCm(spec), 1);
                    var keyCapCm = Round(WingStall.KeyCapCm(spec), 1);
                    var sideKeyCapCm = Round(WingStall.SideKeyCapCm(spec), 1);
                    sizes[size] = new
                    {
                        area = Round(spec.FlatArea), projArea = Round(spec.ProjectedArea),
                        span = Round(spec.FlatSpan), projSpan = Round(spec.ProjectedSpan),
                        chord = Round(spec.RootChord), lineLength = Round(spec.LineLength, 2),
                        mass = Round(spec.CanopyMass, 2), ptvMin = (int)spec.PtvMin, ptvMax = (int)spec.PtvMax,
                        loading = Round(FlightBench.DefaultPtv / spec.FlatArea, 2),
                        trimKmh = Round(FlightBench.Steady(spec, 0, 0, 0).Kmh),
                        topKmh = Round(top.Kmh), topSink = Round(top.Sink), topGlide = Round(top.Glide),
                        stallCm, keyCapCm, sideKeyCapCm, alpha0 = Round(spec.AlphaZero, 3), collapseAlpha = Round(spec.CollapseAlpha, 3),
                        polar,
                        turn30 = new { period = Round(turn.Period, 1), bank = Round(turn.Bank, 1), sink = Round(turn.Sink, 2), speed = Round(turn.Speed, 1), g = Round(turn.G, 2) },
                    };
                }
                list.Add(new
                {
                    key = m.Key,
                    gamme = m.Gamme,
                    model = specM.Model,
                    certification = specM.Certification,
                    cells = specM.Cells,
                    tier = m.Tier, ease = m.Ease, price = m.Price,
                    windMin = m.WindMinKmh, windMax = m.WindMaxKmh,
                    handTravelCm = specM.BrakeHandTravelCm,
                    asymGain = specM.BrakeAsymGain,
                    asymCapCm = specM.BrakeAsymCapCm,
                    angularDamping = specM.AngularDamping,
                    trailingCurve = specM.TrailingEdgeCurve,
                    targetTrim = specM.TargetTrimKmh, targetTop = specM.TargetTopKmh,
                    targetGlide = specM.TargetGlide, targetSink = specM.TargetMinSink,
                    origin = new { pattern = (int)m.OriginPattern, rep = m.OriginRep, accent = Rgb(m.OriginAccent) },
                    colours = m.Unique.Select(c => new
                    {
                        key = c.Key, main = Rgb(c.Main), accent = Rgb(c.Accent),
                        pattern = (int)c.Pattern, rep = c.Rep,
                    }).ToList(),
                    sizes,
                });
            }
            models = list.ToArray();

            var payload = new { generated = DateTime.UtcNow.ToString("yyyy-MM-dd"), ptv = FlightBench.DefaultPtv, wings = models };
            var options = new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
            string json = JsonSerializer.Serialize(payload, options);
            string path = Path.Combine(root, "docs", "fr", "voiles-data.js");
            File.WriteAllText(path,
                "// Généré par sim-tests/VisualiseurVoilesDump.cs (banc FlightBench, 1 000 m ISA, PTV 85 kg) — ne pas modifier à la main.\n" +
                "// Régénérer : dotnet test --filter \"FullyQualifiedName~VisualiseurVoilesDump\" (depuis sim-tests/).\n" +
                "const VOILES_DATA = " + json + ";\n");
            TestContext.WriteLine($"écrit : {path} ({list.Count} modèles)");
        }

        static float Round(float v, int d = 2) => (float)Math.Round(v, d);
        static float[] Rgb(System.Numerics.Vector3 c) =>
            new[] { (float)Math.Round(c.X, 3), (float)Math.Round(c.Y, 3), (float)Math.Round(c.Z, 3) };
    }
}
