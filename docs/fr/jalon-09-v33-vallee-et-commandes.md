# Jalon 9 (version v33) — Vallée et commandes : speedfly, défis, sommets, navette, personnages, clavier, interface

> **Objectif du jalon.** La version v33 rend la vallée plus cohérente et les commandes plus complètes. Le couloir du speedfly quitte le replat pour une vraie pente raide, et la Cometa devient une voile de speed. Les défis sont vérifiés un par un : un survol se fait à 30 m au-dessus du sommet, et le hike & fly de Chusín s'arrête à une vraie balise. Les trois sommets se rejoignent par des parkings au bout de la route, des télésièges et un refuge. La navette se voit de son appel jusqu'à son arrivée, et le bus magique se conduit. Le casque intégral NPB est refait, les personnages gagnent un repère de quête, et les commandes s'étendent : F et Y séparés, regard au clavier, photo à la manette, molette pour les freins, l'accélérateur et le zoom, clavier à l'écran pour la manette. L'interface se pose sur une grille de 8 px. Des points restent ouverts, dont la spirale et la marge du niveau 4 du speedfly.

> **Comment lire ce cours.** Chaque notion est découpée en trois blocs :
> - 🧠 **Explication** : ce qui change pour le joueur ou le pilote, et pourquoi.
> - 🛠️ **Pratique** : où le voir en jeu, les touches au clavier et à la manette, et les commandes à lancer.
> - ✏️ **Exercice** : une petite chose à faire en jeu ou dans le code, avec un résultat vérifiable.
>
> Les chiffres viennent de `docs/CHANGELOG.md` (entrées v33), des audits `docs/fr/audit-defis-v33.md` et `docs/fr/audit-pnj-commandes-v33.md`, et du cours des stages (`docs/fr/stages-siv-speedfly-soaring.md`). Quand un point n'est pas tranché, c'est dit dans la partie *Limites connues*.
>
> Les touches sont données pour la disposition AZERTY, avec les libellés que le jeu affiche. Pour la manette, les noms Select, Start, LB, RB, LT, RT et RS désignent les boutons comme le jeu les affiche.

**Prérequis :** avoir suivi [jalon-08-v32-finitions.md](jalon-08-v32-finitions.md). Les tests se lancent avec `dotnet` depuis la racine du dépôt.

**Carte du dépôt (fichiers touchés par la v33) :**

```
Chmickair/
├── docs/
│   ├── CHANGELOG.md                                 entrées v33
│   ├── fr/audit-defis-v33.md                        faisabilité des défis, sommets, refuge
│   ├── fr/audit-pnj-commandes-v33.md                personnages et commandes (section 6)
│   └── fr/stages-siv-speedfly-soaring.md            couloir du speedfly, Cometa
├── sim-tests/
│   ├── V33SpeedflyCorridorTests.cs                  couloir et pilote scripté du speedfly
│   ├── V33CommandesTests.cs, V33K2KeyboardTests.cs  dosage, regard, clavier à l'écran
│   └── UiGridTests.cs                               grille de 8 px
├── sim-tests-missions/
│   ├── V33DefisTests.cs, V33SommetsTests.cs         défis, sommets, course longue
├── sim-tests-world/
│   ├── V33RefugeTests.cs                            télésièges et refuge
│   ├── V33NpcTests.cs                               personnages et fusions
│   ├── V33SommetsWorldTests.cs                      parkings dans la navette
│   ├── ShuttleBusTests.cs, MagicBusTests.cs         navette et bus magique
│   └── MagicBusFootprintTests.cs                    empreinte du bus
└── unity/ChMickair/Assets/
    ├── Scripts/Sim/                                 logique pure (défis, télésièges, saisie, grille)
    └── Scripts/Game/                                navette, casque, personnages, clavier à l'écran
```

---

## a. Couloir du speedfly et Cometa en vraie voile de speed

### 🧠 Explication

**Le problème.** Le couloir du speedfly était posé sur un replat : 12° de pente moyenne, 22,4° au décollage, et 5 à 10° au-delà de 500 m. La forêt bloquait la ligne de 75 à 500 m. Le stage ne ressemblait donc pas à une pente raide.

**La décision.** Plutôt que de modifier le terrain, le couloir est déplacé vers une pente raide qui existe déjà. Une recherche sur toute la région a retenu trois candidats :
- **Brise**, retenu : 27,1° sur 1 075 m, 551 m de dénivelé, prairie, posé à 5 à 7°, près du hameau et de l'arrêt de navette de la Brise ;
- Venturi : 27,5°, mais une forêt dense à couper (environ 2 500 arbres) ;
- Cross : 29°, mais posé à 13° et loin de tout.

