# Pilote amélioré — intégration de la proposition (PR #5) dans le jeu Unity

> **Résumé.** La proposition du dossier `proposition/` (PR GitHub #5, branche `vibe/pilote-ameliore-6fd221`) était écrite contre
> l'ancien `PilotRig.cs` de la v26 et n'avait jamais été intégrée. Depuis, le jeu a refait une bonne partie autrement (v28 à v34 : visage
> sculpté, yeux, casque NPB intégral, sellettes par pratique, tenue de Jimena Julez, gants à doigts, FPV du chantier 10). Cette passe
> **n'a donc porté que ce qui manquait**, en gardant la meilleure des deux versions. Tout était procédural ; **depuis la décision client du 2026-12-14, le corps (buste, bras, jambes, vêtements, chaussures et tête) est celui des deux FBX fournis** (§ 5).
> Fichiers : `Game/Paraglider/PilotRig.cs`, `Sim/Pilot/PilotLook.cs`, `PilotHandPath.cs`, `PilotLegPose.cs`, tests
> `sim-tests/PilotAmelioreTests.cs`, bancs `Editor/Captures/PilotAllocBench.cs`, `PilotHandsCaptures.cs`, `PilotLookCaptures.cs`.

## 1. Inventaire : proposition → état du jeu

Légende : **déjà** = existe dans le jeu (souvent mieux) ; **partiel** = existe en partie ; **porté** = fait dans cette passe ;
**à porter** = reste à faire (décision ou chantier) ; **obsolète** = ne s'applique plus (aperçu HTML seulement, ou remplacé).

| # | Élément de la proposition | État | Détail |
|---|---|---|---|
| 1 | Yeux (blanc, iris) | **déjà** | `EyesKit` (v32) : blanc, iris, pupille, paupières sculptées sur la forme de la tête (`HeadModel`) ; plus abouti que les deux ellipsoïdes du patch. Couleur : `SetEyeColour`. |
| 2 | `PilotMorphology` + `SetMorphology` | **porté** | carrure 0,85–1,20 et bras 0,94–1,06 ; jambes inchangées (pieds ancrés au sol). Pur : `Sim/Pilot/PilotLook.cs`. |
| 3 | `PilotHair` + `SetHairStyle` | **porté (adapté)** | la chevelure du jeu est un « drapé » (v32 passe 2) : courte = calotte seule (défaut Homme, inchangé), mi-longue = jusqu'aux épaules, longue = milieu du dos (défaut Femme et Jimena, inchangés). |
| 4 | `SetAppearance(skin, hair)` | **porté (adapté)** | recolore les matériaux partagés `Skin`, `Lips`, `HairStreak` sur place, sans reconstruction. La couleur de Jimena (`HairOverride`) reste prioritaire. |
| 5 | Cache de maillages partagés (`SharedMesh`) | **porté** | `KeyedCache<Mesh>` (pur, testé) ; clé = configuration complète de `BuildParts` + nom de pièce + rang. Les maillages déformés par instance (chevelure pliée au vent) restent propres au pilote. Voir § 3. |
| 6 | Zéro allocation par image dans `ApplyPose` | **porté** | tampons réutilisés (`_arms`, `_holds`, `_carabsBuf`, `_shifts`, `_ex`), tri par insertion à la place du délégué. Voir § 3. |
| 7 | Mains détaillées (paume, 4 doigts « dernière phalange », pouce, poignée visible) | **déjà** | `BuildGlove` (v32) : paume, 4 doigts bouclés autour de la poignée (rayon 2,5 cm), pouce, poignée de frein objet à part (`ShowBrakeHandles`) ; Jimena : gants sans doigts. Constantes factorisées dans `PilotHandGeometry` (testées). |
| 8 | Main soudée à l'avant-bras | **déjà** | le poignet est le bout de l'IK (`SolveIK` clampé) : `_hand.localPosition = wrist`, aucun écart. |
| 9 | Paume vers l'intérieur, poing vertical, pouce en haut | **déjà** | vecteur « dos de la main » de la v26 ; le poignet s'articule en plus à la traction (**porté**, 10° à 100 %, proposition v14). |
| 10 | Course des mains d'après les références | **déjà (fusionné)** | voir § 2. La proposition finale (v8) met les mains aux épaules à 0 % et près des hanches à 100 % (v7 « hanches à 0 % » a été corrigée en v8) : c'est la trajectoire du jeu (client + chantier 10). Fusion : **arc FPV conservé**, micro-corrections ≤ 0,5 cm **portées**. |
| 11 | Micro-corrections de pilotage des mains (±1 cm) | **porté (réduit)** | ≤ 0,5 cm (le banc exige 2 cm de dégagement) : `PilotHandPath.Micro`. |
| 12 | Coudes rentrés / pôles IK | **obsolète** | le jeu résout le coude par **dégagement ≥ 3 cm** aux élévateurs et freins (`SolveElbow`), plus fiable que des pôles fixes ; il préfère déjà coudes bas et écartés. |
| 13 | Buste droit (12°) d'après photos | **obsolète** | `ReclineDeg` 18° est le réglage client (réf. 42) et du cadrage FPV ; non modifié. |
| 14 | Chevilles croisées au repos | **porté** | `PilotLegPose` : écart garanti 0,15 à 0,234 m, pied droit posé 2,8 cm plus haut. |
| 15 | Jambes pendantes vivantes (balancement 3 cm) | **porté** | horloge `PoseTime` (avancée par `AdvanceGait`). |
| 16 | Croisement de la jambe intérieure en virage (v10–v14) | **porté** | formules ancrées sur le pied extérieur ; atténué à l'accélérateur ; **coupé dans un carénage** (cocon, course : le fuseau est fixe). Audit § 4. |
| 17 | Orientation des bottes le long du tibia, pied qui pend au croisement (v13) | **porté** | axe latéral projeté sur le tibia de la jambe. (Le bug « bottes inversées » v9 n'existait que dans l'aperçu HTML.) |
| 18 | Clignement des yeux | **à porter** | les paupières du jeu sont fixes dans le maillage de la tête ; il faut un maillage de paupières mobile (petit chantier visage). |
| 19 | Ondulation du buste ±1,2° | **porté** | `ReclineDeg` + 1,2°·sin(0,8·t) en vol. |
| 20 | Bassin actif, lissage exponentiel des commandes | **à porter** | le lissage existe côté simulation (`GliderSimAdapter`) ; le transfert d'appui du bassin (5 cm, 5°) n'est pas reproduit (risque FPV, décision). |
| 21 | Marche 1 : enveloppe skinnée (`PeauSkinee`) | **à porter** | opt-in de la proposition ; incompatible tel quel avec le cache (clones par instance) et avec `SmoothSeams` ; à reprendre avec l'import FBX (§ 5). |
| 22 | Rendu « GTA » de l'aperçu (éclairage 3 points, bloom, peau à pores) | **obsolète** | Three.js uniquement ; le jeu a ses matériaux URP (peau sans grain en v32 sur retour client). |
| 23 | Visage sculpté Loomis / v16 à v19 | **déjà** | `HeadModel` (v32), refait indépendamment. |
| 24 | Corps importé FBX (v17 à v20) | **porté (agent 1, 2026-12-14)** | corps unique du pilote, homme et femme : § 5. |
| 25 | Casque NPB Aéro 2.0 (v21) | **déjà** | intégral NPB v33 (coque satinée, aérations, écran, « NPB »), coloris joueur. Écrans interchangeables : écart boutique (§ 6). |
| 26 | Sellettes selon la pratique (v21) | **déjà / partiel** | école, hike & fly, airbag, cocon, course : faites ; **acro** : écart boutique (§ 6), dépend du chantier acro. |
| 27 | Instrument porté par les cuisses (v21) | **partiel** | le cockpit suit la sellette et l'accélérateur ; pas posé sur les cuisses. Non porté : les suspentes de frein et `CockpitLeft/Right` (FPV) en dépendent ; à décider avec le client. |
| 28 | Siège corrigé / pénétration de l'assise (v20) | **déjà** | assise v33 (`PlaceWornHarness`, sellette visible au sol). |
| 29 | Style « Aventurière » (v20) | **déjà** | c'est Jimena Julez (v30 à v33). |
| 30 | Catalogue boutique (v21) | **écarts listés** | § 6, rien ajouté sans décision client. |
| 31 | Contrat d'orientation (G = −x, D = +x) | **déjà** | le rig suit déjà ce repère (`side = −1` = gauche). |

**Chiffres** : 31 lignes — **8 déjà faites** (1, 7, 8, 23, 25, 28, 29, 31), **11 portées** (2 à 6, 11, 14 à 17, 19), **4 partielles ou fusionnées** (9, 10, 26, 27),
**3 à porter** (18, 20, 21), **3 obsolètes** (12, 13, 22), **2 hors portage** : FBX (24, décision et plan § 5) et catalogue (30, écarts § 6).

## 2. Mains : fusion de la proposition et de la trajectoire FPV du jour

Le jeu avait déjà tout l'essentiel (rappel : gant à doigts refermés sur la poignée, pouce, poignée visible, poignet = bout de l'IK). Les valeurs
sont dans le repère de la sellette (x côté, y haut, z avant). Comparaison avec les valeurs finales de `apercu-pilote.html` (v8, repère du buste) :

