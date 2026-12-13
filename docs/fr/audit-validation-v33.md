# Audit de validation des tâches — lot V33-VALIDATION

Demande du client : « dans les défis, leçons ou autre il y a forcément une action à faire pour valider ; vérifie la possibilité de
chaque leçon ».

## Méthode

Pour chaque tâche validable (leçons, niveaux de stage, missions et défis de personnages, sommets, photos, survols, quêtes, compétitions,
énigmes), quatre questions :

- **(a) action** : la condition est-elle un geste du joueur (passer une balise, se poser dans une zone, tenir une durée, gagner de
  l'altitude, freiner, prendre une photo, saisir un code), et non un état atteint tout seul ?
- **(b) échec et reprise** : la tâche peut-elle échouer, et se recommencer ?
- **(c) consigne** : le texte affiché dit-il l'action attendue ?
- **(d) faisabilité** : un pilote scripté la réussit-il, et un pilote qui ne fait rien échoue-t-il ?

**Banc « comme le jeu »** (`sim-tests-world/V33ValidationRig.cs`, `V33Tasks.cs`) : relief réel, décor réel (arbres, bâtiments), météo
et heure de la tâche (préréglage figé comme `SetWeatherOverride`), voile du joueur au moment où la tâche est proposée (voile de départ
Bio S, inventaire neuf ; Cometa 1 pour le speedfly), 75 kg, incidents activés (réglage par défaut du jeu). Départ au sol : 12 m en
arrière du point, voile étalée, course au clavier (`FlightControls` : Z tenu, S si la voile monte trop vite). Départ en vol : au-dessus
du lieu, face au vent (`MissionController`).

**Pilote passif** : il décolle au clavier puis ne touche plus à rien (ou ne fait rien s'il part en vol). Il ne doit valider aucune tâche
(`V33ValidationTests.PassivePilotDoesNotPass…`, toutes les leçons, tous les niveaux, toutes les missions).

**Test global** : `V33ValidationCoverageTests.EveryValidableTaskHasAScriptedSuccessTestOrAJustifiedExemption` échoue si une tâche des
catalogues n'a pas de test de réussite (« fichier:Méthode », la méthode doit exister) ou d'exemption justifiée. Ajouter une tâche
oblige à ajouter sa ligne.

## Défauts trouvés et corrigés

| Tâche | Défaut (pilote passif) | Correction | Preuve de réussite | Preuve d'échec |
|---|---|---|---|---|
| Leçon 9 `approche` | **validée sans rien faire** : le posé comptait n'importe où (réussi à 30 s, posé à 100 m) | posé debout **à moins de 30 m** de la manche à air (`LandingStep`), textes `V33V_APPROCHE_BRIEF`, `V33V_APPROCHE_LAND` | réel : `ApproachLessonLandsInTheThirtyMetreZoneInTheRealWind` (préréglage « soaring », pilote qui tient sur place) ; synthétique : `LessonScenarioTests.ApproachLessonEndsWithAStandingLanding` | passif : posé trop loin |
| Leçon 11 `siv_asym` | **validée sans rien faire** : la voile se rouvre seule, la récupération aussi | étape **contre-braquage** : frein du côté ouvert ≥ 20 % pendant 2 s (`V33V_SIV_COUNTER`) | réel : `AsymmetricCollapseLessonIsPassedWithTheCounterBrake` (Alpages, à pied) | passif : reste à l'étape 4 |
| Leçon 12 `siv_frontale` | **validée sans rien faire** | étape **abattée amortie** : deux freins ≥ 25 % pendant 1 s après la réouverture (`V33V_SIV_DAMP`, consigne `V33V_SIV_FRONT_BRIEF`) | réel : `FrontalCollapseLessonIsPassedWithTheSurgeDamped` | passif |
| Leçon 34 `av_fermeture` | **validée sans rien faire** (le cap tenait seul) | même étape de contre-braquage avant le cap tenu | réel : `AdvancedCollapseLessonIsPassedWithCounterBrakeAndHeading` (Crête du Soaring) | passif |
| Leçon 14 `soaring` | **validée en ligne droite** (gain de 20 m en partant tout droit dans l'ascendance de crête) | **demi-tour face à la pente** (180° d'un côté, frein ou sellette) avant le gain (`V33V_SOARING_TURN`, `V33V_SOARING_BRIEF`) | synthétique : `LessonScenarioTests.SoaringLessonGainsTwentyMetresInRidgeLift` | passif |
| Leçon 17 `longue` | **validée en plané droit** depuis le Cumulus (5 km sans thermique, alors que la consigne dit « suis les thermiques ») | **50 m gagnés en thermique** d'abord (`V33V_LONGUE_GAIN`, `V33V_LONGUE_BRIEF`) | synthétique : `LongDistanceLessonNeedsFiveKilometresFromTheTakeOff` ; ascendance mesurée : `LessonLiftTests.EveryLessonGainStepFindsLiftAboveTheSchoolWingSinkWithinReach` (désormais 5 leçons) | passif |
| Stage SIV 3 | **validé sans rien faire** (départ en vol) | abattée amortie (`V33V_SIV_DAMP`, `V33V_SIV3_BRIEF`) | réel : `SivFrontalLevelIsPassedWithTheSurgeDamped` | passif |
| Stage soaring 1 | **validé sans rien faire** : par vent fort, la voile lâchée tient la bande sur place | en plus, **300 m parcourus le long de la crête** pendant la minute (`StageCatalog.BandTravelM`, `V33V_SOR1_BAND`, `V33V_SOR1_BRIEF`) | réel : `SoaringLevelsAreFlownAlongTheLakeCrest(sor_1)` | passif |
| Stage soaring 3 | **validé en ligne droite** | demi-tour face à la pente d'abord (`V33V_SOR3_BRIEF`) | réel : `SoaringLevelsAreFlownAlongTheLakeCrest(sor_3)` | passif |
| Décollage de l'Acro (`deco_acro`, défi `precision_acro`) | **départ non décollable** : la forêt commence à 50 m, la voile quitte le sol à 65 m et passe 15 m vers 120 m : arbre à chaque essai, quel que soit le cap | bande sans arbre de 170 m × 36 m devant **chaque** décollage (`WorldLayout.TakeoffRunClearM`, forêt seulement) ; même défaut corrigé à la Crête du Lac par air calme | `EveryGroundStartTakesOffAndClimbsClearOfTheTrees` (tous les départs au sol des tâches, 21 cas) | — |
| Compétitions distance, durée, précision en série | **payées hors course** : le dernier rang était payé même après un accident ou sans aucun posé (le tableau affichait « hors course » sans pièces) | règle pure `CompetitionRun.ClassedPlayerRank` (hors course = rien), utilisée par `CompetitionController.ClassedRank` | `sim-tests-missions/V33ValidationCompetitionTests` (6) | idem |

## Défaut ouvert

- **Grand Décollage du Cross (`deco_cross`, défi `precision_cross`)** : par air calme ou faible (« blue_morning », « calm », « cross_day »),
  la pente (10° qui s'aplatit à 70 m) ne fait pas décoller la voile de départ : elle quitte le sol puis retouche (posé), même sans
  arbre. Le point à 40 m à l'est (cap 180°, pente 22°) décolle en relief brut, mais le relief fin est cuit autour du point actuel
  (`TerrainRefiner`, zone de 120 m) : un déplacement demande une nouvelle cuisson (`tools/bake_region.sh`), hors de ce lot. À faire
  par le level design. Le cas `EveryGroundStartTakesOffAndClimbsClearOfTheTrees(deco_cross, blue_morning)` est ignoré avec cette raison
  (à réactiver après la correction).

- **Leçon `spf_court` (lot V33-LECONS)** : un pilote passif la réussit (décollage court au clavier, puis posé n'importe où). L'action
  exigée est le décollage en moins de 45 m ; le posé n'a pas de zone. Signalé au lot V33-LECONS (non modifié ici), exemption écrite.

## Tableau des tâches

Verdicts : **OK** (action réelle, échec possible, consigne claire, réussite prouvée) ; **OK calc.** (réussite prouvée par le calcul
ou un pilote synthétique, pas par le banc réel) ; **corrigé** ; **exempt** (raison donnée) ; **défaut ouvert**.

### Leçons (35 du cursus)

| Leçon | Action de validation | Réussite | Échec (passif) | Verdict |
|---|---|---|---|---|
| prevol | étaler, cocher 6 cases (Entrée), freins libres 1 s, voile face au vent 2 s | `PreflightLessonIsPassedOnlyWithTheWingFacingTheWind` | reste à la case 2 | OK |
| gonflage | gonfler, temporiser 4 s, tuer (freins à fond 1 s) | `TheKillStepIsDoneByFullBrakesHeldOnTheGround` | décolle : posé avant la fin | OK calc. |
| decollage | courir, 10 s stables, freins ≥ 40 % 2 s | `DecollageLessonLiftsOffAndFliesStable` | posé | OK |
| virages, sellette, oreilles | 90° au frein, 40° à la sellette, oreilles 3 s + accélérateur 3 s | `TurnsWithBrakes…`, `TurnsWithWeightShift…`, `EarsAndSpeedbar…` | posé | OK |
| thermique | vario > 0,5 m/s 3 s, 30 m gagnés | `ThermalLessonGainsThirtyMetres` + ascendance mesurée (`LessonLiftTests`) | posé | OK calc. |
| premier_vol | 20 s de vol, posé < 30 m | exempt (même posé que l'approche, réussie en réel) | posé trop loin | exempt |
| approche | descendre, posé < 30 m | réel | posé trop loin | **corrigé** |
| brevet_pilote | 80 m de gain en crête, posé < 25 m | gain réel (`TheRidgePilotGainsTheExamHeightInTheRealWeather`) | posé trop loin | OK calc. |
| siv_asym, siv_frontale | fermeture, contre-braquage / abattée amortie, récupération | réel | bloqué à l'étape | **corrigé** |
| pente | 300 m sous 60 m du sol | `SlopeFlightLesson…` | posé | OK calc. |
| soaring | ascendance, demi-tour, 20 m | synthétique | bloqué au demi-tour | **corrigé** |
| acro | deux wing-overs, un 360, jamais sous 40 m | `Aerobatics…` | trop bas | OK calc. |
| speedfly | deux balises accélérateur enfoncé | `SpeedflyLessonPassesEachGate…` | balise 1 non validée | OK calc. |
| longue | 50 m en thermique, puis 5 km | synthétique + ascendance mesurée | posé | **corrigé** |
| triangle | trois balises de 400 m dans l'ordre | `CrossTriangle…` | non terminé | OK calc. |
| descente, centrage, manche, vent, plouf | oreilles + spirale + sortie ; tour serré + 25 m ; passage bas de la manche ; sur place 30 s ; accélérateur puis 1,5 km | `LessonScenarioTests` | échec (arbre, posé, écrasé) | OK calc. |
| pil_droit … av_courte (12) | voir `LessonScenarioTests` (V30, V32) | idem | échec | OK calc. ; av_fermeture **corrigé** |

Leçons ajoutées par le lot V33-LECONS (acro, speedfly, compléments, 15) : tests de ce lot (`sim-tests-missions/V33LeconsTests.cs`),
reportés dans le registre du test global.

### Stages (16)

| Niveau | Action | Réussite | Verdict |
|---|---|---|---|
| siv_1, siv_2, siv_4, siv_5, siv_6 | oreilles ; contre-assiette ; deux 180° ; spirale + sortie ; accélérateur puis sellette | exempt : mêmes étapes que des leçons réussies (pas de pilote du niveau) | exempt |
| siv_3 | abattée amortie | réel | **corrigé** |
| siv_7 | lancer le secours | `SivReserveLevelIsPassedWhenTheReserveIsOpen` | OK |
| spd_1 à spd_4 | couloir du speedfly (lot V33-SPEEDFLY, non modifié) | spd_2, spd_4 : `V33SpeedflyCorridorTests` ; spd_1, spd_3 : exempt (recalage en cours) | OK / exempt |
| sor_1, sor_3 | bande + 300 m le long de la crête ; demi-tour + 20 m | réel | **corrigé** |
| sor_2, sor_5 | quatre demi-tours ; accélérateur + sur place | exempt (étapes des leçons) | exempt |
| sor_4 | posé sur la crête | `SoaringCrestLandingIsFlown…` (réel) | OK |

### Missions (19)

| Mission | Action | Réussite | Verdict |
|---|---|---|---|
| dist_alpages_3, dist_brise_4, dist_cumulus_6 | décoller à pied, 3 à 6 km | réel (pilote scripté) | OK ; **le pilote passif réussit aussi** (plané droit) : exemption écrite, le plané est une façon légitime de faire une distance |
| gates_cumulus, gates_brise, aller_retour_cumulus | balises de 400 m dans l'ordre | réel | OK |
| hike_soaring (Chusín) | monter à pied 55 min, puis la balise de 60 m | réel (vol) + `ThePlayerMustWalkToTheTakeOffBeforeFlying` | OK ; le vol seul est un plané droit (exemption : l'action est la marche, sans elle le vol échoue, `HikeAndFlyIsNotValidatedWithoutTheWalk`) |
| precision_saint_aile, precision_port, precision_ecole, precision_acro | posé à 35 m | calcul (`MissionFeasibilityTests`) | OK calc. (pilote scripté non concluant : posé trop loin ou arbre à l'approche) |
| precision_cross | posé à 35 m | — | **défaut ouvert** (décollage) |
| gates_alpages, dist_venturi_8 | balises / 8 km par vent post-frontal | calcul | OK calc. |
| lift_cumulus_200, lift_brise_150, lift_venturi_180, duree_alpages_600 | gain en ascendance ; 10 min en vol | calcul + ascendance mesurée (`V33DefisTests`, `V30MissionTests`) | OK calc. |

### Défis, quêtes, compétitions, énigmes

| Tâche | Action | Réussite | Verdict |
|---|---|---|---|
| sommets (3) | être sur le sommet (rayon, tranche d'altitude), à pied ou en vol bas | `V33DefisTests`, `V32ChallengeTests` | OK (départ conseillé loin du sommet) |
| photos (4) | touche O, cible cadrée à bonne distance | `PhotoFramesTheTarget…`, `CableCarPhoto…` | OK (aucun échec, on recommence la photo) |
| survols Cumulus, Venturi | passer à 150 m du sommet, 30 m au-dessus | `MondeV26Tests`, `V28NpcTests` | OK (le survol fait avant d'accepter compte aussi : l'action a eu lieu) |
| quêtes (colis, gant, cloche, panier et lettre, bague, Chus) | ramasser, porter, remettre | `MondeV26Tests`, `V28NpcTests`, `V33NpcTests` | OK |
| défis de PNJ (Chusín, Elias, Adan) | la mission du défi | voir missions | OK |
| compétitions (11) | classement contre des IA | `V33ValidationCompetitionTests` + parcours volés par les IA | **corrigé** (hors course = rien) |
| énigmes d'Aubin (5) | saisir le code exact | `V33EnigmesTests` | OK |
| refuge, télésièges | payer, monter : services, pas des tâches validées | — | hors champ |

## Compte

- Leçons du cursus (35) : 7 corrigées (approche, siv_asym, siv_frontale, soaring, longue, av_fermeture ; + pente-école déjà corrigée en
  V33-DECOLLAGE), 27 OK ou OK calc., 1 exemptée (premier_vol).
- Stages (16) : 3 corrigés, 4 OK, 9 exemptés (dont 2 du couloir du speedfly).
- Missions (19) : 6 OK en réel, 1 OK (hike & fly), 11 OK calc., 1 défaut ouvert (precision_cross) ; 1 décollage corrigé (Acro).
- Compétitions (11) : règle de paiement corrigée. Défis, quêtes, énigmes : OK.

## Limites

- Pilote scripté en conditions réelles (IA de compétition sur la physique complète, voile de départ, incidents activés) : non concluant
  pour les posés de précision, les gains et la durée (posés trop loin, arbres à l'approche, chutes en thermique). La faisabilité de ces
  tâches reste prouvée par le calcul (finesse, ascendance mesurée) et par des pilotes synthétiques. Les essais non concluants sont gardés
  en `[Explicit]` dans `V33ValidationTests` (premier_vol, brevet, longue, soaring).
- Unity non recompilé : `CompetitionController.ClassedRank` appelle la nouvelle règle (une ligne).
