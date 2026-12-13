# Jalon 8 (version v32) — Finitions : défis, interface, compétitions, paysage, personnage, physique

> **Objectif du jalon.** La version v32 finit ce qui était ouvert après la v31. Trois défis sommet et quatre défis photo donnent un but à la randonnée et au vol libre, avec un repère au sol pour retrouver chaque décollage. L'interface passe au style sombre du kit sur le compas, l'écran titre et la carte ; le bulletin météo annonce désormais les rafales. Les compétitions gagnent en fluidité et leurs fins de manche sont corrigées. La forêt lointaine ne fait plus apparaître de blocs pâles. Le personnage Nell Varga et la voile Rufus sont retravaillés. Côté physique, le virage à 50 % de frein et le posé sur la crête sont corrigés ; la spirale reste le point ouvert.

> **Comment lire ce cours.** Chaque notion est découpée en trois blocs :
> - 🧠 **Explication** : ce qui change pour le joueur ou le pilote, et pourquoi.
> - 🛠️ **Pratique** : où le voir en jeu, les touches, et les commandes à lancer.
> - ✏️ **Exercice** : une petite chose à faire en jeu ou dans le code, avec un résultat vérifiable.
>
> Les chiffres viennent de `docs/CHANGELOG.md` (entrées v32), du guide d'interface (`docs/fr/ui-guide.md`, section « Lot V32-UI ») et de `docs/recherche/physique-reference.md` (§ 6.2, § 15.22 et § 15.24). Quand un point n'est pas tranché, c'est dit dans la partie *Limites connues*.

**Prérequis :** avoir suivi [jalon-07-v15-atterrissage-soaring.md](jalon-07-v15-atterrissage-soaring.md). Les tests se lancent avec `dotnet` depuis la racine du dépôt.

**Carte du dépôt (fichiers touchés par la v32) :**

```
Chmickair/
├── docs/
│   ├── CHANGELOG.md                              entrées v32
│   ├── fr/ui-guide.md, es/guia-ui.md             section « Lot V32-UI »
│   └── recherche/physique-reference.md           § 6.2, § 15.22, § 15.24
├── sim-tests/
│   ├── FlightTests.cs                            virage à 50 %, spirale (ignorée)
│   └── V32BulletinGustTests.cs                   rafales du bulletin
├── sim-tests-missions/
│   ├── V32ChallengeTests.cs                      défis sommet et photo
│   ├── StageTests.cs, HoverPilot.cs              posé sur la crête (sor_4)
│   └── (filtre Competition)                       fins de manche et classements
└── unity/ChMickair/Assets/
    ├── Scripts/Sim/Missions/Challenges.cs        logique pure des défis
    ├── Scripts/Sim/Weather/WeatherBulletin.cs    rafales
    ├── Scripts/Game/HikeFly/HikeChallenges.cs, TakeoffMarkers.cs   défis et repère
    ├── Scripts/Game/Missions/ChallengeRows.cs    onglet Défis › Missions
    ├── Scripts/Game/UI/FlightGauges.cs           compas de vol
    ├── Scripts/Game/Competition/                 CompetitionController, CompetitionHud
    ├── Scripts/Game/Paraglider/                  PilotRig (visage, cheveux), WingMeshBuilder (Rufus)
    ├── Scripts/Game/Shop/, Scripts/Game/UI/      couleur de la boutique, cartes et écrans
    └── Editor/Vegetation/VegetationPrefabs.cs    silhouettes des arbres lointains
```

---

## a. Défis sommet, défis photo et repère de décollage

### 🧠 Explication

**Trois sommets**, du plus bas au plus haut :

| Sommet | Altitude | Pièces | Rayon de validation |
|---|---|---|---|
| Dent de la Brise | 2 360 m | 10 | 60 m |
| Mont Venturi | 2 805 m | 18 | 45 m |
| Pic du Cumulus | 3 090 m | 30 | 35 m |