| Frein | HTML (repère du buste, origine au bassin) | Jeu (repère du pilote, mesuré par `PilotHandsCaptures`) |
|---|---|---|
| 0 % | x 0,26 ; y 0,46 ; z 0,28 | x 0,24 ; y 0,80 ; z 0,05 (≈ 0,45 au-dessus du bassin) |
| 30 % | — | x 0,34 ; y 0,68 ; z 0,23 |
| 60 % | — | x 0,38 ; y 0,55 ; z 0,28 |
| 100 % | x 0,21 ; y 0,06 ; z 0,20 | x 0,31 ; y 0,38 ; z 0,15 (≈ 0,02 au-dessus du bassin) |

Course de descente : 40 cm (HTML) contre 42 cm (jeu) ; le poing du jeu est plus en retrait à 0 % (la ligne part de la poulie C) mais passe plus en avant au milieu (arc FPV).
Mesures identiques avant et après le portage (écarts ≤ 3 mm : micro-corrections).

Trajectoire du jeu conservée : lerp haut → hanche **plus un arc** `sin(π·b)` (+10 cm vers l'extérieur, +18 cm vers l'avant au milieu de la course) pour que les poings
restent dans le cadre en FPV à 0/30/60 %. Constantes désormais dans `Sim/Pilot/PilotHandPath.cs` (pur, testé : descente monotone, poing toujours devant, symétrie,
0 % = poitrine, 100 % = hanche, arc nul aux extrémités). Ajouts : micro-corrections ≤ 0,5 cm et poignet qui s'enroule de 10° à 100 %.

## 3. Mesures

| Mesure | Avant | Après |
|---|---|---|
| Maillages pour 8 pilotes identiques (banc `PilotAllocBench`) | 208 pièces = 208 maillages | 208 pièces = **26 maillages** (cache : 182 accès réussis, 26 constructions) |
| Allocations dans `ApplyPose`, assis (30 000 images) | 4 passages du ramasse-miettes ≈ 7 Ko / image | **0 passage** (< 2,8 Ko / image, borne de la méthode) |
| Variantes (cache) | — | morphologie : +26 maillages ; coiffure longue/mi-longue : +26 chacune ; coiffure courte = défaut Homme (0) |

