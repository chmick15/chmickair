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

## Portage C# des correctifs v10 dans `PilotRig.cs`

Les correctifs anti-collision de l'aperçu HTML sont portés dans le pilote Unity, en respectant sa
géométrie propre (hanches à y −0,06, jambes 0,44 + 0,44, IK `SolveIK` avec clamp de portée) — les
constantes du HTML ne se transposent pas telles quelles, la formule de croisement a donc été revalidée
numériquement pour le C#.

Modifications (toutes taguées `v10` dans le code) :

| Élément | Détail |
|---|---|
| `PoseTime` | nouvelle propriété, avancée dans `AdvanceGait` — horloge des micro-mouvements en vol, indépendante du cycle de marche |
| `Ramp(a, b, x)` | helper de rampe lissée (même définition que `GliderSimAdapter.Ramp`) |
| `dissym` | `Clamp01(BrakeRight) − Clamp01(BrakeLeft)` : dissymétrie de freins, pilote le croisement de virage |
| Jambes pendantes vivantes | balancement lent désynchronisé G/D : `z += 0,03·sin(t·1,25 + side·1,7)`, `y += 0,012·sin(t·1,7 + side·2,3)` |
| Repos-croisé garanti | écart `side·(0,075 + 0,042·\|ws\|)` (0,15 à 0,234 m), décalage longitudinal +9/−2,5 cm, pied +2,8 cm plus haut — atténué dès que les freins se dissymétrisent ou que l'accélérateur s'enfonce |
| Croisement de virage | cible **ancrée sur le pied extérieur réel** (mêmes formules rest/push + dangle + repos-croisé) puis décalage `(+side·0,14, +0,24, +0,22)` : la jambe intérieure passe toujours **au-dessus** de la botte et du tibia adverse. Gate `Ramp(0,15, 0,7, \|dissym\|) · (1 − Ramp(0,3, 0,7, sb))` et condition `−sign(dissym)·side > 0` (frein gauche tiré → jambe droite croise, et réciproquement) |
| Gate `crisp` | `!pose.Lying && pose.LyingFraction <= 0f` : ni crash ni relevé — les autres états gardent leur pose d'origine |

Validation : audit numérique répliquant exactement le C# (capsules à rayon conique, distance
segment-segment exacte, IK avec clamp, dangle échantillonné) :

- **6 480 cas testés, 0 collision** (5 accélérateurs × 9 roulis × 9 dissymétries × 16 phases de balancement).
- Pire marge **2,6 cm** (cuisse-cuisse, sb=0, ws=−1, dis=−1) ; distances minimales : tibia-tibia 0,155,
  botte-botte 0,147, cuisse-cuisse 0,185.
- Baseline sans v10 (même audit, pose C# d'origine) : déjà 0 défaut — le portage ajoute les
  micro-mouvements et le croisement **sans introduire** aucune interpénétration.
- Portage naïf des constantes HTML (testé puis rejeté) : 2 418 défauts — d'où la formule ancrée sur
  le pied extérieur.

Non porté : le clignement des yeux de l'aperçu (les yeux C# sont des sous-maillages de la tête, sans
paupières animables) ; à envisager lors de la marche 1 de la roadmap ci-dessous.

Non vérifiable dans le sandbox : pas de compilateur C# (dotnet/csc/mcs absent). À valider dans Unity
(checklist en fin de PR). La syntaxe a été contrôlée par équilibrage accolades/parenthèses/crochets
(255/255, 1 476/1 476, 170/170).

## Feuille de route 100 % gratuite vers GTA 4/5

Aucun asset payant. Ordre 1 → 2 → 3, chaque marche est réversible et apporte un gain visible seule.

| Marche | Contenu | Coût | Gain |
|---|---|---|---|
| 1. Skinned mesh + clips | Remplacer le pilote procédural par un mesh skinné (Mixamo : rig + skinning + animations **gratuits**), piloté par des blend trees 1D/2D alimentés par `GliderPose` (freins G/D, accélérateur, weight-shift). Les cibles IK existantes (`ankleT`, grips) restent les sorties de la simulation. | 0 € | Expressions faciales (blendshapes → clignement enfin portable), silhouettes organiques, textures réalistes |
| 2. Animation Rigging | Package Unity **natif et gratuit**. Two-Bone IK sur mains et pieds visant les cibles existantes, correction twist des avant-bras, Look-At pour le regard. | 0 € | Position des mains/mains-de-frein exacte au centimètre, regard piloté par la trajectoire |
| 3. Ragdoll actif | DIY : `ConfigurableJoint` + contrôleurs PD (tutoriels libres) pour une physique type Euphoria-lite (réactions aux rafales, crash crédible, relevé). PuppetMaster (~90 €) écarté — payant. | 0 € | Physique du niveau GTA 4/5 sur le personnage |

Déconseillé : cloth sur le voile (coût perf élevé, peu visible en vue pilote). L'ordre recommandé
couvre d'abord le style (marche 1), puis la précision de position (marche 2), puis la physique
(marche 3) — exactement la progression style → position → physique discutée.

## Direction artistique « GTA IV/V » — analyse et application (v11 de l'aperçu)

### Ce qui fait le rendu des personnages GTA IV/V (sources : étude de rendu d'Adrian Courrèges,
gta-v-graphics-study, et décompilations des shaders RAGE)