Un sommet se valide à pied, ou en vol à basse altitude : il faut rester dans le rayon autour du point le plus haut, et ne pas dépasser la tranche de hauteur au-dessus du sommet. Cette tranche se resserre pour les sommets les plus hauts. Il n'y a pas de chronomètre. La fiche indique un **départ conseillé** (le décollage le plus proche en marche) et une durée de marche : environ 6,6 h pour la Dent de la Brise, 4,4 h pour les deux autres, accélérable dans le jeu. Une réussite rapporte ses pièces une seule fois.

**Quatre défis photo** : le village de Saint-Aile, le lac (« Atterrissage du Lac »), la gare basse du téléphérique, et le Pic du Cumulus. La **touche O** ouvre l'appareil photo, à pied comme en vol. Le cadrage est validé par deux critères : la distance au lieu visé, et l'écart entre le cadre et le regard du joueur. Chaque défi photo rapporte de 6 à 12 pièces, une seule fois. Il n'y a pas de test d'occultation par le relief : un objet caché derrière une crête peut donc compter. C'est une limite connue (voir la fin du jalon).

**Repère du décollage à pied** : un anneau orange est posé au sol, au point même de chaque décollage visible. Il épouse le relief. Les décollages secrets n'en ont pas. La manche à air existante reste en place.

Les défis sont regroupés dans l'onglet **Défis › Missions**, dans une section « Sommets et photos » qui montre pour chacun s'il est fait ou à faire, la récompense et un conseil. La progression est un simple drapeau dans la sauvegarde existante : aucune migration n'est nécessaire.

### 🛠️ Pratique

```bash
cd ~/Documents/Chmickair
dotnet test sim-tests-missions/SimTestsMissions.csproj --filter "FullyQualifiedName~V32ChallengeTests"
```

Les neuf tests de `V32ChallengeTests` doivent passer : bilan `Réussi!` et `échec : 0`.

Dans le jeu : ouvre **Défis › Missions** et cherche la section « Sommets et photos ». Pour une photo, appuie sur **O** (à pied ou en vol) quand le lieu demandé est dans le cadre. Le repère est l'anneau orange au sol, au décollage visible le plus proche.

### ✏️ Exercice

Ouvre la section « Sommets et photos » et lis le conseil de départ de la Dent de la Brise. Rends-toi au décollage visible indiqué, repère l'anneau orange et vérifie qu'il est posé exactement sur le point de décollage. Recommence avec un décollage secret : constate l'absence d'anneau.

---

## b. Interface : compas, écran titre, carte, rafales, touche O

### 🧠 Explication

**Compas de vol.** Le compas est désormais un panneau sombre du kit commun. Le cap s'affiche en or dans une bande titrée, dont le libellé ne flotte plus. L'anneau et les graduations sont sobres, et le **N** est en or, pour retrouver le nord d'un coup d'œil.

**Dialogues de l'écran titre** (quitter, recommencer, réglages, crédits). Ils sont dans un cadre à titre doré, relu à chaque changement de langue. Les boutons ont un rôle : « Quitter » et « Oui, archiver » sont en style *danger*. Le dialogue « Ton pilote » garde son panneau.

**Carte.** Pour ne pas surcharger la carte, les noms apparaissent selon le zoom :
- à ×1, seuls les décollages, les villages, les atterrissages (nom court) et la gare portent un nom ; les personnages sont visibles par une pastille ;
- à ×2, les maisons et les hameaux apparaissent ;
- à ×3, les arrêts de navette et les sommets apparaissent.

Un même nom n'est écrit qu'une fois : le téléphérique ne répète pas son nom.

**Rafales.** Chaque ligne de l'onglet **Météo** affiche désormais le vent moyen et les rafales, par exemple « Vent 15 km/h, rafales 25 km/h ». Les cartes de vent du bulletin, en vol, ont une ligne « rafales ». Les rafales sont calculées à partir du vent moyen et de la plus forte excursion de turbulence autour des décollages.

Constat à connaître : par temps calme ou standard, les rafales restent modestes. Une journée de cross ajoute environ +1 km/h, un front environ +3 km/h, un fœhn environ +15 km/h. Ce n'est pas un bug : la simulation ajoute peu de turbulence quand il fait calme.

