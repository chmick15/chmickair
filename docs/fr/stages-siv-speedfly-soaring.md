# Stages : SIV, speedfly et soaring de pente

> **Objectif.** Trois stages en niveaux, hors du cursus de l'école : le **SIV** au-dessus du lac (avec secours), le **speedfly** au Couloir du Speedfly, et le **soaring de pente** à la Crête du Lac, au bord du lac. Chaque niveau est un exercice avec un objectif écrit, une météo fixée, une réussite vérifiée, et quelques pièces à la première réussite. Le niveau suivant s'ouvre quand le précédent est réussi. Les brevets et la progression de l'école ne changent pas.

> **Comment lire ce document.** Chaque notion est découpée en trois blocs :
> - 🧠 **Explication** : le « pourquoi » et le « comment », avec les concepts et le code.
> - 🛠️ **Pratique** : ce que tu fais dans le jeu ou dans l'éditeur, et ce que tu dois voir.
> - ✏️ **Exercice** : une modification concrète, avec un résultat vérifiable.

**Prérequis :** avoir lu [jalon-06-missions-ecole.md](jalon-06-missions-ecole.md) (la tâche de vol, `LessonTask`, les étapes).

**Carte des fichiers (ajouts de la v30-D) :**

```
Chmickair/
├── sim-tests-missions/StageTests.cs            NOUVEAU : structure, progression, faisabilité, scénario du secours, textes
└── unity/ChMickair/Assets/
    ├── Scripts/Sim/Missions/Stages.cs          NOUVEAU : niveaux, lieux, repères, étapes, progression, conseil d'équipement
    ├── Scripts/Game/Missions/MissionController.cs   StartExercise, SettleExercise (résultat, pièces, secours prêté)
    ├── Scripts/Game/Missions/MissionsMenu.cs   quatrième sous-onglet « Stages », fiche, « Équiper la recommandation »
    ├── Scripts/Game/Missions/MissionHud.cs     titre du résultat d'un niveau de stage
    ├── Scripts/Game/Play/PlayHud.cs            câblage du lancement d'un niveau
    └── StreamingAssets/i18n/strings.csv        clés ST_* (FR, EN, ES)
```

Le fichier `Lessons.cs` n'est pas modifié : les étapes des stages reprennent les types `LessonStep`, `LessonTask` et `LessonAim`, et recopient leurs petits helpers (`TurnStep`, `GainStep`, `PathStep`, `GateStep`, `LandingStep`, `CollapseStep`, `RecoverStep`).

---

## a. Un stage, des niveaux

### 🧠 Explication

Un **niveau** (`StageExercise`) est une tâche de vol comme une leçon : un lieu, une météo, un départ au sol ou en vol, des étapes (`LessonStep`) jouées par `LessonTask`. Un niveau ne se relit pas dans le cursus : il a son propre rang (`Level`, de 1 à 7, 4 ou 5), ses pièces, et ses règles (incidents activés pour les fermetures, secours prêté).

Le catalogue (`StageCatalog.All()`) contient les seize niveaux, stage par stage, dans l'ordre :

