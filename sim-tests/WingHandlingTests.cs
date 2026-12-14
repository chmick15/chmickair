using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;

// Commandes par voile (chantier voiles, cahier docs/fr/cahier-branchage-voiles.md, M1, M2, M3, M5) sur TOUTE la gamme et les trois
// tailles (24 modèles × 3 = 72 fiches) : E1 plafond du frein clavier = 0,9 × frein de décrochage (jamais de décrochage sans Maj,
// décrochage atteignable avec Maj), E2 oreilles jamais fatales, E3 familles différenciées, E4 la taille change le ressenti
// (et le conseil d'achat l'explique), E5 récupération du décrochage. Aussi : la table cuite (WingStall) égale la mesure de banc,
// le conseil d'achat (WingAdvice) et les textes des trois langues. Conditions : 1 000 m ISA, PTV 85 kg, air calme.
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    [Category("WingHandling")]
    public class WingHandlingTests
    {
        public static IEnumerable<TestCaseData> AllSpecs()
        {
            foreach (var m in WingRange.Models)
                foreach (var size in WingRange.Sizes)
                    yield return new TestCaseData(m.Key, size).SetName($"{m.Key}_{size}");
        }

        static bool IsEn(WingSpec s) => s.Certification.StartsWith("EN-", StringComparison.Ordinal);

        /// <summary>Tient une touche de frein (les deux freins, une touche chacun) `seconds` s au travers de FlightControls ;
        /// renvoie vrai si la voile a décroché pendant ce temps, et la commande de frein maximale vue.</summary>
        static bool HoldBrakeKey(WingSpec spec, bool shift, float seconds, out float maxCmd, bool bothKeys = true, bool symmetricKey = false)
        {
            var pg = FlightBench.Make(spec);
            var c = new FlightControls();
            var input = new FlightInput { BrakeLeftKey = !symmetricKey, BrakeRightKey = bothKeys && !symmetricKey, BrakesBothKey = symmetricKey, BrakeFullKey = shift, SymBrakeCap = 1f };
            bool stalled = false;
            maxCmd = 0f;
            int n = (int)(seconds / FlightBench.Dt);
            for (int i = 0; i < n; i++)
            {
                c.Apply(pg, FlightBench.Dt, false, input);
                pg.Step(FlightBench.Dt);
                maxCmd = Math.Max(maxCmd, pg.CmdBrakeLeft);
                stalled |= pg.Stalled;
            }
            return stalled;
        }

        // ------------------------------------------------------------------ E1 : plafond de frein par voile (M1)

        [Test, TestCaseSource(nameof(AllSpecs))]
        public void E1_KeyBrakeNeverStallsWithoutShift(string key, string size)
        {
            var spec = WingRange.SpecOf(key, size);
            // Les deux touches de frein tenues (symétrique), la touche S (réglage du joueur au maximum) : plafond 0,9 × frein de décrochage.
            Assert.That(WingStall.KeyCapCm(spec), Is.EqualTo(0.9f * WingStall.StallCm(spec)).Within(1e-3f));
            bool sym = HoldBrakeKey(spec, false, 25f, out float maxSym, symmetricKey: true);
            Assert.That(maxSym, Is.EqualTo(WingStall.KeyCap(spec)).Within(1e-3f), key + " " + size + " : S = 0,9 × frein de décrochage");
            Assert.IsFalse(sym, $"{key} {size} : aucun décrochage en tenant S sans Maj ({maxSym * spec.BrakeHandTravelCm:F0} cm)");
            // Une seule touche (un côté), tenue 25 s : plafond propre au décrochage en rotation (SideKeyCap).
            bool side = HoldBrakeKey(spec, false, 25f, out float maxSide, bothKeys: false);
            Assert.That(maxSide, Is.EqualTo(WingStall.SideKeyCap(spec)).Within(1e-3f), key + " " + size + " : touche seule");
            Assert.That(WingStall.SideKeyCap(spec), Is.LessThanOrEqualTo(WingStall.KeyCap(spec) + 1e-6f));
            Assert.IsFalse(side, $"{key} {size} : aucun décrochage en tenant une touche de frein seule sans Maj ({maxSide * spec.BrakeHandTravelCm:F0} cm)");
            // Les deux touches ensemble : même plafond qu'une seule (le plus bas).
            bool both = HoldBrakeKey(spec, false, 25f, out float maxBoth);
            Assert.That(maxBoth, Is.EqualTo(WingStall.SideKeyCap(spec)).Within(1e-3f));
            Assert.IsFalse(both, $"{key} {size} : aucun décrochage avec les deux touches");
        }

        [Test, TestCaseSource(nameof(AllSpecs))]
        public void E1_ShiftReachesTheStall(string key, string size)
        {
            var spec = WingRange.SpecOf(key, size);
            bool stalled = HoldBrakeKey(spec, true, 40f, out float max);
            Assert.That(max, Is.EqualTo(1f).Within(1e-3f), "avec Maj : course complète");
            Assert.IsTrue(stalled, $"{key} {size} : le décrochage volontaire reste accessible avec Maj");
        }

        [Test, TestCaseSource(nameof(AllSpecs))]
        public void E1_SymmetricBrakeSettingNeverExceedsTheWingCap(string key, string size)
        {
            var spec = WingRange.SpecOf(key, size);
            var pg = FlightBench.Make(spec);
            var c = new FlightControls();
            var s = new FlightInput { BrakesBothKey = true, SymBrakeCap = 1f };   // réglage du joueur au maximum
            for (int i = 0; i < 240; i++) c.Apply(pg, 1f / 60f, false, s);
            Assert.That(pg.CmdBrakeLeft, Is.LessThanOrEqualTo(WingStall.KeyCap(spec) + 1e-4f), "le réglage S ne dépasse jamais le plafond de la voile");
            var low = new FlightInput { BrakesBothKey = true, SymBrakeCap = 0.3f };
            var pg2 = FlightBench.Make(spec);
            var c2 = new FlightControls();
            for (int i = 0; i < 240; i++) c2.Apply(pg2, 1f / 60f, false, low);
            Assert.That(pg2.CmdBrakeLeft, Is.EqualTo(0.3f).Within(1e-4f), "un réglage plus bas que le plafond de la voile est respecté");
        }

        [Test, TestCaseSource(nameof(AllSpecs))]
        public void E1_BakedTableMatchesTheBench(string key, string size)
        {
            var spec = WingRange.SpecOf(key, size);
            var baked = WingStall.Polar(spec);
            var r = Soufflerie.Run(spec);
            Assert.That(baked.StallCm, Is.EqualTo(Soufflerie.MeasureStallBrakeCm(spec)).Within(0.5f), "frein de décrochage cuit = mesure");
            Assert.That(baked.SideStallCm, Is.EqualTo(Soufflerie.MeasureSideStallBrakeCm(spec)).Within(0.5f), "décrochage d'un seul côté cuit = mesure");
            Assert.That(baked.TrimKmh, Is.EqualTo(r.TrimKmh).Within(0.15f), "trim");
            Assert.That(baked.TopKmh, Is.EqualTo(r.TopKmh).Within(0.15f), "accéléré");
            Assert.That(baked.BestGlide, Is.EqualTo(r.BestGlide).Within(0.03f), "finesse");
            Assert.That(baked.MinSink, Is.EqualTo(r.MinSink).Within(0.03f), "chute mini");
        }

        [Test]
        public void E1_TableCoversTheWholeRange()
        {
            Assert.AreEqual(WingRange.Models.Count * WingRange.Sizes.Length, WingStall.BakedCount, "une ligne par modèle et par taille");
            Assert.AreEqual(24, WingRange.Models.Count, "24 modèles (fusion locale + GitHub)");
        }

        [Test]
        public void E1_CapIsPerWingNotGlobal()
        {
            // Volta : 0,9 × 40 = 36 cm (45 % de la course) ; Duo : 0,9 × 72 = 65 cm. L'ancien plafond global (48 cm) décrochait la Volta.
            Assert.That(WingStall.KeyCapCm(WingRange.SpecOf("nanard_volta", "M")), Is.LessThan(40f));
            Assert.That(WingStall.KeyCapCm(WingRange.SpecOf("niko_duo", "M")), Is.GreaterThan(60f));
            Assert.That(WingStall.KeyCap(WingRange.SpecOf("nanard_volta", "M")), Is.LessThan(FlightControls.KeyBrakeMax));
            // Touche seule : un seul frein tenu décroche en rotation bien avant le symétrique sur beaucoup de voiles (Cross 5 S : 24 cm contre 64).
            Assert.That(WingStall.SideKeyCapCm(WingRange.SpecOf("piej_cross", "S")), Is.LessThan(25f));
            Assert.That(WingStall.SideKeyCapCm(WingRange.SpecOf("niko_bio", "S")), Is.GreaterThan(55f), "la Bio de départ garde son virage de 72 %");
        }

        // ------------------------------------------------------------------ E2 : oreilles jamais fatales (M2)

        [Test, TestCaseSource(nameof(AllSpecs))]
        public void E2_BigEarsAreNeverFatal(string key, string size)
        {
            var spec = WingRange.SpecOf(key, size);
            var ears = IncidentBench.BigEars(spec, false);
            var earsBar = IncidentBench.BigEars(spec, true);
            Assert.IsFalse(ears.Stalled, $"{key} {size} : oreilles seules, pas de décrochage (chute {ears.Sink:F2} m/s)");
            Assert.IsFalse(earsBar.Stalled, $"{key} {size} : oreilles + accélérateur, pas de décrochage (chute {earsBar.Sink:F2} m/s)");
            Assert.That(ears.Sink, Is.GreaterThan(1.8f), "les oreilles freinent la descente");
            if (IsEn(spec)) Assert.That(ears.Sink, Is.InRange(2.2f, 3.4f), $"{key} {size} : voile EN, oreilles ≈ 2,6 m/s");
            else Assert.That(ears.Sink, Is.InRange(1.8f, 6f), $"{key} {size} : voile hors EN, descente stabilisée");
            Assert.That(ears.Sink, Is.LessThan(6f));
        }

        [Test]
        public void E2_StandardWingsKeepTheirMeasuredEars()
        {
            // Les voiles standards ne sont pas touchées : BigEarsSpan par défaut, chute ≈ 2,6 m/s (critère DHV du calage).
            foreach (var key in new[] { "niko_bio", "niko_ecole", "piej_cross", "piej_vieja", "chmick_epure" })
            {
                var spec = WingRange.SpecOf(key, "M");
                Assert.That(spec.BigEarsSpan, Is.EqualTo(0.32f).Within(1e-6f), key + " : repli inchangé");
                Assert.That(IncidentBench.BigEars(spec, false).Sink, Is.InRange(2.2f, 3.1f), key);
            }
        }

        [Test]
        public void E2_ReducedEarsOnlyOnTheWingsThatNeedThem()
        {
            var reduced = WingRange.Models.Where(m => m.Spec("M").BigEarsSpan < 0.31f).Select(m => m.Key).OrderBy(k => k).ToArray();
            CollectionAssert.AreEqual(new[] { "chmick_pivot", "chmick_vortex", "nanard_brisa", "nanard_mini", "nanard_soar", "nanard_sprint", "nanard_volta", "nanard_zephyr" }, reduced);
        }

        // ------------------------------------------------------------------ E3 : familles différenciées

        [Test]
        public void E3_FamiliesAreDifferentiated()
        {
            float Stall(string k) => WingStall.StallCm(WingRange.SpecOf(k, "M"));
            // EN-A / EN-B : frein long et tolérant.
            foreach (var k in new[] { "niko_ecole", "niko_tranquila", "niko_bio", "niko_zenith", "piej_alize" })
                Assert.That(Stall(k), Is.GreaterThanOrEqualTo(64f), k + " : frein long");
            // Biplace : tout en douceur (le plus long de la gamme).
            Assert.That(Stall("niko_duo"), Is.GreaterThanOrEqualTo(70f));
            Assert.That(Stall("niko_duo"), Is.EqualTo(WingRange.Models.Max(m => Stall(m.Key))));
            // Parakites Nanard : course de frein courte assumée.
            foreach (var m in WingRange.Models.Where(m => m.Gamme == "Nanard"))
                Assert.That(Stall(m.Key), Is.LessThanOrEqualTo(55f), m.Key + " : frein court (caractère du parakite)");
            Assert.That(Stall("nanard_volta"), Is.LessThan(Stall("niko_bio") - 20f));
        }

        [Test]
        public void E3_EveryModelHasAFamilyAndThreeCharacterLines()
        {
            var counts = new Dictionary<WingFamily, int>();
            foreach (var m in WingRange.Models)
            {
                var f = WingAdvice.FamilyOf(m);
                counts[f] = counts.TryGetValue(f, out int n) ? n + 1 : 1;
            }
            Assert.AreEqual(6, counts[WingFamily.Parakite], "les six Nanard");
            Assert.AreEqual(1, counts[WingFamily.Biplace]);
            Assert.That(counts.Values.Sum(), Is.EqualTo(24));
            Assert.AreEqual(WingFamily.Gentle, WingAdvice.FamilyOf(WingRange.Find("niko_bio")));
            Assert.AreEqual(WingFamily.Lively, WingAdvice.FamilyOf(WingRange.Find("piej_cross")));
            Assert.AreEqual(WingFamily.Acro, WingAdvice.FamilyOf(WingRange.Find("chmick_acro")));
        }

        // ------------------------------------------------------------------ E4 : taille et PTV (M3)

        [Test, TestCaseSource(nameof(AllModels))]
        public void E4_SmallerSizeIsFasterAndStallsEarlier(string key)
        {
            var m = WingRange.Find(key);
            var s = WingAdvice.EffectOfSize(m, "S");
            var l = WingAdvice.EffectOfSize(m, "L");
            Assert.That(s.LoadingPct, Is.GreaterThan(0), key + " : S plus chargée");
            Assert.That(l.LoadingPct, Is.LessThan(0), key + " : L moins chargée");
            Assert.That(s.TrimDeltaKmh, Is.GreaterThan(0.5f), key + " : S plus rapide");
            Assert.That(l.TrimDeltaKmh, Is.LessThan(-0.5f), key + " : L plus lente");
            Assert.That(s.StallDeltaCm, Is.LessThanOrEqualTo(0f), key + " : S décroche plus tôt");
            Assert.That(l.StallDeltaCm, Is.GreaterThanOrEqualTo(0f), key + " : L décroche plus tard");
            var med = WingAdvice.EffectOfSize(m, "M");
            Assert.AreEqual(0, med.LoadingPct);
            Assert.AreEqual(0f, med.TrimDeltaKmh, 1e-4f);
        }

        static IEnumerable<string> AllModels() => WingRange.Models.Select(m => m.Key);

        [Test]
        public void E4_FitStatusFollowsTheRangeAndTheFiveKilosEdge()
        {
            var spec = WingRange.SpecOf("niko_bio", "M");   // 85 – 105 kg
            Assert.AreEqual(FitStatus.Inside, WingAdvice.Fit(95f, spec));
            Assert.AreEqual(FitStatus.Inside, WingAdvice.Fit(90f, spec), "5 kg pile : encore dans la plage");
            Assert.AreEqual(FitStatus.Edge, WingAdvice.Fit(88f, spec), "à moins de 5 kg de la limite basse");
            Assert.AreEqual(FitStatus.Edge, WingAdvice.Fit(103f, spec), "à moins de 5 kg de la limite haute");
            Assert.AreEqual(FitStatus.Edge, WingAdvice.Fit(85f, spec), "sur la limite : dedans mais au bord");
            Assert.AreEqual(FitStatus.Outside, WingAdvice.Fit(84f, spec));
            Assert.AreEqual(FitStatus.Outside, WingAdvice.Fit(120f, spec));
            Assert.AreEqual("SHOP_FIT_OK", WingAdvice.FitKey(FitStatus.Inside));
            Assert.AreEqual("SHOP_FIT_EDGE", WingAdvice.FitKey(FitStatus.Edge));
            Assert.AreEqual("SHOP_FIT_OUT", WingAdvice.FitKey(FitStatus.Outside));
        }

        [Test]
        public void E4_PurchaseOutsidePtvIsNeverBlockedByTheSimulation()
        {
            // L'achat reste possible hors PTV (décision client) : WingAdvice ne fait que décrire ; rien dans Fit ne refuse.
            var spec = WingRange.SpecOf("nanard_sprint", "S");
            Assert.AreEqual(FitStatus.Outside, WingAdvice.Fit(spec.PtvMax + 40f, spec));
        }

        [Test]
        public void E4_DurableWarningsByFamily()
        {
            CollectionAssert.Contains(WingAdvice.DurableWarnings(WingRange.Find("nanard_volta")), "SHOP_WARN_PARAKITE");
            CollectionAssert.Contains(WingAdvice.DurableWarnings(WingRange.Find("nanard_volta")), "SHOP_WARN_NOEN");
            foreach (var k in new[] { "piej_vieja", "piej_boree", "chmick_javelot" })
                CollectionAssert.Contains(WingAdvice.DurableWarnings(WingRange.Find(k)), "SHOP_WARN_END", k);
            CollectionAssert.Contains(WingAdvice.DurableWarnings(WingRange.Find("chmick_acro")), "SHOP_WARN_NOEN");
            Assert.IsEmpty(WingAdvice.DurableWarnings(WingRange.Find("niko_bio")));
            Assert.IsEmpty(WingAdvice.DurableWarnings(WingRange.Find("piej_cross")));
        }

        // ------------------------------------------------------------------ E5 : récupération du décrochage

        // E5 sur les 24 modèles. Avant la correction du 13/12/2026, les six parakites Nanard restaient en décrochage parachutal
        // stable en lâchant tout (banc : incidence 45°, vitesse air 12 m/s, chute 9,5 m/s, plus de 30 s) : force décrochée normale
        // à la corde (plaque plane) et forte traînée de profil (Cd0 0,032-0,044) s'équilibraient sans composante vers l'avant.
        // Correctif : WingSpec.StallForceTilt (0,10 rad sur les Nanard, 0 ailleurs, les 18 autres modèles inchangés au bit près).
        // Parakite : la voile pique du nez (abattée), se rattrape en moins de 5 s et vole encore 10 s après la relâche.
        [Test, TestCaseSource(nameof(AllModels))]
        public void E5_ReleasingEverythingRecoversFromAStall(string key)
        {
            var spec = WingRange.SpecOf(key, "M");
            var pg = FlightBench.Make(spec);
            var c = new FlightControls();
            var full = new FlightInput { BrakeLeftKey = true, BrakeRightKey = true, BrakeFullKey = true };
            int guard = (int)(40f / FlightBench.Dt);
            for (int i = 0; i < guard && !pg.Stalled; i++) { c.Apply(pg, FlightBench.Dt, false, full); pg.Step(FlightBench.Dt); }
            Assert.IsTrue(pg.Stalled, key + " : décrochage obtenu avec Maj");
            var free = new FlightInput();
            float recoveredAt = -1f, minPitch = float.MaxValue;
            int steps = (int)(30f / FlightBench.Dt), after = (int)(10f / FlightBench.Dt);
            for (int i = 0; i < steps; i++)
            {
                c.Apply(pg, FlightBench.Dt, false, free);
                pg.Step(FlightBench.Dt);
                minPitch = MathF.Min(minPitch, pg.PitchDeg);
                if (recoveredAt < 0f && IncidentBench.Flying(pg)) recoveredAt = (i + 1) * FlightBench.Dt;
                if (recoveredAt >= 0f && i >= after) break;
            }
            Assert.That(recoveredAt, Is.GreaterThanOrEqualTo(0f), key + " : lâcher tout rend le vol normal en moins de 30 s");
            if (WingRange.Find(key).Gamme != "Nanard") return;
            Assert.That(recoveredAt, Is.LessThan(5f), key + " : parakite rattrapé en moins de 5 s");
            Assert.That(minPitch, Is.LessThan(-10f), key + " : la voile pique du nez (abattée) avant de reprendre le vol");
            Assert.IsTrue(IncidentBench.Flying(pg), key + " : toujours en vol normal 10 s après la relâche (pas de retour en parachutal)");
        }

        // ------------------------------------------------------------------ textes (3 langues, pas de % nu)

        static readonly string[] NewKeys =
        {
            "SHOP_STAT_STALL", "SHOP_STAT_KEYCAP", "SHOP_STALL_VALUE", "SHOP_KEYCAP_VALUE", "SHOP_FIT_HEAD", "SHOP_FIT_LINE",
            "SHOP_FIT_OK", "SHOP_FIT_EDGE", "SHOP_FIT_OUT", "SHOP_PTV_WHY_UNDER", "SHOP_PTV_WHY_OVER", "SHOP_SIZE_BUY_WARN2",
            "SHOP_SIZE_EFFECT_HEAD", "SHOP_SIZE_EFFECT_REF", "SHOP_SIZE_EFFECT_S", "SHOP_SIZE_EFFECT_L", "SHOP_CHAR_HEAD",
            "SHOP_WARN_PARAKITE", "SHOP_WARN_END", "SHOP_WARN_NOEN",
        };

        static Dictionary<string, string[]> Table()
        {
            string dir = Path.GetFullPath(Path.Combine(TestData.RegionDir, "..", "..", "i18n"));
            var table = new Dictionary<string, string[]>(StringComparer.Ordinal);
            var rows = Parse(File.ReadAllText(Path.Combine(dir, "strings.csv"), Encoding.UTF8));
            foreach (var r in rows) if (r.Count >= 4 && r[0].Length > 0) table[r[0]] = new[] { r[1], r[2], r[3] };
            return table;
        }

        static List<List<string>> Parse(string text)
        {
            var rows = new List<List<string>>(); var row = new List<string>(); var sb = new StringBuilder(); bool q = false;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (q) { if (ch == '"') { if (i + 1 < text.Length && text[i + 1] == '"') { sb.Append('"'); i++; } else q = false; } else sb.Append(ch); }
                else if (ch == '"') q = true;
                else if (ch == ',') { row.Add(sb.ToString()); sb.Clear(); }
                else if (ch == '\n' || ch == '\r') { if (ch == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++; row.Add(sb.ToString()); sb.Clear(); rows.Add(row); row = new List<string>(); }
                else sb.Append(ch);
            }
            if (sb.Length > 0 || row.Count > 0) { row.Add(sb.ToString()); rows.Add(row); }
            return rows;
        }

        [Test]
        public void M3_AllNewTextsExistInThreeLanguagesWithoutBarePercent()
        {
            var table = Table();
            var keys = new List<string>(NewKeys);
            foreach (var f in Enum.GetValues(typeof(WingFamily)).Cast<WingFamily>())
                for (int line = 1; line <= 3; line++) keys.Add(WingAdvice.CharacterKey(f, line));
            foreach (var k in keys)
            {
                Assert.IsTrue(table.ContainsKey(k), "clé absente : " + k);
                for (int c = 0; c < 3; c++)
                {
                    string t = table[k][c];
                    Assert.IsNotEmpty(t, $"{k} ({c}) vide");
                    // Aucun « % » nu : seulement %s, %d, %.1f ou %%.
                    string stripped = System.Text.RegularExpressions.Regex.Replace(t, "%(%|s|d|\\.1f)", "");
                    Assert.That(stripped, Does.Not.Contain("%"), $"{k} ({c}) : « % » nu");
                }
            }
            // Les textes affichés sans formatage (Loc.Get) ne contiennent aucun jeton « % ».
            foreach (var f in Enum.GetValues(typeof(WingFamily)).Cast<WingFamily>())
                for (int line = 1; line <= 3; line++)
                    for (int c = 0; c < 3; c++) Assert.That(table[WingAdvice.CharacterKey(f, line)][c], Does.Not.Contain("%"));
        }

        [Test]
        public void M3_FormatsKeepTheirArgumentCounts()
        {
            var table = Table();
            int Count(string k, int c) => System.Text.RegularExpressions.Regex.Matches(table[k][c], "%(s|d|\\.1f)").Count;
            var expect = new Dictionary<string, int>
            {
                ["SHOP_STALL_VALUE"] = 2, ["SHOP_KEYCAP_VALUE"] = 1, ["SHOP_FIT_HEAD"] = 1, ["SHOP_FIT_LINE"] = 4,
                ["SHOP_SIZE_BUY_WARN2"] = 3, ["SHOP_SIZE_EFFECT_S"] = 4, ["SHOP_SIZE_EFFECT_L"] = 4,
            };
            foreach (var kv in expect)
                for (int c = 0; c < 3; c++) Assert.AreEqual(kv.Value, Count(kv.Key, c), $"{kv.Key} ({c}) : nombre d'arguments");
        }
    }
}