Limites honnêtes. (1) Dans l'éditeur Mono, aucun compteur d'octets exact n'est disponible : le banc compte les passages du ramasse-miettes pendant 30 000 images et
les convertit avec un étalonnage ; « 0 passage » est donc une borne haute, pas un zéro absolu. Le code source ne contient plus d'allocation dans `ApplyPose`
(avant : ≈ 50 listes dans `AddHeld`, trois tableaux d'IK, un tableau de décalages). (2) Le cache économise la **mémoire** et le `ToMesh` + `SmoothSeams`, pas la
construction des `MeshKit` (calculés avant l'appel) : le gain CPU à la création reste partiel. (3) Une configuration abandonnée reste dans le cache :
`PilotRig.ClearMeshCache()` le vide. (4) `ApplyPose` est cher (≈ 2 ms par pilote en éditeur, résolution des coudes) : hors périmètre, à profiler.

## 4. Jambes : preuve numérique

`sim-tests/PilotAmelioreTests.cs`, `LegsNeverCollide` : capsules coniques (cuisse 0,084 → 0,058 ; tibia 0,056 → 0,044 ; botte 0,058), IK identique à `SolveIK`,
**5 200 cas** (5 accélérateurs × 5 roulis × 13 dissymétries × 16 phases de balancement), **0 collision, pire marge 2,2 cm**. Dans un carénage (cocon, course) les formules
sont coupées (`relax = 0` : position d'origine exacte, test dédié).

## 5. Corps FBX (agent 1/3, 2026-12-14) : import et corps

**Décision client du 2026-12-14.** `male_casual.fbx` + `man_tex.png` et `female_secretary.fbx` + `secretary_tex.png` (libres de droits, `docs/CREDITS.md`) sont
le **seul pilote** du jeu. Le choix Homme / Femme de la création du pilote (`PilotCreation`, `PilotRig.SetSex`) sélectionne le corps FBX correspondant. Le corps, ses
vêtements, ses chaussures (bottes) et sa tête (visage et coiffure du modèle) remplacent les éléments procéduraux ; restent ceux du jeu (pour l'agent 2) : casque, lunettes,
sellette et ses sangles, gants (attachés au poignet), élévateurs, instruments. **Repli** : `PilotBodyFbx.Enabled = false` (ou assets absents) → corps procédural d'avant ;
`PilotRig.SetFbxBody(bool)` bascule à chaud, les captures « avant » utilisent `-fbx off`.

**Import (reproductible).** Dossier `Assets/Art/Pilot/Resources/PilotBodies/` (Resources : chargé par `Resources.Load`, pas de référence de scène). `Editor/PilotBodyImport.cs`
(`AssetPostprocessor`, `GetVersion` à augmenter si les réglages changent) : rig **Generic** (les os sont pilotés à la main, aucun Animator : il n'y a ni contrôleur ni animation), animations,
matériaux, caméras, lumières et blendshapes non importés, `optimizeGameObjects` faux (tous les os accessibles par nom), maillage lisible (scindé au premier chargement), échelle du fichier
conservée ; textures 256 × 256 → max 1024, compressées, mipmaps. Poids : FBX 98 Ko + 102 Ko, PNG 115 Ko + 83 Ko (bien moins après compression des textures) ; 779 et 763 sommets, 952 et 932 triangles.
Matériau : URP Lit double face (`GliderMaterials.Textured`, clé `PilotFbx<sexe>`) : double face pour que le haut du cou ouvert ne disparaisse pas vu de l'intérieur en FPV.
Pièges du rig traités : Armature femme à l'échelle 100 et rotation X −90° (les os sont lus en repère monde ; limites de la peau posées à la main, `localBounds` 2,6 m) ; noms mixtes
(`shin.L` chez les deux, `hips`/`pelvis`, `shoulder.L`/`shoulder_left`) : table pure `Sim/Pilot/PilotBodyRig.cs`.

**Pilotage** (`Game/Paraglider/PilotBodyFbx.cs`, appelé par `PilotRig.ApplyPose` et `ApplySeatedPose`). Retargeting de la proposition v17 : bassin posé (la hanche du rig est le point de pose, rotation de la sellette),
colonne (moitié au milieu, thorax à l'inclinaison du buste), tête (regard) ; les **épaules et les hanches de la pose sont les articulations réelles du rig** ; les membres sont conduits en **orientation seulement**
(arc le plus court entre la direction de repos de l'os et la direction articulation → articulation), les positions des os enfants en découlent ; l'IK de la pose (épaule → coude → poignet, hanche → genou → cheville) tourne
aux **longueurs naturelles du rig** (`Thigh`, `Shin`, `UpperArm`, `Forearm` deviennent variables). Les relais `UpperArm*`, `Forearm*`, `Hand*`, `Thigh*`, `Shin*`, `Foot*` restent des Transform vides qui portent les articulations posées
(BodyCaptures, GripLeft/Right et le reste du code ne changent pas). Calage de la taille (pur, testé : `PilotBodyRig.Fit`) : homme à l'échelle 1, femme 1,04 ; jambes étirées de 2,7 % (homme) et 11,7 % (femme, os de pied sans étirement)
pour que le pied touche le sol quand la hanche est à 0,95 m ; hauteur de cheville du modèle (8,4 cm ; 12,1 cm, talons) à la place des 9 cm de la botte. Réglages d'ajustement mesurés (`PilotBodyRig`) : bras × 1,10 (homme) / 1,12 (femme) (bras de modèle
plus courts : 0,515 m et 0,489 m contre 0,57 m), thorax rehaussé de 6 cm (homme) / 4 cm (femme) : les épaules du rig sont à 52 cm des hanches, celles des modèles à 46 et 48 cm, et le haut du bras tombait sur le pied des élévateurs
(dégagement de 0 cm au sol ; 4 cm après le correctif).

**Maillage.** Scindé une fois par sexe (`PilotBodyFbx.SplitMesh`, cache statique) en **corps** (sans les triangles de la main : les gants du jeu les remplacent) et **tête + cou** (masqué en vue 1re personne par le même
mécanisme que l'ancienne tête : `HeadRenderers`, ombre conservée). Deux peaux par pilote, 2 maillages partagés par sexe, 872 triangles de peau par pilote, 25 os.

**Tête : celle du modèle** (utilisable : visage peint cohérent avec le corps, coiffure et queue de cheval). Le visage, les yeux, les lèvres, les sourcils, les cheveux procéduraux (et la longue chevelure pliée au vent) ne sont plus construits ; le casque, les lunettes
et la jugulaire restent procéduraux et se calent sur le visage du modèle (l'œil du modèle tombe sur l'œil de la tête du jeu, `PilotBodyFbx.HeadAttach`). Conséquence : `SetHairStyle`, `SetAppearance` (cheveux, peau) et `SetEyeColour` n'ont plus d'effet visible en mode FBX.
**Caméra 1re personne inchangée** (même position que le chantier 10, poings dans le cadre à l'identique) : la tête affichée n'est pas celle de la caméra.

**Morphologie.** `Limbs` (longueur des bras) s'applique en échelle d'os ; **`Build` (carrure) n'est pas appliquée** (une échelle d'os non uniforme cisaillerait les bras et la tête qui tournent par rapport à la colonne ; à traiter avec la tenue, agent 2/3).
Le cache de maillages ignore désormais la coiffure et la morphologie en mode FBX (une seule clé).

**Mesures.** (Éditeur Mono, `PilotAllocBench`.) 8 pilotes identiques : **104 pièces, 13 maillages** (avant : 208 pièces, 26) + 16 peaux, 2 maillages de peau ; `ApplyPose` : **0 passage du ramasse-miettes en 30 000 images** (< 3,6 Ko / image, borne de la méthode)
dans les quatre cas, comme avant ; coût d'`ApplyPose` mesuré : 4,4 à 5,6 ms (éditeur, résolution des coudes comprise), contre ≈ 2 ms avant : à profiler en build (la conduite des os ajoute des conversions repère pilote → monde).
Triangles (pièces + `V32PilotCaptures`) : 32 346 avant (tête sculptée 10 600 comprise) → 12 286 de pièces + 872 de peau.

**Contraintes tenues / écarts.**
- FPV (`FpvCaptures`, homme et femme) : poings visibles à 0 / 30 / 60 % comme avant (y = 0,12 / 0,22 / 0,23), œil–corps ≥ 27 cm, aucune traversée.
- `BodyCaptures` : la mesure se fait désormais sur la **peau réelle** (BakeMesh, 10 points par triangle) et non sur des capsules. Au sol et en gonflage : toutes les phases ≥ 2 cm (homme ≥ 2,1 cm, femme ≥ 4,6 cm). **En vol, quatre phases restent sous 2 cm** chez l'homme
  (`vol_frein30_gauche/droite` : avant-bras contre un élévateur, 0,4 à 0,6 cm ; `vol_frein100_gauche` : −0,9 cm ; `vol_acceleration` : le pied contre la drisse d'accélérateur, 1,0 cm) et deux chez la femme (`vol_frein100_gauche` −0,9 cm, `vol_acceleration` 1,1 cm).
  Cause : épaules et avant-bras du modèle plus épais que les capsules sur lesquelles l'IK règle le dégagement ; augmenter les rayons du solveur de coude (0,08 / 0,064) n'a rien changé : il faut régler la position du haut du corps assis (`ShoulderYSeat`) ou la trajectoire des mains en vol. **À traiter par l'agent 2.**
- `Torso` : seules les sangles de la sellette (bretelles, sangle de poitrine, boucle, radio) sont gardées ; veste, zip, coutures, collet, sur-vêtements (`Softshell`), pantalon, chaussures, bassin procéduraux ne sont plus construits : les choix de veste / pantalon / chaussures / sur-vêtement de la boutique n'ont donc plus d'effet visuel (couleurs comprises) tant que l'agent 2 n'a pas repris la tenue. Jimena (`CharacterLook`) prend le corps femme.
- Hors boucle de jeu (captures de l'éditeur), la peau GPU n'est pas recalculée entre deux poses : `ParagliderCaptures.Render` fige chaque peau (BakeMesh) le temps du rendu (`PilotBodyFbx.AlwaysSkin`).
- Les sangles de la sellette sont posées sur la surface du torse procédural : légers écarts avec le thorax du modèle.

**Pour l'agent 2 (tenues, sellette, gants, bottes, personnalisation).** Le modèle est une seule texture par sexe (atlas 256², UV dans les images `man_tex.png` / `secretary_tex.png`) : recoloration par code = repeindre l'atlas par zone (haut, bas, peau, chaussures : les triangles se
classent par os dominant, voir `SplitMesh`) ; la peau lit `PilotBodyFbx.BodyRenderer` / `HeadRenderer`. Gants : `_hand[i]` (procédural) est posé au poignet exact du rig ; les triangles de main du modèle sont retirés, l'avant-bras est ouvert au poignet (le manchon du gant le couvre). Bottes : celles du modèle
(chaussures, talons pour la femme) ; une botte procédurale demanderait de retirer les triangles de pied (`IsHandBone` fait déjà le même travail pour les mains). Sellette : points de pose = articulations du rig (hanche = point d'assise), thorax rehaussé (`PilotBodyRig.ChestRaise`) ; l'assise et le dossier n'ont pas bougé.
Noms et correspondance des os : `Sim/Pilot/PilotBodyRig.cs` (tests `sim-tests/PilotBodyFbxTests.cs`).

**Reste à faire.** En FPV, le haut du cou du modèle (calotte de peau) apparaît au bas du cadre ; carrure (`Build`) ; dégagement en vol (ci-dessus) ; profiler le coût d'`ApplyPose` en build (Mono éditeur : 4,4 ms) et LOD des pilotes lointains (peau seule sans conduite fine) ; casque ouvert / intégral ajusté par lancers de rayons sur la tête réelle (aujourd'hui calage par l'œil, correct à l'œil nu) ; build WebGL à vérifier sur machine (taille des assets ≈ 0,4 Mo).

## 5 bis. Tenue de vol et personnalisation sur le corps FBX (agent 2/3, 2026-12-14)

**Décision client.** Le corps et le visage des FBX restent ; leurs vêtements de ville (jupe, talons hauts, jean, baskets) deviennent une **tenue de vol / de randonnée** : pantalon long, veste à manches longues, chaussures de randonnée,
pour l'homme comme pour la femme. La boutique propose ensuite des tenues, des coloris et des chaussures qui se VOIENT sur le corps.

**Mécanisme (`Sim/Pilot/PilotAtlas.cs`, pur, `sim-tests/PilotAtlasTests.cs` ; `PilotBodyFbx`).**
- *Zones de l'atlas.* Chaque triangle du modèle est classé par os dominant (vote des trois sommets) : haut (colonne, thorax, épaules), manches (haut du bras), avant-bras, bassin (haut ou bas : par la couleur du texel, ou par une coupe horizontale
  chez la femme, qui évite l'ourlet en dents de scie du chemisier), jambes (cuisse haute, cuisse basse, tibia haut, tibia bas), tête (peau ou cheveux : cheveux = triangles du crâne au-dessus de 80 % de la hauteur de tête ou à l'arrière).
  Les triangles sont rastérisés dans l'espace UV (tolérance d'un demi-pixel, dilatation de 2 pixels contre les saignements de mip) : une carte de zones 256 × 256 par sexe, calculée une fois.
- *Cuisson.* Pour chaque pixel d'une zone, on garde la **luminance d'origine** (plis, ombres peintes ; manches et jambes presque à plat, 12 %) et on remplace la teinte par celle du choix : `PilotAtlas.Bake`. La peau du col reste de la peau (la teinte de peau du réglage s'y applique),
  le col du chemisier sur le cou prend la couleur du haut.
- *Cache.* **Une texture par combinaison** (haut, bas, rapport de peau, cheveux, parties nues), clé en octets ; cuite une fois (RGBA32 256², 0,35 Mo avec mips), jamais par image ; au plus 40 combinaisons gardées, les plus anciennes inutilisées sont détruites.
  Les trois réglages d'une tenue (veste, pantalon, peau) arrivent par trois appels : un compteur les regroupe et la cuisson a lieu à la pose suivante (une cuisson par tenue finale).
  L'atlas devient lisible (non compressé, `PilotBodyImport` v3).
- *Chaussures.* Les triangles de chaussure du modèle (pied, orteils, talons) sont retirés **sous la cheville** (à moins de 2 cm au-dessus : ce qui monte plus haut, col ou sangle, reste et prend la couleur du pantalon : la jambe descend sans espace jusque dans la botte). Les chaussures sont celles du jeu
  (`BuildBoot`, formes et couleurs de la boutique, alignées sur le pied du rig) ; le calage de taille utilise la cheville de 9 cm de ces bottes (`PilotBodyRig.BootAnkle` : jambes de la femme étirées de 16,5 % au lieu de 11,7 %).
- *Parties nues.* Tee-shirt : avant-bras à la couleur de la peau ; pantacourt : bas des tibias ; short : cuisses basses et tibias (mêmes zones, peintes en couleur de peau du pilote).
- *Veste.* Détails posés sur la surface MESURÉE du buste du modèle (ellipse par tranche de 2 cm, `PilotBodyFbx.TorsoZ`) : fermeture, poches de poitrine, col montant (alpine, pro) ou roulé (pull). Le sur-vêtement (coupe-vent, softshell, doudoune) est un **gilet sans manches repeint sur le buste** (zone Top de l'atlas : flancs et dos compris, manches à la couleur de la veste) : plus de coque flottante (une première version à coque procédurale faisait un « tablier » devant le buste). Les trois modèles ne diffèrent que par la couleur sur le corps FBX.

**Ce qui marche (vu en captures).** Couleur de la veste et du pantalon (homme et femme), des chaussures (bottes du jeu), teinte de peau (visage et cou), teinte des cheveux (crâne, queue de cheval), tee-shirt, pantacourt, short, pull, forme des chaussures, sur-vêtements,
veste alpine / pro (col, poches). **Ne marche pas / documenté.** `SetHairStyle` (longueur de cheveux) et `SetEyeColour` : la coiffure est celle du modèle, seule sa couleur change ; les cheveux de la femme (blond) prennent la couleur avec leur luminance : un noir profond reste un peu plus clair.
Casquettes, bonnets, tour de cou : ajoutés par l'agent 3/3 (§ 5 ter). Pantalon cargo / technique : seules les couleurs changent sur la jambe du modèle (poches et panneaux de genou procéduraux non reportés). Pas de filtre de sexe dans la boutique : tous les articles vont aux deux corps (la coupe suit le corps : épaules, hanches).

**Carrure (`Build`).** Non appliquée, volontairement : une échelle d'os non uniforme cisaille les bras et la tête qui tournent par rapport à la colonne. La solution sans cisaillement est une déformation du **maillage au repos** (comme l'amincissement des bras ci-dessous, avant le skinning) ;
un réglage d'interface de carrure n'existe pas encore (décision client) : non implémentée ici, la mécanique est prête (`PilotBodyFbx.SlimArms`).

**Sellette et sangles.** Bretelles, sangle de poitrine, boucle et radio se posent sur la surface mesurée du buste (devant, derrière, haut des épaules à ±8-16 cm de l'axe) : plus d'écart avec le thorax du modèle (+1,2 cm de garde sur la peau). Les sellettes par pratique sont inchangées.

**Boutique (contenu).** Catalogue existant (`ClothingRange`) : vestes std / alpine / pro / **pull à col roulé** / **tee-shirt** (6 coloris, lilas ajouté) ; pantalons std / rando / tech / **pantacourt** / **short** (5 coloris : sable, noir) ; chaussures hautes / basses / rando / **bottines** (5 coloris : gris, sable) ;
sur-vêtements (5 coloris : bordeaux, olive). Tous les articles vont aux deux corps ; la coupe suit le corps (pas de filtre de sexe ; casquettes, bonnets et tour de cou : § 5 ter). L'aperçu 3D de la boutique passe par les mêmes setters (`GearPreview` → `PilotRig.SetGear*`) : il montre donc la tenue sur le corps FBX.
Pas de talons ni de jupe en vol : la jupe du modèle est repeinte en pantalon (coupe horizontale), les talons sont retirés.

**Mesures (BodyCaptures, peau réelle + bottes et pièces du jeu, homme ET femme).** Sol, course, gonflage, relevé : toutes les phases ≥ 3,7 cm. En vol : accélérateur 2,7 / 2,8 cm (avant : 1,0 / 1,1), frein 30 % gauche et droite 2,3 / 4,4 cm (avant : 0,4 à 0,6), bras hauts 5,1 / 5,3, oreilles 5,1 / 4,7. **Reste une phase sous 2 cm : frein 100 % à gauche avec 60 % de roulis, −1,0 cm (homme, avant-bras gauche) et −0,9 cm (femme, avant-bras gauche) contre l'élévateur gauche** (avant : −0,9 / −0,9). Causes explorées :
l'épaule intérieure se rapproche de l'élévateur avec l'inclinaison du buste (rentrée dynamique de l'épaule, jusqu'à 8 cm à 60 % de roulis, `PilotBodyFbx.ShoulderTuck`, a réglé le haut du bras) ; l'avant-bras passe ensuite contre l'élévateur sans solution (la portée du bras est presque entièrement utilisée, main à la hanche). Leviers restants (décision client) : main à la hanche plus rentrée (`PilotHandPath.HipX`,
essayé à 0,26 : pire), moins d'inclinaison du buste en virage (`PilotRig.FbxLeanScale`, essayé à 0,55 : pire), ou accepter 1 cm de contact visuel à fond de frein et de roulis. Remèdes retenus : bras amincis dans le maillage (haut du bras 16 %, avant-bras 12 %, dessus de l'épaule 20 % de plus), épaules rentrées (−2 cm / −1,5 cm), pieds à l'accélérateur à ±8,8 cm.
**FPV** : la calotte de peau du bas du cou est dans le maillage de la tête (triangles centrés au niveau du bas du cou), masquée en 1re personne : elle n'apparaît plus (captures `fpv2_h/`, `fpv2_f/`) ; poings visibles à 0 / 30 / 60 % (y = 0,12 / 0,22 / 0,23 homme, 0,11 / 0,22 / 0,22 femme), œil–corps ≥ 27 cm.
**Coût d'`ApplyPose` (éditeur Mono, même exécution du banc, assis en vol, 30 000 images)** : **6,67 ms → 2,57 ms** par pilote avec le corps FBX (corps procédural, même banc : 1,46 ms). Cause : quand aucune position du coude ne tient la marge, la pose rejouait les six décalages de main (six résolutions complètes) à chaque image, ce que les bras plus épais du FBX déclenchent presque toujours ;
on rejoue désormais le décalage gagnant de l'image précédente, et la recherche complète une image sur 8. Sans effet mesurable : le tri des obstacles par bras (2,55 contre 2,54 ms, gardé, résultat identique) et la conduite des os (0,15 ms). Niveau de détail par la distance en plus (en jeu : 1 image sur 2 au-delà de 40 m, 4 au-delà de 120 m, 8 au-delà de 300 m ; jamais le pilote du joueur près de la caméra). Après correctif : gonflage 2,49, marche 1,96, grandes oreilles 2,18 ms ; 0 passage du ramasse-miettes en 30 000 images.

## 5 ter. Cheveux, couvre-chefs, tour de cou, tenue de Jimena Julez, frein 100 % (agent 3/3, 2026-12-15)

**Cheveux qui traversaient le casque (corrigé).** La coiffure du modèle (femme comme homme) sortait en dents de scie au-dessus de la coque procédurale. Règle pure (`Sim/Pilot/PilotHeadCover.cs`, `sim-tests/PilotHeadCoverTests.cs`) : chaque sommet de la tête
du modèle situé **au-dessus du bord de la coque** (latitude de l'ellipsoïde du casque, repère de la tête du jeu) et **en dehors** d'elle est ramené à 93 % de la coque ; ce qui est sous le bord (visage, nuque, queue de cheval) ne bouge pas. Les ellipsoïdes et les bords sont ceux de
`PilotRig.BuildHead` pour le casque bol, le casque ouvert (Jimena), le casque intégral NPB, la casquette et le bonnet (tableaux recopiés dans `PilotHeadCover`). `PilotBodyFbx.SetHeadCover` donne à la peau de la tête le maillage dérivé (un par couvre-chef et par sexe, partagé,
créé à la première demande ; 25 à 93 sommets déplacés selon le cas, 4 maillages de 780 sommets au plus : négligeable). Vérifié sur les trois casques et les deux corps (`scratchpad/fbx3/final/tete_*`). Reste visible, volontairement : les mèches **sous** le casque à l'arrière et sur la nuque.
Une première version limitée aux triangles de la zone « cheveux » de l'atlas laissait des mèches sombres aux tempes (triangles de peau texturés en cheveux) : la règle s'applique donc à tous les sommets de la tête au-dessus du bord.

**Boutique : couvre-chefs et tour de cou.** Deux emplacements ajoutés au catalogue (`ShopSlot.Headwear`, `ShopSlot.Neck`, avant `Accessory`, défauts « aucun » : sauvegardes anciennes inchangées, clés `headwear` et `neck`) et six formes (`ClothingStyle` : `HeadCap`, `HeadBeanie`, `HeadPompon`,
`NeckGaiter`, `NeckFleece`, plus les deux « aucun »). **Casquette** (10 pièces, 0,08 kg), **bonnet** (8, 0,07 kg), **bonnet à pompon** (12, 0,09 kg) : 6 coloris chacun ; **tour de cou fin** (6 pièces, 0,05 kg) et **polaire** (11, 0,09 kg, niveau Intermédiaire) : 6 coloris chacun. Même règle de prix que le reste
(un coloris de plus : 10 %, au moins 6 pièces), mêmes coloris pour l'homme et la femme (la coupe suit la tête). Écran Vêtements de la boutique (liste « Casque et couvre-chefs » : casque, couvre-chef, tour de cou) et menu Équipement (catégorie Casque). Compte du catalogue : 136 → **166** articles de vêtement
(+18 couvre-chefs, +12 tours de cou ; les deux « aucun » ne comptent pas). **Règle de port (cohérente et documentée) :** le **casque l'emporte en sellette** (vol, décollage : on vole casqué) ; la **casquette et le bonnet se portent à pied** (randonneur : celle achetée, sinon la casquette de marche de départ,
teintée comme le casque, comme avant) **et dans l'aperçu de la boutique quand on les essaie** (ils remplacent alors le casque : `PilotRig.HeadwearInstead`) ; le **tour de cou se porte sous le casque, à pied comme en vol** (tube posé sur le bas du cou mesuré du modèle, un peu plus court pour le cou de la femme).
Pas de nouveaux gants : le catalogue en a déjà trois modèles cohérents (fins, cuir à manchette, thermiques) en quatre coloris chacun, plus les gants sans doigts de Jimena. Les cheveux du modèle passent sous la casquette et le bonnet (même règle que sous le casque). Matériaux partagés « Headwear » et « Neckwear » (`PilotRig.SetHeadwearColors`).
Textes fr / en / es en fin de `strings.csv` ; coloris : clés `SHOP_CCOL_*` existantes. **Aperçu de la boutique : correctif.** Le cadrage de l'aperçu 3D prenait la boîte de culling de la peau (2,6 m, voulue pour la conduite à la main) : le pilote y apparaissait minuscule et les cadrages de zone (tête, jambes, pieds) tombaient à côté ;
`GearPreview.TightBounds` prend la boîte des os de la peau (+ 20 cm) : l'aperçu montre de nouveau le pilote en grand et la tête en gros plan pour le casque, le couvre-chef et le tour de cou.

**Tenue de Jimena Julez (code `kim_possible` seul).** Le personnage féminin du choix Homme / Femme reste disponible de base ; la tenue de Jimena n'existe qu'après le code (aucune option avant : la carte « Personnages spéciaux » du menu Réglages n'apparaît pas ; l'indice est celui de l'énigme d'Aubin,
`docs/fr/solutions-enigmes.md`). Après le code, le choix est libre et **sans coût** (la voile Rufus est offerte avec le code) ; l'ancienne valeur de sauvegarde `nell_varga` est toujours reconnue. La tenue est décrite dans la simulation (`SpecialPilot.StylesFor`, couleurs `TopColour`, `GlovesColour`, `PantsColour`,
`ShoesColour`, `HairColour`) : sur le **corps FBX femme**, **haut noir à col roulé et manches longues** (zone Top de l'atlas, forme `JacketPull`), **pantalon cargo kaki / beige** (`PantsCargo`, poches de cuisse posées sur les relais de cuisse), **gants noirs sans doigts**, **baskets sombres** (`ShoesLow`, bottes du jeu), **ceinture brune à poches et émetteur vert**
(`PilotRig.FbxBeltKit`, posée sur la section du bassin mesurée : le modèle est peu maillé, la section est l'enveloppe de trois tranches de 2 cm), **cheveux roux** par la teinte de l'atlas. **Écart documenté : la coiffure est celle du modèle** (mi-longue avec queue de cheval, attachée) : sa longueur ne change pas, seule sa couleur ;
les yeux verts de la version procédurale ne s'appliquent pas au modèle (visage peint). Hommage original : aucun élément ni marque d'un personnage existant. Tests purs (`sim-tests/FbxOutfitTests.cs`) : option cachée et tenue refusée sans le code, drapeau écrit à la main sans effet, choix gratuit, formes de la tenue, couleurs, persistance, ancienne valeur `nell_varga`.

**Frein 100 % à gauche : compromis visuel accepté (décision de l'orchestrateur).** À fond de frein à gauche avec 60 % de roulis, l'avant-bras gauche touche l'élévateur d'environ **1 cm** (mesuré −1,0 cm homme, −0,9 cm femme : la portée du bras est presque entièrement utilisée, la main est déjà à la hanche ; les leviers testés
— main plus rentrée, moins d'inclinaison du buste — aggravaient la mesure). Le banc `BodyCaptures` garde l'exigence de 2 cm pour **toutes les autres phases** et admet cette seule phase (`vol_frein100_gauche`) jusqu'à **−1,5 cm** (`FullBrakeContactMin`, commenté dans le code) : le banc est vert tant que cette phase ne se dégrade pas.

**Vérifications finales (captures dans `scratchpad/fbx3/`).** FPV (`FpvCaptures`, homme, femme et Jimena : `fbx3/fpv_homme`, `fpv_femme`, `fpv_jimena`) : poings visibles à 0 / 30 / 60 % (y = 0,11-0,12 / 0,22 / 0,22-0,23), distance œil–corps 29-32 cm assis, ni cou ni cheveux dans le cadre. **Correctif trouvé en chemin :** le col (alpin, pro, et surtout le col roulé de Jimena) faisait un anneau noir dans le bas du cadre : il est désormais une pièce à part (`FbxCollarKit`), rangée avec la tête et masquée en 1re personne, comme le tour de cou. Seule alerte du banc FPV : « debout, en marche » de la femme et de Jimena, caméra à 11,2 cm du corps ; non concerné par les contrôles demandés (assis en vol), non étudié (à traiter si la marche en 1re personne est utilisée avec le corps femme).
`BodyCaptures` (homme et femme, `fbx3/corps_h`, `corps_f`) : **vert** ; sol, course, gonflage, relevé ≥ 3,7 cm, accélérateur 2,7 / 2,8 cm, freins 30 % 2,3 / 4,4 cm, bras hauts 5,1 / 5,3 cm, oreilles 5,1 / 4,7 cm, frein 100 % gauche −1,0 cm (homme) et −0,9 cm (femme) sous le seuil accepté de −1,5 cm. Boutique réelle (`Fbx3ShopCaptures`, `fbx3/boutique/`) : liste, fiche, coloris et aperçu 3D du pilote FBX avec la tenue, le couvre-chef, le tour de cou et le casque intégral, pour l'homme et pour la femme.
Captures : `fbx3/final/` (têtes sous casque bol / intégral / ouvert, couvre-chefs et tours de cou sur l'homme et la femme, randonneur à pied, Jimena verrouillée puis débloquée : sol, vol, buste, ceinture, jambes, pieds, visage). Tests purs : `FbxOutfitTests` (10), `PilotHeadCoverTests` (11), `V19ShopTests` (compte 166).
**Reste à faire.** Tour de cou et cou de la femme : le tube suit le buste, pas le cou (léger décalage si la tête est très inclinée) ; thorax : carrure ; marche en 1re personne avec le corps femme (alerte ci-dessus) ; poches de cuisse des pantalons cargo à ajuster à l'œil sur le corps femme.

## 6. Catalogue boutique : écarts avec la proposition

Boutique actuelle (`ClothingRange.cs`) : 5 sellettes (std, légère, airbag, cocon, course), 3 vestes, 2 casques (bol, intégral), 3 gants, 3 pantalons (std, cargo, tech), 3 chaussures
(hautes, basses, rando), 4 sur-vêtements, 2 secours ; 24 voiles. La proposition compte 24 modèles / 139 articles. Écarts :

| Dans la proposition, absent du jeu | Clé proposée |
|---|---|
| Sellette **Acro** (dos renforcé, 2 secours ventraux) | `harness_acro` (prix 75) : dépend du chantier acro en cours |
| Casque bol skate, **NPB Aéro 2.0** comme article distinct, **écrans** (miroir argent / bleu, fumé, clair) | `helmet_bol`, `helmet_npb_aero`, `visor_npb` : le jeu a l'intégral NPB (`helmet_pro`) mais pas d'écran interchangeable |
| ~~Casquettes et bonnets (au sol) : nouvel emplacement `Headwear`~~ **fait (§ 5 ter)** : `cap_std`, `beanie_std`, `beanie_pompon` + tours de cou `neck_gaiter`, `neck_fleece` |
| Hauts : pull col roulé, tee-shirt, haut court col montant | `jacket_pull`, `jacket_tee`, `jacket_court` (le haut court existe côté Jimena, pas en article) |
| Bas : pantacourt, short | `pants_pantacourt`, `pants_short` |
| Chaussures : bottines | `shoes_bottine` |
| Coloris : 5 à 6 par modèle (nombreux nouveaux : menthe/olive/lilas/bleu nuit pour le casque) | palettes du jeu plus courtes (`HelmetPalette` 5 + menthe) |
| Dans le jeu, absent de la proposition | gants (3), sur-vêtements (4), secours (2), `jacket_alpin`, `jacket_pro`, `pants_tech`, `shoes_hike`, `harness_race` |

Les prix et poids des modèles « existants » de la proposition sont ceux du jeu. **Décision client attendue** avant d'ajouter des articles (`ClothingRange.propositions.cs.txt` est prêt, non compilé).

## 7. Captures (scratchpad `…/scratchpad/pilote/`)

`avant_mains/` et `apres_mains/` (gros plans des poings à 0/30/60/100 %, jambes au repos et en virage G/D, vol 3/4), `avant_fpv/` et `apres_fpv/` (`FpvCaptures`),
`avant_3p/` et `apres_3p/` (`V32PilotCaptures` : homme, femme, Jimena, course ; sol et vol), `avant_corps/` et `apres_corps/` (`BodyCaptures`), `apres_look/` (coiffures sur un homme, carrure, teintes).
Vérifié à l'œil : FPV identique à 0/30/60/100 % (poings gantés dans le bas du cadre) ; en vol, chevilles légèrement croisées au repos et jambe intérieure qui passe au-dessus de l'autre
en virage, botte qui pend ; cheveux longs sur un homme. Limite : les prises « carrure » de `apres_look/` sont mal cadrées (la voile masque le pilote) : la carrure est vérifiée par le banc
(+26 maillages) et non à l'œil ; à refaire en boutique.

## 8. À voir en jeu (tests client)

1. Voler en vue 3e personne, freins à 0 / 50 / 100 % : poing fermé sur la poignée, main vivante (très légères micro-corrections), poignet qui s'enroule vers 100 %.
2. Voler en vue FPV : les poings restent dans le bas du cadre à 0 / 30 / 60 % (rien n'a changé du cadrage du chantier 10).
3. Tirer un frein à fond d'un côté : la jambe du côté intérieur croise par-dessus l'autre ; en vol droit, les chevilles sont légèrement croisées et les jambes balancent.
4. Cocon et sellette de course : les jambes restent dans le carénage (aucun croisement).
5. Dans l'éditeur ou un banc : `PilotRig.SetMorphology`, `SetHairStyle`, `SetAppearance` (pas encore d'écran de réglage : décision d'interface au client).