| Stage | Lieu | Départ | Météo | Niveaux |
|---|---|---|---|---|
| SIV au-dessus du lac | rive du lac (cap sur l'eau) | en vol, 150 m | `blue_morning` | 7 |
| Speedfly | Couloir du Speedfly (`deco_couloir_speedfly`) | au sol | `blue_morning` | 4 |
| Soaring de pente | Crête du Lac (`deco_crete_lac`) | au sol | `soaring` (niveau 5 : `post_frontal`) | 5 |

La progression est dans `StageProgress` : elle range les niveaux réussis (`passed`) et les niveaux déjà payés (`paid`) sous la clé `stages` des « flags » de l'inventaire. Un niveau est ouvert s'il est le premier de son stage, s'il est réussi, ou si le précédent est réussi. Les pièces ne se paient qu'une fois par niveau.

```csharp
// unity/ChMickair/Assets/Scripts/Sim/Missions/Stages.cs
public bool Unlocked(StageExercise e)
{
    if (e == null) return false;
    if (Passed(e.Id) || e.Level <= 1) return true;
    var prev = StageCatalog.Previous(e);
    return prev == null || Passed(prev.Id);
}
```

Le menu « Défis » a un quatrième sous-onglet, **Stages** (`MissionsMenu`). Un groupe par stage, puis les niveaux : vert pour réussi, doré pour à faire, gris pour verrouillé. Le bouton **Commencer** ne marche qu'à pied, comme pour un défi. Le lancement passe par `ExerciseRequested` (PlayHud), donc un niveau démarre sur place, sans passer par le moniteur.

### 🛠️ Pratique

1. Ouvre le menu (Échap), puis **Défis**, puis **Stages**. Tu vois trois groupes et seize niveaux ; seul le premier niveau de chaque stage est ouvert.
2. Clique sur « 1. Oreilles » : la fiche donne le lieu, la météo, le nombre de niveaux réussis et les pièces.
3. Réussis le niveau, puis reviens : le suivant est ouvert, et le message annonce « Niveau suivant ouvert ».

Vérification automatique : `tools/unity_batch.sh --nographics -executeMethod ChMickair.EditorTools.ProjectSetup.Run` (0 « error CS »), et `dotnet test sim-tests-missions/SimTestsMissions.csproj --filter "FullyQualifiedName~StageTests"` (11 tests).

### ✏️ Exercice

Fais débloquer le premier niveau du speedfly **après** la réussite du premier niveau du SIV. Modifie `StageProgress.Unlocked` pour ce cas (un stage qui en exige un autre), puis écris le test qui le vérifie dans `StageTests.cs`. Dis ce que devient la règle « un niveau par stage ».

---

## b. SIV au-dessus du lac, avec secours

### 🧠 Explication

Le SIV s'entraîne au-dessus de l'eau du lac, avec un **secours prêté par le moniteur** pour toute la durée du stage (`NeedsRescue`). La voile du pilote n'est pas changée : à l'arrêt, le secours d'origine, ou son absence, revient (`MissionController.Stop`).

Le départ est une **rive** : un point fixe à 455,5 m d'altitude, à 50 m de l'eau, le cap tourné vers le lac (cap 0). On ne pose pas le pilote sur l'eau : le marcheur est téléporté sur la terre, puis la voile démarre à 150 m au-dessus de ce point (`StartFlightForBench`). Le relief réel le confirme (`SivStartsFromTheLakeShoreFacingTheWater`).

| Niveau | Étapes (réussite) | Pièces |
|---|---|---|
| 1. Oreilles | oreilles tenues 3 s (chute > 2 m/s), relâchées 1 s, vol droit 4 s | 2 |
| 2. Fermeture asymétrique | vol stable 5 s, fermeture à gauche provoquée, réouverture, contre-assiette (frein droit 2 s), récupération 5 s | 3 |
| 3. Décrochage frontal simulé | vol stable 5 s, fermeture frontale provoquée, récupération 5 s | 3 |
| 4. Wing-over | deux wing-overs de 180°, gauche puis droite, sans descendre sous 40 m | 3 |
| 5. Spirale engagée | spirale de 360° au frein (30 % au moins), sortie propre 4 s au-dessus de 40 m | 4 |
| 6. Tangage et roulis | accélérateur 2 s, relâché 2 s, sellette à gauche 2 s, à droite 2 s | 4 |
| 7. Lancement du secours | secours ouvert à au moins 30 m du sol (`{k:r}` maintenu 1 s) | 5 |

Les fermetures reprennent `ProvokeCollapse` et `ProvokeFrontalCollapse`, qui n'agissent que si les incidents sont activés (`NeedsIncidents`, niveaux 2 et 3). Le secours est lu par `RescueChute.Open` : un secours ouvert ne compte pas comme une fin de vol (`TaskRules.Ended` ne le voit pas).

```csharp
// Stages.cs : niveau 7 — réussi dès que le secours est ouvert
steps.Add(new LessonStep { TextKey = "ST_SIV7_DEPLOY", Done = (pg, dt) => pg.Rescue.Open || pg.Rescue.Used });
```

### 🛠️ Pratique

1. Va à la rive du lac (la carte : Atterrissage du Lac, puis la rive à l'ouest). Lance le niveau 1 depuis le menu : tu es déposé en l'air à 150 m, face au lac.
2. Au niveau 2, la fermeture est provoquée à l'entrée de l'étape ; laisse la voile se rouvrir, puis tire le frein du côté ouvert.
3. Au niveau 7, maintiens `{k:r}` une seconde : le secours s'ouvre, le niveau est réussi.

Test scripté : `SivReserveLevelIsPassedWhenTheReserveIsOpen` (secours déployé à 150 m, niveau réussi).

### ✏️ Exercice

Ajoute une étape « contre-assiette à droite » au niveau 2, symétrique de celle de gauche (une seconde fermeture, côté droit). Vérifie que `Build` ne donne pas la même étape deux fois et que le niveau 2 reste réussissable en `SivLevelsWithCollapsesRunWithTheIncidentsOn`.

---

## c. Speedfly au Couloir du Speedfly

### 🧠 Explication

Le **Couloir du Speedfly** (`deco_couloir_speedfly`) est une vraie pente raide, au-dessus du hameau de la Brise (lot V33-SPEEDFLY-2). Le décollage est à 2 012 m, sur un épaulement à 27° ; la ligne de pente part vers le nord (cap 6°). Sur 1 075 m à vol d'oiseau, elle perd 551 m : **27,1° de moyenne**. Par tronçons de 50 m, la pente va de 14° à 51° (une courte barre vers 250 m) ; 16 tronçons sur 18 sont à 20° ou plus. Le posé est dans le **replat du bas**, à 1 461 m (pente locale 5 à 7°). Toute la pente est en prairie : aucun arbre dans une bande de ±60 m, aucun bâtiment, et le téléphérique est à plus de 10 km.

**Pourquoi ce déménagement.** L'ancien couloir (`deco_speedfly`, au-dessus des Prés) n'avait que 12° de pente moyenne (212 m sur 1 000 m) : ce n'est pas du speedfly. On a cherché dans le relief existant (sans le modifier) une ligne de 25 à 40° sur 600 à 1 200 m, avec un posé plat et un accès à pied. Trois candidats :

| Candidat | Pente moyenne | Tronçons de 50 m | Dénivelé | Posé | Arbres à couper | Accès |
|---|---|---|---|---|---|---|
| **Brise** (retenu) | 27,1° sur 1 075 m | 14 à 51° | 551 m | replat 5-7° | aucun | sentier de 2,7 km depuis le décollage de la Brise (arrêt de navette du hameau) |
| Venturi (8 650, 5 760) | 27,5° sur 1 080 m | 14 à 39° | 562 m | replat dans la forêt | ~2 500 (forêt dense) | 600 m hors sentier, puis sentier du Venturi |
| Cross (−4 200, −5 950) | 29,0° sur 1 150 m | 13 à 37° | 637 m | 13-14° (pas plat) | ~1 600 | 750 m hors sentier, aucun hameau |

L'ancien lieu reste un décollage, renommé **Balcon des Prés** : Chus y attend toujours, avec son défi de précision vers les Prés, et la course des Prés y part. Il n'a plus de bande sans arbre ni de balises.

**Accès.** Le sentier `acces_couloir_speedfly` (2,7 km, D+ 521 m) part du décollage de la Brise, longe le couloir à plus de 75 m de la ligne et monte en lacets jusqu'au décollage. Il reste marchable partout (pente du terrain sous 45°).

**Recommandation d'équipement, avant le stage.** Le menu affiche une ligne « Équipement conseillé » sur chaque niveau speedfly : une petite voile rapide (**Cometa 1**, à défaut la **Mini**), une **sellette légère** et un **casque intégral**. Pour chaque article, le texte dit « en ta possession » ou « à acquérir ». Si tu possèdes un article conseillé non porté, le bouton **Équiper la recommandation** apparaît (à pied seulement ; la voile ne change que rangée, comme dans la boutique). Sans le matériel, le bouton n'apparaît pas et la fiche le dit.

| Niveau | Étapes (réussite) | Pièces |
|---|---|---|
| 1. Vol rasant suivi | décollage, puis 200 m à vol d'oiseau entre 3 et 30 m du sol | 2 |
| 2. Slalom entre balises | trois balises (cylindres de 55 m), à 260, 520 et 780 m sur la ligne de pente, décalées de 90 m alternativement | 3 |
| 3. Carving près du relief | deux virages de 180° au frein (30 % au moins), sans descendre sous 6 m (échec « trop bas » en dessous) | 3 |
| 4. Posé rapide | accélérateur enfoncé 2 s à 12 m du sol au moins, puis posé à 30 m du point visé, 1 075 m en aval | 4 |

**Faisabilité.** La difficulté n'est plus d'arriver mais de **descendre assez**. La pente a une finesse de 1,9 (1 075 m pour 551 m). La Cometa 1 est, depuis le lot V33-SPEEDWING, une vraie voile de speedfly (banc en air calme, 85 kg : finesse 4,4 au trim, 54 km/h ; 73 km/h accélérée, finesse 2,9 ; **2,0 oreilles + accélérateur**, 6,6 m/s de chute). Elle plane encore plus que la pente : les oreilles avec l'accélérateur, et des virages en S, la font descendre au rythme du relief. Les oreilles seules ne la mettent plus en parachutale (finesse 2,4). Attention : plus de 30 % de frein d'un côté, ou 0,8 de sellette, la font partir en spirale ; oreilles + sellette forte aussi.

**Pilote scripté (tests `ScriptedSpeedflyPilotFliesTheWholeCorridorAndLandsOnTheSpot` et `…FromOtherStarts`).** Départ en vol 54 m après le décollage, 20 m au-dessus du sol. Technique : bras hauts à la sortie du décollage ; puis hauteur visée 18 m : accélérateur, oreilles + accélérateur, virages en S doux à la sellette quand il est trop haut ; ailes à plat sous 12 m. En finale (150 derniers mètres) : face au point, écart latéral corrigé, sellette pilotée par l'inclinaison (sans balancer). Le pilote compare le posé prévu en vol lisse (6 m parcourus par mètre de hauteur sur le replat, plus 30 m d'arrondi) à la distance au point. Trop long : oreilles + accélérateur au-dessus de 8 m, accélérateur dosé puis un peu de frein plus bas. Arrondi à 3 m (plus haut si la chute est forte), piloté au vario. Résultat : jamais sous **16 m** du sol dans la partie raide (moyenne **41 m**), posé debout à **9 m du point** (niveau 4 réussi). Sur quatre autres départs (décalés, plus hauts, autres météos), il se pose à 19-28 m du point. Le slalom (niveau 2) passe aussi.

**Limite connue.** La marge est faible : un départ se pose à 28 m pour 30 m demandés. Les virages en S en finale (prise de terrain en S) ont été essayés : avec les oreilles, ils font partir la voile en spirale près du sol ; sans les oreilles, ils ne perdent pas assez. Le pilote les fait donc dans le couloir, pas en finale. Dans la barre à 45-50°, le pilote passe encore à 60-80 m du sol (la pente y est deux fois plus raide que la finesse oreilles + accélérateur).

### 🛠️ Pratique

1. Ouvre la fiche « 1. Vol rasant suivi » : la ligne « Équipement conseillé » dit ce que tu possèdes. Si tu as la Cometa, le bouton « Équiper la recommandation » apparaît à pied.
2. Décolle, reste entre 3 et 30 m du sol pendant 200 m : le compteur de la consigne avance.
3. Au niveau 4, l'accélérateur doit être enfoncé en vol, à 12 m du sol au moins, avant le posé. Le repère guide vers le point visé, à 1 075 m. Trop haut au-dessus du replat ? Oreilles + accélérateur en ligne droite, et relâche-les avant 8 m pour laisser la voile se stabiliser avant l'arrondi.

Test : `SpeedflySlalomGatesAlternateAcrossTheFallLine` (balises dans l'ordre, alternées) et la faisabilité du posé ci-dessus.

### ✏️ Exercice

Lance le test `TheCorridorIsARealSpeedflySlope` et lis la pente de chaque tronçon dans la sortie. Puis, dans le pilote scripté (`DescentPilot`), passe `TargetAglM` de 18 à 30 m : la hauteur moyenne dans le couloir change-t-elle ? Et le point de posé ? Explique pourquoi avec la finesse 2,1 des oreilles + accélérateur.

---

## d. Soaring de pente à la Crête du Lac

### 🧠 Explication

La **Crête du Lac** (`deco_crete_lac`, 704,6 m, pente de 17,9° vers le nord-nord-ouest) domine le lac : l'eau commence à 1,2 km au pied de la pente. Ce n'est pas une côte marine (il n'y en a pas dans la vallée) : c'est le **bord du lac**. Le préréglage `soaring` (vent de nord) donne une ascendance de pente quasi permanente (`LiftShare` à 1,00 dans un rayon de 1,5 km). Le niveau 5 passe au préréglage `post_frontal` (vent de nord-ouest fort, 28 km/h).

La **bande** du niveau 1 est définie par rapport à la ligne de crête : devant la crête (0 à 250 m), à 400 m au plus de part et d'autre, entre 10 et 200 m du sol. La réussite exige 60 s **d'affilée** : `Hold` repart de zéro si la condition cesse.

| Niveau | Étapes (réussite) | Pièces |
|---|---|---|
| 1. Tenir la bande | 60 s d'affilée dans la bande, entre 10 et 200 m | 3 |
| 2. Huit face à la pente | quatre demi-tours de 180° alternés, sans descendre sous 15 m | 3 |
| 3. Gain de hauteur | 20 m gagnés dans l'ascendance (vario positif) | 4 |
| 4. Posé sur la crête | voile posée et debout à 40 m du décollage au plus | 5 |
| 5. Vent fort avec accélérateur | accélérateur 3 s à 15 m du sol au moins, puis 30 s sur place à moins de 150 m | 4 |

**Posé sur la crête (niveau 4) : non vérifié.** Le posé se fait au point de décollage, en remontant la pente depuis la bande ; le relief et l'ascendance le rendent plausible, mais aucun pilote scripté ne l'a joué. Il est livré tel quel, à valider en jeu avant de le tenir pour acquis.

### 🛠️ Pratique

1. Lance le niveau 1 : le guidage et le panneau d'étapes indiquent la consigne. Reste devant la crête 60 s sans sortir de la bande (un retour hors bande remet le compteur à zéro).
2. Au niveau 3, le gain se compte dans l'ascendance seulement : une montée perdue ne compte pas, et la barre d'étapes avance à la fin de l'étape.
3. Au niveau 5, la voile est soumise au vent fort : garde l'accélérateur 3 s, puis tiens-toi sur place.

Test : `SoaringCrestHasRidgeLiftOnMostOfTheTimeWithTheSoaringPreset` (portance de crête au-dessus de 1/3 des instants).

### ✏️ Exercice

Élargis la bande du niveau 1 à 600 m de part et d'autre (`BandWidthM`). Refais tourner le test de portance et explique pourquoi il ne change pas : que mesure `LiftShare`, et que ne mesure-t-il pas (la position du pilote) ?

---

## e. Ce qui est vérifié, ce qui reste

### 🧠 Explication

Trois niveaux de preuve, par exercice :
- **Structure** (tous les niveaux) : rangs, préréglages connus, pièces entre 2 et 5, étapes construites, textes fr, en et es présents.
- **Faisabilité sur le relief réel** : finesse du posé speedfly, portance de la crête, départ de la rive face à l'eau.
- **Scénario scripté** : seul le niveau 7 du SIV (le secours) est joué de bout en bout par un pilote scripté.

Les autres étapes (oreilles, fermetures, virages, gain, vent) utilisent les mêmes types d'étapes que les leçons déjà jouées par un pilote scripté (`LessonScenarioTests`), mais ne sont pas rejouées ici sur le relief réel. Le posé de la crête (soaring, niveau 4) n'est pas vérifié.

### 🛠️ Pratique

Lance `tools/unity_batch.sh` puis la suite `StageTests` pour voir les seize niveaux construits, et les trois mesures de faisabilité imprimées par les tests.

### ✏️ Exercice

Écris un scénario scripté pour le niveau 4 du soaring (posé sur la crête) : un pilote qui remonte la bande, puis se pose au point de décollage. Si la finesse ou la portance ne suffisent pas, change le niveau (rayon, préréglage) et écris ce que tu as changé.

---

## Changements, pour le CHANGELOG (à relire)

- **Stages** : trois stages en niveaux (SIV au-dessus du lac avec secours, speedfly au Couloir du Speedfly, soaring à la Crête du Lac), seize niveaux, pièces à la première réussite, niveau suivant débloqué. Onglet « Stages » dans Défis. Tests `StageTests`.
- **Speedfly** : recommandation d'équipement (Cometa 1 ou Mini, sellette légère, casque intégral), bouton « Équiper la recommandation » si le matériel est possédé.
