# Pilote amélioré — intégration de la proposition (PR #5) dans le jeu Unity

> **Résumé.** La proposition du dossier `proposition/` (PR GitHub #5, branche `vibe/pilote-ameliore-6fd221`) était écrite contre
> l'ancien `PilotRig.cs` de la v26 et n'avait jamais été intégrée. Depuis, le jeu a refait une bonne partie autrement (v28 à v34 : visage
> sculpté, yeux, casque NPB intégral, sellettes par pratique, tenue de Jimena Julez, gants à doigts, FPV du chantier 10). Cette passe
> **n'a donc porté que ce qui manquait**, en gardant la meilleure des deux versions. Tout est procédural (aucun asset importé).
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
| 24 | Corps importé FBX (v17 à v20) | **non importé (décision)** | licence confirmée le 2026-12-14 (libres de droits) ; import non fait dans cette passe : § 5. |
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

## 5. FBX `proposition/assets-pilote/` : ce qu'il faudrait faire (non importé dans cette passe)

**Licence.** Décision client du 2026-12-14 : les deux corps (`female_secretary.fbx`, `male_casual.fbx`) et leurs textures (`man_tex.png`, `secretary_tex.png`) sont
« modèles fournis par le client, libres de droits (confirmé le 2026-12-14) » : noté dans `docs/CREDITS.md`. Aucun fichier n'a été copié dans `Assets/`.

**Pourquoi pas dans cette passe.** Le portage procédural était la priorité ; l'import demande un chantier propre, vérifiable par les deux bancs (FPV, `BodyCaptures` ≥ 2 cm).

**Étapes** (approche v17 de la proposition ; option « Corps : procédural / modèle importé », procédural par défaut jusqu'à validation du client en jeu) :
1. Importer dans un dossier dédié `Assets/Art/PilotBodies/` ; réglages FBX explicites : *Humanoid* non requis (rig générique), **animations embarquées désactivées**, échelle d'import
   fixée, normales calculées, pas de matériaux importés (matériaux URP du jeu). Le rig femme porte `scale=100` et un quaternion rotX(−90°) (export Blender Z-up) ; le rig
   homme est à l'échelle 1 ; noms mixtes (`shinR/shinL`).
2. `PilotBodyFbx` (nouveau, `Game/Paraglider/`) : mesure des longueurs naturelles des os (cuisse, tibia, bras, avant-bras), IK à ces longueurs, os pilotés en **orientation et
   échelle seulement** (aucune position d'os écrite), homothétie globale pour que les pieds touchent `FeetLocalY`, recentrage mesuré **après** l'homothétie.
3. Masquer les pièces procédurales du corps (buste, bras, jambes) mais **garder** têtes, casque, sellette, gants, bottes, cockpit ; accrocher gants et bottes aux os du rig.
4. Textures : recolorer à l'exécution (veste, pantalon aux couleurs du pilote) à partir de l'atlas d'origine (les atlas « repeints » de la v17 étaient corrompus : la v18 recolore
   l'original par triangle) ; peau et visage préservés.
5. Options et sauvegarde : champ dans `GameSettings` (procédural par défaut) ; `GearLook`/`Inventory` inchangés.
6. Vérifier : `BodyCaptures` ≥ 2 cm **sur les deux corps** et les deux sexes, `FpvCaptures` (poings gantés visibles à 0/30/60 %), tenue de Jimena (haut court + ventre en peau : à refaire
   sur le modèle importé ou rester procédural), budgets de triangles (≈ 950 par corps : léger).
**Risques** : jonctions épaule/hanche avec le torse procédural de Jimena et les sellettes (cocon) ; poids du cache de maillages (corps skinné = clone par instance) ;
cohérence FPV (corps visibles sous l'œil). **Durée estimée : 2 à 3 jours** (import et retargeting 1 j, jonctions et textures 1 j, bancs et corrections 0,5 à 1 j).

## 6. Catalogue boutique : écarts avec la proposition (rien ajouté)

Boutique actuelle (`ClothingRange.cs`) : 5 sellettes (std, légère, airbag, cocon, course), 3 vestes, 2 casques (bol, intégral), 3 gants, 3 pantalons (std, cargo, tech), 3 chaussures
(hautes, basses, rando), 4 sur-vêtements, 2 secours ; 24 voiles. La proposition compte 24 modèles / 139 articles. Écarts :

| Dans la proposition, absent du jeu | Clé proposée |
|---|---|
| Sellette **Acro** (dos renforcé, 2 secours ventraux) | `harness_acro` (prix 75) : dépend du chantier acro en cours |
| Casque bol skate, **NPB Aéro 2.0** comme article distinct, **écrans** (miroir argent / bleu, fumé, clair) | `helmet_bol`, `helmet_npb_aero`, `visor_npb` : le jeu a l'intégral NPB (`helmet_pro`) mais pas d'écran interchangeable |
| Casquettes et bonnets (au sol) : nouvel emplacement `Headwear` | `cap_std`, `beanie_std`, `beanie_pompon` |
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
