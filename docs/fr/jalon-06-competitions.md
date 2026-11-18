# Jalon 6 (suite) — Compétitions contre IA

> **Objectif du jalon.** Le joueur peut maintenant courir contre cinq pilotes virtuels. Deux formats d'origine : la **course** (passer des balises dans l'ordre, premier arrivé gagne) et la **précision** (poser au centre d'une cible, le plus près gagne). Le jalon 16 en ajoute cinq (section f) : course longue, vitesse, distance libre, précision en série, durée au soaring, avec un bâtiment et une organisatrice pour s'inscrire. Les IA volent avec **la physique complète** du joueur tant qu'elles sont à moins de 500 m de lui (même voile, mêmes commandes), et avec une **polaire simplifiée** (voile cinématique) au-delà (section b). Leur contrôleur n'a que les commandes d'un pilote (freins, sellette, accélérateur). Le niveau (débutant, confirmé, expert) règle leurs réglages, jamais la physique.

> **Comment lire ce cours.** Chaque notion est découpée en trois blocs :
> - 🧠 **Explication** : le « pourquoi » et le « comment », avec les concepts et le code.
> - 🛠️ **Pratique** : ce que tu tapes dans le Terminal ou dans l'éditeur, et ce que tu dois voir.
> - ✏️ **Exercice** : une modification concrète, avec un résultat vérifiable.

**Prérequis :** [jalon-06-missions-ecole.md](jalon-06-missions-ecole.md) (le cadre `IFlightTask`, les balises, la licence « Cross »).

**Carte du dépôt (ajouts) :**

```
Chmickair/
├── sim-tests-missions/CompetitionTests.cs    tests : pilote IA, LOD, course, précision, progression
│   PolarTests.cs                             calibrage de la polaire contre la physique complète
└── unity/ChMickair/Assets/
    ├── Scripts/Sim/Competition/              LOGIQUE PURE (pas de UnityEngine)
    │   ├── AiPilot.cs                        pilote virtuel : transit, enroulement, approche, niveaux
    │   ├── PolarFlight.cs                    modèle simplifié (polaire) des IA lointaines
    │   ├── Competitor.cs                     IA = pilote + voile, LOD physique complète / polaire
    │   ├── CompetitionCatalog.cs             sept compétitions, plateau, parcours, pièces par rang
    │   ├── CompetitionRun.cs                 manche : départ, balises, posés, classement
    │   └── CompetitionProgress.cs            meilleur rang (les pièces ne paient que l'amélioration)
    ├── Scripts/Game/Competition/             AFFICHAGE ET JEU (UnityEngine)
    │   ├── CompetitionController.cs          départ, arrêt, pas de simulation, résultat
    │   ├── CompetitorViews.cs                voiles des IA (complètes ou repère)
    │   └── CompetitionHud.cs                 classement en direct, résultat
    └── Editor/Captures/CompetitionCaptures.cs  banc de captures
```

---

## a. Le pilote virtuel : les commandes d'un pilote

### 🧠 Explication

Le pilote virtuel (`AiPilot.Decide`) reçoit ce qu'un pilote voit : sa position, son cap, son vario, sa hauteur, le point visé. Il répond par trois commandes : **virage** (frein d'un seul côté, pour l'enroulement), **sellette** (virage doux, sans frein), **freins aux deux mains** et **accélérateur**. Ce sont les entrées du clavier : rien de plus.

Trois comportements :

- **Transit** : cap sur la balise suivante. Il s'enroule dès que le vario lissé dépasse un seuil d'entrée, et quitte la thermique sous un seuil plus bas (hystérésis). L'accélérateur n'est utilisé qu'en ligne droite, quand il reste de la hauteur à perdre.
- **Approche de posé** : il vise le point, descend par **demi-freins proportionnels** à la hauteur en trop, et arrondit à 3 m du sol avec la loi de freins déjà éprouvée par les tests du posé.
- **Niveaux** : seuils de vario, frein d'enroulement, erreur de visée, marge de finesse (`AiLevels.Of`).

| Niveau | Entrée en thermique | Sortie | Frein d'enroulement | Erreur de visée | Accélérateur max |
|---|---|---|---|---|---|
| Débutant | 0,9 m/s | 0,3 m/s | 0,40 | 25 m | 0 |
| Confirmé | 0,6 m/s | 0 m/s | 0,50 | 10 m | 0,5 |
| Expert | 0,35 m/s | −0,2 m/s | 0,55 | 3 m | 0,8 |

**Enroulement en thermique.** L'IA s'enroule quand le vario lissé dépasse son seuil ; elle **sonde** l'ascendance à 25 m à droite et à gauche (champ de vent réel de la météo) et serre ou ouvre son virage pour rester dans le noyau. Elle quitte la thermique quand elle faiblit, ou au **plafond** visé (300 m au-dessus du départ en course). Mesuré : en thermique réelle (préréglage cross, 13 h), un expert gagne environ 90 m en 4 min.

**Spirale d'approche.** Trop haut pour la finesse maximale, l'IA spirale sur place à 0,3 de frein, sens verrouillé, jusqu'à ce que la finesse redevienne atteignable : la spirale à 0,5 part en piqué au bout d'une minute sur cette voile. Le **sens de virage est verrouillé** à l'entrée d'une thermique ou d'une spirale : le changer en cours de virage fait piquer la voile.

### 🛠️ Pratique

Dans `unity/ChMickair/Assets/Scripts/Sim/Competition/AiPilot.cs`, cherche `Transit` puis `Landing`. Compare les deux méthodes : la première ne met jamais de freins, la seconde n'utilise que le freinage symétrique. Lance les tests du pilote :

```bash
cd sim-tests-missions
/usr/local/share/dotnet/dotnet test --filter "FullyQualifiedName~CompetitionTests.AiTurns|FullyQualifiedName~CompetitionTests.AiCircles|FullyQualifiedName~ApproachBrakes"
```

### ✏️ Exercice

Donne au niveau « Confirmé » un seuil d'entrée de 0,3 m/s dans `AiLevels.Of`. Relance `AiCirclesWhileTheVarioClimbsAndLeavesWhenItWeakens` : le test doit encore passer. Explique pourquoi un seuil trop bas fait s'enrouler des IA dans du vent faible, et ce que ça coûte en temps de course.

---

## b. Lorsque la physique est trop chère : la polaire

### 🧠 Explication

Une voile complète coûte environ **100 µs par pas de simulation** (mesuré en Release, sur ce poste). Pour 5 IA à 120 Hz, c'est déjà plus d'une milliseconde par image sur un poste de bureau, et davantage dans un navigateur. Le choix retenu, comme le demande le cahier :

- **Moins de 500 m du joueur** : physique complète (`Paraglider`, les mêmes voiles, les mêmes incidents désactivés).
- **Au-delà** : **polaire simplifiée** (`PolarFlight`) : vitesse air (trim 38 km/h, accélérateur 50 km/h, freins 27 km/h), sinus parabolique autour du trim, cap à 48°/s × frein de virage et 7°/s × sellette, air réel (vent et thermiques du préréglage). Les obstacles (arbres) ne sont pas simulés pour une IA lointaine.

Le passage d'un modèle à l'autre garde la position, le cap et la vitesse air (`Competitor.EnterFull` / `LeaveFull`). Le calibrage a été mesuré contre la physique complète (air calme, même commande) :

| Mesure | Physique complète | Polaire |
|---|---|---|
| Sinus au trim | 1,21 m/s | 1,20 m/s |
| Sinus à l'accélérateur 0,8 | 1,87 m/s (13,3 m/s) | 1,84 m/s (13,2 m/s) |
| Virage au frein 0,5 | 25,1 °/s | 24,0 °/s |

`PolarTests` vérifie ces écarts à chaque lancement des tests.

### 🛠️ Pratique

```bash
cd sim-tests-missions
/usr/local/share/dotnet/dotnet test --filter "FullyQualifiedName~PolarTests" --logger "console;verbosity=normal"
```

Tu dois voir les trois lignes `TRIM`, `ACCÉLÉRATEUR`, `VIRAGE` avec les valeurs ci-dessus (à quelques pour cent près).

### ✏️ Exercice

Passe le rayon de bascule `Competitor.FullRadiusM` à 1 000 m. Mesure le temps de la suite de tests de la course (`dotnet test`, Release) avant et après. Explique pourquoi le gain de temps ne vient que des IA lointaines, et quel rayon tu choisirais pour une course de 30 concurrents.

---

## c. La course et la précision : deux manches, un même moteur

### 🧠 Explication

`CompetitionRun` gère une manche. Chaque concurrent (le joueur compris) a un avancement dans les balises (`GateCourse`, celui des missions) ou une distance au posé.

- **Départ commun en l'air** : 5 s de compte à rebours pendant lesquels les IA restent figées ; le joueur est placé à la même position. Les balises ne comptent qu'après le départ.
- **Course** : le premier qui franchit le dernier cylindre gagne. Un concurrent qui se pose avant l'arrivée est hors course. Le classement en direct trie d'abord les arrivées (par temps), puis les autres (par balises franchies, puis par distance à la balise suivante).
- **Précision** : chacun pose, le classement se fait à la distance du centre. Une chute est hors course.

Les deux formats sont définis sur les POI de la région (`CompetitionCatalog`), pas en coordonnées :

| Compétition | Départ | Parcours | Licence | Météo |
|---|---|---|---|---|
| Course des Alpages | Décollage des Alpages, +600 m | Balise du Soaring, puis Saint-Aile (5,7 km) | Cross | Bleu du matin |
| Précision à Saint-Aile | Crête du Soaring, +120 m | Posé de Saint-Aile | Décollage | Calme |

Pourquoi ces parcours ? La première version (Pic du Cumulus, 11 km) n'était pas faisable sans ascendance de crête : les IA s'écrasaient sur le relief. La course des Alpages descend dans la vallée : 1 200 m de hauteur pour 5,7 km, sans compter sur les thermiques.

**Résultats mesurés** (sur la vraie région, 5 IA) :

- Course, physique complète : débutants 379 à 441 s, confirmés 354 à 387 s, experts 322 à 377 s (4 arrivées sur 5 : un expert abandonne après une balise). Le niveau se voit au temps.
- Précision, polaire, air calme (3 graines) : expert posé à 4 à 6 m du centre, débutant à 4 à 7 m. La finesse de l'approche est résolue sur la polaire du modèle ; le vent est compensé pendant la chute. Voir la limite plus bas pour la physique.

### 🛠️ Pratique

```bash
cd sim-tests-missions
/usr/local/share/dotnet/dotnet test --filter "FullyQualifiedName~CompetitionTests.CountdownFreezes|FullyQualifiedName~CompetitionTests.RaceAi|FullyQualifiedName~CompetitionTests.CompetitionOnTheRealRegion|FullyQualifiedName~CompetitionTests.ExpertsInFullPhysics" --logger "console;verbosity=normal"
```

Chaque course écrit son classement : temps, balises. Les IA experts arrivent en premier, le joueur ne figure pas dans ce test.

### ✏️ Exercice

Dans `CompetitionCatalog.All`, change la course pour passer par `"atterro_soaring"` seul (une balise) au lieu de deux. Relance `CompetitionOnTheRealRegion…` : le test doit encore réussir, avec un temps plus court. Explique pourquoi une course à une balise est plus facile à terminer pour une IA.

---

## d. Progression : pièces et meilleur rang

### 🧠 Explication

Les pièces suivent le rang (`CompetitionCatalog.PrizeTable` : 30, 20, 12, 8, 5, 3 pour les six premiers). Pour éviter de gagner en répétant une manche déjà classée au même rang, `CompetitionProgress.Record` ne paie que la **différence** avec le meilleur rang précédent. Un premier rang après un troisième paie 30 − 12 = 18 pièces ; refaire le troisième ne paie rien.

Les résultats sont rangés dans `Inventory.Flags` (clé `competitions`), donc dans `progress.json`, comme les missions.

### 🛠️ Pratique

```bash
cd sim-tests-missions
/usr/local/share/dotnet/dotnet test --filter "FullyQualifiedName~PrizesPayOnlyAnImprovement"
```

### ✏️ Exercice

Fais payer chaque rang à chaque fois (sans la différence). Relance le test `PrizesPayOnlyAnImprovementOfRank` : il doit échouer, et tu dois expliquer pourquoi la règle de l'amélioration protège l'économie du jeu.

---

## e. Le jeu : départ, classement, résultat

### 🧠 Explication

`CompetitionController` lance la manche depuis l'onglet « Défis › Missions » (section Compétitions, avec un sélecteur de niveau d'IA). Le départ suit la séquence des missions : à pied au décollage, météo imposée, puis le parapente est posé **en vol** au point de départ (`ValleyBootstrap.StartFlightAt`), cap vers la première balise. Une manche se termine quand tous ont fini ; ranger la voile ou se téléporter l'abandonne sans pièces. Le résultat s'affiche huit secondes, et le menu « Au sol » attend cet affichage : un seul panneau à la fois.