**Touche O.** La touche O est indiquée dans l'aide à pied, dans l'aide de vol (**F1**) et dans l'onglet **Pilotage** du menu. Elle figure aussi dans les invites du bas d'écran à pied (« O : appareil photo »). Il n'existe pas encore de touche manette pour la photo (voir *Limites connues*).

**Correction technique.** Les anneaux de l'interface (freins, cadran G, contours des coloris) s'affichaient parfois en disque plein et gris après un changement de scène. Le cache des anneaux est reconstruit quand le sprite a disparu : les anneaux retrouvent leur forme.

### 🛠️ Pratique

- **Compas** : en vol, regarde le compas du HUD. Le **N** doit être en or.
- **Écran titre** : depuis le titre, ouvre « Quitter » pour voir le dialogue, puis annule. Vérifie que le titre du dialogue reste doré si tu changes la langue dans les réglages.
- **Carte** : ouvre la carte, puis zoome avec les commandes de la carte. Les noms et les icônes changent aux paliers ×1, ×2 et ×3.
- **Rafales** : ouvre le menu, onglet **Météo**. Chaque ligne donne le vent et les rafales.
- **Touche O** : ouvre l'aide de vol (**F1**) et cherche la ligne de la touche O. Elle doit aussi figurer dans l'onglet **Pilotage**.

Tests : `V32BulletinGustTests` vérifie le calcul des rafales.

```bash
cd ~/Documents/Chmickair
dotnet test sim-tests/SimTests.csproj --filter "FullyQualifiedName~V32BulletinGustTests"
```

### ✏️ Exercice

Sur la carte, à zoom ×1, compte les noms affichés. Passe à ×2, puis à ×3 : note les maisons, les hameaux, puis les arrêts de navette qui apparaissent. Dans l'onglet Météo, relève le vent et les rafales sur trois lignes différentes ; l'écart doit être plus grand quand le vent est fort.

---

## c. Compétitions : fluidité et écrans de fin

### 🧠 Explication

**Fluidité.** Pendant une course, le pilote était posé deux fois par image : une pose pour lire les mousquetons, puis la vraie pose. Les mousquetons ne dépendent que de la pose ; la pose précédente sert désormais, avec un écart de quelques millimètres. Il n'y a plus qu'une pose par image. Le temps de calcul du pilote passe de 4,0 à 2,1 ms par image.

Sur le banc, au calme, la moyenne passe de 62 à 72 IPS à 78 à 84 IPS (p95 ≈ 16 ms). Machine chargée, de 52 à 55 IPS à 59 à 67 IPS. Le 45 IPS observé chez le client ne se reproduit que sous charge. Le tissu (≈ 2,9 ms), les suspentes (≈ 1,5 ms) et le pilote (≈ 2,1 ms) restent les postes principaux. Un troisième palier de niveau de détail pour les voiles d'IA (de 80 à 300 m) a été écarté : pas de gain mesurable, et un changement visible.

**Fins de manche.**
- Un joueur hors course a désormais le rang « — » et le résultat « hors course », sans pièces. Avant, la case était vide, mais les pièces étaient celles du dernier rang.
- Après un accident, le classement de fin affiche « Accroché dans un arbre ! ».
- En français, le point était remplacé par une virgule dans « fixé, » : seul le point entre deux chiffres est désormais une virgule décimale.
- Le classement à pied est déplacé en haut à gauche : il recouvrait le message de départ et la carte.

**Texte corrigé.** Le message « Nouveau record de la compétition ! » était affiché pour un record personnel. Le français et l'espagnol disent désormais « record personnel ».

### 🛠️ Pratique

```bash
cd ~/Documents/Chmickair
dotnet test sim-tests-missions/SimTestsMissions.csproj --filter "FullyQualifiedName~Competition"
```

Le filtre `Competition` doit donner 53 tests réussis, sans échec.

