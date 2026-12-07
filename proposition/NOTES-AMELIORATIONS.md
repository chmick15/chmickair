# Proposition d'amélioration du pilote (PilotRig v27)

Périmètre : **`Assets/Scripts/Game/Paraglider/PilotRig.cs` uniquement** — aucune autre classe modifiée,
aucun nouvel asset, API publique inchangée (tout ce qui existait reste appelable pareil).

## Contenu de la proposition

| Fichier | Rôle |
|---|---|
| `PilotRig.cs.patch` | Patch à appliquer sur `main` (`git apply PilotRig.cs.patch`) — ou voir le diff directement dans la PR |
| `apercu-pilote.html` | Aperçu 3D local (Three.js) : « Actuel vs Amélioré » côte à côte, avec les contrôles de la proposition. S'ouvre dans un navigateur, ne nécessite rien d'autre |

## Améliorations

### 1. Réalisme visuel
- **Yeux** : blanc et iris (sous-maillages 10-11 de la tête), alignés sur les verres des lunettes,
  à fleur de la surface du visage. Absents de la version actuelle — c'est le manque le plus visible
  du visage, notamment dans l'aperçu boutique et en vue 3e personne.
- Le reste (nez, oreilles, pommettes, arcades, lèvres, mèches) existait déjà et est conservé.

### 2. Personnalisation
- `PilotMorphology { Build, Limbs }` + `SetMorphology()` : **carrure** (0,85–1,20 : épaules, buste,
  rayons des bras) et **longueur relative des bras** (0,94–1,06). Limites assumées : les jambes gardent
  leur longueur pour que les pieds restent ancrés au sol (`FeetLocalY` dépend de la simulation, hors
  périmètre PilotRig) ; la hauteur « assis en vol » est pilotée par le CoM de la sim.
- `PilotHair { FromSex, Short, Mid, Long }` + `SetHairStyle()` : la longueur des mèches devient un
  réglage indépendant du sexe (comportement v22 conservé par défaut avec `FromSex`).