**Le nouveau lieu.** Le **Couloir du Speedfly** est à 2 012 m, avec une aire d'envol à 27°. Un sentier d'accès de 2,7 km (dénivelé de 521 m) le relie au décollage de la Brise. L'ancien lieu est renommé **Balcon des Prés** : Chus, son défi de précision, la course des Prés, le gant de Gaspard et les pièces y restent. Le slalom ne change pas : balises à 260, 520 et 780 m, ±90 m. Le posé est à 1 075 m dans la prairie.

**Le couloir dégagé.** Une bande sans arbre de ±60 m court de −40 à 1 135 m. Chaque balise a une clairière, et le posé en a une de 40 m. Seule la forêt est enlevée : le relief et les bâtiments ne bougent pas.

**La Cometa 1 devient une voile de speed.** Elle est recalée pour se comporter comme une voile de speed, et non comme une voile d'école :

| Donnée | Avant | Après |
|---|---|---|
| Surface | 12,7 m² | 11,5 m² |
| Pente de portance (ClSlope) | 3,3 | 3,0 |
| Traînée de base (Cd0) | 0,020 | 0,050 |
| Calage | 0,02 rad | −0,03 rad |
| Course de l'accélérateur | 14 cm | 18 cm |
| Vitesse de trim | 49,3 km/h | 54,2 km/h |
| Vitesse accélérée | 68,3 km/h | 73,1 km/h |
| Finesse | 6,28 | 4,43 |
| Chute mini | 1,93 m/s | 2,7 m/s |

Le frein court (0,45) ne change pas. Un virage tenu à 30 % de frein dure 18,5 s, avec 3,8 m/s de chute. Les oreilles seules ne font plus de descente parachutale. Les oreilles avec l'accélérateur donnent une finesse de 2,0.

**Le pilote scripté de descente.** Avec l'ancienne Cometa, il se posait à 69 m du point, à 100 m de hauteur moyenne. Avec la Cometa recalibrée et une finale refaite (face au point, oreilles + accélérateur au-dessus de 8 m, arrondi à 3 m), il vole à **41 m** de hauteur moyenne dans la partie raide (minimum 16 m) et se pose debout à **9 m du point visé**. Le slalom passe toujours.

**Le niveau 4 est atteint, avec une marge faible.** La cible du posé est à 30 m. Depuis le départ normal, le pilote se pose à 9 m ; depuis quatre autres départs (décalés, plus hauts, autres météos), à 19, 20, 21 et 28 m. La prise de terrain en S en finale a été essayée puis écartée : avec les oreilles, elle fait partir la voile en spirale près du sol.

### 🛠️ Pratique

```bash
cd ~/Documents/Chmickair
dotnet test sim-tests/SimTests.csproj --filter "FullyQualifiedName~V33SpeedflyCorridorTests"
dotnet test sim-tests/SimTests.csproj --filter "FullyQualifiedName~WingCatalogTests"
dotnet test sim-tests/SimTests.csproj --filter "FullyQualifiedName~V25WingsTests"
```

Le premier filtre doit passer en entier : bande sans arbre, place libre jusqu'au posé, clairières, pente réelle, accès, slalom et descente.

Dans le jeu, ouvre le stage speedfly à l'école et choisis le niveau 4. Décolle du **Couloir du Speedfly** (accès par le sentier depuis le décollage de la Brise) et suis le repère vers le point visé, à 1 075 m en aval.

| Action | Clavier (AZERTY) | Manette |
|---|---|---|
| Accélérateur | Z ou flèche haut | RB |
| Freins asymétriques | Q (gauche), D (droite) | LT (gauche), RT (droite) |
| Frein symétrique | S | LT + RT |
| Oreilles (tenues) | B | LB |
| Sellette | A (gauche), E (droite) | stick gauche, gauche et droite |
| Plier la voile | Espace | X |

Au niveau 4, l'accélérateur se tient en vol, à 12 m du sol au moins, avant le posé.

### ✏️ Exercice

Lance le filtre `V33SpeedflyCorridorTests` et compte les tests réussis : tous doivent passer. Ensuite, dans le jeu, ouvre le niveau 4 du speedfly et descends jusqu'au posé. Note la distance entre ton posé et le point visé. Si tu es à moins de 30 m, tu réussis le niveau ; sinon, recommence en sortant plus tôt de tes virages, face au point.

---

## b. Faisabilité des défis : survols, Chusín, Odile, cloche, course longue

### 🧠 Explication