Pour mesurer les performances, lance le banc de la compétition depuis le joueur construit :

```
<app>/Contents/MacOS/ChMickair -screen-width 1600 -screen-height 900 --bench-jeu=competition
```

La mesure est écrite dans le journal, avec la ligne « BancJeu competition ».

Dans le jeu : lance la course hike & fly « Montée de la crête du Soaring », puis abandonne à pied. Le message de départ doit rester lisible, et le classement à pied doit être en haut à gauche.

### ✏️ Exercice

Dans une course, arrive ou abandonne, puis lis l'écran de fin. Un joueur hors course doit afficher « — » et « hors course ». Vérifie que le message de départ n'est pas recouvert par le classement.

---

## d. Forêt lointaine

### 🧠 Explication

Au loin, la forêt montrait des **blocs pâles** qu'on prenait à tort pour des bâtiments. La cause était les arbres lointains. Au-delà de la bande moyenne, chaque arbre est un « billboard » (un plan qui porte la silhouette de l'arbre). Sa silhouette avait été calculée par une caméra au moment de la fabrication. Le rendu donnait un aplat gris (alpha 80 %), donc un rectangle pâle par arbre. Les villages et le terrain n'y étaient pour rien : les masquer ne changeait rien ; couper le streamer de forêt supprimait les blocs.

La correction calcule la silhouette sur le processeur, par projection orthographique du tronc et du feuillage LOD0, avec la teinte moyenne de l'atlas. Le cadrage, le maillage et les matériaux sont inchangés. Le coût de rendu aussi, avec moins de pixels couverts.

**Limites.** Les toits et les murs des chalets à 2 km restent des points sombres dans la forêt : c'est normal à cette distance. Les toits n'ont pas été retravaillés (ardoise, tôle, bois), et le mélange de textures lointaines des bâtiments n'a pas été réglé. Les IPS n'ont pas été mesurés pour ce lot.

### 🛠️ Pratique

Dans le jeu, monte sur un point haut à 14 h, et regarde la forêt à 500 m puis à 2 km. Les blocs pâles ne doivent plus apparaître entre les arbres. Pour une comparaison avant/après, l'éditeur Unity dispose d'un outil de captures du lot village ; il ne faut pas se fier à un souvenir de l'ancien rendu.

Pour mesurer les IPS dans le village, lance le banc du joueur :

```
<app>/Contents/MacOS/ChMickair -screen-width 1600 -screen-height 900 --bench-jeu=village
```

### ✏️ Exercice

À 14 h, depuis un point haut, regarde la forêt à 500 m, puis à 2 km. Note combien de rectangles pâles tu vois. Ensuite, regarde un chalet à 2 km : il doit ressembler à un point sombre, pas à une tache claire.

---

## e. Nell Varga et voile Rufus : hommage original

### 🧠 Explication

Le personnage spécial **Nell Varga** et la **voile Rufus** sont retravaillés. Tout le dessin est fait pour le projet : l'hommage est original.

**Visage.** La tête est une seule peau à normales lisses, obtenue par déformation d'une tête lisse : tranches de largeur, puis reliefs locaux (arcades, orbites, pommettes, nez fin à pointe relevée, menton). On n'ajoute plus de sphères. Les yeux en amande sont logés dans l'orbite, avec un trait de cils ; les lèvres sont modelées en arc de Cupidon ; le cou est plus fin. Les mêmes méthodes servent pour l'homme, avec des traits plus marqués.

**Cheveux longs** (femme et Nell). Une coque continue suit le crâne puis tombe jusqu'au milieu du dos. Elle passe par-dessus le dossier de la sellette ; sans dossier, elle reste près du dos. En vol, la chevelure se plie vers l'arrière. Nell a en plus une frange.

**Casque ouvert de Nell.** Coque épaisse et arrondie, bord net, petite visière, aérations. La jugulaire suit maintenant la mâchoire, pour tous les casques.

**Sellette de Nell.** Elle garde la couleur de l'équipement du joueur ; seule la ceinture est brune. Elle suit la taille, avec ses poches et son émetteur.