Les IA près du joueur ont leur **voile complète** (`ParagliderView`, dessin de leur coloris) ; les autres sont un **repère** (une plaque de la couleur de la voile, orientée selon le cap). Le classement en direct (`CompetitionHud`) affiche le rang, le nom, l'état et la valeur ; le résultat donne le rang du joueur et les pièces versées.

### 🛠️ Pratique

Lance le jeu, ouvre le menu (Tab), onglet **Missions**, descends dans la section **Compétitions**. Choisis le niveau des IA avec le bouton du bas de la fiche (il tourne : débutant, confirmé, expert). Commence la compétition à pied.

Pour un contrôle sans jeu, le banc de captures produit six images (`docs/captures/missions/v15_compet_*.png`) :

```bash
tools/unity_batch.sh -executeMethod ChMickair.EditorTools.CompetitionCaptures.Run -captureDir "$PWD/unity/ChMickair/Captures/competitions"
```

### ✏️ Exercice

Dans `CompetitorViews.Update`, passe le seuil de voile complète de `Competitor.FullRadiusM` à 150 m (au lieu de 500). Lance le banc : les voiles des IA disparaissent en cours de course, remplacées par les repères. Explique ce qu'un joueur perçoit de cette différence, et pourquoi la distance à laquelle l'œil ne distingue plus une voile est un critère de conception.