L'audit de faisabilité (lot V33-DEFIS) a vérifié chaque défi selon trois critères :
- **la marche** : estimation de Naismith, comme celle qui est affichée au joueur (× 1,3 pour un sentier) ;
- **le vol** : une ascendance est disponible si elle dépasse la chute de la voile d'école (1,15 m/s) dans le rayon et à l'altitude demandés, heure par heure de 10 h à 17 h ; le seuil retenu est un tiers des instants ;
- **la finesse** : la finesse requise pour un parcours, comparée à celle de chaque voile.

**Survols d'Elena et de Sylvain.** La hauteur minimale au-dessus du sommet passe de 60 m à **30 m**. Le rayon de 150 m n'était pas la contrainte : c'était la hauteur. Au Mont Venturi, en jour de cross, l'ascendance atteignait 60 m au-dessus du sommet pendant 2 % des instants seulement : Sylvain était donc infaisable un jour type. À 30 m, elle y est présente 75 % des instants à partir de midi. Le survol d'Elena, au Pic du Cumulus, passe de « serré » à « faisable ». Les vallées sans vent (valley_breeze) n'ont pas d'ascendance au sommet : ce sont des journées à éviter. Le texte de Sylvain dit désormais « pars vers midi ou après ».

**Hike & fly de Chusín.** La balise d'arrivée, à l'atterrissage du Soaring, avait 400 m de rayon : elle contenait déjà le décollage, à 315 m. Le défi se validait donc au premier pas en vol. La balise passe à 60 m. Le vol reste court (environ 255 m) ; une arrivée plus loin, à l'atterrissage de Saint-Aile, est une piste pour plus tard.

**Élias et Adan.** Élias tient dix minutes en vol : l'ascendance à 300 m du sol est présente 88 % des instants, à partir de 11 h. Adan, avec son aller-retour de 6,6 km, demande une finesse de 5,4 : la voile cross (9,4) a une marge de 42 %.