**Articulations.** Bras, cuisses et tibias ont des bouts arrondis ; les boules de genou, de coude et d'épaule ont disparu.

**Voile Rufus.** Livrée rose chair, bord d'attaque et stabilos plus soutenus, bandes noire et olive, caissons de bord de fuite beiges, coutures et renforts. Le lettrage « RUFUS » est sur l'extrados et à plat sur les deux stabilos : il ne se déforme plus. Le petit rat-taupe est redessiné (contour net, ombrage, pattes à doigts, incisives ivoire) ; une version simplifiée est sur l'intrados.

**Couleur de la boutique.** Le personnage spécial a désormais la même couleur rose que la voile en vol, dans les aperçus comme dans la boutique.

**Budget de triangles** (pose de vol) : Nell 40 310, femme 35 070, homme 32 346, sellette de course 30 490.

### 🛠️ Pratique

Ouvre la **boutique** et cherche le personnage Nell Varga et la voile Rufus. La couleur rose de l'aperçu doit correspondre à la voile en vol. Pour voir le visage de près, reste sur l'aperçu du personnage plutôt qu'en vol lointain.

Le budget de triangles est mesuré par le banc de pose `V32PilotCaptures`, dans l'éditeur Unity.

### ✏️ Exercice

Compare la couleur rose du personnage dans la boutique avec celle de la voile en vol : elles doivent être identiques. Ensuite, vérifie que la jugulaire du casque ouvert de Nell suit bien la mâchoire quand le personnage tourne la tête.

---

## f. Physique de vol : virage à 50 % et posé sur la crête

### 🧠 Explication

**Virage à 50 % de frein tenu.** La cible était 7 à 10 s, sans source : elle a été ignorée. Elle est remplacée par **10 à 13 s, avec une inclinaison de 25 à 35°** pour un frein seul (§ 6.2 de la physique : 30° correspondent à 10,5 à 12 s). Mesure : 12,2 s, 28,7°. Le test `OneSideBrake50TurnsTight` est réactivé. Le 360° appuyé à la sellette (6 à 10 s) reste ouvert.

**Posé sur la crête** (étape « sor_4 »). Le pilote scripté tenait sur place à 50–60 % de frein jusqu'au sol. Il prend désormais une vraie finale : sous 15 m, sans oreilles ni accélérateur, avec 15 % de frein au plus. Le pilote se pose debout à 7 m du décollage. Le test marqué `[Ignore]` est réactivé.

### 🛠️ Pratique

```bash
cd ~/Documents/Chmickair
dotnet test sim-tests/SimTests.csproj --filter "FullyQualifiedName~OneSideBrake50TurnsTight"
dotnet test sim-tests-missions/SimTestsMissions.csproj --filter "FullyQualifiedName~StageTests"
```

Le premier test doit passer avec une durée comprise entre 10 et 13 s. Le second vérifie le posé de l'étape de crête.

Dans le jeu : sur la Crête du Soaring, fais un virage avec un frein tenu à 50 % et note le temps d'un tour. Pour le posé, approche la crête sans oreilles et pose-toi debout.

### ✏️ Exercice

Dans `sim-tests/FlightTests.cs`, cherche `OneSideBrake50TurnsTight` et lis la fourchette attendue. Remplace-la temporairement par 7 à 10 s, relance le test et note le résultat. Remets ensuite 10 à 13 s : la valeur d'origine est celle de la référence.

---

## g. Leçon 35 : approche courte par vent fort

### 🧠 Explication

La leçon 35 (niveau avancé, « Approche courte par vent fort ») a un départ à 45 m, un vent fort de nord-ouest, et un objectif : descendre vite vers le point de posé, passer sous 20 m, puis se poser debout dans la zone de 25 m.

**Ce qui change en v32.** La leçon n'est pas modifiée, mais elle est maintenant vérifiée par vent fort : un pilote automatique, qui tient sur place face au vent, la réussit à 9 m/s (posé à 5 m de la cible) et à 6 m/s (posé à 21 m, pour une limite de 25 m).