| Ingrédient | Rôle | État dans notre pilote |
|---|---|---|
| SSS peau (noyau 13-échantillons dans RAGE) | la lumière « traverse » la peau, sang sous l'épiderme, jamais d'aspect plastique | approximation : sheen chaud 0xff9d80 + texture de pores + roughness 0,48 (Three.js n'a pas de SSS natif gratuit) |
| Wrinkle maps / normal maps haute fréquence | pores, rides micro-expressions (personnages GTA V : 80 000+ polygones + normal maps) | texture procédurale de pores (bump + albedo), visages construits en relief (nez 3D, arcades, mâchoire) |
| Éclairage 3 points + ACES | clé chaude, remplissage froid, contre-jour bleuté ; tonemap filmique | implémenté : clé 0xffe7c4 (2,1), remplissage 0x9db8e8, contre-jour 0xcfe0ff, ACES + bloom discret 0,22 |
| Ombres 2 048² filtrées | ombres douces nettes au contact | PCFSoft 2 048² + normalBias |
| Vêtements : plis + coutures | lecture « tissu » à toutes les distances | bump de plis verticaux sur le buste, zip métallique, col, ceinture + boucle, deltoïdes/trapèzes |

### Améliorations v11 appliquées à l'aperçu (100 % procédural, aucun fichier externe)
1. **Peau** : texture pores + rougeurs diffuses + taches de rousseur (albedo + bump), sheen sous-cutané,
   lèvres clearcoat (humides), cornée brillante (iris clearcoat 0,9), reflet d'œil constant.
2. **Visage anatomique** : crâne + front, menton, ligne de mâchoire, nez en relief (arête, pointe,
   ailes, narines), bouche en 3 volumes (arc de Cupidon), philtrum, creux d'orbites, pommettes +
   pli naso-génien rosé, oreilles à hélice, sourcils obliques en poils.
3. **Vêtements** : plis verticaux (bump) sur le buste, zip + curseur + tirette métal, col ouvert,
   ceinture noire à boucle métal, coloris veste synchronisé avec le sélecteur.
4. **Éclairage cinéma** : 3 points + bloom (case « Cinéma » désactivable), exposition 1,05 ACES.

Abandonné après retour visuel : les bourrelets musculaires (biceps, quadriceps, mollets, trapèzes,
deltoïdes gonflés) — jugés artificiels ; les membres sont revenus aux cônes d'origine, plus
naturels. Une vraie musculature passera par le skinned mesh de la marche 1 (silhouette sculptée +
normal maps), pas par des ellipsoïdes ajoutés. La vue est désormais **un seul pilote** en plein
cadre (le comparatif « actuel v26 » a été retiré, la case « Pilote seul » n'a plus lieu d'être).

### Ce que Three.js/procédural ne peut PAS atteindre (honnêteté)
- Pas de **SSS réel** ni de **wrinkle maps animées** (expressions) sans shaders custom lourds.
- Cheveux en mèches tubes : loin des **strand hair** de RAGE (dual scattering).
- Le vrai saut GTA V = **marche 1 de la roadmap** : skinned mesh 80k+ polygones + normal maps 2K
  (Mixamo/base pour le rig), shaders URP/HDRP SSS — voir roadmap 100 % gratuite ci-dessous.

### Ressources gratuites et légalement utilisables (pour la suite, en Unity ou Blender)

| Ressource | Licence | Lien | Usage |
|---|---|---|---|
| Mixamo | gratuit (compte Adobe) | https://www.mixamo.com | rig + skinning + clips d'animation humanoïdes (marche, idle, chute) |
| Poly Haven | CC0 | https://polyhaven.com | HDRIs d'éclairage (studio/extérieur) + textures PBR 4K + modèles |
| ambientCG | CC0 | https://ambientcg.com | textures PBR (peau n'a pas d'équivalent, mais tissus, cuir, sol, métal) |
| BlenderKit (filtre gratuit) | variées, filtre « Free » | https://www.blenderkit.com | modèles/brushes/matériaux gratuits, y compris personnages scannés |
| Sketchfab (filtre téléchargeable + CC0/CC-BY) | CC0 / CC-BY | https://sketchfab.com/search?features=downloadable&licenses=7c23a1ba438d43c69f2ae9b72490d921 | modèles de personnages scannés, têtes, accessoires |
| Unity Animation Rigging | package Unity natif, gratuit | https://docs.unity3d.com/Packages/com.unity.animation.rigging@1.3/manual/index.html | IK mains/pieds/regarde sur le mesh importé |
| Unity HDRP/URP Lit + Skin (Digital Human samples HDRP, gratuits) | inclus Unity | https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@latest | SSS peau réel, hair shading |
| MakeHuman | open source (AGPL) | http://www.makehumancommunity.org | génération de base humanoïde anatomique, export FBX → retopo/rig Mixamo |

Règle respectée : **aucun élément payant, aucun abonnement obligatoire, aucune ressource piratée.**
Tout ce qui entre dans le repo reste 100 % procédural ou licence CC0/CC-BY avec attribution en
README.

### v12 — rendu : le mode « Cinéma » devient réellement visible

Retour utilisateur : bloom quasi invisible (seuil 0,92, intensité 0,22). Corrigé et élargi :

- **Étalonnage filmique** (ShaderPass) : contraste 1,07, saturation 1,12, **vignettage** — la différence
  cochée/décochée est maintenant évidente ; le bloom passe à intensité 0,45 / seuil 0,8.
- **Anticrénelage rétabli** : l'EffectComposer court-circuitait le MSAA du renderer → cible de rendu
  multisamplée (4x, HalfFloat) — les contours (notamment la peau et les lacets) sont nets.
- **Cyclorama** : mur incurvé de studio (rayon 13,5 m) qui fonde le sol dans le fond — effet plateau
  photo, la brume fait le dégradé.
- **Maillage plus fin** : ellipsoïdes 20×14 → 28×20 segments, cylindres/sphères de membres 14 → 18 —
  arêtes des coudes/genoux/épaules lissées.

### Indispensable vs facultatif
- **Indispensable** (fait en v11) : éclairage 3 points + bloom, peau texturée, visage anatomique,
  plis/zip/ceinture, pilote unique.
- **Facultatif** (après validation) : barbe optionnelle, variations de visages (3 morphologies de
  tête), dossier du studio (cyclorama incurvé), version « capture d'écran » haute qualité (ombres
  4 096², pixelRatio 2 forcé) — l'aperçu reste la version jeu, légère.

## Correctif « chaussures au croisement » (v13)

Retour visuel : en croisement de jambe, la chaussure de la jambe croisée semblait désarticulée.

| Cause | Correctif |
|---|---|
| **C#** : le pied vol était orienté par rotation autour de l'axe droit **de la sellette** — avec un tibia incliné latéralement (croisement), la chaussure se vrillait par rapport à la jambe | l'axe latéral du pied est désormais **projeté sur le tibia de chaque jambe** (`ProjectOnPlane(right, shinDown)`) : la chaussure reste alignée avec sa jambe quel que soit l'angle du croisement |
| **HTML** : `plat = 0,5` redressait la tige vers la verticale même jambe inclinée → tige désaxée | au croisement, `plat` tend vers 0 (`0,5·(1 − 0,85·crois)`) : la tige suit l'axe du tibia, comme un pied qui pend |
| Pied raide en l'air | surpendu progressif quand la jambe croise (`+12°` C# / `−12°` toePitch HTML, proportionnel au poids de croisement) : le pied croisé pend naturellement au-dessus de l'autre |

Aucune cible de cheville modifiée : l'audit anti-collision (6 480 cas, 0 défaut) reste valable — seul
l'orientation du pied change.

## Inclinaison de la jambe croisée vers l'appui (v13, suite)

Retour : « ce n'est pas juste le fait de lever la jambe, il faut chercher à l'incliner du côté où le
pilote se penche, il faut de la cohérence ». La jambe croisée montait droit, sans pencher dans le virage.

**Cause** : la cible de croisement `cross` était uniquement décalée en hauteur (+24 cm), en dehors
(+14 cm) et en avant (+22 cm) — jamais latéralement vers l'intérieur du virage. La jambe restait
verticale alors que tout le corps roule du côté de l'appui.