---

## f. Jalon 16 : bâtiment, sept compétitions, précision en série, guidage, fin d'épreuve

### 🧠 Explication

**Le bâtiment et l'organisatrice.** L'abri de l'organisatrice Hélène (`Npcs.Organiser`) est le bâtiment des compétitions : `WorldLayout.HallScale` (×1,5) à Saint-Aile, à 60 m du village, sur un replat contrôlé (dénivelé < 1,5 m sous l'emprise, hors sentiers, sans chevauchement). Son enseigne est en trois langues (`VillageBuilder.HutSign`). Il apparaît sur la carte et le GPS (repère de la maison, libellé « Compétitions · Vol libre ») et dans « Partir de… » (groupe Compétitions, `MainMenu.HallRows`).

**L'inscription.** Dans la conversation avec Hélène : la liste des épreuves (`CompetitionInfo.List`), le palmarès (`CompetitionInfo.Palmares`), et une inscription par épreuve (`comp_reg:<id>`). Une inscription exige la licence de l'épreuve, n'existe qu'une fois à la fois, et est consommée au départ (`CompetitionProgress.Consume`). Sans inscription, l'onglet Défis › Missions le signale.

**Les sept compétitions** (`CompetitionCatalog.All`), deux formats d'origine (course, précision) et cinq ajoutés au jalon 16 :