### 🛠️ Pratique

```bash
cd ~/Documents/Chmickair
dotnet test sim-tests-missions/SimTestsMissions.csproj --filter "FullyQualifiedName~Lesson"
```

Ce filtre couvre les tests de leçons de l'école (scénarios, portée, ascendance et textes).

Dans le jeu : à l'école, ouvre la leçon 35 (le niveau avancé se débloque après les précédentes) et refais-la jusqu'au posé.

### ✏️ Exercice

Lance la leçon 35 et note la hauteur à laquelle tu passes sous 20 m. Pose-toi, puis regarde si tu es dans la zone de 25 m. Recommence une fois avec un vent un peu moins fort, si le jeu le permet, et compare la descente.

---

## h. Spirale : ce qui reste ouvert

### 🧠 Explication

La spirale n'est pas corrigée dans la v32. Le diagnostic est le suivant :

- Jusqu'à 8,5 s, la spirale est crédible : 2,9 G et 16 m/s de chute.
- Ensuite, le rayon du pilote diminue, la rotation augmente, et la voile passe de l'autre côté de l'axe de la spirale. Elle vole alors de côté (dérapage de 14 à 60°), puis se referme et décroche (à 12,4 s, 7,2 G au maximum).

**Cause.** La masse apparente est appliquée à l'accélération dans le repère monde. La voile reçoit donc 34 à 45 kg d'inertie centripète, au lieu d'environ 1 kg. Cette erreur stabilise aujourd'hui les virages. La formulation correcte (celle de Kirchhoff) a été essayée : la spirale devient stable, mais à 6,7 G, et 16 tests de vol cassent. Elle a été rejetée pour cette passe. Le détail est dans `docs/recherche/physique-reference.md`, § 15.24.

En pratique pour le joueur : une spirale tenue au-delà de 8 s n'est pas fiable dans le jeu, et la voile peut se refermer de côté.

### 🛠️ Pratique

```bash
cd ~/Documents/Chmickair
dotnet test sim-tests/SimTests.csproj
```

Le bilan compte à part les tests ignorés. La spirale y figure parmi les tests ignorés de `FlightTests.cs`, avec sa mesure en message.

Dans le jeu, fais une spirale avec frein à 50 % et sellette du côté du frein, et observe la voile après 8 s.

### ✏️ Exercice

Ouvre `docs/recherche/physique-reference.md` au § 15.24 et retrouve le chiffre de 34 à 45 kg. Explique en une phrase pourquoi une erreur peut stabiliser les virages, alors que la formulation juste donne une spirale stable mais trop chargée.

---

## Limites connues

- **Spirale** : la spirale engagée décroche encore. La refonte de la masse apparente reste à prévoir ; la formulation de Kirchhoff, essayée, a été rejetée (6,7 G, 16 tests cassés).
- **360° appuyé à la sellette** (6 à 10 s) : reste ouvert.
- **Amortissement** : les critères D1 et D4 restent ignorés (§ 15.22 de la physique).
- **Rafales** : modestes par temps standard (environ +1 km/h par journée de cross, +3 km/h par front, +15 km/h par fœhn).
- **Chalets lointains** : non retravaillés. Les toits (ardoise, tôle, bois) et le mélange de textures lointaines restent à régler.
- **Visage en gros plan** : les détails fins (iris, lèvres, sourcils) demandent une vérification de près, qui n'est pas encore faite.
- **Écran de fin après un accident** : non capturé. Le joueur reste en vol après la remise à 3 m, car elle produit une ascendance, pas un posé.
- **Touche O** : pas de touche manette pour la photo.
- **Défis photo** : le cadrage ne teste pas l'occultation par le relief.
- **Performances du village** : IPS non mesurés pour ce lot. À vérifier avec `--bench-jeu=village`.
- **Leçon 35** : validée par un pilote automatique à 6 et 9 m/s de vent (posé à 21 m et 5 m de la cible) ; à 6 m/s, la marge est faible.
