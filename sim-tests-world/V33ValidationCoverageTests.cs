using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;

// V33-VALIDATION : chaque tâche validable du catalogue (leçons, niveaux de stage, missions, défis sommet et photo, survols, quêtes
// des personnages, compétitions, énigmes) a un test de réussite scripté (« fichier:Méthode ») ou une exemption justifiée
// (« EXEMPT: raison »). Le test échoue si une tâche manque, ou si la méthode citée n'existe plus. Ajouter une tâche = ajouter sa ligne.
// Tableau détaillé : docs/fr/audit-validation-v33.md.
namespace ChMickair.Sim.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class V33ValidationCoverageTests
    {
        const string LS = "sim-tests-missions/LessonScenarioTests.cs:", VT = "sim-tests-world/V33ValidationTests.cs:",
                     LC = "sim-tests-missions/V33LeconsTests.cs:", AF = "sim-tests-missions/V33AcroFigureLessonsTests.cs:", ST = "sim-tests-missions/StageTests.cs:",
                     SP = "sim-tests/V33SpeedflyCorridorTests.cs:", MV = VT + "MissionIsFlownByAScriptedPilotInTheGameConditions";

        /// <summary>Tâche (« genre:id ») → test de réussite, ou exemption.</summary>
        public static readonly Dictionary<string, string> Registry = new Dictionary<string, string>
        {
            // ---- Leçons (cursus 0 à 34) ----
            { "lesson:prevol", LS + "PreflightLessonIsPassedOnlyWithTheWingFacingTheWind" },
            { "lesson:gonflage", LS + "TheKillStepIsDoneByFullBrakesHeldOnTheGround" },
            { "lesson:decollage", LS + "DecollageLessonLiftsOffAndFliesStable" },
            { "lesson:virages", LS + "TurnsWithBrakesAreMadeBothWays" },
            { "lesson:sellette", LS + "TurnsWithWeightShiftAreMade" },
            { "lesson:oreilles", LS + "EarsAndSpeedbarLessonIsPassed" },
            { "lesson:thermique", LS + "ThermalLessonGainsThirtyMetres" },
            { "lesson:premier_vol", "EXEMPT: pas de pilote scripté concluant en conditions réelles ; même posé et même vent que la leçon approche (réussie en réel, ApproachLessonLandsInTheThirtyMetreZoneInTheRealWind) ; le pilote passif échoue (posé trop loin)" },
            { "lesson:approche", VT + "ApproachLessonLandsInTheThirtyMetreZoneInTheRealWind" },
            { "lesson:brevet_pilote", "sim-tests-missions/LessonLiftTests.cs:TheRidgePilotGainsTheExamHeightInTheRealWeather" },
            { "lesson:siv_asym", VT + "AsymmetricCollapseLessonIsPassedWithTheCounterBrake" },
            { "lesson:siv_frontale", VT + "FrontalCollapseLessonIsPassedWithTheSurgeDamped" },
            { "lesson:pente", LS + "SlopeFlightLessonFliesThreeHundredMetresAlongTheRidgeBelowSixtyMetres" },
            { "lesson:soaring", LS + "SoaringLessonGainsTwentyMetresInRidgeLift" },
            { "lesson:acro", LS + "AerobaticsLessonIsFlownAboveTheLakeWithTwoWingOversAndAnEngaged360" },
            { "lesson:speedfly", LS + "SpeedflyLessonPassesEachGateWithTheSpeedbarDown" },
            { "lesson:longue", LS + "LongDistanceLessonNeedsFiveKilometresFromTheTakeOff" },
            { "lesson:triangle", LS + "CrossTriangleLessonPassesItsThreeGatesInOrderInThermals" },
            { "lesson:descente", LS + "DescentLessonSinksWithBigEarsSpiralsAndExitsCleanly" },
            { "lesson:centrage", LS + "CentringLessonGainsTwentyFiveMetresInTheCoreAfterATightTurn" },
            { "lesson:manche", LS + "WindsockPassLessonPassesWithinSixtyMetresBelowFortyMetres" },
            { "lesson:vent", LS + "WindHoldLessonHoversNearTheTakeOffInAStrongWind" },
            { "lesson:plouf", LS + "MorningSinkLessonCrossesTheSinkAndReachesOneAndAHalfKilometres" },
            { "lesson:pil_droit", LS + "V30BasicStraightLessonIsPassedWithHandsUp" },
            { "lesson:pil_virages", LS + "V30BasicTurnsAreMadeGentlyToTheTargetHeading" },
            { "lesson:pil_freins", LS + "V30BasicBrakeLessonIsPassedWithBothBrakesInTheBand" },
            { "lesson:pil_approche_u", LS + "V30BasicUTurnApproachLandsInTheZone" },
            { "lesson:pil_huit", LS + "V30NormalFigureOfEightPassesTheMarkerGoesOutAndComesBack" },
            { "lesson:pil_tangage", LS + "V30NormalSurgeIsDampedWithGentleBrakes" },
            { "lesson:pil_accel", LS + "V30NormalSpeedbarLessonKeepsItsHeading" },
            { "lesson:pil_approche_s", LS + "V30NormalSApproachLandsWithinFortyMetres" },
            { "lesson:av_engage", LS + "V30AdvancedEngagedTurnsHaveNoDivingSpiral" },
            { "lesson:av_wingover", LS + "V30AdvancedWingOverIsFlownWithTwoWeightShiftSwings" },
            { "lesson:av_fermeture", VT + "AdvancedCollapseLessonIsPassedWithCounterBrakeAndHeading" },
            { "lesson:av_courte", LS + "V32AdvancedShortApproachIsFlownInStrongWind" },
            // ---- Leçons ajoutées par le lot V33-LECONS (tests de ce lot) ----
            { "lesson:pf_arrondi", LC + "FlareLessonEndsWithASoftStandingLandingInTheZone" },
            { "lesson:pf_plier", LC + "LandKillAndFoldLesson" },
            { "lesson:acro_roulis", LC + "AcroRollIsFlownWithTheHarnessAlone" },
            { "lesson:acro_tangage", LC + "AcroPitchIsPumpedThenDamped" },
            { "lesson:acro_wingover", LC + "AcroWingOversAreFlownWithBrakeAndHarness" },
            { "lesson:acro_wingover_serie", LC + "AcroWingOversAreFlownWithBrakeAndHarness" },
            { "lesson:acro_360", LC + "AcroTwoEngagedTurnsWithTheBrakeAloneThenACleanExit" },
            { "lesson:acro_abattee", LC + "AcroSurgeIsProvokedAndDamped" },
            // ---- Chantier 9 : figures à régime (looping, spirale, SAT, hélicoptère, infinity) ----
            { "lesson:acro_looping", AF + "LoopLessonIsPassedWithSpeedThenFullBrakesThenReleaseAndCleanExit" },
            { "lesson:acro_spirale", AF + "SpiralLessonIsPassedWithSideBrakeHarnessAndSpeedbarThenReleased" },
            { "lesson:acro_sat", AF + "SatLessonIsPassedWithAWingOverThenFullBrakesAtTheTopThenReleaseAndSpeedbar" },
            { "lesson:acro_helico", AF + "HelicopterLessonIsPassedWithAStallThenOneBrakeThenReleaseAndSpeedbar" },
            { "lesson:acro_infinity", AF + "InfinityLessonIsPassedWithTheBrakesHeldThroughTwoCyclesThenReleaseAndSpeedbar" },
            // ---- Chantier 1b (L5) : « Choisir sa voile », à la boutique ----
            { "lesson:choix_voile", "sim-tests-missions/V34Lecons456Tests.cs:ShopLessonIsPassedByTheFourShopGestures" },
            { "lesson:spf_gonflage", LC + "SpeedflyInflationReachesTheKillStepAndTheKillWorks" },
            { "lesson:spf_court", LC + "SpeedflyShortTakeoffAndLanding" },
            { "lesson:spf_pente", LC + "SpeedflyFollowsTheSlopeLow" },
            { "lesson:spf_slalom", LC + "SpeedflySTurnsAlongTheSlope" },
            { "lesson:spf_balises", LC + "SpeedflyGatesAreCrossedInOrder" },
            { "lesson:spf_vitesse", LC + "SpeedflySpeedbarEarsAndGlide" },
            { "lesson:spf_pose", LC + "SpeedflyPreciseLandingAtTheFootOfTheCorridor" },
            // ---- Stages ----
            { "stage:siv_1", "EXEMPT: pas de pilote scripté de réussite ; l'action (oreilles tenues 3 s, chute > 2 m/s) est celle de la leçon « oreilles » et de la descente, réussies par LessonScenarioTests ; le pilote passif échoue (V33ValidationTests)" },
            { "stage:siv_2", "EXEMPT: pas de pilote scripté de réussite ; mêmes gestes que la leçon siv_asym (contre-braquage 2 s), réussie en conditions réelles ; le pilote passif échoue" },
            { "stage:siv_3", VT + "SivFrontalLevelIsPassedWithTheSurgeDamped" },
            { "stage:siv_4", "EXEMPT: pas de pilote scripté de réussite ; deux 180° au frein, mêmes étapes que les wing-overs de la leçon acro (LessonScenarioTests) ; le pilote passif échoue" },
            { "stage:siv_5", "EXEMPT: pas de pilote scripté de réussite ; spirale de 360° et sortie, mêmes étapes que la leçon descente (LessonScenarioTests) ; le pilote passif échoue" },
            { "stage:siv_6", "EXEMPT: pas de pilote scripté de réussite ; accélérateur puis sellette tenus 2 s chacun (commandes directes, sans condition de vol) ; le pilote passif échoue" },
            { "stage:siv_7", ST + "SivReserveLevelIsPassedWhenTheReserveIsOpen" },
            { "stage:spd_1", SP + "OnFootTakeoffThenLowPassOfLevelOne" },
            { "stage:spd_2", SP + "ScriptedSpeedflyPilotPassesTheSlalomGatesOnTheCorridor" },
            { "stage:spd_3", "EXEMPT: couloir du speedfly en cours de recalage par le lot V33-SPEEDFLY ; deux 180° au frein au-dessus de 6 m (TurnStep) ; le pilote passif échoue" },
            { "stage:spd_4", SP + "ScriptedSpeedflyPilotFliesTheWholeCorridorAndLandsOnTheSpot" },
            { "stage:sor_1", VT + "SoaringLevelsAreFlownAlongTheLakeCrest" },
            { "stage:sor_2", "EXEMPT: pas de pilote scripté de réussite ; quatre demi-tours au frein au-dessus de 15 m (étapes TurnStep, comme les virages des leçons) ; le pilote passif échoue (trop bas)" },
            { "stage:sor_3", VT + "SoaringLevelsAreFlownAlongTheLakeCrest" },
            { "stage:sor_4", ST + "SoaringCrestLandingIsFlownFromTheRidgeWithTheSoaringPreset" },
            { "stage:sor_5", "EXEMPT: pas de pilote scripté de réussite ; accélérateur 3 s puis tenir sur place 30 s (comme la leçon vent, LessonScenarioTests.WindHoldLessonHoversNearTheTakeOffInAStrongWind) ; le pilote passif échoue (posé)" },
            // ---- Défis sommet et photo, survols ----
            { "summit:sommet_brise", "sim-tests-missions/V33DefisTests.cs:EverySummitCanBeReachedInTheAirOnATypicalDay" },
            { "summit:sommet_venturi", "sim-tests-missions/V33DefisTests.cs:EverySummitCanBeReachedInTheAirOnATypicalDay" },
            { "summit:sommet_cumulus", "sim-tests-missions/V33DefisTests.cs:EverySummitCanBeReachedInTheAirOnATypicalDay" },
            { "photo:photo_saint_aile", "sim-tests-missions/V32ChallengeTests.cs:PhotoFramesTheTargetFromTheRightDistanceAndDirection" },
            { "photo:photo_lac", "sim-tests-missions/V32ChallengeTests.cs:PhotoFramesTheTargetFromTheRightDistanceAndDirection" },
            { "photo:photo_telepherique", "sim-tests-missions/V32ChallengeTests.cs:CableCarPhotoNeedsTheStationPosition" },
            { "photo:photo_cumulus", "sim-tests-missions/V32ChallengeTests.cs:PhotoFramesTheTargetFromTheRightDistanceAndDirection" },
            { "flyover:pic_cumulus", "sim-tests-world/MondeV26Tests.cs:OverflightOfTheCumulusUnlocksElenasReward" },
            { "flyover:mont_venturi", "sim-tests-world/V28NpcTests.cs:OverflightOfTheVenturiPaysElenaOnce" },
            // ---- Quêtes des personnages (remise d'objet, colis, défis) ----
            { "quest:parcel", "sim-tests-world/MondeV26Tests.cs:ParcelDeliveryFromMathildeToRamon" },
            { "quest:glove", "sim-tests-world/MondeV26Tests.cs:LostGloveIsReturnedToGaspard" },
            { "quest:bell", "sim-tests-world/V33NpcTests.cs:BellRewardStillRevealsTheHiddenBalcony" },
            { "quest:basket_letter", "sim-tests-world/V28NpcTests.cs:BasketAndLetterChainBetweenNievesAndOdile" },
            { "quest:ring", "sim-tests-world/V28NpcTests.cs:RingIsFoundAndReturnedToOdile" },
            { "quest:chus", "sim-tests-world/V28NpcTests.cs:ChusPaysAChallengeOnlyAfterThePrecisionFlightIsDone" },
            { "challenge:chusin", VT + "HikeAndFlyFlightReachesItsSixtyMetreGateAfterTheWalk" },
            { "challenge:elias", "sim-tests-missions/V33DefisTests.cs:EliasTenMinutesAreFlyableOnAfternoonLift" },
            { "challenge:adan", MV },
            // ---- Énigmes d'Aubin (réponse = le code exact) ----
            { "riddle:R1", "sim-tests-world/V33EnigmesTests.cs:RewardIsPaidOnceAfterTheCodeIsFound" },
            { "riddle:R2", "sim-tests-world/V33EnigmesTests.cs:NextRiddleOpensOnlyWhenThePreviousCodeIsFound" },
            { "riddle:R3", "sim-tests-world/V33EnigmesTests.cs:NextRiddleOpensOnlyWhenThePreviousCodeIsFound" },
            { "riddle:R4", "sim-tests-world/V33EnigmesTests.cs:BusRiddleNeedsALicence" },
            { "riddle:R5", "sim-tests-world/V33EnigmesTests.cs:LastRiddleNeedsFiveLandedFlights" },
        };

        /// <summary>Toutes les tâches validables du jeu, lues dans les catalogues.</summary>
        public static List<string> CatalogTasks()
        {
            var list = new List<string>();
            foreach (var d in LessonCatalog.All()) list.Add("lesson:" + d.Id);
            foreach (var e in StageCatalog.All()) list.Add("stage:" + e.Id);
            foreach (var m in MissionCatalog.All()) list.Add("mission:" + m.Id);
            foreach (var m in DailyChallenges.Models()) list.Add("daily:" + m.Id);   // défi du jour : un pilote scripté par modèle
            foreach (var c in SummitChallenges.All()) list.Add("summit:" + c.Id);
            foreach (var c in PhotoChallenges.All()) list.Add("photo:" + c.Id);
            foreach (var (poi, _) in Npcs.Overflights) list.Add("flyover:" + poi);
            foreach (var c in Npcs.Challenges) list.Add("challenge:" + c.Npc);
            foreach (var q in new[] { "parcel", "glove", "bell", "basket_letter", "ring", "chus" }) list.Add("quest:" + q);
            foreach (var d in CompetitionCatalog.All()) list.Add("competition:" + d.Id);
            foreach (var r in RiddleRules.Chain) list.Add("riddle:" + r.Key);
            return list;
        }

        static string Root()
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d != null && !Directory.Exists(Path.Combine(d.FullName, "unity"))) d = d.Parent;
            return d.FullName;
        }

        /// <summary>Test de réussite d'une tâche, missions et compétitions comprises (ligne générique quand il n'y a pas d'entrée).</summary>
        public static string TestOf(string task)
        {
            if (Registry.TryGetValue(task, out var t)) return t;
            if (task.StartsWith("daily:", StringComparison.Ordinal))
                return "sim-tests-world/V33DailyChallengeTests.cs:EveryDailyModelIsFlownByAScriptedPilotWithAllItsSteps";
            if (task.StartsWith("mission:", StringComparison.Ordinal))
            {
                string id = task.Substring(8);
                if (Array.IndexOf(V33ValidationTests.ScriptedMissions, id) >= 0) return MV;
                if (id == "hike_soaring") return VT + "HikeAndFlyFlightReachesItsSixtyMetreGateAfterTheWalk";
                if (id == "precision_cross") return "EXEMPT: DÉFAUT OUVERT : le Grand Décollage du Cross ne décolle pas par air calme (pente de 10° qui s'aplatit à 70 m : la voile retouche le sol) ; à déplacer par le level design avec une nouvelle cuisson (docs/fr/audit-validation-v33.md)";
                return "EXEMPT: faisabilité par le calcul (sim-tests-missions/MissionFeasibilityTests : finesse requise et ascendance mesurée avec la voile de départ) ; le pilote scripté en physique complète n'est pas concluant (posé trop loin, arbre) ; le pilote passif échoue (V33ValidationTests)";
            }
            if (task.StartsWith("competition:", StringComparison.Ordinal))
                return "EXEMPT: classement contre des IA, pas une validation : seul un joueur classé est payé (sim-tests-missions/V33ValidationCompetitionTests) ; parcours volés par les IA en physique (CompetitionTests, V30CompetitionTests, V33SommetsTests, V30HikeFlyTests)";
            return null;
        }

        [Test]
        public void EveryValidableTaskHasAScriptedSuccessTestOrAJustifiedExemption()
        {
            var root = Root();
            var missing = new List<string>();
            foreach (var task in CatalogTasks())
            {
                var t = TestOf(task);
                if (t == null) { missing.Add(task + " : aucun test"); continue; }
                if (t.StartsWith("EXEMPT:", StringComparison.Ordinal))
                {
                    if (t.Length < 40) missing.Add(task + " : exemption sans raison");
                    continue;
                }
                int k = t.LastIndexOf(':');
                string file = Path.Combine(root, t.Substring(0, k)), method = t.Substring(k + 1);
                if (!File.Exists(file)) { missing.Add(task + " : fichier absent " + t); continue; }
                if (method != "EXISTS" && !File.ReadAllText(file).Contains("void " + method + "(")) missing.Add(task + " : méthode absente " + t);
            }
            foreach (var m in missing) TestContext.WriteLine(m);
            Assert.IsEmpty(missing, "tâches sans test de réussite : " + string.Join(" ; ", missing));
        }
    }
}
