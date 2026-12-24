# Audit de faisabilité des défis — lot V33-DEFIS

Périmètre : défis sommets et photos (`Sim/Missions/Challenges.cs`), survols demandés par les PNJ, missions de PNJ
(`Sim/World/Npcs.cs`), compétitions (`Sim/Competition/CompetitionCatalog.cs`), stages (`Sim/Missions/Stages.cs`).
Hors périmètre : modèle de vol, PilotRig, GearLook, WingMeshBuilder, navette, couloir du Speedfly (listé, non modifié).

## Méthode

- **Marche** : estimation Naismith du jeu (`WalkPace.EstimateS`, ×1,3 pour le sentier), c'est la durée affichée au joueur.
  Le marcheur réel suit la vitesse de Tobler (`Walker.ToblerSpeed`), plus rapide sur pente modérée : l'estimation affichée
  est donc prudente (voir « Limites »).
- **Vol** : une ascendance est « disponible » si le vent vertical du modèle `Weather` dépasse la chute de la voile d'école
  (1,15 m/s) dans le rayon et à l'altitude demandés. Mesure sur grille fine (25 à 50 m), heure par heure de 10 h à 17 h,
  préréglage du défi. Seuil de faisabilité retenu : au moins un tiers des instants.
- **Finesse** : voiles par brevet (`WingSpec`) : démarrage/école 8,2 (Ecole), décollage 8,9 (Prado), cross 9,4 (Cross),
  avancée 10,2 (Vieja), experte 7,2 (Pivot, la plus fine de l'expertise).
- **Compétitions** : parcours à vol d'oiseau (portes dans l'ordre), temps minimal à la vitesse de trim (10,6 m/s, air calme),
  finesse requise sans ascendance = longueur / altitude perdue jusqu'au dernier passage.

Tests : `sim-tests-missions/V33DefisTests.cs` (9 tests, tous verts).

## Tableau

Verdicts : **faisable** (marge confortable), **serré** (faisable seulement avec certaines voiles ou certains jours),
**infaisable**, **trop long** (faisable mais plus de 4 h de jeu, ou plus long que l'intérêt du défi).

### Sommets

| Défi | Où | Conditions | Verdict | Preuve | Correction |
|---|---|---|---|---|---|
| `sommet_brise` (Dent de la Brise, R 60 m, tranche 2 300–2 510 m) | départ `deco_brise` (1 495 m) | à pied : 4,6 km, +865 m, **6,6 h** (Naismith). En vol : ascendance à 2 305 m dans 60 m, **63 %** des instants en « cross_day » (0 % avant midi, 100 % de 13 h à 17 h). | **trop long à pied**, faisable en vol après midi | `EverySummitCanBeReachedInTheAirOnATypicalDay`, calcul `WalkPace` | Aucune donnée corrigée : le sommet est à 4,5 km du décollage le plus proche. Proposition : le brief indique « en vol après 13 h » ; la marche reste possible, mais sa durée réelle n'a pas été calculée à la vitesse de Tobler. |
| `sommet_venturi` (Mont Venturi, R 45 m, tranche 2 770–2 896 m) | `deco_mont_venturi` (1 699 m) | à pied : 2,8 km, +1 107 m, **4,4 h**. En vol : ascendance à 2 776 m, **100 %** des instants (cross, post-frontal, bleu). | **trop long à pied**, faisable en vol | `EverySummitCanBeReachedInTheAirOnATypicalDay`, calcul | Aucune. Proposition : préférer la voie aérienne, la marche reste à ~2,5-3 h réelles (Tobler). |
| `sommet_cumulus` (Pic du Cumulus, R 35 m, tranche 3 070–3 140 m) | `deco_cumulus` (2 050 m) | à pied : 2,8 km, +1 041 m, **4,4 h**. En vol : ascendance à 3 076 m, **100 %** des instants en « cross_day ». | **trop long à pied**, faisable en vol | idem | Aucune. Même proposition. |

Aucun sommet n'est infaisable : chacun se fait à pied ou en vol.

**Mise à jour (lot V33-SOMMETS, révisé)** : les marches sont corrigées par un parking au bout d'une route (voir « Lot V33-SOMMETS :
fait » plus bas) : Brise 47 min (cible atteinte), Venturi 4 h 20 et Cumulus 4 h 23 (cibles ≤ 1 h 30 et ≤ 2 h non atteintes : pas de
route plausible au-dessus de 2 000 m).