**Correctif (C# et HTML, formules identiques)** :

```
penche  = signe(dissym)                      // virage à gauche = dissym < 0 = penche = −1
incline = penche · (0,04 + 0,06·|dissym|) · (1 − 0,55·|ws|)
cross.x = outer.x + side·0,14 + incline      // le pied glisse vers l'intérieur du virage
cross.y = outer.y + 0,26                     // surélévation portée de 0,24 à 0,26 (C#)
                                             // (HTML : ySur = 0,32·wC pour compenser l'échelle locale)
```

- La jambe entière s'incline du côté de l'appui (le genou ET le pied suivent via l'IK), pas seulement
  le pied : cohérence avec le roulis du buste et de la sellette.
- Atténuation `(1 − 0,55·|ws|)` sous fort roulis : les pieds ont déjà suivi le débattement `ws·0,10`,
  l'inclinaison supplémentaire diminue quand le corps penche déjà beaucoup.
- Premier essai sans atténuation (`0,06 + 0,10·|dissym|`) : 137 défauts de collision (pire marge
  −1,65 cm) → rejeté.

**Validation numérique** (grille 5 sb × 9 ws × 9 dissym × 16 t, capsules coniques, distance
segment-segment exacte) :

| Audit | Cas | Défauts | Pire marge |
|---|---|---|---|
| C# (`PilotRig.cs`) | 6 480 | **0** | 2,6 cm |
| HTML (`apercu-pilote.html`) | 31 546 | **0** | 12,7 cm (min toutes paires, vol) |

### Assouplissement de la jambe croisée (v13, retour « plus dépliées, plus relâché »)

La jambe croisée restait trop repliée (genou ~100° sans accélérateur). Correctif :

- **C#** : cible de croisement avancée de +22 à +30 cm en avant du pied extérieur — le genou s'ouvre
  à ~118°, la jambe forme une ligne longue et détendue, le pied pend naturellement.
- **HTML** : même extension (z 0,55 → 0,65) + **rétablissement de la porte d'accélérateur du C#**
  (`wC × (1 − smoothstep(sb, 0,3, 0,7))`) : le HTML croisait encore à haute vitesse où la cible
  dépassait la longueur de jambe → genou claqué raide (rendu « mou et tendu » à la fois).
  Désormais plus de croisement au-delà de sb ≈ 0,5, comme dans `PilotRig.cs`.
- L'inclinaison vers l'appui (formules ci-dessus) est conservée.

Audit inchangé au vert après extension : C# 6 480 cas / 0 défaut / pire marge **2,6 cm** (en
amélioration : la botte avancée s'éloigne du tibia adverse) ; HTML 31 546 cas / 0 défaut.

Visible dans l'aperçu HTML : frein à fond en vol (dissymétrie > 0,15) → la jambe intérieure au virage
monte ET penche du côté où le pilote se penche. Dans Unity : recompiler après pull.

## v14 — croisement amplifié, bassin actif, fluidité, mains

Retours : « exagérer le croisement de la jambe et baisser la rotation vers l'intérieur », « mouvement
avec bassin également, fluidité entre les membres », « meilleure gestion des mains ».

### Croisement amplifié, rotation intérieure réduite (C# + HTML)

| Paramètre | Avant | v14 |
|---|---|---|
| Déclenchement du croisement | dissym > 0,15 (plein à 0,7) | **dissym > 0,10 (plein à 0,55)** : croise plus tôt et plus franchement |
| Latéral de la cheville croisée | −4,5 cm du côté opposé | **−11 cm** : la cheville passe largement de l'autre côté |
| Incline (rotation intérieure v13) | 0,04 + 0,06·\|dis\| | **0,02 + 0,03·\|dis\|** : divisé par deux |
| Rotation du pied croisé | +8° (HTML) / +12° (C#) | **+4° / +6°** |
| Surélévation | 0,32·wC / +0,26 m | **0,36·wC / +0,28 m** (garantit le passage au-dessus) |
| Latéral C# | side·0,14 | **side·0,18** |

Le geste vient désormais du bassin et de la hanche, plus d'une rotation du pied.

### Bassin actif + fluidité (HTML)

- **Transfert d'appui** : le bassin glisse de 5 cm vers l'intérieur du virage (`selletteG.position.x =
  dissym·0,05`) et s'incline de +5° — le buste, les bras et les jambes suivent (même déplacement),
  la chaîne bassin → buste → bras → jambes est cohérente.
- **Lissage temporel** : freins, roulis, accélérateur et position du bassin passent par un filtre
  exponentiel (`1 − e^(−7·dt)`) — plus aucun à-coup quand on bouge les curseurs ou change de mode :
  tous les membres répondent ensemble, avec le même retard naturel.

### Mains (HTML)

- À la traction, la main descend **devant la hanche** (y min 0,06 au lieu de −0,09 : elle ne plonge
  plus vers la cuisse/le bassin), reste en avant (z 0,20) et rentre légèrement vers l'axe.
- Le **poignet s'articule** à la traction (−12° progressifs) : la main vivante suit le geste.
- Les cibles de mains sont lissées par le même filtre : plus de téléportation des bras.

### Validation

| Audit | Cas | Défauts | Pire marge |
|---|---|---|---|
| C# (`PilotRig.cs`) | 6 480 | **0** | 2,6 cm |
| HTML (`apercu-pilote.html`) | 31 546 | **0** | 13,2 cm |

(pelvis décalé de dis·0,05 et incliné de 5·dis inclus dans l'audit HTML ; lint 0 erreur, équilibrage
C# vérifié)

## Marche 1 — chantier démarré : enveloppe skinnée (Unity)

Première pierre de la marche 1 (skinned mesh), **dans le pilote existant**, sans rien casser :

- `PilotRig.PeauSkinee` (opt-in, `false` par défaut = rendu rigide d'origine exactement identique) :
  convertit les 8 maillages de membres (bras, avant-bras, cuisse, tibia × 2) en **SkinnedMeshRenderer**
  liés à leurs transforms, qui restent les os pilotés par `ApplyPose`/`Place` (IK inchangée).
- **Mélange 2 os aux articulations** (rampe lissée sur z local, poids normalisés ≤ 4 os) :
  épaule → buste 40 %, coude → avant-bras 50 % (la sphère du coude suit la moyenne des deux os),
  hanche → bassin 35 %, genou → tibia/cuisse 45 %. La flexion déforme le maillage au lieu de casser
  le membre en deux cylindres rigides.
- Galbes musculaires, poches, genoux renforcés, lacets : **tout le détail vestimentaire existant est
  conservé** (les maillages de MeshKit sont skinnés tels quels, seule la déformation change).
- Mémoire : maillages clonés par instance (le cache `SharedMesh` n'est pas touché), clones détruits
  dans `ReleaseMeshes` et à chaque `Refit` (`LibererPeau`).
- Activation : case **Peau Skinee** sur le composant **avant** le build, ou à tout moment via
  `rig.ActiverPeauSkinee(true)` (recrée le pilote et ré-applique la dernière pose).
- Pourquoi c'est le bon premier pas : c'est exactement le pipeline d'un mesh Mixamo (os + SkinnedMesh-
  Renderer + poids). Quand on importera un skinned mesh scanné (gratuit), les cibles/IK et l'habillage
  de cette marche s'y transposent directement.

Reste à faire en marche 1 : import d'un skinned mesh scanné (Mixamo/MakeHuman, gratuits), clips d'animation
retargetés, blend tree piloté par `GliderPose` (dFreins/Accel/Roulis).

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

## v15 — clavier du jeu + transitions (cascade physiologique)

L'aperçu reproduit maintenant **exactement les commandes du jeu** (lecture de `FlightControls.cs`
et `PlayInput.cs`) :

- **Rampes identiques** : frein 0 → 100 % en 0,6 s quand la touche est tenue, retour en 0,4 s
  relâchée (`PullRate = 1/0.6`, `ReleaseRate = 1/0.4`) ; plafond **60 %** sans Maj, **100 %** avec
  Maj ; deux freins avec `S/↓` ; accélérateur `Z/↑` à 0,7/s montée / 1,5/s descente ; sellette
  physique `Q/E` (0,6 s en charge / 0,4 s en retour).
- **Touches physiques** (`event.code`) : sur clavier AZERTY, ZQSD = WASD physiquement, exactement
  comme en jeu (`PlayInput` teste `KeyA/KeyD/KeyW/KeyS`).
- **Cascade physiologique** dans `appliquerPose` : les **mains** répondent vite (k = 10/s), le
  **corps** (dissymétrie, roulis, speedbar) suit avec inertie (k = 4,5/s), le **bassin** s'installe
  en dernier (k = 3,5/s). Mesuré : main à 60 % de sa cible en ~0,6 s (la rampe du jeu), le corps
  suit avec ~0,4 s de retard, le bassin ~2 s — c'est la chaîne main → bras → buste → bassin d'un
  vrai pilote.
- Aide clavier ajoutée dans le panneau.

## v15b — correction gauche/droite (handedness three.js vs Unity)

**Symptôme** : dans l'aperçu, flèche gauche → le pilote tournait à droite (bras droit qui tirait,
corps penché à droite, mauvaise jambe croisées). **Le jeu Unity, lui, était déjà correct** — aucun
changement C#.

**Cause** : three.js est en coordonnées **main droite**, Unity en **main gauche**. Le pilote est
modélisé face +z : son côté **gauche** est en **+x** dans l'aperçu, mais en **−x** dans Unity. Le C#
place le côté « L » (`side = -1`) en −x = gauche du pilote en Unity ✓. L'aperçu plaçait aussi le
frein gauche en −x, c'est-à-dire sur le **bras droit** du pilote en three.js → tout le virage était
en miroir.

**Convention corrigée dans l'aperçu** : `dissym > 0` = frein **gauche** tiré = virage à **gauche**
du pilote ; `s = +1` = côté gauche du pilote (+x).

Inversions corrigées (5 points, tous dans `apercu-pilote.html`) :
1. **Cascade** : `dis = (freinG − freinD)/100`, `ws` idem — le corps penche du côté du frein tiré.
2. **Bras** : `freinC = (s > 0 ? freinGL : freinDL)` — le frein gauche tire le bras **gauche**.
3. **Voile** : position et lacet vers l'intérieur du virage (`+dissym`), gîte conservée
   (`rotation.z = −dissym·12°`, signe déjà correct).
4. **Clavier** : sellette `E` (droite) → roulis négatif = penché à droite (et `Q` symétrique).
5. **Label du slider** : « Roulis (transfert, + = à gauche) ».

**Validation** : lint 0 erreur ; audits anti-collision relancés **sans modification** (les formules
sont exprimées en `(s, dissym)` avec grille symétrique, le mapping touches→dissym est hors
périmètre) : **31 546 cas HTML, 0 défaut ; 6 480 cas C#, 0 défaut**.

## Contrat d'orientation — garantie à l'intégration Unity

Convention figée et vérifiée des deux côtés (aperçu + jeu) :

| Élément | Aperçu (three.js, main droite) | Jeu (Unity, main gauche) |
|---|---|---|
| Face du pilote | +z | +z local |
| Côté **gauche** du pilote | **+x** | **−x** |
| Frein gauche tiré | `dissym > 0` → bras `s = +1` (+x) | `side = -1` (« L », en −right) |
| Virage gauche | corps penché +x, jambe **droite** croise | corps penché vers la gauche anatomique, même jambe |

- `PilotRig.cs` respecte déjà ce contrat (commentaire de contrat ajouté au-dessus de `Side()`) —
  **aucune formule à changer côté jeu**.
- Si le virage paraissait un jour en miroir **en jeu**, la cause serait le conteneur du rig tourné
  de 180° en lacet : corriger la rotation du conteneur, jamais les formules du rig.
- Test de recette en jeu : **flèche gauche** → main gauche tire, le pilote penche à gauche, la
  jambe droite croise, la voile s'incline à gauche (et symétriquement à droite).

## v16 — visage sculpté : un vrai maillage, plus aucune primitive visible

La tête n'est plus un assemblage d'ellipsoïdes : c'est **un maillage paramétrique unique**
(sphère 96×72, crâne de base + champs de déplacement gaussiens par vertex, normales recalculées).

- **Relief facial** : arête du nez profilée, pointe saillante (relief lisible de profil, z = 0,123 m),
  ailes du nez, **orbites creusées** (le globe oculaire s'y enfonce, l'iris reste visible — vérifié
  numériquement), arcades sourcilières, pommettes, pli naso-génien, philtrum, lèvre supérieure en
  **arc de Cupidon** (double bosse), lèvre inférieure plus pleine, creux sous-lèvre, menton, angle
  mandibulaire, tempes discrètement plates.
- **Couleur par vertex** (matériau `vertexColors`) : lèvres rosées, narines sombres, joues avec
  teinte rosée diffuse — les teintes suivent la sculpture au lieu d'être des pastilles posées.
- **Sourcils** : mèches courbes (tubes sur l'arcade sculptée, posés à `rayon(direction) + 1,6 mm`)
  au lieu de boîtes ; les **narines** sont posées sur la surface exacte du nez.
- **Variantes** : mâchoire/menton plus fins et lèvres plus pleures chez la femme (`mand`, `arc`).
- **Visière de casquette** : arc de cylindre cintré (suivant la calotte) au lieu d'une boîte plate.
- **Validation** : lint 0 erreur ; grille de 160 801 directions — aucun pincement (rayon min
  0,076 m sur la tempe, max 0,129 m à la pointe du nez) ; bas de tête à 0,6265 dans le buste =
  recouvrement du cou (0,62) sans trou ; globe oculaire en avant du fond d'orbite (0,090 > 0,079).

La même fonction de sculpture (`rayonTete`) est réutilisable telle quelle pour le portage C#
(génération de mesh Unity par déplacement de sommets), quand tu valideras le rendu.

## v16b — visage refait sur références de proportions (canons + Loomis)

La sculpture v16 avait la bonne technique mais de mauvaises proportions (tiers inférieur trop
court, tête trop petite, bouche étroite, visage « sphérique »). Refonte guidée par des références
de proportions faciales utilisées en dessin/modélisation :

- **Méthode Loomis** (*Drawing the Head and Hands*, 1956 — cf. grillemakerpro/gridmakerpro.com,
  wikisource) : la **ligne des yeux est à la mi-hauteur exacte de la tête** ; œil→menton = demi-tête ;
  le crâne est une « bille + plans » → **masse faciale avancée**, pas une sphère qui fuse.
- **Canons néoclassiques** (Alberti/Da Vinci, formalisés — cf. qoves.com/insights/facial-
  proportionality, plasticsurgerykey.com « Facial Analysis ») : **tiers égaux** (ligne des cheveux →
  arcade → base du nez → menton), **cinquièmes** = largeurs d'œil, **largeur du nez ≈ une largeur
  d'œil**, **largeur de la bouche ≈ écart pupillaire**, **bouche au 1/3 du tiers inférieur** (rapport
  1:2 base du nez→bouche→menton), **oreilles entre l'arcade et la base du nez**.

Changements appliqués (`rayonTete` réécrite, ancrages en commentaires) :
1. **Crâne agrandi** : demi-axes (0,077, 0,106, 0,096) → tête de **0,215 m** ( était ~0,19) ; menton
   à −0,109, recouvrement cou intact.
2. **Yeux à mi-hauteur** (mesuré −0,0044 vs mi-hauteur −0,0016) au lieu de yeux trop hauts.
3. **Tiers rééquilibrés** : arcade 0,028 / base du nez −0,044 / menton −0,109 → tiers médian
   0,071 vs inférieur 0,065 (égaux à 9 % près ; avant : 0,071 vs 0,049).
4. **Bouche** descendue au bon tiers (−0,0646 ; canon −0,0657) et **élargie** (0,059 m ≈ écart
   pupillaire) ; lèvre supérieure en vrai **arc de Cupidon** (creux central, plus de bosse décentrée).
5. **Masse faciale** : massif médio-facial avancé, mâchoire pleine, nuque pleine — le visage n'est
   plus une calotte sphérique ; **saillie du nez 2,5 cm** (profil lisible, dans la norme 2–3 cm).
6. **Nez** : largeur 0,035 m ≈ une largeur d'œil ; narines repositionnées sous la pointe.
7. **Yeux réalistes** : **iris texturé procéduralement** (fond radial, 150 fibres, colerette, limbe
   sombre) sur un disque géométrique + pupille nette ; scléra réchauffée (0xe9e2d6) ; cornée
   brillante (clearcoat).
8. **Oreilles** : haut à l'arcade (0,024 vs 0,027), bas à la base du nez (−0,038 vs −0,044) ;
   **anti-hélice** ajoutée.
9. Casquette/casque et coiffe recalés sur la nouvelle calotte crânienne.

Validation : lint 0 erreur ; grille 160 801 directions (r min 0,077 — pas de pincement, r max
0,126 à la pointe du nez) ; tous les rapports canon vérifiés numériquement (script `rayonTete`
répliqué, mesures ci-dessus).

## v16c — structure « bille + plans » du visage (Loomis planches 9 et 18, tête Asaro)

Le visage restait « amorphe » malgré les bonnes proportions : un ellipsoïde déformé par des
gaussiennes donne des bosses molles, jamais des **plans**. Or ce qui rend une tête lisible, c'est
la structure en plans (méthode Loomis planche 9, tête Asaro) : le visage est un bloc quasi plat,
en **triangle inversé** qui se rétrécit vers le menton, posé sur la bille du crâne.

Références (domaine public / analyse) :
- Loomis, *Drawing the Head and Hands*, **planche 18** (wikisource, p. 38) : la tête mesure
  **3,5 unités de haut = 3,5 unités de profondeur** (nez → arrière), ~3 unités de large oreilles
  comprises ; les 3 unités du visage = front / nez / mâchoire ; **oreilles, nez (arcade → base),
  lèvres et menton = 1 unité chacun** ; ligne des yeux à mi-hauteur.
- Loomis, **planche 9** (p. 28) : plans de base et secondaires (front, tempes, pommettes,
  mâchoire, nez, menton).
- **Tête Asaro** (~41 plans ; cf. gridmakerpro.com, canmom.art) : les plans frontaux forment un
  triangle inversé qui se rétrécit vers le menton ; 6 plans clés : front, tempe, pommette,
  mâchoire, côtés du nez, menton.

Changements (`rayonTete` réécrite — avec correctif `Math.abs(dy)` : la puissance fractionnaire
d'une valeur négative produisait des sommets NaN et une explosion radiale par annulation de
termes près de dy ≈ −0,7) :

1. **Super-ellipsoïde facial** : exposant `n = 2 + face·(1,0 | 0,7 femme)` avec `face` rampe
   douce côté avant — n≈3 côté visage (**faces quasi planes**), n=2 à l'arrière (bille du crâne).
2. **Mâchoire en triangle inversé** : resserrement progressif `rx = CR.x·(1 − 0,30·mand·s)`
   vers le menton (mand 0,85 femme) — ratio bigonial/bizygomatique mesuré **0,71** (canon ~0,75).
3. **Ancrages Loomis exacts** (H = 0,212 m, u = 0,0606) : ligne des sourcils à 1,5 u sous le
   sommet (**+0,016 mesuré vs +0,015 canon**), base du nez à 2,5 u (**−0,050 vs −0,045**),
   menton à 3,5 u (**−0,109**), oreilles = 1 unité (centre −0,017).
4. **Plans sculptés** (18 champs) : plan sous-menton/gorge, museau de la bouche (arc dentaire),
   tempes creusées, arête + pointe + ailes du nez, **orbites creusées** (fond à 0,088 < globe
   0,090 — l'œil est dans l'orbite, plus plaqué dessus), arcades saillantes, pommettes (plan
   zygomatique), pli naso-génien, philtrum, arc de Cupidon, creux mento-labial, **menton-plan
   Asaro** ; nuque pleine.
5. **Yeux resserrés au canon** : écart pupillaire 6,2 cm (x = ±0,031), ligne des yeux ≈ mi-hauteur
   (y ≈ −0,002) ; sourcils, narines, animation du regard et cap capillaires recalés.
6. **Profil structuré vérifié** (décroissance monotone après le nez) : front 0,095/0,097 → nez
   0,105/0,113 → bouche 0,095 → 0,092 → 0,075 → menton 0,054 : le visage se lit en plans, plus
   en bosses.

Validation : lint 0 erreur ; grille 160 801 directions × 2 morphologies, **0 NaN, 0 explosion**
(r min 0,078 — pas de pincement ; r max 0,127 à la pointe du nez), tous les repères ci-dessus
numériquement dans la tolérance (script `/tmp/test_tete3.mjs`, `rayonTete` répliquée à l'identique).

## v16d — physionomie calée sur 5 photos de référence fournies

Analyse des 5 visages de référence (3 hommes 30-50 ans, 2 femmes 20-30 ans) — convergence des
traits : visage **ovale à mâchoire légèrement carrée et marquée** (angle gonial visible), nez
droit à saillie modérée (~19 mm), **lèvres fines**, **paupières supérieures un peu tombantes**,
**sourcils épais légèrement froncés** (homme) / fins arqués (femme), **pommettes saillantes avec
creux dessous**. Ajustements appliqués :

1. **Mâchoire carrée** : largeur conservée plus bas (taper démarrant à dy = −0,38) + **angle
   gonial** sculpté (+4,5 mm local, côté/arrière) — ratio bigonial/bizygomatique mesuré **0,72**
   (homme) / 0,72 (femme), dans le canon ~0,75.
2. **Creux sous-zygomatique** (sillon de la joue sous la pommette, −2,8 mm) : les joues ne
   gonflent plus, elles structurent.
3. **Creux glabellaire** entre les sourcils (−1,8 mm) : expression sérieuse/concentrée des
   références, sans grimace.
4. **Lèvres fines** : amplitude sup 6,0 → 4,8 mm, inf 8,0 → 6,2 mm (les couleurs lèvres/ligne
   inchangées).
5. **Paupière supérieure tombante** : brique agrandie en hauteur (3,0 → 4,2 mm) et descendue
   (y 0,005 → 0,0045) — elle mord légèrement sur le haut de l'iris.
6. **Sourcils** : mèches plus épaisses (rayon 2,8 → 3,5 mm) et abaissées (0,14 → 0,125).

Validation inchangée : lint 0 erreur ; grille complète × 2 morphologies — 0 NaN, 0 explosion,
r min 0,079, profil avant décroissant, tous les repères Loomis dans la tolérance
(`/tmp/test_tete3.mjs` synchronisé sur la formule).

## v16e — peau, yeux et sourcils : le réalisme par la matière (références photo)

La géométrie v16c/v16d avait les bons plans et les bonnes proportions, mais le rendu restait
« plastique » : la tête utilisait la texture du corps + une peinture par **sommets** (96×72 ≈
7 000 nuances floues) et des yeux en disques plats. Or sur les photos de référence, le
photoréalisme vient de la **micro-structure de la peau**, des **yeux** et de la **lumière**.

1. **Peau peinte par texel** (texture dédiée 768×384 générée une fois par sexe, mise en cache) :
   chaque texel évalue sa **direction 3D** et reçoit : teint de base + mottling (variations
   larges), **pores** (bruit haute fréquence), rougeurs diffuses (nez, joues, zone oreilles),
   **lèvres détaillées** (dégradé, striations verticales, ligne de fermeture sombre), **ombre de
   barbe + poils** (homme ; ×0,3 femme), **occlusions** (orbites, pli de paupière, narines, ligne
   des lèvres, pli naso-génien, sous-menton, tempes, ombre des sourcils, conduit auditif) et
   grain final. La peinture se fait en « espace teinte » : le sélecteur de couleur de peau
   continue de piloter la teinte réelle. Une **roughnessMap** (zone T plus lisse, lèvres
   brillantes, barbe mate) et une **bumpMap** (pores, poils, striations) sortent du même passage.
2. **Matière peau** : MeshPhysicalMaterial avec sheen cutané chaud + clearcoat léger (sébum) —
   la lumière « accroche » comme sur les photos.
3. **Yeux reconstruits** : globe sphérique en **scléra veinée** (texture dédiée), **iris en
   calotte sphérique** texturée en coordonnées polaires (pupille, fibres, colerette, limbe) au
   lieu d'un disque plat, **cornée en dôme transparent** brillant + reflet ; le regard pivote le
   globe entier (rotation naturelle, plus de glissement de l'iris).
4. **Sourcils** : 24 **mèches fines** implantées par sourcil (variance déterministe, plus fins
   chez la femme) au lieu d'un tube unique — texture pileuse + ombre peinte dessous.
5. Coût : ~1-2 s de génération une seule fois par sexe (cache), rien par image.

Validation : lint 0 erreur ; tests numériques — géométrie inchangée (tous les repères Loomis v16c
re-passent) ; textures vérifiées par échantillonnage (aucun NaN, orbite assombrie −30 % vs front,
lèvres G/B abaissés, limbe d'iris sombre, roughness lèvres < tempe, barbe homme 187 vs femme 223
sur le bas de joue).

## v16f — crédibilité « personnage de jeu vidéo » : cheveux, crâne et corps

Le visage avait la bonne structure, mais trois éléments trahissaient encore la maquette :
la **coiffure** (un ellipsoïde posé = casque de cheveux), le **crâne** (profil fuyant, symétrie
parfaite irréelle) et le **buste** (sections cylindriques = robot). Traitement par élément :

1. **Coque capillaire sculptée** : la coiffure n'est plus une primitive posée, c'est un
   **deuxième passage de `rayonTete`** (64×48) décalé : `rc = rayonTete − 0,004 + masque·(ep+0,004)`.
   Hors zone capillaire, la coque passe **sous la peau** (bord net invisible) ; dans la zone,
   elle ajoute 7 à 18 mm de chevelure (plus fournie au sommet et à l'arrière crânien, ×1,2 femme).
   La **ligne d'implantation** est bruitée (`vnoise`, ±3 %) et va de la **nuque (uy −0,25)** à
   l'avant (**uy 0,68 au front**) — plus de nuque dégarnie, plus de front caché. Pattes (homme) :
   voile fin (5×22×18 mm) posé sur la joue devant l'oreille au lieu d'un ellipsoïde enterré.
2. **Mèches par coupe** : chaque mèche est une courbe de 3-4 points **posés sur la coque elle-même**
   (`surCap`, écart 2-4 mm mesuré) — la v16f intermédiaire les calculait à ~40 mm du centre et ils
   étaient **enfouis dans le crâne** (défaut détecté par la validation numérique, corrigé).
   Courte : 16 touffes au ras qui suivent le crâne sans retomber. Mi-longue/longue : 14 mèches qui
   retombent **côtés et arrière uniquement** (jamais devant le visage — aucun croisement du plan
   facial, enfoncement du segment de chute mesuré : 0,00 mm), jusqu'à −0,30 (épaules).
3. **Crâne** : **occiput plein** (+6 mm, fondu gaussien sur l'arrière-haut — plus de profil fuyant
   « casque vide ») et **asymétrie discrète** (±1,2 mm, fondu vers l'avant, nulle à l'arrière) —
   un vrai visage n'est jamais parfaitement symétrique.
4. **Buste** : **trapèzes** (ellipsoïdes inclinés −0,38 rad au-dessus des épaules), **dos/omoplates**
   (nappe dorsale wk-dépendante à z −0,125, hors de la protection dorsale de la sellette
   z −0,34..−0,46), **pectoraux** (homme, sous la ligne des épaules). Le buste gagne les masses
   musculaires lisses d'un torse vêtu, sans silhouettes de « robot ».
5. Sourcils légèrement désaxés (+0,003·s) ; reflets capillaires (clearcoat 0,35, roughness 0,5).

Validation : lint 0 erreur ; 19 tests numériques coiffe (coque sous la peau hors masque 3072/3072,
nuque couverte masque 0,999, front dégarni, oreilles dégagées tip 0,092 > coque 0,089, mèches sur
la coque 2-4 mm, chute 0,00 mm d'enfoncement, pattes affleurantes ±1 mm) ; géométrie du visage et
textures re-testées (tous passent).

## v17 — corps importé (FBX) : retargeting exact du pilote sur un rig réel

Conformément à la consigne « tu regardes et tu t'en sers comme base pour le corps, pas pour les
tenues », les deux modèles fournis sur main (`female_secretary.zip`, `male_casual.zip`) servent de
**corps** : maillage + rig Blender, avec nos tenues repeintes dans l'atlas et nos éléments (tête
v16f, sellette, bottes, gants, voile) conservés.

1. **Assets** : 2 FBX (~950 tris chacun, rigs propres : bassin→spine→neck→head,
   shoulder→upper_arm→forearm→hand, thigh→shin→foot) + 2 atlas PNG **repeints** (veste/pantalon
   aux couleurs du pilote — femme 7 165 px veste + 1 602 px pantalon, homme 1 778 px + 6 037 px ;
   peau/visage du modèle préservés). Copiés dans `proposition/assets-pilote/`.
2. **Pièges de rig traités** : Armature femme avec scale=100 + quaternion rotX(−90°) (export
   Blender Z-up) → unités passées par le bassin (`unit=0,01`) ; homme scale=1 ; naming mixte
   (`shinR/shinL` chez l'homme). Les deux rigs regardent +Z comme le preview (handedness validé).
3. **Retargeting exact** : `mesurerMembre`/`conduireMembre` pilotent les os en orientation +
   échelle pures (aucune position d'os écrite — les origines des os coïncident déjà avec les
   articulations). IK aux **longueurs naturelles** du rig (fini l'étirement de maillage, échelles
   d'os ≈ 1). Attaches épaule/hanche = **articulations réelles** du rig (soudures exactes).
   Homothétie globale `k = max(1, distDebout/(0,99·jambe))` → femme 1,0477, homme 1 ; le bassin
   porte l'unité, `corpsG` porte k, et le **recentrage est mesuré après k** (sinon la translation
   du bassin subit k deux fois : +3,82 m détecté puis corrigé chez la femme).
4. **Substitutions** : head/hand/foot du rig réduits à 0,02 et remplacés par la tête v16f (posée
   sur le cou réel : `teteG.y = cou·k + 0,10`), les gants et les bottes. Torse procédural masqué
   (buste, zip, col, ceinture, épaules, dos, pectoraux, cou, trapèzes + cylindres des segments) ;
   groupes conservés pour accrocher gants/bottes.
5. **Intégration** : select « Corps » (Procédural / Importé FBX) dans le panneau Morphologie
   (`cfgPilote.corpsFbx`) ; les deux corps coexistent, bascule à chaud. FBX + textures embarqués
   en base64 (~525 Ko), `FBXLoader` + `fflate` ajoutés à l'importmap.

Validation : **16/16 scénarios × 2 rigs à 0,000 mm** (debout, vol droit, virages G/D appuyés,
accélération, marche, gonflage, atterrissage — code embarqué du HTML testé tel quel via
extraction du module, avec diagnostic par articulation) ; échelle ∆ = 0 % ; lint 0 erreur.
Limites : le slider « Longueur des bras » et les couleurs veste/pantalon n'ont pas d'effet en
mode FBX (fixées par le rig et l'atlas). Licence des zips à vérifier (aucune fournie).

## v18 — corps importé corrigé : jonctions, sellette ajustée, tête/cheveux, nouveau casque

Retours utilisateur sur la v17 : « éléments et jonctions, cheveux, tête pas entièrement visible,
style de casque, chaussures pas collées aux jambes, pilote pas dans la sellette ».
Tout a été vérifié par rendus automatiques (Chromium sans fenêtre) et par mesures numériques.

**Défauts de la v17 trouvés (et corrigés)**
1. **Corps décalé de ≈ 15 cm vers le haut** : le recentrage soustrayait la position *monde* du bassin
   dans le repère du buste (la position du buste comptait deux fois). Les os n'étaient donc pas sur les
   cibles (pied femme à −0,19 au lieu de −0,33…), contrairement au « 0,000 mm » annoncé.
   → mesure dans le repère du buste (`worldToLocal`). Écart os/cibles mesuré : **0 mm** (pieds et
   mains, femme et homme, debout et en vol).
2. **Atlas « repeints » corrompus** (rayures, moitié inférieure noire) : tout le corps sortait noir.
   → on embarque les **textures d'origine** et on les recolore à l'exécution : chaque triangle est
   peint dans l'espace UV selon sa zone (veste / pantalon), en gardant le relief du tissu. Les
   couleurs **Veste** et **Pantalon** du panneau fonctionnent maintenant aussi en mode FBX.
3. **Tête, mains et pieds du modèle écrasés à 2 %** (os réduits) : cela créait des « bulles » et un
   col noir qui cachait le visage. → les triangles de la tête et des mains sont **retirés** du maillage.
4. **Pieds** : le modèle femme est très peu dense (un seul anneau de sommets entre mi-tibia et pied).
   Retirer le pied coupait tout le bas de la jambe. → les sommets sous la cheville sont **ramenés dans
   la tige de la botte** (cheville + 25 mm, rayon ≤ 38 mm), via la matrice exacte du tibia (la pose
   de repos de la femme diffère de sa pose de liaison).
5. **Poids de peau de la femme** : cuisse et tibia mélangés sur une grande zone, et faces de tibia
   inversées. Genou plié en vol, le bas de jambe se repliait. → re-pondération géométrique des bras
   et des jambes (fondu de ±35 mm autour du genou et du coude), matériau double face.

**Ajouts**
- **Sellette ajustée au corps** (mode FBX) : assise (mousse + planchette, à plat en vol, pendante
  derrière les cuisses au sol), dossier, flancs, **bretelles**, **sangle de poitrine**, **ventrale**,
  **tours de cuisses**. Les sangles sont posées *sur* la surface réelle du torse (lancers de rayons
  sur le torse figé du modèle). La sellette « bulles » reste celle du corps procédural.
- **Pose assise en vol** (mode FBX) : cuisses sur l'assise (+8°), tibias pendants (≈ 58°). Avant,
  les genoux remontaient vers la poitrine. Les variations de virage, de croisement et d'accélérateur
  sont conservées (décalage appliqué à la cible de cheville).
- **Cou et col montant** : cou (peau) de l'os du cou jusque sous la tête, col de veste ouvert vers le
  haut. Il n'y a plus de trou entre le corps et la tête.
- **Casque de parapente** : coque ouverte qui épouse le crâne et les cheveux (+16 mm), front dégagé
  au-dessus des sourcils, couvre-oreilles, bord caoutchouc, petite visière, aérations, bande centrale
  à la couleur de la voile, jugulaire. Le visage est **entièrement visible** (l'écran sombre devant
  les yeux est supprimé).
- **Cheveux** : la masse qui tombe est une nappe sculptée continue (bas irrégulier, léger évasement,
  mèches effilées en relief). Elle remplace le « rideau de tubes ». Les mèches du dessus sont plus
  fines, plus nombreuses, effilées, et partent du sommet. Sous le casque, les cheveux sortent
  naturellement sous le bord.
- Cockpit : posé sur les cuisses en vol, contre le ventre au sol.

Ces ajouts (casque et cheveux) s'appliquent aussi au corps procédural. Son corps et sa sellette ne
changent pas.

Validation : `node --check` OK ; eslint 0 erreur (1 avertissement préexistant : `expo` inutilisé) ;
rendus des 2 corps × debout / vol / virage / accélérateur / gonflage / atterrissage, plus le corps
procédural (non-régression) : voir `apercu-v18.png`. Accès de débogage : `window.__apercu`
(caméra, scène, pilote) et `pilote.userData.dbg`.
Limites : le slider « Longueur des bras » reste sans effet en mode FBX (longueurs du rig).
Licence des modèles fournis : toujours à vérifier.

## v19 — visage harmonieux : tête des modèles fournis

Retour utilisateur : « corrige le visage, il est laid ; visage harmonieux, inspire-toi de male_casual
et female_secretary ».

- En mode « Importé (FBX) », le pilote garde **le visage et la coiffure du modèle** (texture peinte
  d'origine : traits réguliers, yeux, barbe de l'homme, queue de cheval de la femme). Visage et corps
  ont ainsi le même style. La tête sculptée v16f est masquée dans ce mode.
- La tête du modèle **suit la pose** du preview (contre-inclinaison en vol, regard, roulis) : l'os de
  tête est conduit par la rotation de `teteG`, qui pivote à l'articulation réelle du cou.
- **Casque et casquette ajustés à la tête réelle** (`habillerTete`, code commun aux deux têtes) :
  - surface mesurée par lancers de rayons sur la tête du modèle, puis lissée (les facettes de la
    coiffure ne ressortent pas sur la coque) ;
  - plafond vers la nuque : la queue de cheval et l'évasement des cheveux sortent sous le bord ;
  - centre du crâne et ligne des yeux pris sur des repères anatomiques (front, menton, canon des
    yeux à mi-hauteur), parce que le volume de la coiffure faussait la boîte englobante ; bord avant
    au-dessus des sourcils : les yeux restent visibles.
- La casquette est maintenant une calotte ajustée avec une visière (avant : dimensions fixes,
  calotte flottante). Cela vaut pour les deux têtes.
- « Importé (FBX) » devient le **corps par défaut** à l'ouverture de la page.

Validation : `node --check` OK ; eslint 0 erreur ; rendus casque / casquette / sans casque /
lunettes × 2 modèles, vol et debout, plus le corps procédural (non-régression) : voir `apercu-v19.png`.
Limites : en mode FBX, les couleurs Peau et Cheveux et le choix de coiffure n'agissent pas (ce sont
le visage et la coiffure du modèle). Le corps procédural garde la tête sculptée v16f.

## v20 — siège corrigé, garde-robe, couvre-chefs, style « Aventurière »

Retours utilisateur : « la femme passe à travers le siège » ; style de la femme largement inspiré de
Kim Possible ; série d'accessoires (casques dont un inspiré du TSG Pass Pro 2.0 marqué « NPB »,
casquettes, bonnets, vestes, tee-shirts, pulls, pantalons, pantacourts, shorts, chaussures), en
plusieurs couleurs.

**Siège (mesuré : 0 sommet de jambe sous l'assise, 2 corps × 10 scénarios de vol)**
- Cause principale : chez la femme, le rayon qui mesurait le dos au niveau du bassin traversait un
  trou du gabarit et touchait le *devant* du corps. L'assise était avancée de 20 cm, sous les genoux.
  On prend maintenant plusieurs rayons, le plus en arrière, avec un garde-fou à 80 mm derrière la hanche.
- Cuisses posées **le long de l'assise** (repère du buste, qui bascule avec le dossier et
  l'accélérateur). L'accélérateur ouvre le genou au lieu de faire plonger la cuisse. Assise
  ramenée à 36 cm (les genoux dépassent du bord).
- Jupe d'origine de la femme resserrée en jambes de pantalon (95 → 70 mm autour de l'axe de la
  cuisse) ; fondu du genou élargi (±60 mm) : l'arrière du genou ne pivote plus sous la cuisse.

**Garde-robe (corps importé)** — menus Haut / Bas / Chaussures / Couvre-chef, couleurs Haut / Bas /
Chaussures / Couvre-chef / Cheveux, préréglages de tenue.
- Hauts : veste zippée (col montant + fermeture éclair posée sur le torse), pull col roulé (maille),
  tee-shirt (manches courtes + revers), haut court col montant (ventre découvert).
- Bas : pantalon, cargo (toile + poches sur les cuisses), pantacourt, short (revers).
- Découpe **exacte** des vêtements : chaque triangle est coupé le long de la ligne de coupe (champ
  affine par sommet, le long de la chaîne hanche→genou→cheville ou depuis l'épaule) → bord droit.
  Revers mesurés sur le maillage (intersection des arêtes avec la coupe : centre, axe et rayon
  réels — le modèle est trop peu dense pour avoir des sommets pile à la coupe) et **accrochés à l'os
  du modèle** (ils suivent exactement la peau, dans toutes les poses).
- Peau découverte : teint moyen du visage du modèle (raccord harmonieux).
- Correctif couleurs : les couleurs peintes étaient écrites en linéaire dans une texture sRGB (trop
  sombres et trop saturées) ; conversion sRGB + albédo de tissu aligné sur les pièces 3D.
- Chaussures : rando montantes, baskets (semelle blanche, liseré, bout renforcé), bottines (cuir,
  zip latéral) ; couleur au choix.

**Couvre-chefs** (sur la tête réelle, coques rigides sur ellipsoïde ajusté et lissé)
- Casque ouvert (v18), en couleur au choix.
- **Casque intégral « NPB »** inspiré du TSG Pass Pro 2.0 (casque intégral de descente : coque lisse
  profilée en goutte, mentonnière enveloppante, grand écran fumé intégré avec joint, aérations
  nasales, fentes d'oreilles, aérations hautes) ; logos « NPB » sur les flancs et à l'arrière
  (pas de marque TSG).
- Casquette ajustée, casquette à l'envers, bonnet, bonnet à pompon.

**Cheveux** : « Teindre les cheveux » recolore la coiffure du modèle (séparation géométrique
visage/coiffure — blond et peau ont des teintes trop proches —, plus la couleur pour les zones
sombres et la barbe) ; « Coiffure : Longue » ajoute une chevelure longue posée sur la coiffure du
modèle.

**Préréglage « Aventurière (mission) »** : inspiré de la tenue de mission d'une héroïne de dessin
animé — haut noir court à col montant, cargo vert olive à poches, gants et bottines noirs, longs
cheveux auburn. C'est une inspiration de style : ni le nom, ni le visage, ni le logo du personnage
ne sont repris. Autres préréglages : Pilote classique, Été, Hiver, Descente (intégral).

Validation : `node --check` OK ; eslint 0 erreur ; pénétration de l'assise 0 sommet (femme et
homme, vol neutre / virages / accélérateur / roulis / combinés, avec les préréglages) ; rendus :
voir `apercu-v20.png`.
Limites : hauts et bas variables seulement sur le corps importé (le corps procédural garde sa
tenue, mais profite des chaussures et couvre-chefs) ; le pantacourt de l'homme suit l'évasement de
son jean d'origine.

## v21 — casque NPB Aéro 2.0, sellettes selon la pratique, instrument porté, catalogue boutique

Retours utilisateur : casque NPB d'après 5 photos du TSG Pass Pro 2.0 (coloris de la boutique), autres
modèles et coloris = articles distincts de la boutique, rangés par catégories ; l'instrument sur les
genoux doit bouger ; différentes sellettes selon la pratique.

**Casque NPB Aéro 2.0** (`tetiere=npbAero`) — inspiré des photos, sans marque TSG :
- Coque satinée (matériau à reflet doux) en **goutte** : la queue est un déplacement vers l'arrière
  seulement (un gonflement radial donnait une silhouette en champignon).
- Grand écran enveloppant sur deux **pivots** ronds (disque sombre, bague transparente, « NPB »),
  liseré clair intérieur, joint sombre, onglet de verrouillage.
- Mentonnière avec **4 aérations obliques**, bouton et fente d'oreille, arête latérale.
- Gros **« NPB »** sur la mentonnière, écusson + « NPB » + « AÉRO 2.0 » à l'arrière.
- Écran au choix (articles « Écrans ») : miroir argent, miroir bleu iridium, fumé, clair (visage visible).
- Coloris : la page de la boutique indiquée a refusé la lecture automatique (erreur 429) ; coloris pris
  des fiches revendeurs du casque de référence : menthe, noir, olive, rouge doux, jaune acide (satinés)
  + propositions : blanc, orange, lilas, bleu nuit.

**Autres casques** : casque bol skate (nouveau : sans couvre-oreilles, aérations rondes) ; casque
ouvert et intégral classique conservés.

**Sellettes selon la pratique** (`sellette=`, couleur au choix) — les 4 styles du jeu + 1 nouveau :
école/loisir (std), hike & fly (légère : panneau dorsal étroit, sans mousse ni flancs), confort
airbag (coussin sous l'assise + dans le dos), cross (cocon : fuseau autour des jambes recalculé à
chaque image + carénage arrière ; jambes allongées, pieds dans le cocon), **acro** (nouveau : grosse
protection dorsale, 2 conteneurs de secours ventraux à poignée rouge).
Pénétration de l'assise re-mesurée : 0 sommet (cocon, légère + accélérateur, acro + virage, airbag + roulis).

**Instrument porté par les cuisses** : cockpit + vario + radio posés au milieu des deux cuisses
(55 % de leur longueur), normale = « haut » du pilote rabattu perpendiculairement aux cuisses, deux
sangles vers les mousquetons ; sur le cocon, posé sur le fuseau. Mesure : 115 mm au-dessus du milieu
des cuisses dans tous les cas (neutre, accélérateur, virage) — il suit l'accélérateur et les virages.

**Catalogue boutique** (`tools/catalogue/catalogue_boutique.py`, source unique) → 7 catégories,
24 modèles, 139 articles (modèle × coloris, identifiants `clé_coloris` comme `ShopCatalog` du jeu) :
- `catalogue-boutique.json` (injecté dans la page : panneau « Boutique », un clic = équiper),
- `CATALOGUE-BOUTIQUE.md` (tableau lisible),
- `ClothingRange.propositions.cs.txt` (lignes au format de `Sim/Items/ClothingRange.cs`, **non
  compilées** : nouveaux `ClothingStyle` et emplacement `Headwear` à créer dans le jeu).
Les modèles « en jeu » reprennent les clés, prix et poids existants ; les autres sont marqués « nouveau ».
Captures : `apercu-v21.png`, `apercu-v21-boutique.png`.
