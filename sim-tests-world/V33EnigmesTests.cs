using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using NUnit.Framework;

// v33 (lot V33-ENIGMES) : Aubin, ermite conteur, et ses énigmes (RiddleRules). Une énigme par code secret existant, ordre
// de difficulté, conditions d'accès (précédente, brevet, vols), indices progressifs sans code en clair, récompense unique,
// réaction quand un code est trouvé (avec ou sans Aubin), sauvegardes d'avant v33, emplacement à pied.
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class V33EnigmesTests
    {
        static RegionData Region => TestData.Region;
        static TrailNetwork Trails => WorldTestData.Trails;
        static Npcs _npcs;
        static Npcs N => _npcs ??= new Npcs(Region);

        static readonly string[] AllCodes = { "parapente", "bicicleta", "arcoiris", "bus_magique", "kim_possible" };

        static Inventory Fresh(int coins = 0) => new Inventory { Coins = coins };

        static bool Offers(Inventory inv, string action)
        {
            foreach (var o in N.Options(RiddleRules.SageId, inv))
                if (o.Action == action) return true;
            return false;
        }

        static bool OffersAny(Inventory inv, string prefix)
        {
            foreach (var o in N.Options(RiddleRules.SageId, inv))
                if (o.Action != null && o.Action.StartsWith(prefix, StringComparison.Ordinal)) return true;
            return false;
        }

        static NpcResult Do(string action, Inventory inv) => N.Apply(action, inv, new HashSet<string>());

        /// <summary>Résout l'énigme d'un code : le code est saisi comme dans Réglages (SecretCodes.Redeem).</summary>
        static void Find(Inventory inv, string code) => SecretCodes.Redeem(inv, code.Replace('_', ' '));

        // ------------------------------------------------------------------ une énigme par code, dans l'ordre

        [Test]
        public void EveryExistingSecretCodeHasExactlyOneRiddle()
        {
            var codes = RiddleRules.Chain.Select(r => r.Code).ToList();
            CollectionAssert.AreEquivalent(AllCodes, codes, "les cinq codes existants, chacun une seule fois");
            Assert.That(codes.Distinct().Count(), Is.EqualTo(codes.Count));
            Assert.That(RiddleRules.Of("bicicleta"), Is.Not.Null);
            Assert.That(RiddleRules.Of("bus_magique"), Is.Not.Null);
            Assert.That(RiddleRules.Of("inconnu"), Is.Null);
        }

        [Test]
        public void RiddlesAreOrderedFromEasiestToHardest()
        {
            var chain = RiddleRules.Chain;
            Assert.That(chain[0].Code, Is.EqualTo(SecretCodes.CoinsCode), "le premier mot est le plus simple");
            Assert.That(chain[chain.Length - 1].Code, Is.EqualTo(SpecialPilot.Code), "le dernier est le plus difficile");
            Assert.That(chain[3].Gate, Is.EqualTo(RiddleGate.Licence), "le bus demande un brevet");
            Assert.That(chain[4].Gate, Is.EqualTo(RiddleGate.Flights), "la dernière énigme demande des vols");
            for (int i = 0; i < chain.Length; i++)
                Assert.That(chain[i].Key, Is.EqualTo("R" + (i + 1)), "clés de texte dans l'ordre");
        }

        [Test]
        public void OnlyTheFirstRiddleIsOpenAtTheStart()
        {
            var inv = Fresh();
            Assert.That(Offers(inv, RiddleRules.ActionAsk + "parapente"), Is.True, "la première énigme se pose");
            foreach (var code in AllCodes.Skip(1))
                Assert.That(Offers(inv, RiddleRules.ActionAsk + code), Is.False, code + " : pas avant la précédente");
            Assert.That(N.Greeting(RiddleRules.SageId, inv), Is.EqualTo("V33Q_AUBIN_HELLO"));
        }

        [Test]
        public void NextRiddleOpensOnlyWhenThePreviousCodeIsFound()
        {
            var inv = Fresh();
            Find(inv, "parapente");
            Assert.That(OffersAny(inv, RiddleRules.ActionAsk), Is.True, "la deuxième énigme (bicicleta) se pose");
            Assert.That(Offers(inv, RiddleRules.ActionAsk + "bicicleta"), Is.True);
            Assert.That(Offers(inv, RiddleRules.ActionAsk + "arcoiris"), Is.False, "pas encore à la troisième");
        }

        [Test]
        public void BusRiddleNeedsALicence()
        {
            var inv = Fresh();
            Find(inv, "parapente");
            Find(inv, "bicicleta");
            Find(inv, "arcoiris");
            Do(RiddleRules.ActionReward, inv);                       // les récompenses d'abord
            Assert.That(N.Greeting(RiddleRules.SageId, inv), Is.EqualTo("V33Q_AUBIN_LOCK_LICENCE"));
            Assert.That(OffersAny(inv, RiddleRules.ActionAsk), Is.False, "sans brevet, rien à poser");
            new MissionProgress(inv.Flags).GrantLicence("cross");
            Assert.That(Offers(inv, RiddleRules.ActionAsk + "bus_magique"), Is.True, "avec un brevet, l'énigme du bus se pose");
        }

        [Test]
        public void LastRiddleNeedsFiveLandedFlights()
        {
            var inv = Fresh();
            foreach (var c in new[] { "parapente", "bicicleta", "arcoiris", "bus_magique" }) Find(inv, c);
            Do(RiddleRules.ActionReward, inv);
            new MissionProgress(inv.Flags).GrantLicence("cross");
            Assert.That(N.Greeting(RiddleRules.SageId, inv), Is.EqualTo("V33Q_AUBIN_LOCK_FLIGHTS"));
            var progress = new MissionProgress(inv.Flags);
            for (int i = 0; i < 4; i++) progress.AddFlight();
            Assert.That(OffersAny(inv, RiddleRules.ActionAsk), Is.False, "quatre vols : pas encore");
            progress.AddFlight();
            Assert.That(Offers(inv, RiddleRules.ActionAsk + SpecialPilot.Code), Is.True, "cinq vols : la dernière énigme");
        }

        [Test]
        public void AllRiddlesSolvedLeavesAubinWithoutOptions()
        {
            var inv = Fresh();
            foreach (var c in AllCodes) Find(inv, c);
            Do(RiddleRules.ActionReward, inv);
            new MissionProgress(inv.Flags).GrantLicence("cross");
            Assert.That(RiddleRules.CurrentIndex(inv), Is.EqualTo(-1));
            Assert.That(N.Greeting(RiddleRules.SageId, inv), Is.EqualTo("V33Q_AUBIN_ALL"));
            Assert.That(N.Options(RiddleRules.SageId, inv).Count(o => o.Action != RiddleRules.ActionReward), Is.EqualTo(0));
        }

        // ------------------------------------------------------------------ aide progressive

        [Test]
        public void HintsGoFromRiddleToSecondClueToMostDirectAndStop()
        {
            var inv = Fresh();
            var r = RiddleRules.Chain[0];
            var first = Do(RiddleRules.ActionAsk + r.Code, inv);
            Assert.That(first.Ok, Is.True);
            Assert.That(first.MessageKey, Is.EqualTo("V33Q_R1_Q"), "la première visite donne l'énigme");
            Assert.That(Offers(inv, RiddleRules.ActionAsk + r.Code), Is.False, "on ne la repose pas");
            Assert.That(Offers(inv, RiddleRules.ActionHint + r.Code), Is.True, "puis un indice");

            Assert.That(Do(RiddleRules.ActionHint + r.Code, inv).MessageKey, Is.EqualTo("V33Q_R1_H2"), "2e visite : indice 2");
            Assert.That(Do(RiddleRules.ActionHint + r.Code, inv).MessageKey, Is.EqualTo("V33Q_R1_H3"), "3e visite : indice le plus direct");
            Assert.That(Do(RiddleRules.ActionHint + r.Code, inv).MessageKey, Is.EqualTo("V33Q_R1_H3"), "ensuite : on répète le plus direct");
            Assert.That(RiddleRules.Level(inv, r), Is.EqualTo(RiddleRules.MaxLevel));
        }

        [Test]
        public void AnswerButtonAppearsOnlyOnceTheRiddleIsAskedAndDisappearsWhenSolved()
        {
            var inv = Fresh();
            Assert.That(Offers(inv, RiddleRules.ActionAnswer), Is.False, "pas de réponse avant l'énigme");
            Do(RiddleRules.ActionAsk + "parapente", inv);
            Assert.That(Offers(inv, RiddleRules.ActionAnswer), Is.True, "l'énigme est posée : on propose sa réponse");
            Assert.That(Do(RiddleRules.ActionAnswer, inv).Ok, Is.False, "l'action ne change rien dans la simulation");
            Assert.That(RiddleRules.Level(inv, RiddleRules.Chain[0]), Is.EqualTo(1));
            Find(inv, "parapente");
            Assert.That(OffersAny(inv, RiddleRules.ActionAnswer), Is.False, "réponse trouvée : il ne reste que la question suivante");
        }

        [Test]
        public void HintBeforeAskIsRefused()
        {
            var inv = Fresh();
            Assert.That(Do(RiddleRules.ActionHint + "parapente", inv).Ok, Is.False);
            Assert.That(Do(RiddleRules.ActionAsk + "bicicleta", inv).Ok, Is.False, "pas la bonne énigme");
            Assert.That(RiddleRules.Level(inv, RiddleRules.Chain[0]), Is.EqualTo(0), "refus sans changement de niveau");
        }

        [Test]
        public void HintsNeverGiveTheCodeInClear()
        {
            var rows = ReadCsv();
            foreach (var r in RiddleRules.Chain)
            {
                string spaced = r.Code.Replace('_', ' ');
                foreach (var part in new[] { "Q", "H2", "H3" })
                {
                    var f = rows[r.TextKey(part)];
                    for (int lang = 1; lang <= 3; lang++)
                    {
                        string norm = SecretCode.Normalize(f[lang]);
                        Assert.That(norm.Contains(spaced), Is.False, $"{r.TextKey(part)} (langue {lang}) donne le code en clair");
                        Assert.That(norm.Contains(r.Code), Is.False, $"{r.TextKey(part)} (langue {lang}) donne le code en clair");
                    }
                }
            }
        }

        [Test]
        public void EveryRiddleTextExistsInThreeLanguages()
        {
            var rows = ReadCsv();
            foreach (var r in RiddleRules.Chain)
                foreach (var part in new[] { "Q", "H2", "H3", "FOUND" })
                {
                    Assert.That(rows.ContainsKey(r.TextKey(part)), Is.True, r.TextKey(part) + " : clé absente de strings.csv");
                    var f = rows[r.TextKey(part)];
                    Assert.That(f.Length, Is.GreaterThanOrEqualTo(4));
                    for (int i = 1; i <= 3; i++) Assert.That(string.IsNullOrWhiteSpace(f[i]), Is.False, r.TextKey(part) + " langue " + i);
                }
            foreach (var key in new[] { "V33Q_ROLE", "V33Q_AUBIN_HELLO", "V33Q_AUBIN_NEXT", "V33Q_AUBIN_WAITING", "V33Q_AUBIN_ALL",
                                        "V33Q_AUBIN_LOCK_LICENCE", "V33Q_AUBIN_LOCK_FLIGHTS", "V33Q_OPT_ASK", "V33Q_OPT_HINT",
                                        "V33Q_OPT_REWARD", "V33Q_REWARD_DONE", "V33Q_OPT_ANSWER", "V33Q_ANSWER_ASK",
                                        "V33Q_ANSWER_PLACEHOLDER", "V33Q_ANSWER_OK", "V33Q_ANSWER_RIGHT" })
            {
                Assert.That(rows.ContainsKey(key), Is.True, key + " : clé absente");
                for (int i = 1; i <= 3; i++) Assert.That(string.IsNullOrWhiteSpace(rows[key][i]), Is.False, key + " langue " + i);
            }
            Assert.That(rows["V33Q_REWARD_DONE"][1].Contains("%s"), Is.True, "la récompense affiche son montant");
        }

        // ------------------------------------------------------------------ récompense et réaction

        [Test]
        public void RewardIsPaidOnceAfterTheCodeIsFound()
        {
            var inv = Fresh();
            Do(RiddleRules.ActionAsk + "parapente", inv);
            Assert.That(Offers(inv, RiddleRules.ActionReward), Is.False, "rien à prendre avant le code");
            Find(inv, "parapente");                                  // donne aussi les 100 pièces du code « parapente »
            int c0 = inv.Coins;
            Assert.That(N.Greeting(RiddleRules.SageId, inv), Is.EqualTo("V33Q_R1_FOUND"), "Aubin réagit au code");
            Assert.That(Offers(inv, RiddleRules.ActionReward), Is.True);
            var r = Do(RiddleRules.ActionReward, inv);
            Assert.That(r.Ok, Is.True);
            Assert.That(r.MessageKey, Is.EqualTo("V33Q_REWARD_DONE"));
            Assert.That(r.Arg, Is.EqualTo("2"));
            Assert.That(inv.Coins, Is.EqualTo(c0 + 2));
            Assert.That(Do(RiddleRules.ActionReward, inv).Ok, Is.False, "une seule fois");
            Assert.That(inv.Coins, Is.EqualTo(c0 + 2));
            Assert.That(N.Greeting(RiddleRules.SageId, inv), Is.Not.EqualTo("V33Q_R1_FOUND"));
        }

        [Test]
        public void AubinRewardsCodesFoundWithoutHim()
        {
            var inv = Fresh();
            Find(inv, "parapente");                                  // trouvé sans Aubin
            Find(inv, "bicicleta");
            int c0 = inv.Coins;
            Assert.That(N.Greeting(RiddleRules.SageId, inv), Is.EqualTo("V33Q_R1_FOUND"));
            var r = Do(RiddleRules.ActionReward, inv);
            Assert.That(r.Ok, Is.True);
            Assert.That(inv.Coins, Is.EqualTo(c0 + 2 + 3), "les deux codes trouvés sans lui : deux récompenses");
            Assert.That(Do(RiddleRules.ActionReward, inv).Ok, Is.False);
        }

        [Test]
        public void RedeemingAnyCodeAgainPaysNothingMore()
        {
            var inv = Fresh();
            Find(inv, "parapente");
            Do(RiddleRules.ActionReward, inv);
            int c0 = inv.Coins;
            Find(inv, "parapente");                                  // le code répété ne redonne ni pièces ni récompense
            Assert.That(inv.Coins, Is.EqualTo(c0));
            Assert.That(Do(RiddleRules.ActionReward, inv).Ok, Is.False);
        }

        [Test]
        public void FoundFlagIsSetByEveryRecognisedCodeIncludingTheBus()
        {
            var inv = Fresh();
            Find(inv, "bus magique");                                 // le bus n'a pas de drapeau propre : c'est le drapeau d'énigme
            Assert.That(RiddleRules.Found(inv, "bus_magique"), Is.True);
            var kim = Fresh();
            Find(kim, "Kim Possible");
            Assert.That(RiddleRules.Found(kim, SpecialPilot.Code), Is.True, "saisie avec espace et casse");
        }

        // ------------------------------------------------------------------ sauvegardes d'avant v33

        [Test]
        public void OldSavesWithTheCodeFlagsCountAsFound()
        {
            var old = Fresh(coins: 7);
            old.Flags[SecretCodes.CoinsFlag] = true;                 // parapente trouvé avant la v33
            old.Flags["bicicleta"] = true;                            // vélo débloqué avant la v33
            old.Flags[SpecialPilot.UnlockFlag] = true;                // kim_possible trouvé avant la v33
            Assert.That(SaveFile.TryParse(old.ToJson(), out var back), Is.True, "la sauvegarde se relit");

            Assert.That(RiddleRules.Found(back, "parapente"), Is.True);
            Assert.That(RiddleRules.Found(back, "bicicleta"), Is.True);
            Assert.That(RiddleRules.Found(back, "kim_possible"), Is.True);
            Assert.That(RiddleRules.Met(back), Is.False, "Aubin pas encore rencontré");
            Assert.That(RiddleRules.Level(back, RiddleRules.Chain[2]), Is.EqualTo(0));
            Assert.That(N.Greeting(RiddleRules.SageId, back), Is.EqualTo("V33Q_R1_FOUND"), "récompense en attente, sans erreur");
            Assert.That(Do(RiddleRules.ActionReward, back).Ok, Is.True);
            Assert.That(back.Coins, Is.EqualTo(7 + 2 + 3 + 5), "une récompense par code, une seule fois");
        }

        [Test]
        public void OldSavesWithNoRiddleFlagsStartFromTheFirstRiddle()
        {
            var old = Fresh(coins: 4);
            old.Flags["venturi_quest"] = "done";                     // d'autres drapeaux d'avant v33
            Assert.That(SaveFile.TryParse(old.ToJson(), out var back), Is.True);
            Assert.That(RiddleRules.CurrentIndex(back), Is.EqualTo(0));
            Assert.That(N.Greeting(RiddleRules.SageId, back), Is.EqualTo("V33Q_AUBIN_HELLO"));
            Assert.That(() => N.Options(RiddleRules.SageId, back), Throws.Nothing);
            foreach (var id in N.Ids)
                Assert.That(() => N.Greeting(id, back), Throws.Nothing, id);
        }

        [Test]
        public void RiddleFlagsSurviveASaveRoundTrip()
        {
            var inv = Fresh();
            Find(inv, "parapente");
            Do(RiddleRules.ActionReward, inv);
            Do(RiddleRules.ActionAsk + "bicicleta", inv);             // l'énigme suivante est ouverte : on la pose et on donne un indice
            Do(RiddleRules.ActionHint + "bicicleta", inv);
            Assert.That(SaveFile.TryParse(inv.ToJson(), out var back), Is.True);
            Assert.That(RiddleRules.Found(back, "parapente"), Is.True);
            Assert.That(RiddleRules.Paid(back, RiddleRules.Chain[0]), Is.True);
            Assert.That(RiddleRules.Level(back, RiddleRules.Chain[1]), Is.EqualTo(2));
        }

        // ------------------------------------------------------------------ emplacement

        [Test]
        public void AubinIsOffTheTrailsAndCloseEnoughToWalkTo()
        {
            var at = new Vector2(N.Positions[RiddleRules.SageId].X, N.Positions[RiddleRules.SageId].Z);
            float trail = Trails.DistanceToTrail(at.X, at.Y);
            TestContext.WriteLine($"Aubin à ({at.X:F0}, {at.Y:F0}) : {trail:F0} m du sentier le plus proche");
            Assert.That(trail, Is.GreaterThanOrEqualTo(40f), "hors des sentiers principaux");

            var hamlets = new Hamlets(Region, N);
            var shuttle = new Shuttle(Region, Trails, hamlets);
            var access = new List<(string Name, Vector2 At)>();
            foreach (var s in shuttle.StopList) access.Add(("arrêt " + s.Id, new Vector2(s.Pos.X, s.Pos.Z)));
            var cable = new CableCar(Region);
            access.Add(("gare basse", new Vector2(cable.Bottom.X, cable.Bottom.Z)));
            var best = access.Select(x => (x.Name, Min: WalkPace.EstimateS(Region, x.At, at) / 60.0)).OrderBy(x => x.Min).First();
            TestContext.WriteLine($"Aubin : {best.Min:F0} min de marche depuis « {best.Name} » (arrêt ou gare)");
            Assert.That(best.Min, Is.LessThan(45.0), "moins de 45 min de marche d'un arrêt de navette ou d'une gare");
        }

        // ------------------------------------------------------------------ lecture

        /// <summary>Lignes de strings.csv : clé → champs (clé, fr, en, es) ; guillemets retirés.</summary>
        static Dictionary<string, string[]> ReadCsv()
        {
            var path = Path.GetFullPath(Path.Combine(TestData.RegionDir, "..", "..", "i18n", "strings.csv"));
            var dict = new Dictionary<string, string[]>();
            foreach (var line in File.ReadAllLines(path))
            {
                if (!Regex.IsMatch(line, "^[A-Z0-9_]+,")) continue;
                dict[line.Substring(0, line.IndexOf(','))] = SplitCsv(line);
            }
            return dict;
        }

        static string[] SplitCsv(string line)
        {
            var list = new List<string>();
            var sb = new System.Text.StringBuilder();
            bool quoted = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (quoted)
                {
                    if (c != '"') sb.Append(c);
                    else if (i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                    else quoted = false;
                }
                else if (c == '"') quoted = true;
                else if (c == ',') { list.Add(sb.ToString()); sb.Clear(); }
                else sb.Append(c);
            }
            list.Add(sb.ToString());
            return list.ToArray();
        }
    }
}