### Photos (touche O)

| Défi | Où | Conditions | Verdict | Preuve | Correction |
|---|---|---|---|---|---|
| `photo_saint_aile` | village Saint-Aile | 60–400 m, visée à 8 m, écart 14° | faisable (à pied, depuis le village) | `PhotoFramesTheTargetFromTheRightDistanceAndDirection` | Aucune |
| `photo_lac` | posé du Lac (`atterro_port`) | 100–600 m, visée à 2 m | faisable (à pied) | calcul | Aucune |
| `photo_telepherique` | gare basse | 60–500 m, visée à 15 m | faisable (position de gare fixée par le jeu) | `CableCarPhotoNeedsTheStationPosition` | Aucune |
| `photo_cumulus` | Pic du Cumulus | 150–1 500 m, écart 10° | faisable : points à 1,5 km du sommet à environ 1 h de marche de `deco_cumulus` (estimation à la main) | calcul | Aucune |

### Survols demandés par les PNJ

| Défi | Où | Conditions (v32) | Verdict avant | Verdict après | Preuve | Correction |
|---|---|---|---|---|---|---|
| Elena, `photo_quest` (Pic du Cumulus) | sommet 3 090 m | R 150 m, **≥ 60 m** au-dessus | « cross_day » 99 %, post-frontal 100 %, bleu 6 %, vallée 0 % : **serré** | « cross_day » 100 %, bleu 77 %, post-frontal 100 % : **faisable** | `TheSummitFlyoversAreFlyableOnATypicalDay` | **Hauteur 60 → 30 m** (`FlyoverChallenge.HeightM`) |
| Sylvain, `venturi_quest` (Mont Venturi) | sommet 2 806 m | R 150 m, **≥ 60 m** au-dessus | « cross_day » **2 %** (0 % avant midi) : **infaisable** un jour type ; post-frontal et bleu 100 % | « cross_day » 75 % (à partir de midi), post-frontal et bleu 100 % : **faisable** | idem | **Hauteur 60 → 30 m** ; le texte « Pars entre 13 h et 16 h » devient « Pars vers midi ou après » |

La hauteur est la contrainte qui bloque : le rayon de 150 m n'y change rien (le résultat à 300 m et 400 m est identique). Les
vallées sans vent (`valley_breeze`) restent sans ascendance au sommet : les deux survols y sont infaisables, c'est un jour
à éviter, à noter dans les textes si besoin.

### Missions de PNJ