| Compétition | Genre | Parcours | Licence | Pièces | Règle de classement |
|---|---|---|---|---|---|
| Course des Alpages | Course | Alpages → balise du Soaring → Saint-Aile | Cross | ×1 | premier arrivé |
| Précision à Saint-Aile | Précision | Crête du Soaring → posé de Saint-Aile | Décollage | ×1 | distance du centre au posé |
| Course longue du Cumulus | Course | Cumulus → Pic du Cumulus → atterrissage du Soaring → Saint-Aile (~11 km) | Siv | ×2 | premier arrivé |
| Vitesse de la Brise | Course | Brise → Port-Thermique → posé du Lac (~6 km, −1 000 m) | Cross | ×1 | temps (le plus rapide) |
| Distance libre | Distance | décollage du Cumulus, le plus loin à vol d'oiseau | Cross | ×2 | plus grande distance, fixée au posé |
| Précision en série | Précision (3 manches) | Crête du Soaring → posé de Saint-Aile, trois fois | Cross | ×2 | total des trois posés (une manche sans posé : 100 m) |
| Durée au soaring | Durée | Crête du Soaring, parakites Nanard imposés | Décollage | ×1 | temps en l'air, fixé au posé |

**Précision renforcée.** La cible (`MissionScene`) a des cercles concentriques de 2,5 m en 2,5 m jusqu'à 10 m (blanc et rouge) et une pastille de 10 cm au centre. Le classement se lit en centimètres sous le mètre et en mètres au-delà (`CompetitionHud.Score`). Le tableau des scores est le classement en direct : chaque posé y entre avec sa distance.