- `SetAppearance(skin, hair)` : teintes de peau et de cheveux (matériaux partagés, comme les couleurs
  d'équipement) ; les lèvres suivent la peau automatiquement.

### 3. Performance
- **Cache de maillages partagés** (`SharedMesh`/`MeshCache`) : les pièces sont identiques pour tous les
  pilotes de même configuration (tenue, accessoires, sexe, coiffure, morphologie, positions de
  mousquetons). Aujourd'hui chaque instance reconstruit et possède ses propres `Mesh` — avec plusieurs
  compétiteurs IA et randonneurs en scène, c'est autant de maillages et de mémoire en double. Le cache
  supprime aussi le coût CPU de reconstruction à chaque création (boutique, refits).
  `ReleaseMeshes()` conserve son rôle (destruction des objets) mais ne détruit plus les maillages partagés.
- **Zéro allocation par image dans `ApplyPose`** : la liste d'exclusions d'`AddHeld`, le tableau de bras
  et les tableaux de points de prise sont réutilisés d'une image à l'autre (avant : 2 listes + 4 tableaux
  alloués par image et par pilote).

## Aperçu v7 — mains détaillées, posture et regard d'après références photo

Recherche de références (photos non téléchargeables dans le sandbox : curl bloqué, analyse d'image
limitée aux fichiers locaux) → sources **textuelles expertes** exploitées :

| Source | Observation | Changement dans l'aperçu |
|---|---|---|
| [White Cloud Adventures — harness posture](https://whitecloudadventures.com/paragliding-harness-posture/) | Chevilles croisées, genoux fléchis, **coudes rentrés**, yeux sur l'horizon, freins tenus dans la **dernière phalange** | Chevilles légèrement croisées au repos en vol droit ; poles IK rapprochés du buste ; doigts refermés sur la poignée ; regard horizon conservé |
| [Flybubble — Grab that brake](https://flybubble.com/blogs/blog/paraglider-control-grab-that-brake) | Position « touriste » = mains basses relâchées ; en virage serré « la main finit très bas » ; grip à l'extérieur de la poignée | Mains à hauteur des hanches à 0 % de frein (y 0,38 → 0,30), descente jusqu'à −0,22 à 100 % (course plus ample qu'en v6) |
| [Kortel Design — position de pilotage](https://www.korteldesign.com/gb/content/32-reflexion-sur-la-position-de-pilotage) | Assis : dos assez droit, jambes pendantes sous la sellette | Posture vol inchangée (buste 18° + 8°/accél.), cohérente avec la référence |
| [Level Wings (speedfly) — FURY/FIZZ](https://www.speedfly.com/products/furymax) | Mains en position « médiane latérale » : ni trop hautes ni trop basses, course de frein conservée | Course de mains 0,52 m entre les deux butées, grips à mi-course à 50 % de frein |

### Mains (remplacent l'ellipsoïde « gant »)
- `construireMain(s)` : paume (ellipsoïde aplati), **4 doigts** (tubes courbés refermés sur la poignée,
  tenue « dernière phalange »), **pouce** (tube courbé côté interne), **poignée de frein visible**
  (cylindre tenu entre paume et doigts) — la ligne de frein aboutit maintenant à la poignée.
- **Soudure structurelle** : la main est **enfant du groupe avant-bras**, positionnée à
  `(0, 0, AVBRAS)` dans son repère. Comme `orienter()` place l'avant-bras de `ik.joint` vers `ik.end`
  et que `solveIK` garantit `|joint−end| = AVBRAS` (démontré analytiquement), le poignet coïncide
  **exactement** avec `ik.end` à chaque image, sans aucun calcul supplémentaire.
- Rotation du poignet par pose (`rollK`) : paume vers l'intérieur au sol, orientée prise de frein en vol.

### Posture
- **Coudes rentrés** en vol (pole IK `s·0,7 → s·0,35`).
- **Mains basses relâchées** à 0 % de frein (référence Flybubble « tourist position »).
- **Chevilles légèrement croisées au repos** en vol droit (fondu `wR` qui disparaît dès que le pilote
  freine, accélère ou engage un virage — le **croisement de jambe en virage v5 est conservé** et les
  deux effets se relaient continûment).
- Semelle toujours exactement à −0,95 et clamps de portée inchangés.

### Tests
- `node --check` ✅ · eslint **0 erreur** ✅ · audit numérique **1 900 cas, 0 défaut**
  (5 freins × 5 accél. × 5 roulis × 7 dissymétries × 2 côtés × 4 poses ; semelle vérifiée sur 150 cas sol).

## Aperçu v8 — posture vol calée sur les 4 photos de référence fournies

Analyse des 4 images envoyées (pilote en sellette, vues de trois-quarts/profil) :

| Observation sur les photos | Décision v8 |
|---|---|
| Mains à **hauteur des épaules**, avant-bras vers l'avant (2 images) | Grips vol remontés : `y = 0,46 − 0,55·c` (au lieu de 0,30 − 0,52·c), `z = 0,28 − 0,10·c` — mains devant, à hauteur d'épaule à 0 % de frein, près des hanches à 100 % |
| Coudes **semi-écartés** (~90°), coude bas et en arrière | Pole IK bras : `(s·0,8, −0,5, −0,3)` (compromis entre « coudes rentrés » texte White Cloud et photos) |
| Buste **assez droit** (10-15° de penché), pas très couché | `bustePitch` vol : 18°+8°/accél. → **12°+8°/accél.** |
| Cuisses fléchies, genoux ~90°, pieds tendus vers l'avant | Déjà conforme en v7 (angle de genou calculé ~97°, pointes relâchées) — conservé |
| 2 images « mains au-dessus de la tête, bras tendus » | Correspond aux poses **gonflage** (élévateurs A) et **atterrissage** (élévateurs tendus) déjà présentes |
| Regard vers l'avant / légèrement bas | Conservé : tête contre-inclinée vers l'horizon |

Tests v8 : node --check ✅ · eslint 0 erreur ✅ · audit 1 900 cas, 0 défaut (portées clampées, semelle −0,95).

## Aperçu v9 — correction du bug de orientation des bottes, fin des collisions, vie du personnage

### Bug critique trouvé et corrigé : bottes inversées
`orienterBotte()` construisait son repère avec la direction **genou → cheville** (qui pointe vers le bas)
comme axe « haut » de la botte : la semelle se retrouvait **au-dessus** de la cheville et la tige vers le
sol — d'où « pieds extrêmement bizarres » et déjà le faux « talon » signalé en v4. Correctif :
- axe de tige = **cheville → genou** (vers le haut) ;
- au sol, l'axe est **aligné sur la verticale** (`plat = 1`) : semelle parfaitement à plat à −0,95, la
  cheville absorbe l'angle du tibia (comme en vrai) ; en vol, mix 50 % (tige suit le tibia) ;
- vérifié numériquement sur les 1 900 cas de l'audit : plus aucune botte inversée, semelle plate
  exactement à −0,95 dans les 150 cas sol.

### Collisions de membres supprimées
- Chevilles croisées au repos : pied droit **posé sur** l'autre (+2 cm) et décalé en avant (7,5 cm),
  plus d'interpénétration des semelles ; en virage la jambe passe nettement au-dessus (+15 cm).
- Gonflage : mains écartées (±0,24) pour ne plus toucher la tête.

### Anti-robotique
- **Clignement des yeux** toutes les ~4 s (paupières animées).
- **Jambes pendantes** en vol : balancement lent désynchronisé gauche/droite (amplitude 3 cm),
  pointe de pied naturellement vers le bas.
- **Micro-corrections de pilotage** des mains en vol (±1 cm, fréquences différentes par main).
- **Ondulation du buste** en vol (±1,2°, période 8 s) en plus de la respiration existante.

Tests : node --check ✅ · eslint 0 erreur ✅ · audit 1 900 cas, 0 défaut (portées, semelle, orientation bottes).

## Aperçu v10 — collisions de jambes : preuve numérique, plus aucune interpénétration

L'audit est remplacé par une **détection de collision géométrique exacte** : chaque paire de segments
(cuisse, tibia, semelle, tige, gauche × droite) est traitée comme des capsules dont le rayon suit le
cône réel du membre (cuisse 0,084→0,058, tibia 0,056→0,044), avec distance segment-segment exacte et
balancement des jambes échantillonné dans le temps (20 phases par cas).

Causes réelles trouvées et corrigées :

| Cas | Cause | Correctif |
|---|---|---|
| Roulis maximal (\|ws\|=1) | la base `s·(0,12 + ws·0,06)` ramenait les chevilles à **0,12** d'écart total, moins que la largeur des deux bottes (0,094 + marges) | écart minimal garanti : `s·max(0,088, 0,12 + ws·0,06)` → **0,176** au pire |
| Repos croisé + roulis | semelles face à face | écart du repos-croisé → `0,075 + 0,042·\|ws\|` (**0,15 à 0,234**), décalage longitudinal +9/−2,5 cm, pied croisé +2,8 cm plus haut |
| Transition repos-croisé → croisement virage (dissym ≈ 0,45) | le pied entamait son croisement latéral **avant** d'être assez haut pour passer au-dessus de l'autre botte | le croisement latéral ne progresse qu'avec l'altitude garantie (`wX = ss(ySur, 0,14, 0,28)`) : d'abord surélever, ensuite traverser |
| Croisement de virage | franchissement limite (0,15 puis 0,21 m) | surélévation **0,30 m** + avance 0,55 m : la botte survole nettement l'autre tibia |
| Genoux proches | pôle IK sans composante latérale | pôle jambe `(s·0,18, 0,3, 1)` dans les 4 branches : les genoux s'écartent naturellement |

Résultat :

- **31 546 cas testés, 0 collision** (grille fine : 7 dissymétries × 9 roulis × 5 accél. × 5 carrures ×
  20 phases de balancement, vol + gonflage + atterrissage + debout + marche), plus les vérifications
  héritées (portées, semelle à −0,95, orientation des bottes) : 0 défaut.
- Distances minimales garanties en vol : tibia-tibia 0,161 (besoin 0,106), botte-botte 0,127
  (besoin 0,118), botte-tibia 0,126/0,127 (besoin 0,100/0,118), cuisse-cuisse 0,190 (besoin 0,168)
  — marges de 0,9 à 5,5 cm.

Tests : node --check ✔ · eslint 0 erreur ✔ · audit 31 546 cas, 0 défaut (collisions + portées +
semelle + orientation bottes).

## Recommandation « assets ou pas »
Rester **100 % procédural** pour ce périmètre : le projet n'a aucune dépendance d'asset pour les
personnages, le pipeline actuel (MeshKit + matériaux générés) est cohérent et léger en mémoire.
Des assets (FBX riggé + textures) ne se justifieraient que pour un saut de qualité faciale important
(blendshapes, expressions), avec un coût réel en taille de build et en complexité — à envisager
séparément si tu le souhaites, pas dans ce patch.

## Vérification faite
- Diff appliqué proprement sur une copie de `main`, accolades/parenthèses équilibrées, plus aucune
  référence aux anciens `Own`/`KillMeshes`/`_meshes`.
- **À valider dans Unity** (le sandbox n'a pas d'éditeur Unity) : ouvrir la scène `Titre` ou `Vallee`,
  vérifier l'aperçu pilote (boutique/menu), un vol avec freins + accélérateur, la marche au sol et
  l'apparition de plusieurs compétiteurs.