| Défi | Où | Conditions | Verdict | Preuve | Correction |
|---|---|---|---|---|---|
| Chusín, `hike_soaring` (à pied de Saint-Aile, vol Soaring) | marche 1,9 km (+139 m) : **0,91 h** ; vol de 315 m jusqu'au `atterro_soaring` | balise de 400 m : elle **contient déjà le décollage** (315 m). Le défi se valide au premier pas en vol. | **faisable, trivial** (corrigé) | `ChusinHikeEndsOnlyWhenTheFlightReachesTheLanding` | **Balise d'arrivée 400 → 60 m** (`MissionDef.GateRadiusM`). Le vol reste court (≈ 255 m) : une piste pour plus tard, arrivée à `atterro_saint_aile` (1,3 km), à mesurer. |
| Elias, `duree_alpages_600` (dix minutes en vol) | `deco_alpages` (1 250 m) | 600 s en vol, valley_breeze, dès 11 h | **faisable** : ascendance à 300 m du sol dans 1,5 km, **88 %** des instants (0 % à 10 h, 100 % de 11 h à 17 h) | `EliasTenMinutesAreFlyableOnAfternoonLift` | Aucune. Le brief dit déjà « thermiques de l'après-midi ». |
| Adan, `aller_retour_cumulus` (Cumulus → Saint-Aile → crête du Soaring) | 6,6 km, brevet cross | finesse requise **5,4** (sans ascendance), voile cross 9,4 : marge 42 % ; durée ~10 à 15 min | **faisable** | `AdanRoundTripIsFlyableWithACrossWingWithMargin` | Aucune |
| Chus, `precision_ecole` (listé, couloir Speedfly non modifié) | `deco_speedfly` → `atterro_ecole`, 1,7 km | finesse requise 6,45, voile école 8,2 : marge 21 % | faisable (calcul, déjà testé par `ChusPrecisionFlightIsFeasibleWithTheSchoolWing`) | `V28MissionTests` | Non modifié (autre agent) |
| Marcel, cloche perdue (`bell` à `secret_balcon`) | Alpages ou Saint-Aile → Balcon caché | marche **7,4 h** depuis `deco_alpages`, **6,2 h** depuis Saint-Aile (Naismith) | **trop long** | calcul `WalkPace` (`WalksOfTheNpcMissionsAreReported`) | Non corrigé (choix de scénario : le Balcon est secret). Proposition : placer la cloche à moins de 2 h de marche d'un village ou d'un décollage, ou la rendre accessible par la navette. |
| Nieves → Odile → Nieves (panier, puis lettre) | `atterro_cross` ↔ `deco_ecole` | 1,27 h de marche par trajet, deux allers et retours : **~2,5 h** | **trop long** | calcul (1,27 h) | Non corrigé. Proposition : placer Odile à `atterro_ecole` (≈ 0,7 h de marche depuis `atterro_cross`), la chaîne passe sous 1,5 h. |
| Matylde → Ramon (colis) | `deco_crete_lac` | Matylde à 300 m, Ramon à 45 m | faisable, court | calcul | Aucune |
| Gaspard, gant perdu | `deco_speedfly` + 35 m (couloir Speedfly, listé) | marche depuis `deco_ecole`, environ 1 km | faisable (couloir non modifié) | — | Aucune |
| Odile, bague perdue | `atterro_ecole` + 700 m au nord | marche depuis `deco_ecole` (120 m) | faisable | — | Aucune |
| Compétition `montee_soaring` (hike & fly) | Saint-Aile → crête du Soaring | 0,9 h de marche (55 min), limite 120 min | faisable | `V30HikeFlyTests` | 24/12 : arrivée au posé, à moins de 100 m |

### Compétitions (`CompetitionCatalog`, temps mini = air calme au trim, finesse requise sans ascendance)

| Compétition | Brevet | Parcours | Finesse requise (max accessible) | Temps mini / limite | Verdict |
|---|---|---|---|---|---|
| `course_alpages` | cross | 5,7 km | 4,8 (10,2) | 9 / 20 min | faisable |
| `precision_soaring` | décollage | 1,2 km | 4,5 (8,9) | 2 / 7 min | faisable |
| `precision_serie` (3 manches) | cross | 1,2 km × 3 | 4,5 (10,2) | 2 / 7 min par manche | faisable |
| `course_longue` | siv | 11,9 km | **7,0** (10,2 avec Vieja ; **7,2** avec la Pivot, voile experte la plus fine) | 19 / 50 min | **serré** avec les seules voiles expertes ; faisable avec la Vieja ou des thermiques (cross_day) |
| `vitesse_brise` | cross | 6,3 km | 5,3 (10,2) | 10 / 15 min | faisable |
| `tour_des_pres` | décollage | 2,1 km | 6,2 (8,9) | 3 / 15 min | faisable (couloir Speedfly, listé) |
| `precision_acro_serie` (3 manches) | décollage | 2,0 km × 3 | 4,2 (8,9) | 3 / 7 min par manche | faisable |
| `tour_des_cretes` | siv | 7,1 km | 6,1 (10,2) | 11 / 40 min | faisable |
| `montee_soaring` (hike & fly) | décollage | 0,3 km après marche de 55 min | 2,5 (8,9) | 55 / 120 min | faisable |
| `distance_libre`, `soaring_duree` | — | point visé libre / durée | — | non calculé (durée ou distance, couverts par `CompetitionFormatsTests`) | — |

Les compétitions testent déjà l'arrivée des IA (`CompetitionOnTheRealRegionIsFinishedByAnExpertInPlausibleTime`,
`NewCompetitionsAreFlyableWithTheReferenceWing`). Le test V33 ajoute le temps minimal et la finesse requise par parcours.

### Stages