**Fin d'épreuve.** Quand le joueur se pose, son score est fixé (`CompetitionController.NotePlayerEnded`) : distance du centre, distance au décollage, temps en l'air. Les IA finissent. Le classement final est alors définitif : rang, score, pièces, record.

**Avance rapide.** `CompetitionRun.Skip` avance par pas fixes (même pas, même temps que le temps réel) : le résultat ne dépend ni du découpage en images ni de la vitesse d'affichage (test `FastForwardGivesTheSameResultAsRealTimeSteps`). F mène les IA à la fin de la manche ; G (précision) les mène à l'approche finale, quand toutes sont à moins de 400 m du posé. L'avance rapide n'est possible que lorsque le joueur ne vole plus.

**Guidage.** En haut de l'écran (`GateGuide`) : une flèche relative au cap, le numéro de la balise, la distance et le dénivelé ; en dessous, l'altitude à laquelle il faut arriver au point avec la finesse actuelle, et si c'est atteignable. Une balise validée fait un bip et un bandeau. Le GPS vise la même balise (`CompetitionController.SetWaypoint`). Les balises prennent trois couleurs : validée, prochaine (cyan), arrivée (or).

**Limite mesurée : la physique complète des IA de précision.** Le posé en physique complète n'est pas fiable avec le plateau : à 250 m de la cible, les voiles du plateau (piej_cross, nanard, chmick…) se posent en chute verticale (`EVENT_FALL_VERTICAL`) : sur cinq, aucun posé ; avec une seule voile (niko_bio), quatre posés sur cinq à 11–18 m. Aucune loi d'arrondi essayée (départ de l'arrondi à 2, 3, 4 et 6 m, freins plafonnés à 0,3–0,6) ne les fait toutes se poser. Les IA de précision restent donc en polaire, et sont montrées par leur repère. Voir les limites.

### 🛠️ Pratique

Tests des formats, du classement, de la fin au posé et de l'avance rapide :

```bash
cd sim-tests-missions
/usr/local/share/dotnet/dotnet test --filter "FullyQualifiedName~CompetitionFormatsTests"
```

Tests du bâtiment, de son placement et des inscriptions :

```bash
cd sim-tests-world
/usr/local/share/dotnet/dotnet test --filter "FullyQualifiedName~CompetitionHallTests"
```

Cuisson de la scène (le bâtiment n'est construit que par `VillageBuilder.Build`, jamais par `ValleyBuilder` seul) :

```bash
tools/unity_batch.sh -executeMethod ChMickair.EditorTools.VillageBuilder.Build
```

Captures (avec GPU, sans `--nographics`) : bâtiment et organisatrice, menu, départ, guidage en vol, tableau des scores, approche, fin d'épreuve :

```bash
tools/unity_batch.sh -executeMethod ChMickair.EditorTools.CompetitionCaptures.Run -captureDir "$PWD/unity/ChMickair/Captures/competitions"
```

### ✏️ Exercice

Dans `CompetitionController.ApproachM`, passe la distance d'approche de 400 m à 1 000 m. Relance une précision (par exemple « Précision en série »), avec la touche G au posé du joueur. Explique pourquoi l'avance rapide s'arrête plus tôt, et ce que le joueur voit de moins sur les IA à leur arrivée.

---

## Mise à jour v18 : essais, niveaux, dispersion

### 🧠 Explication
- **Inscription = 3 essais.** Un départ en consomme un ; une manche abandonnée avant le posé le rend (`CompetitionProgress.Refund`). Une manche jouée jusqu'au posé reste consommée. Une organisatrice rencontrée à son abri (drapeau `_met`) permet de **renouveler** depuis l'onglet Défis › Missions, bouton « S'inscrire (3 essais) ». Une inscription de la v17 (valeur booléenne) vaut un essai.
- **Une graine par essai** : `CompetitionCatalog.AttemptSeed(id, niveau, numéro)` fixe la météo (`SetWeatherOverride(…, seed)`) et les IA (`Roster`). Même numéro, même essai (tests reproductibles) ; numéro suivant, autre météo et autres IA.
- **Niveau et pièces** : débutant ×1, confirmé ×1,5, expert ×2 (`LevelPrizeFor`, arrondi à moitié vers le haut : 5 × 1,5 = 8). **Records séparés par niveau** : le débutant garde la clé d'origine (une sauvegarde v17 y retrouve ses records), confirmé et expert ont `id@1` et `id@2`. Le palmarès de l'organisatrice affiche les trois niveaux.
- **Dispersion des posés** (`AiPilot`) : deux corrections. (1) L'erreur de visée s'effaçait à partir de 65 m du sol jusqu'à 5 m : elle tient maintenant jusqu'à 8 m, et ne s'efface qu'entre 8 et 3 m (l'arrondi reste identique). (2) La zone morte du cap d'approche était de 4° fixes, soit environ 7 m de dérive à 100 m ; elle est maintenant une tolérance latérale de 1,5 m (bornée entre 0,5° et 4°). La fiche affiche la dispersion par niveau : ±25 m, ±10 m, ±3 m.

### 🛠️ Pratique
Mesures (`sim-tests-missions/CompetitionAttemptsTests.PrecisionLandingSpreadFollowsTheAiLevel`, précision « soaring », météo calme, quatre manches de cinq IA, 20 posés par niveau) :

| Niveau | Avant v18 (moyenne / max) | v18 (moyenne / max) |
|---|---|---|
| Débutant (±25 m) | 11,6 m / 26,6 m | 12,0 m / 24,0 m |
| Confirmé (±10 m) | 6,0 m / 13,8 m | 5,2 m / 11,7 m |
| Expert (±3 m) | 6,0 m / 9,8 m | 4,4 m / 7,7 m |

Le plancher d'environ 4 m des experts ne vient plus de la visée : il reste dans le reste de l'approche (virage final, arrondi). Le ±3 m affiché est donc l'erreur de visée maximale, pas la dispersion mesurée ; à reprendre si l'on veut annoncer la dispersion mesurée.

Captures : `docs/captures/missions/v18_competition_expert.png`, `v18_competition_debutant.png`, `v18_competition_renouvellement.png` (commande `MissionCaptures.RunV18`).

Tests : `CompetitionAttemptsTests` (graines, pièces par niveau, records séparés, migration v17, compteur d'essais, dispersion), `CompetitionTests` et `CompetitionFormatsTests` (inscription à trois essais).

### ✏️ Exercice
Un expert améliore son 3e rang (24 pièces : 12 × 2) en 1er (60 pièces : 30 × 2) : il reçoit 36 pièces de plus.


Limites v18 : les records v17 comptent pour le niveau débutant ; un vol de compétition posé compte aussi comme vol (voir le jalon missions) ; la dispersion mesurée des experts reste autour de 4 m.

## Limites connues

- **Précision : les IA restent en polaire.** En physique complète près de la cible (à 250 m), le posé échoue avec la plupart des voiles du plateau (chute verticale, « EVENT_FALL_VERTICAL ») : l'approche descend plus vite que la polaire ne le prévoit. Aucune loi d'arrondi essayée ne règle les cinq voiles à la fois (section f). Conséquence : les IA en polaire (précision et course lointaine) sont montrées par une voile et un pilote cinématiques (`KinematicWing` : inclinaison tan φ = V·ω/g, arrondi visuel, pilote qui se redresse, voile qui retombe), calés sur leur trajectoire ; leur posé reste calculé en polaire.
- **Recherche d'ascendance locale seulement.** L'IA sonde l'air à 25 m de part et d'autre pour recentrer son enroulement, mais ne cherche pas une thermique hors de sa portée : ni crête, ni soleil, ni carte des thermiques. Une IA qui manque les thermiques finit au sol.
- **Pas de départ au décollage.** Le départ est en l'air, au-dessus du décollage (600 m pour la course, 120 m pour la précision), pour éviter les départs à pied de cinq concurrents.
- **Obstacles et polaire.** Les arbres ignorent les IA lointaines.
- **Pas d'incidents pour les IA.** Fermetures et vrilles ne les touchent pas ; seul le joueur garde ses réglages.