**Course longue.** L'arrivée passe du village de Saint-Aile à l'atterrissage de Saint-Aile : 11,0 km au lieu de 11,9 km. La finesse requise passe de 8,8 à 8,1 (départ au décollage) et de 7,0 à 6,4 (départ réel en l'air). Prado (8,9) passe sans ascendance, avec une marge de 9 %. Randa (8,0) passe avec les thermiques. Cross (9,4) passe sans ascendance, avec une marge de 16 %. Trois IA en Prado finissent en 15 minutes, pour une limite de 50.

**Chaîne de Nieves et Odile.** Odile est placée à l'atterrissage des Prés, à 68 m. La chaîne Nieves → Odile → Nieves dure 84 minutes, contre 2 h 30 avant.

### 🛠️ Pratique

```bash
cd ~/Documents/Chmickair
dotnet test sim-tests-missions/SimTestsMissions.csproj --filter "FullyQualifiedName~V33DefisTests"
dotnet test sim-tests-missions/SimTestsMissions.csproj --filter "FullyQualifiedName~V33SommetsTests"
```

Les tests des deux filtres doivent passer.

Dans le jeu, au clavier ou à la manette, va voir Elena (au Cumulus) et Sylvain (au Venturi) et lis leur demande : la hauteur demandée est de 30 m au-dessus du sommet. L'onglet **Défis › Missions** liste les défis en cours. Pour le hike & fly de Chusín, l'arrivée est une balise de 60 m à l'atterrissage du Soaring.

### ✏️ Exercice

Demande à Sylvain avant midi, puis après 13 h. Lis le conseil d'heure (« vers midi ou après ») et vérifie qu'il correspond à l'ascendance que tu observes au Mont Venturi. Relis ensuite sa demande : la hauteur demandée doit être de 30 m.

---

## c. Sommets : parkings, télésièges, refuge du Cumulus

### 🧠 Explication

**Trois parkings au bout de la route.** Chaque défi sommet a désormais son départ au bout d'une route, sur un terrain peu pentu (dalle de 12 × 7 m, dénivelé inférieur à 1,2 m). L'arrêt de navette est posé sur la dalle.

| Sommet | Parking | Altitude | Marche | Cible |
|---|---|---|---|---|
| Dent de la Brise | Parking du Col de la Dent, au bout d'une piste nouvelle de 36 m | 2 160 m | **47 min** | ≤ 1 h 15 : atteinte |
| Mont Venturi | Parking du Chemin du Venturi, fin du chemin | 1 708 m | 4 h 20 | ≤ 1 h 30 : non atteinte |
| Pic du Cumulus | Parking de la Traversée du Cumulus, fin de l'alpage | 2 050 m | 4 h 23 | ≤ 2 h : non atteinte |

Aucune route ne monte au-dessus de 2 000 m dans la zone des deux derniers sommets. Deux parkings plus hauts ont été refusés, car ils sont sur des sentiers de crête, sans route. Pour le Venturi et le Cumulus, la montée depuis la route est trop longue à pied : c'est pourquoi les télésièges existent.

**Deux télésièges.** Le Venturi et le Cumulus sont à 16 km l'un de l'autre, donc deux lignes :

| Télésiège | Gare aval | Gare amont | Marche de l'amont au sommet |
|---|---|---|---|
| Venturi (4 places) | 1 705 m, à 40 m du parking | 2 476 m, sur la crête | **74 min** (cible ≤ 1 h 30 : atteinte) |
| Cumulus (2 places) | 2 058 m, à 55 m du parking | 2 660 m | **105 min** (cible entre 45 min et 2 h : atteinte) |

Les deux lignes montent à 2,3 m/s, et la montée dure environ 15 à 16 minutes. Chaque passage coûte 3 pièces. Les télésièges sont ouverts de 8 h à 17 h 30. Hors horaires ou sans pièces, la gare le dit. Le téléphérique reste au forfait et toujours ouvert. Le cahier visait environ 2 400 m pour l'amont du Cumulus. À cette altitude, la marche serait de 2 h 17, au-delà de la cible : l'amont est donc monté à 2 660 m (décision ADR-038).

**Le refuge du Cumulus.** Il est à 2 689 m, à 117 m de la gare amont du Cumulus. C'est un lieu secret : on le découvre en s'en approchant, puis dans « Aller à… » et sur la carte. Il a une terrasse, un étage en bois, un toit d'ardoise, et un gardien, Aurèle.
- **Nuit** (6 pièces, de 17 h à 21 h) : l'énergie est remplie, il est 7 h le lendemain matin, et la partie est sauvegardée. Le refuge devient le point de reprise près du refuge.
- **Petit déjeuner** (3 pièces, de 7 h à 11 h, une fois par matin) : +35 % d'énergie, avec un plafond de 100 %.
- **Refus** : pièces insuffisantes, hors horaires, petit déjeuner déjà pris. Dans ces cas, aucune pièce n'est prise et rien ne change.

Du refuge au sommet du Cumulus, la marche dure 98 minutes. Les conseils des deux sommets citent maintenant le télésiège, les durées et le refuge.

### 🛠️ Pratique

```bash
cd ~/Documents/Chmickair
dotnet test sim-tests-world/WorldTests.csproj --filter "FullyQualifiedName~V33RefugeTests"
dotnet test sim-tests-world/WorldTests.csproj --filter "FullyQualifiedName~V33SommetsWorldTests"
dotnet test sim-tests-missions/SimTestsMissions.csproj --filter "FullyQualifiedName~V32ChallengeTests"
```

Dans le jeu, approche la gare aval du Venturi. L'invite de la gare indique la touche : **E** au clavier et **A** à la manette, comme aux arrêts de navette. Pendant la montée, **Entrée** au clavier ou le bouton affiché à l'écran à la manette passe le trajet. Au refuge, le dialogue du gardien propose la nuit (6 pièces, à partir de 17 h) ou le petit déjeuner (3 pièces, de 7 h à 11 h) selon l'heure, avec **E** ou **A**.

### ✏️ Exercice

Compte le prix d'une montée au Venturi ou au Cumulus : 3 pièces par passage. Puis, après 17 h 30, tente de monter : la gare doit refuser, sans prendre de pièces. Enfin, au refuge, vérifie que le petit déjeuner ne peut être pris qu'une seule fois par matin.

---

## d. Navette visible et bus magique conduisible

### 🧠 Explication

**L'appel de la navette.** Depuis Granges, la navette était à 3,2 km, et l'attente durait 6 min 26 au rythme ×1 par défaut. La caméra restait sur le joueur, qui ne voyait donc jamais le minibus. Désormais, le temps passe au moins à ×4 pendant l'attente, et pendant l'approche la caméra suit le minibus.

**Le quai.** Le minibus se gare 4,5 m avant le quai, et non dessus. Sa porte avant s'ouvre en 1,2 s, et le joueur monte 2,5 s réelles après l'ouverture, au lieu de monter tout de suite.

**Le trajet et l'arrivée.** Le trajet part du stationnement et finit au stationnement d'arrivée. Le joueur descend par la porte avant. Le trajet lui-même (caméra, minibus, HUD) reste celui de la v29. Une arrivée à Port-Thermique a été vérifiée : 282 s de trajet à ×4, minibus garé à l'arrêt, statut « tu peux monter ». Le HUD de trajet, qui débordait sur la ligne de l'énergie, affiche maintenant la vitesse et « ×4 » sur une seule ligne.

**Le bus magique : collision.** La caisse est testée en douze points : à l'avant, au milieu et à l'arrière, à gauche, au centre et à droite. Le seul point central laissait passer un obstacle droit devant. Un pas qui, en tournant, poserait la caisse sur un obstacle est annulé. Un pas minuscule au contact (moins de 2 mm) ne bloque plus le bus.

**Le bus magique : apparition et démarrage.** La place doit être libre pour toute la caisse, avec 30 cm de dégagement. Avant, le bus pouvait apparaître contre l'abri ou un arbre, et rester bloqué. Le blocage au démarrage, sur une pente, avait une cause précise : à 4,5 km du centre de la carte, les coordonnées sont stockées avec un pas d'environ 0,5 mm. Un pas de 0,15 mm était arrondi à zéro, pris pour un contact, et la vitesse était remise à zéro. Le seuil de contact est maintenant de 2 mm.

**Conduite vérifiée.** Monter, accélérer sur le sentier (31 km/h à 6 s), tourner à droite et à gauche, freiner jusqu'à l'arrêt, monter une pente (4,7 m/s), reculer, s'arrêter dans la pente, et descendre.

### 🛠️ Pratique

```bash
cd ~/Documents/Chmickair
dotnet test sim-tests-world/WorldTests.csproj --filter "FullyQualifiedName~ShuttleBusTests"
dotnet test sim-tests-world/WorldTests.csproj --filter "FullyQualifiedName~MagicBus"
```

Dans le jeu, appelle la navette depuis Granges, puis observe le minibus qui approche. Au clavier, appuie sur **E** à l'arrêt ; à la manette, sur **A**. Pendant l'approche, la caméra suit le minibus. Une fois la porte ouverte, monte après la pause de 2,5 s.

Pour le bus magique, monte et descends avec **K** au clavier, ou avec **Select + B** à la manette. Conduis avec **ZQSD** au clavier, ou avec le stick gauche à la manette. Pour un test de pente, monte une rampe puis arrête-toi dans la pente.

### ✏️ Exercice

Depuis Granges, appelle la navette et note la durée de l'attente affichée : elle doit être bien plus courte que les 6 min 26 de l'ancienne version au ×1, car le temps passe à ×4 au moins. Puis, avec le bus magique, avance vers un obstacle droit devant : le bus doit s'arrêter avant le contact, sans rester bloqué.

---

## e. Casque intégral NPB Pass Pro refait

### 🧠 Explication

**Une nouvelle géométrie.** Le casque intégral est une pièce à part, enfant de la tête, de 3 778 triangles (le budget est de 4 000 : pas besoin de niveaux de détail). Il comprend :
- une coque lisse, basse et allongée, à queue arrière ;
- une mentonnière fine, projetée, avec une arête centrale ;
- une large ouverture des yeux et une visière courte ;
- un liseré noir sur tous les bords, et un garnissage intérieur sombre ;
- des inserts d'aération : front, dessus, arrière, joues, et mentonnière à barrettes.

La coque est satinée et prend les couleurs de l'équipement du joueur. L'ancien intégral, fait d'ellipsoïdes avec une visière miroir et des boutons de pivot, est retiré. Le casque bol et le casque ouvert de Nell ne changent pas.

**Le logo NPB.** Il se lisait à l'envers sur un côté. Il est maintenant lisible des deux côtés.

**L'ajustement.** Sur les personnages Homme, Femme et Nell, le casque ne traverse ni le visage ni les cheveux. La longue chevelure sort sous le bord arrière, à pied comme en vol. Nell porte l'intégral lorsqu'il est équipé (auparavant, elle portait toujours le casque ouvert), et sa frange est plaquée sous la coque. Avec l'intégral, les lunettes de soleil se posent sur le nez.

**La forme.** Elle est inspirée, mais rien n'est repris : la section « Crédits » est mise à jour en conséquence.

### 🛠️ Pratique

Ouvre la **boutique** et choisis le casque NPB Pass Pro. Au clavier, navigue avec les flèches et **Entrée** ; à la manette, avec le stick et **A**. Pour tourner l'aperçu, utilise le pavé numérique (8, 2, 4, 6) ou Alt + flèches au clavier ; le stick droit à la manette. Un passage en vol montre le casque de loin : il doit rester net, sans traverser les cheveux.

Il n'y a pas de test automatisé dédié. La vérification s'est faite sur les captures, et sur le budget de triangles.

### ✏️ Exercice

Dans l'aperçu, fais tourner le casque et compare le logo NPB des deux côtés : il doit se lire des deux côtés. Ensuite, équipe Nell avec l'intégral, et vérifie que sa frange passe bien sous la coque.

---

## f. Personnages : repère de quête, fusions, Gaspard

### 🧠 Explication

**Le repère « quête à faire ».** Un losange doré apparaît au-dessus des personnages qui ont une mission ou un défi à prendre, ou une remise à faire. Il est visible à 150 m au plus, et masqué au-delà. Il apparaît aussi sur la carte, sous la forme d'un anneau doré autour de la pastille du personnage. La légende indique « Personnage (or : quête à faire) ». Le repère se met à jour toutes les 0,5 s.

**Les fusions.** Aucun contenu n'est supprimé, et les drapeaux de sauvegarde sont conservés.
- **Elena et Sylvain** : Sylvain est retiré de la vallée. Son survol du Venturi est chez Elena, qui a deux accueils selon les photos déjà prises.
- **Lucie et Bruno** : la location des bâtons passe chez Lucie (drapeau `poles_rent`). Bruno devient conseiller de décollage : son texte porte sur le cobra (touches P, E, A et D).
- **Ramón et Flavie** : Ramón donne les conseils du lac et des vents du col. Flavie devient secouriste du lac : la réserve est de 30 m au minimum, à remballer après un posé.

**Gaspard.** La récompense du gant jaune est une paire de gants en cuir, offerte, qui se trouve dans la boutique. Si le joueur les possède déjà, la récompense est de 10 pièces.

**Les durées.** Odile est à l'atterrissage des Prés, à 68 m. La cloche de Marcel est à 800 m de la Crête du Lac, sur le sentier du Balcon caché : 49 minutes de marche depuis l'arrêt de navette du hameau de la Crête, au lieu de 7,4 h. Le Balcon lui-même ne bouge pas.

**Les répliques.** Lucie, Marcel, Gaspard, Bruno, Elena, Flavie et Hélène ont des accueils propres. Les 26 textes nouveaux existent en français, en anglais et en espagnol.

**Limite.** Le repère doré de la carte ressemble à l'anneau des décollages. C'est à revoir en jeu.

### 🛠️ Pratique

```bash
cd ~/Documents/Chmickair
dotnet test sim-tests-world/WorldTests.csproj --filter "FullyQualifiedName~V33NpcTests"
```

Dans le jeu, approche un personnage à moins de 150 m : le losange doré apparaît. Ouvre la carte avec **M** au clavier, ou **Select** à la manette : l'anneau doré entoure la pastille du même personnage. Pour parler, approche-toi à moins de 4 m et appuie sur **E** au clavier, ou **A** à la manette.

### ✏️ Exercice

Va à Marcel et note l'endroit où le losange doré apparaît, puis recule au-delà de 150 m : il doit disparaître. Ensuite, sur la carte, compare l'anneau doré et l'anneau d'un décollage : dis en une phrase lequel est le plus lisible.

---

## g. Commandes : F et Y, regard au clavier, photo à la manette, molettes, clavier à l'écran

### 🧠 Explication

**F et Y.** F recentre la caméra partout. L'avance rapide jusqu'à la fin de la manche passe sur **Y** (à la manette, Select + Y, comme avant). G, qui rejoint l'approche, ne change pas. En compétition, la course lit les commandes par le même lecteur que le reste du jeu, et non par une touche codée en dur ; les textes d'aide sont mis à jour.

**Regard au clavier.** Le pavé numérique (8, 2, 4, 6) et Alt + flèches, pour les portables, tournent la tête. C'est actif à pied, en vol, en poursuite et en première personne. Tant qu'Alt est tenu, les flèches ne pilotent plus (marche, freins, accélérateur). L'aperçu de la boutique tourne aussi au clavier.

**Photo à la manette.** La photo se prend avec Select + Start (O au clavier). Start seul reste le menu.

**Dosage au clavier.** Trois molettes :
- **molette** en vol : plafond du frein S, par paliers de 10 %, de 20 à 100 % (60 % par défaut, comme avant) ;
- **Alt + molette** : plafond de l'accélérateur (100 % par défaut) ;
- **Ctrl + molette** : zoom de la caméra en vol. À pied et en poursuite, la molette zoome comme avant.

La rampe progressive existait déjà et reste la même. À la manette, il n'y a pas de molette : les plafonds gardent leur valeur par défaut, et les commandes des freins (LT et RT) et de l'accélérateur (RB) ne changent pas.

**Plier et ouvrir le sac.** I n'ouvre que le sac. Plier la voile se fait avec Espace au clavier (X à la manette, inchangé).

**Sensibilité du stick droit.** Un curseur, dans Réglages, est placé à côté de la sensibilité de la souris. Il s'applique au stick droit et au regard au clavier ; la souris garde son propre réglage.

**Rappels selon le périphérique.** La ligne de touches du dialogue des personnages s'adapte au périphérique utilisé. L'aperçu de la boutique affiche soit des touches, soit « stick droit ». L'aide ne donne que les touches du périphérique actif : un mot comme « pavé », « Alt », « Ctrl », « molette », « Échap » ou « manette » n'apparaît pas dans l'aide d'un autre périphérique.

**AZERTY.** Les touches affichées sont celles de la disposition réelle : Q et D pour les freins, A et E pour la sellette. Une ligne l'indique dans l'aide des commandes.

**Clavier à l'écran pour la manette.** Il s'affiche quand un champ de saisie a le focus et que la manette est le dernier périphérique utilisé. Il propose AZERTY, QWERTY ou QWERTY avec ñ selon la langue, les accents usuels, les chiffres, le tiret bas, Maj, Espace, Effacer, Annuler et Valider. La croix ou le stick choisissent une touche, **A** la tape, **B** annule, **Start** valide. Il est utilisable à la souris. Les touches du clavier réel le ferment. Pendant qu'il est ouvert, la manette ne commande plus le jeu, et Start ne ferme pas le menu. Le clavier à l'écran a un panneau opaque et un voile sombre, pour que le menu ne se lise pas à travers les touches.

**Zoom à la molette en vue orbitale.** Le zoom à pied, en vue orbitale, passe d'environ 0,01 m par cran (invisible) à environ 10 % par cran.

**Changer de périphérique.** Passer du clavier à la manette ne reconstruit plus l'interface : seuls les textes qui en dépendent sont mis à jour.

**Reporté** : les accents hors de la troisième rangée du clavier à l'écran, et le remappage des touches.

### 🛠️ Pratique

| Action | Clavier (AZERTY) | Manette |
|---|---|---|
| Recentrer la caméra | F | Select + clic stick droit (RS) |
| Avance rapide jusqu'à la fin | Y | Select + Y |
| Aller jusqu'à l'approche | G | Select + X |
| Regarder | pavé 8, 2, 4, 6, ou Alt + flèches | stick droit |
| Prendre une photo | O | Select + Start |
| Ouvrir la carte | M | Select |
| Ouvrir le sac | I | Select + ↓ |
| Plier la voile | Espace | X |
| Aide des touches | F1 | Select + ↑ |
| Plafond du frein S | molette | (pas de molette) |
| Plafond de l'accélérateur | Alt + molette | (pas de molette) |
| Zoom en vol | Ctrl + molette | (pas de molette) |

```bash
cd ~/Documents/Chmickair
dotnet test sim-tests/SimTests.csproj --filter "FullyQualifiedName~V33CommandesTests"
dotnet test sim-tests/SimTests.csproj --filter "FullyQualifiedName~V33K"
```

Les deux filtres doivent passer. Dans le jeu, ouvre un champ de saisie avec la manette : le clavier à l'écran doit s'afficher. Le clavier doit s'afficher, et Start doit le valider.

### ✏️ Exercice

En vol, fais défiler la molette et compte les paliers du plafond du frein S : de 20 à 100 %, par pas de 10 %, avec 60 % par défaut. Ensuite, dans Réglages, règle la sensibilité du stick droit, puis regarde autour de toi avec le pavé numérique et avec le stick : la vitesse doit suivre le réglage. Enfin, avec la manette, ouvre le clavier à l'écran et tape un mot : Start doit valider, B doit annuler.

---

## h. Espacement de l'interface : grille de 8 px

### 🧠 Explication

**L'échelle.** Les espacements sont désormais 8, 16 et 32 px (fins, par défaut, et entre sections). La fonction `Pad` donne la marge selon la taille du texte (8, 16 ou 32). Les anciennes valeurs intermédiaires sont supprimées et remplacées dans les kits et les écrans.

**Le canevas de référence.** Il passe de 1600 × 900 à 1600 × 896 (multiple de 8), dans les treize canevas et racines d'écran.

**La pose sur la grille.** Un bord est arrondi au pas de 8 px quand il est posé. De nouvelles fonctions déplacent, redimensionnent et calent un arbre entier sur la grille ; elles sont appelées à l'ouverture de la boutique, de la navette, de l'école, des dialogues, de la carte, des menus, du titre, du HUD, de la compétition et des missions.

**La lisibilité.** La légende passe de 14 à 18 px de référence (14,4 px réels à 1280 × 720). Les titres de carte et les sous-titres de liste sont réduits au besoin, sans passer sous un minimum lisible.

**Les contrastes.**
- Une carte de liste au repos est sombre : la légende passe de 2,2:1 à 9,1:1.
- La carte choisie est à encre sombre (4,65:1).
- Les onglets prennent la couleur d'encre quand ils sont choisis. Leur libellé peut être réduit jusqu'à 72 %.
- Les invites du véhicule (remontée et navette) sont lisibles.

**Le contrôle.** Un outil d'audit de l'éditeur Unity compte les bords hors grille et les écarts hors échelle. Une trame de 8 px peut être affichée, et des captures sont faites avec et sans la trame, en 1280 × 720 et en 1920 × 1080.

**Les mesures.** Sur 25 écrans à 1280 × 720, avec le même vérificateur : les bords hors grille passent de 6 678 à 1 582, et les écarts hors échelle de 1 167 à 298.

**Les retours du coordinateur.** Les pages des menus sont ramenées à 352 px, et leur bas à 16 px au-dessus du pied. La liste « Aller à… » commence à 96 px. Les cartes de la boutique font 248 px dans une grille de 528 px. La phrase d'accueil de la boutique est à 8 px du titre et à 16 px des onglets. La fiche des missions fait 384 px. Les colonnes auto-dimensionnées (navette, dialogue, école) se calent sur la grille.

### 🛠️ Pratique

```bash
cd ~/Documents/Chmickair
dotnet test sim-tests/SimTests.csproj --filter "FullyQualifiedName~UiGridTests"
```

Dans le jeu, ouvre la boutique, puis la navette : les cartes et les colonnes doivent s'aligner sur une trame de 8 px. Au clavier, navigue avec les flèches et **Entrée** ; à la manette, avec le stick et **A**. Les écrans se parcourent de la même façon dans les deux cas.

### ✏️ Exercice

Lance l'outil d'audit de l'espacement dans l'éditeur, à 1280 × 720, et compte les bords hors grille rapportés sur la boutique. Compare avec la mesure d'avant (6 678 bords hors grille sur 25 écrans) : l'écart doit être fort, comme les mesures ci-dessus l'indiquent.

---

## Limites connues

- **Spirale** : la spirale engagée décroche encore. La masse apparente reste à refaire ; la formulation de Kirchhoff, essayée, a été rejetée (6,7 G, 16 tests cassés). Détail dans `docs/recherche/physique-reference.md`, § 15.24.
- **Speedfly, niveau 4** : la marge est faible. Le pilote scripté se pose entre 9 et 28 m du point, pour une cible de 30 m ; un relâché des oreilles trop près du sol fait varier le posé d'environ 20 m.
- **Espacement, résidus** : la fiche de la boutique, la navette, le HUD à pied, la carte et les réglages gardent des hauteurs fixées par le dimensionnement automatique, et des écarts hors échelle subsistent dans les menus Missions et Réglages.
- **Enseigne de la gare du télésiège** : une enseigne de la gare aval du Venturi est apparue sombre sur une capture. Non confirmé : à vérifier.
- **Vue de loin du télésiège** : peu lisible à l'écran. À revoir en jeu.
- **Marches** : estimées par Naismith, comme l'affiche le jeu. La marche réelle n'est pas mesurée par un marcheur scripté. Depuis les parkings du Venturi et du Cumulus, la marche reste à 4 h 20 et 4 h 23 : ce sont les télésièges qui ramènent la marche à 74 min et 105 min depuis leur gare amont.
- **Télésièges** : la boucle s'arrête à chaque passager, comme le téléphérique. C'est réaliste pour un passage à la fois, pas pour une file.
- **Prix** : écrits en dur dans les textes du gardien et des gares.
- **Petit déjeuner** : il ne donne que de l'énergie, sans bonus pendant la matinée.
- **Chusín** : le vol reste court (environ 255 m). Une arrivée plus loin reste à faire.
- **Photos** : le cadrage ne teste pas l'occultation par le relief : un objet caché derrière une crête peut compter.
- **Repère de quête** : sa forme sur la carte ressemble à l'anneau des décollages. À revoir au jeu.
- **Remappage des touches** et accents hors de la troisième rangée du clavier à l'écran : reportés.