| Stage | Niveaux | Verdict | Preuve |
|---|---|---|---|
| SIV (lac) | 1 à 7 | faisable par géométrie (départ à 150 m, rive à 50 m de l'eau, figures à 40 m minimum). Secours : scénario scripté. Figures et incidents des niveaux 2 à 7 : **non joués par un pilote scripté** | `StageTests` (secours, rive), à compléter |
| Speedfly (couloir) | 1 à 4 | listé, non modifié (autre agent) | `SpeedflyLandingTargetNeedsLessGlideThanTheCometaHasAtTrim` |
| Soaring (Crête du Lac) | 1 à 5 | faisable : crête porteuse avec le préréglage « soaring » (portance de crête mesurée, atterrissage sur la crête) | `SoaringCrestHasRidgeLiftOnMostOfTheTimeWithTheSoaringPreset`, `SoaringCrestLandingIsFlownFromTheRidgeWithTheSoaringPreset` |

### Missions du tableau (17)

Déjà couvertes par `MissionFeasibilityTests` et `V30MissionTests` (chacune faisable avec la voile de référence, ou avec ses
thermiques). Non recalculées ici.

## Corrections faites

1. **Survols d'Elena et de Sylvain** : hauteur minimale 60 m → 30 m. Constante unique `FlyoverChallenge` (`Sim/Missions/Challenges.cs`),
   reprise par `HikeFlyGame` (Game). Textes `V33D_ELENA_QUEST` et `V33D_SYLVAIN_QUEST` (fr, en, es) à la fin de `strings.csv`,
   au lieu de `NPC_ELENA_QUEST` et `NPC_SYLVAIN_QUEST`, dont le texte disait 60 m. `Npcs.cs` renvoie les nouvelles clés.
2. **Chusín (`hike_soaring`)** : balise d'arrivée de 60 m (champ `MissionDef.GateRadiusM`, 0 = rayon par défaut de 400 m).  Depuis le 24/12/2026 : posé obligatoire à moins de 100 m (`MissionDef.LandToFinish`).
   `MissionCatalog.Build`, `GatesOf` et `RadiusOf` l'utilisent. Les autres missions ne changent pas.

## Lot V33-SOMMETS : fait (révisé)

Mesures : `WalkPace.EstimateS` (Naismith, ×1,3) depuis le parking ; finesse requise par `MissionFeasibility` et, pour la course,
départ réel en l'air (2 350 m) jusqu'à l'atterrissage. Tests : `sim-tests-missions/V33DefisTests.cs`, `V33SommetsTests.cs`,
`V32ChallengeTests.cs` ; `sim-tests-world/V33SommetsWorldTests.cs`.

### Sommets : départ à pied depuis un parking au bout d'une route (révision)

Première version : arrêts sur des sentiers d'arête et d'éboulis, sans route (refusée). Révision : chaque départ est un parking
au bout d'une route (chemin, traversée d'alpage ou piste). Sur le terrain, la dalle (12 × 7 m) doit avoir un dénivelé sous 1,2 m,
et l'accès doit rester sous une pente de 0,35 là où le relief le permet. Recherche de tracés (A*, pente limite 0,25 à 0,40) : aucune
route ne monte au-dessus de 2 000 m dans la zone des sommets Venturi et Cumulus ; la seule piste nouvelle plausible est celle du Brise.

| Défi | Parking | Accès | Altitude | Marche Naismith | Cible | Navette depuis Saint-Aile |
|---|---|---|---|---|---|---|
| `sommet_brise` | `parking_brise` « Parking du Col de la Dent » | piste nouvelle `piste_brise` « Piste du Col de la Dent » (36 m, pente ≤ 0,31), raccord au sentier `dent_brise` | 2 160 m | **47 min** | ≤ 1 h 15 : atteinte | 42 min |
| `sommet_venturi` | `parking_venturi` « Parking du Chemin du Venturi » | fin du chemin du Venturi (`venturi`), 1 m du tracé | 1 708 m | **4 h 20** | ≤ 1 h 30 : **non atteinte** | 11 min |
| `sommet_cumulus` | `parking_cumulus` « Parking de la Traversée du Cumulus » | fin de la traversée d'alpage (`traversee_cumulus`), 7 m du tracé | 2 050 m | **4 h 23** | ≤ 2 h : **non atteinte** | 18 min |

Pourquoi les cibles ne tiennent pas (Venturi et Cumulus) : le dénivelé du sommet depuis la fin de route est de 1 100 m (Venturi)
et 1 040 m (Cumulus), soit 3,7 h et 3,5 h de montée brute (Naismith, 300 m par heure). Le Cumulus ne peut pas être à 2 h depuis un
point sous 2 450 m : le dénivelé 2 450 → 3 090 m (640 m) coûte à lui seul 2 h 08. Les deux emplacements plus hauts que la fin de route
existent mais ne sont pas plausibles : un parking à 2 420 m (Venturi, 1 h 27 de marche) est sur le sentier de la crête, sans route ; un
parking à 2 138 m (Cumulus, 4 h 02) est sur le sentier de l'arête, 190 m au-dessus de la fin de la traversée. Ils sont refusés.

Ordre de difficulté conservé (47 min < 4 h 20 < 4 h 23). Le Cumulus reste « mérité » (≥ 45 min).

Le parking est un arrêt de la navette, posé exactement sur la dalle (`Shuttle.cs`, sans recalage sur le sentier). Dans le monde :
dalle de gravier qui suit le relief (`PropKind.Parking`, `PropModels.ParkingSlab`, `VillageBuilder`), panneau de départ (poteau
`PropKind.Signpost`, « depart:parking_… »), réservation de l'aire (pas d'arbre). La piste `piste_brise` est une entrée de `region.json`
(tracé de 8 points, altitude du relief) : elle se dessine comme les autres sentiers.

### Course longue : finesse requise

- Tracé : l'arrivée passe du village de Saint-Aile à l'atterrissage de Saint-Aile (balise existante, proche) : **11,0 km** au lieu de 11,9 km.
- Finesse requise, départ réel (en l'air, 2 350 m, `CompetitionCatalog.Build`) : **7,0 → 6,4**.
- Finesse requise, `MissionFeasibility` (départ au décollage, 2 050 m) : **8,8 → 8,1**. Prado (8,9, voile intermédiaire) passe
  sans ascendance (marge 9 %) ; Randa (8,0) passe avec les thermiques du préréglage ; Cross (9,4) sans ascendance (marge 16 %).
- Pilotes scriptés (physique complète, 3 IA voile Prado, air calme) : les trois arrivent en 15 min (temps limite 50 min) ;
  Bio, Randa et Cross arrivent aussi en cross_day (13 h).
- Constat : le texte « seules les voiles expertes font 7,2 » ne correspond pas au tableau des voiles : Ecole 8,2, Randa 8,0 et
  Prado 8,9 dépassent déjà 7,0. Le problème réel est la marge sur la mesure stricte de `MissionFeasibility` (8,8 avec la voile
  intermédiaire la plus fine) ; le tracé la ramène à 8,1.
- Texte : `V33M_RACE_LONGUE_BRIEF` (« environ 11 km », arrivée à l'atterrissage de Saint-Aile).

### Tests

- `V33DefisTests.SummitsOnFootFromTheirParkingMeetTheTargets` : Brise ≤ 1 h 15, Venturi ≤ 4 h 30 (fin de route), Cumulus entre
  2 h 08 (minimum physique sous 2 450 m) et 4 h 30, Cumulus ≥ 45 min, ordre de difficulté.
- `V33SommetsTests.SummitParkingsAreBelow2450WithACarPadOnGentleGround` : altitude ≤ 2 450 m, dalle plate (< 1,2 m), au bord d'un
  tracé (< 12 m).
- `V32ChallengeTests.EachSummitCanBeWalkedUpFromItsAdvisedParking` : parking au bord d'un tracé, pas un lieu de la carte.
- `V33SommetsTests` (missions) : finesse requise sous 0,8 × Prado ; faisable sans ascendance par Prado ; trois IA Prado finissent
  (physique complète, calme, 3 IA).
- `V33SommetsWorldTests` (world) : chaque parking dans la navette, posé exactement, relié au réseau depuis Saint-Aile ; trajet du
  minibus < 1 h.

## Limites et reste à faire

- Les marches sont estimées par Naismith, comme l'affiche le jeu. Le marcheur réel utilise Tobler : sur les approches
  des sommets (pente moyenne ~35 %), le calcul à la main donne ~2,5 à 3 h au lieu de 4,4 h. Non mesuré par un marcheur scripté.
- Les ascendances viennent d'un échantillonnage (instants de 150 s, grille 25 à 50 m) : une colonne réelle peut être plus étroite.
  La faisabilité reste une estimation, comme pour les autres tests de missions.
- Pas de pilote scripté pour les survols, les sommets en vol, Elias et Adan : preuve par mesure d'ascendance et par calcul.
- Stages SIV 2 à 7 et soaring 1 à 3 : pas de pilote scripté (les tests existants ne couvrent que le secours et la crête).
- Texte espagnol de ce document et journal ES à compléter (CLAUDE.md, méthode C.1 : documentation FR + ES).
- Le build Unity n'a pas été relancé : la modification de `HikeFlyGame.cs` (deux constantes) reste à compiler en batch.
- Non modifié, mais à traiter par le level design : cloche de Marcel (7,4 h), chaîne Nieves → Odile (2,5 h).

## Lot V33-REFUGE : refuge du Cumulus et deux télésièges (décision client)

Décision du client : « télésiège et refuge, avec petit déjeuner et nuit à payer en pièces ». Le Venturi et le Cumulus restaient à 4 h 20 et 4 h 23 de marche depuis leurs parkings : aucune route ne monte plus haut (section V33-SOMMETS).

### Télésièges : deux lignes, pas une

Venturi et Cumulus sont à 16 km l'un de l'autre : un seul télésiège ne peut pas servir les deux. Le lot en fait donc deux, sur la même mécanique que le téléphérique (`CableCar`, paramétré par `LiftSpec`) :

| Télésiège | Gare aval | Gare amont | Marche amont → sommet | Cible |
|---|---|---|---|---|
| Venturi (4 places) | (9 380, 5 130), 1 705 m, à 40 m du parking du Venturi | (11 000, 6 330), **2 476 m**, sur la crête | **74 min** | ≤ 1 h 30 : atteinte |
| Cumulus (2 places) | (3 370, −3 880), 2 058 m, à 55 m du parking du Cumulus | (2 250, −5 440), **2 660 m** | **105 min** | ≤ 2 h, ≥ 45 min : atteintes |

- **Altitude de la gare amont du Cumulus** : le cahier parlait d'environ 2 400 m. À 2 400 m, la marche jusqu'au sommet (Naismith, ×1,3, relief fin) est de 2 h 17 : la cible ≤ 2 h n'est pas tenue. Il faut être à 2 550 m au moins ; 2 660 m donne 1 h 45 avec une marge. Le Venturi reste à 2 476 m (proche des 2 400 m du cahier, 74 min).
- **Longueur et durée** : Venturi ≈ 2,2 km, Cumulus ≈ 2,0 km ; à 2,3 m/s la montée dure environ 15 à 16 min (temps de jeu, passable par Entrée comme le téléphérique).
- **Prix** : 3 pièces par passage (`ChairliftCatalog.Fare`), comme la navette (2) plus une demi-marge pour une montée longue. Pris au passage, avant la montée (`CableCar.Charge`).
- **Horaires** : 8 h à 17 h 30 (`LiftSpec.IsOpen`). Hors horaires ou sans pièces, l'invite le dit (`LiftRefusal`) ; le téléphérique reste au forfait et toujours ouvert.
- **Réutilisation** : même boucle, mêmes phases (attente, approche, embarquement, trajet, arrivée) et mêmes pylônes et câbles que le téléphérique. `LiftNetwork` pilote les trois lignes comme une seule : une ligne active à la fois, les autres tournent. Modèles : sièges (banc, dossier, barre de sécurité) dans `HikeFlyCableCabins` ; gares via `CableCarModel.Station(chair)` ; pylônes et câbles déjà génériques.
- **Terrain** : les gares sont posées sur des replats (pente < 0,3 mesurée à 20 m) ; un corridor de 6 m sans arbre suit la ligne (`WorldLayout.ReserveChairLine`).

### Refuge du Cumulus

- **Lieu** : `refuge_cumulus` (region.json, type `refuge`, secret : découvert en s'en approchant, puis dans « Aller à… » et sur la carte). Altitude 2 689 m, à 117 m de la gare amont du Cumulus et à 116 m du câble (deuxième passe : le premier emplacement, à 2 378 m, était à 209 min du sommet). Le bâtiment est 8 m en arrière du lieu : la terrasse reste face au sentier et l'accès ne passe pas dans le bâtiment (un premier essai posé sur le lieu bloquait l'accès, voir Corrections).
- **Bâtiment** : `Game/World/Buildings/RefugeModel.cs` (pierre, étage en bois, toit d'ardoise, terrasse, drapeau rouge). Dégagement d'arbres sur 26 m.
- **Gardien** : PNJ `gardien`, « Aurèle » (`HikeFlyGame.NpcNames`), 10 m à l'est du lieu, hors du bâtiment. Dialogue existant (`HikeFlyDialog`), options selon l'heure (`Npcs.Options(npc, inv, hour)`).
- **Nuit** (6 pièces, de 17 h à 21 h) : énergie à 100 %, heure à 7 h (le matin suivant, `WorldClock.Record` et `Weather.SetClockHour`), sauvegarde. Le refuge devient le dernier lieu sûr enregistré près du refuge (`ResumePoint`), donc le point de départ du matin.
- **Petit déjeuner** (3 pièces, de 7 h à 11 h, une fois par matin, drapeau `refuge_breakfast_day`) : énergie +35 % (plafond 100 %).
- **Refus** : pièces insuffisantes (« Il vous faut %s pièces »), hors horaires, petit déjeuner déjà pris. Aucune pièce n'est prise et rien ne change.
- **Règle de calcul** : `Sim/World/Refuge.cs` (`RefugeRules.Night`, `RefugeRules.Breakfast`, `RefugeRules.GuardianOptions`). Le jeu applique l'énergie, l'horloge et la sauvegarde (`HikeFlyGame.ApplyRefuge`).

### Durées (Naismith ×1,3, `WalkPace.EstimateS`, relief fin)

| Départ | Sommet | Durée |
|---|---|---|
| Gare amont du Venturi (2 476 m) | Mont Venturi | 74 min |
| Gare amont du Cumulus (2 660 m) | Pic du Cumulus | 105 min |
| Refuge (2 690 m) | Pic du Cumulus | 98 min |
| Refuge (2 690 m) | Mont Venturi | 800 min (hors de portée à pied, sans intérêt : le refuge sert au Cumulus) |

Les parkings des défis restent les départs « à pied depuis la route » : leurs durées (4 h 20, 4 h 23, Brise 47 min) ne changent pas. Les conseils de départ des deux sommets (`V33R_SUMMIT_VENTURI_BRIEF`, `V33R_SUMMIT_CUMULUS_BRIEF`) citent maintenant le télésiège et le refuge.

### Textes

`V33R_*` (fr, en, es) et `POI_NAME_refuge_cumulus`, en fin de `strings.csv`. Les prix (6, 3, 3 pièces) sont écrits dans les textes : à mettre à jour si les prix changent (`RefugeRules`, `ChairliftCatalog.Fare`).

### Tests

- `sim-tests-world/V33RefugeTests.cs` (18) : réglages des télésièges (2,3 m/s, 3 pièces, 2 à 4 places, horaires) ; gares près des parkings, pente, altitude d'amont ; longueur et durée de montée ; une montée complète jusqu'à la gare amont ; refus fermé et sans pièces ; téléphérique toujours au forfait ; durées Venturi (74 min) et Cumulus (105 min) depuis les gares amont, durée depuis le refuge ; refuge secret et praticable ; nuit (6 pièces, énergie 1, 7 h, refus sans pièces ou trop tôt) ; petit déjeuner (une fois par matin, plafond, horaires, refus) ; options du gardien selon l'heure ; bâtiment et gares dans la mise en place ; textes `V33R_*` présents dans les trois langues.
- Adaptés : `sim-tests/LayoutTests.cs` (abris : sans le gardien, qui est dans le refuge ; pylônes et câbles : téléphérique et télésièges), `sim-tests/WorldTests.cs` et `CableStationTests.cs` (`CableCar.Speed` devient `CableCar.CableSpeed`).
- Suites : `sim-tests-world` 279 réussis sur 279 ; `sim-tests-missions` 229 réussis sur 229.

### Corrections faites en route

1. **Lieu sur l'accès du sentier** : le refuge posé sur son lieu coupait le connecteur du sentier (`LayoutTests.TrailsAndStopsAreClear`). Le bâtiment est reculé de 8 m (`WorldLayout.RefugeSetbackM`).
2. **Gare basse du Venturi sur le sentier d'arrivée** : posée au parking, elle coupait le dernier tronçon du chemin du Venturi (`EveryTrailIsWalkedEndToEnd`, `WalkerReachesEveryHamletFromTheVillage`). Elle est à 40 m du parking, hors du sentier (9 380, 5 130).
3. **Gare basse du Cumulus** : la première position (3 300, −3 920) avait une pente de 0,58 ; déplacée à (3 370, −3 880), pente < 0,2.
4. **Lieu secret du refuge annoncé comme décollage** (« Décollage secret découvert ») : texte propre `V33R_SECRET_REFUGE`. Enseigne du refuge retournée (lisible depuis la terrasse).

### Captures

`unity/ChMickair/Captures/v33_refuge/` (`Editor/Captures/V33RefugeCaptures.cs`) : gares aval (près, loin), montée assise (première personne et vue extérieure de la ligne), gares amont, refuge extérieur, dialogue du gardien le soir et le matin, matin après la nuit. Relu : dialogue et prix lisibles, refuge et ligne visibles. Enseigne de la gare aval du Venturi vue sombre sur une capture : non confirmée.

### Limites et reste à faire

- Naismith (×1,3) : la marche réelle (Tobler) n'est pas mesurée par un marcheur scripté. Les 105 min du Cumulus ont une marge d'environ 15 min sur la cible.
- Les télésièges arrêtent toute la boucle à chaque passager, comme le téléphérique (pas de défilement continu) : réaliste pour un passage à la fois, pas pour une file.
- Les prix sont en dur dans les textes du gardien et des gares.
- Le petit déjeuner ne donne que de l'énergie ; pas de bonus de récupération pendant la matinée.
- Documentation espagnole de ce lot : ADR-038 traduit ; la présente section d'audit reste en français (comme les lots précédents).

### Deuxième passe (retours du coordinateur)

1. **Refuge flottant** : le pied du bâtiment est au point le plus bas de son emprise (`WorldLayout.BuildRefuge`) ; le soubassement de pierre descend jusqu'au sol côté aval (test `TheRefugeStoneBaseTouchesTheGroundUnderItsWholeFootprint`). Côté amont, le relief dépasse le pied d'environ 7 m sur cette pente : le refuge est adossé à la colline, son étage amont est enterré en partie. Un replat artificiel (aplanissement du relief à la cuisson) n'a pas été fait.
2. **Refuge utile au sommet** : déplacé à (2 350 ; −5 500), 2 689 m, à 117 m de la gare amont du Cumulus et à 116 m du câble. Refuge → Pic du Cumulus : 98 min (≈ 1 h 40 ; test 90 à 120 min). Le site le plus proche d'un replat sur l'itinéraire est à 200 m de la trace : le raccord du sentier (`LayoutTests.TrailsAndStopsAreClear`) passe.
3. **Refuge soigné** : fenêtres à encadrement de bois, volets verts, vitres, bardage en trois rangs de planches, cheminée de pierre avec chapeau, terrasse à tables et bancs, enseigne en planche de bois avec lettrage crème (`ShopSign.Lettering`), drapeau.
4. **Télésiège, siège** : assise et dossier, montants, traverse, garde-corps rabattable (barre devant les genoux), pince de suspente ; 2 places (1,5 m) ou 4 places (2,7 m). Plus de cabine fermée (`HikeFlyCableCabins.ChairSeat`, `ChairFrame`).
5. **Pilote assis** : sur un siège, le pilote reste visible (`HikeFlyGame.HidesHiker`) ; ses pieds pendent de 0,55 m sous l'assise (`CableCar.SeatedFeetDropM`, test `ThePilotSitsOnAChairlistSeatWithHangingFeet`). Approximation : la figure reste debout dans son rig (`PilotRig.cs` n'a pas été modifié, interdit).
6. **Pylône de télésiège** : tube conique, massif de béton, traverse et balanciers à poulies (`Game/World/Buildings/ChairliftModel.cs`) ; le téléphérique garde ses pylônes en treillis (`WorldLayout.Pylon.Chair`).
7. **Textes** : « Télésiège Télésiège du Venturi » devient « Télésiège du Venturi · reste … » (`V33R_TRIP_HUD_CHAIR`).
8. **Panneau de gauche** : pendant la remontée, « en véhicule » pour la distance, le dénivelé, le temps et le sentier, et la vitesse de la ligne (8,3 km/h), comme en navette (`ValleyBootstrap.InLift`, `PlayHud.Marche`).
9. **Captures** : `unity/ChMickair/Captures/v33_refuge/` : `v33_refuge_aval.png` (refuge vu de l'aval), `v33_refuge_siege_pilote.png`, `v33_refuge_pylone.png`, `v33_refuge_siege_exterieur.png`, et les autres vues.
