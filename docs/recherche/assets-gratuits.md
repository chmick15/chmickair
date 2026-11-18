# Catalogue d'assets gratuits — migration Unity 6 (URP) — Ch'Mickair

> Recherche du 12/11/2026, rien n'a été téléchargé. Cible : Unity 6000.5.8f1, URP, Mac M1 Pro puis Web (WebGL/WebGPU).
> Contrainte : budget 0 €, licence qui permet l'usage **et** la redistribution *intégrée* dans un jeu gratuit, version Web comprise.
> Légende — **Qualité** : 1 (placeholder) à 5 (photoréaliste AAA). **Web** : ✅ OK, ⚠️ possible avec réduction (textures 1K-2K, LOD, compression ASTC/DXT), ❌ inadapté.
> Les mentions « à vérifier » signalent un point non confirmé par une source primaire : relire la page de l'asset avant de le télécharger.

## 0. Licences : ce qu'il faut savoir

| Source | Licence | Attribution | Redistribution dans un jeu Web | Remarques |
|---|---|---|---|---|
| Poly Haven | CC0 | Non (appréciée) | ✅ | Aucune contrainte. |
| ambientCG | CC0 | Non | ✅ | Aucune contrainte. |
| Kenney | CC0 | Non | ✅ | Style low-poly, pas réaliste : prototypes et UI. |
| Unity Asset Store (gratuits) | EULA standard Unity (certains « Non standard » ou Unity Companion License) | Non | ✅ si intégré au build | On ne redistribue jamais les fichiers sources (dépôt Git public : **ne pas commiter les assets Store** → `.gitignore`). |
| Fab (Epic), dont Megascans | Fab Standard License | Non | ✅ dans tout moteur, Unity compris (annonce Epic, mars 2025) | Compte Fab requis. Toute la bibliothèque Megascans (> 23 000 assets) est désormais gratuite ; le reste devait l'être au 12/11/2026. Les anciens téléchargements via Bridge/Quixel (Epic Content License) étaient **réservés à Unreal**, donc il faut récupérer les assets **via Fab**. Les *Megaplants* (Nanite) sont inutilisables dans Unity. |
| Sketchfab | Variable : CC0, CC-BY, CC-BY-NC, etc. | Oui pour CC-BY | ✅ CC0/CC-BY seulement | Exclure NC (non commercial, ambigu) et ND (pas de modification). |
| OpenGameArt | Variable (CC0, CC-BY, CC-BY-SA, GPL) | Selon licence | ✅ CC0/CC-BY ; ⚠️ SA/GPL (contamination) | Filtrer sur CC0. |
| Mixamo (Adobe) | Conditions Adobe, libres de droits | Non | ✅ si intégré au jeu | Interdit : redistribuer les fichiers bruts (paquet d'assets, dépôt public). Compte Adobe gratuit requis. Service peu maintenu. |
| Freesound | Par son : CC0, CC-BY, CC-BY-NC | Selon licence | ✅ CC0/CC-BY | Filtrer « Creative Commons 0 ». |
| Google Fonts | SIL OFL 1.1 / Apache 2.0 | Non (licence à joindre) | ✅ | Joindre le fichier OFL. |

Tout asset retenu sera listé dans `docs/CREDITS.md` (règle du projet), même en CC0.

## 1. Outils Unity gratuits (packages officiels, Package Manager)

| Nom | Source | Licence | URP / Web | Qualité | Usage prévu |
|---|---|---|---|---|---|
| Terrain Tools (`com.unity.terrain-tools`) | Package Manager | Unity Companion License | ✅ / ✅ (éditeur seulement) | 4 | Sculpture, érosion, tampons, import de heightmap, peinture de couches. |
| Shader Graph | Package Manager (inclus avec URP) | UCL | ✅ / ✅ | 5 | Shaders de terrain, eau, végétation au vent, voile. |
| Cinemachine 3 | Package Manager | UCL | ✅ / ✅ | 5 | Caméras de vol (poursuite, cockpit, orbite). |
| Input System | Package Manager | UCL | ✅ / ✅ | 5 | Clavier, manette, tactile Web. |
| Splines (`com.unity.splines`) | Package Manager | UCL | ✅ / ✅ | 4 | Câble du téléphérique, routes du minibus, sentiers, clôtures le long d'une courbe. |
| ProBuilder | Package Manager | UCL | ✅ / ✅ | 3 | Blocage des chalets, gare du téléphérique, église. |
| Visual Effect Graph | Package Manager | UCL | ⚠️ URP oui, **Web non** (compute shaders) | 4 | Mac seulement ; sur le Web, utiliser le Particle System (Shuriken). |
| Polybrush | Package Manager | UCL | ✅ | 3 | Dispersion de rochers et fleurs sur maillages. |
| Unity Recorder | Package Manager | UCL | n/a | 4 | Captures et vidéos de démonstration. |
| URP 3D Sample | Unity Hub (modèle de projet) | UCL | ✅ (URP) / ⚠️ | 5 | Référence d'éclairage et de post-traitement ; décor non réutilisé. |
| CristianQiu / Unity-URP-Volumetric-Light — https://github.com/CristianQiu/Unity-URP-Volumetric-Light | GitHub | MIT | ✅ Unity 6 Render Graph / ⚠️ Web à tester | 4 | Brouillard volumétrique, rayons du soleil en vallée. |

## 2. Textures de sol (PBR)

Taille indicative d'un matériau 2K JPG (albedo, normal, roughness, AO, displacement) : 15 à 30 Mo zippé. En 4K, compter environ ×4.

| Nom | URL | Licence | Format | Poids (2K) | URP / Web | Qualité | Usage |
|---|---|---|---|---|---|---|---|
| Poly Haven « aerial_grass_rock », « forrest_ground_01 », « brown_mud_leaves_01 », « rocky_terrain_02 », « coast_sand_rocks » (et la catégorie *terrain*) | https://polyhaven.com/textures/terrain | CC0 | JPG/PNG/EXR, 1K-16K | ~20 Mo chacun | ✅ / ✅ en 1K-2K | 5 | Herbe alpine rase, sol forestier, terre de sentier, éboulis mêlé d'herbe. |
| Poly Haven, catégorie *rock* (« rock_face », « rock_wall_*», « cliff_side ») | https://polyhaven.com/textures/rock | CC0 | idem | ~20 Mo | ✅ / ✅ | 5 | Parois calcaires et granitiques (triplanar sur les falaises). |
| Poly Haven, catégorie *snow* (« snow_02 », « snow_field_aerial ») | https://polyhaven.com/textures/snow | CC0 | idem | ~20 Mo | ✅ / ✅ | 5 | Névés, sommets. |
| ambientCG Ground (Ground037, Ground054…), Grass (Grass001-005), Rock (Rock030…), Gravel (Gravel022…), Snow (Snow003-010) | https://ambientcg.com/list?type=Material | CC0 | JPG/PNG, 1K-8K, préréglages Unity | 10-40 Mo | ✅ / ✅ | 4-5 | Variantes et remplissage : gravier d'éboulis, neige tassée, prairie. |
| Fab Megascans Surfaces (« Alpine grass », « Limestone cliff », « Scree », « Forest floor », « Snow ») | https://www.fab.com (filtre Megascans, Surfaces) | Fab Standard | FBX/JPG/EXR, 2K-8K | 30-100 Mo | ✅ / ⚠️ réduire en 2K | 5 | Meilleure qualité photoréaliste ; choisir les surfaces alpines/calcaires. |
| Terrain Sample Asset Pack (couches de terrain) | https://assetstore.unity.com/packages/3d/environments/landscapes/terrain-sample-asset-pack-145808 | EULA Unity | `.unitypackage` | 1,6 Go (pack complet) | ✅ URP+HDRP / ⚠️ | 4 | Couches de terrain prêtes à l'emploi, tampons de montagne, brosses. Nécessite Shader Graph. |

## 3. Ciel : HDRI

| Nom | URL | Licence | Format | Poids | URP / Web | Qualité | Usage |
|---|---|---|---|---|---|---|---|
| Poly Haven HDRI, catégorie *skies* et *outdoor/nature* (ex. « kloofendal_48d_partly_cloudy », « table_mountain_1 », « belfast_sunset », « snowy_park ») | https://polyhaven.com/hdris/skies | CC0 | HDR/EXR, 1K-24K | 4K ≈ 20-25 Mo ; 8K ≈ 80-100 Mo | ✅ / ⚠️ (4K max, ou cubemap compressée) | 5 | Ciel de fond et éclairage ambiant ; un HDRI par météo (beau temps, cumulus, couchant, voilé). Rester sur des ciels **sans sol** (horizon dégagé) pour coller au relief. |
| Poly Haven, HDRI de montagne (« mountain » / « alps » dans la recherche) | https://polyhaven.com/hdris | CC0 | idem | idem | ✅ / ⚠️ | 4-5 | Ambiance d'altitude (à vérifier selon les prises disponibles). |
| ambientCG HDRI (DaySkyHDRI…) | https://ambientcg.com/list?type=HDRI | CC0 | EXR, 1K-16K | 10-100 Mo | ✅ / ⚠️ | 4 | Ciels complémentaires. |

Recommandation : HDRI pour l'éclairage, et **ciel procédural** (skybox Shader Graph avec soleil dynamique) pour l'heure du jour.

## 4. Nuages volumétriques (URP)

| Nom | URL | Licence | Poids | URP / Web | Qualité | Usage |
|---|---|---|---|---|---|---|
| jiaozi158 / UnityVolumetricCloudsURP | https://github.com/jiaozi158/UnityVolumetricCloudsURP | MIT | < 10 Mo | ✅ URP (portage des nuages HDRP) ; compatibilité Unity 6.5 Render Graph **à vérifier** / ⚠️ Web lourd | 4-5 | Couche de cumulus volumétrique (Mac). Pas de nuages locaux. |
| End3r6 / volumetrics | https://github.com/End3r6/volumetrics | MIT | < 10 Mo | ✅ URP / ⚠️ | 3 | Alternative et base d'étude. |
| Fait maison : ray-marching Shader Graph/HLSL à basse résolution + reprojection temporelle ; ou « cumulus en billboards/impostors » pour le Web | — | — | — | ✅ / ✅ | 3-4 | **Recommandé pour le Web** : il faut de toute façon relier les nuages aux thermiques de la simulation (nuage = sommet de thermique). |

Payants exclus : Altos (49,50 $), Thungsten Clouds, Enviro, Expanse.

## 5. Arbres (épicéa, mélèze, pin cembro, feuillus de vallée)

**Point faible du catalogue : aucun pack gratuit de conifères alpins à la fois photoréaliste, avec LOD et prêt pour URP n'a été trouvé.** Les bons packs (Conifers Collection 15 $, Conifers Vol.1 Spruces 8,99 $, Nature Manufacture, etc.) sont payants.

| Nom | URL | Licence | Format | Poids | URP / Web | Qualité | Usage |
|---|---|---|---|---|---|---|---|
| Terrain Sample Asset Pack (végétation incluse) | voir § 2 | EULA Unity | unitypackage | inclus dans les 1,6 Go | ✅ / ⚠️ | 3-4 | Arbres et herbes de démonstration ; espèces exactes **à vérifier**. |
| Fab Megascans 3D Plants / Trees (rechercher « spruce », « pine », « larch », « birch », « beech ») | https://www.fab.com/category/3d-model/nature-plants--trees | Fab Standard | FBX + textures, LOD | 100-500 Mo par arbre | ✅ / ⚠️ (LOD bas + imposteurs) | 5 | Feuillus de vallée et arbustes confirmés (charme, aulne…) ; conifères alpins **à vérifier**. Exclure les « Megaplants » (Nanite, Unreal seulement). |
| Book of the Dead: Environment (Unity) | Asset Store | EULA Unity | unitypackage | ~2-3 Go | ❌ **HDRP seulement** | 5 | **À éviter** (conversion URP coûteuse). Ne garder qu'en référence. |
| Fir Trees Textured Pack (venturon) | https://venturon.itch.io/fir-trees-textured | **CC-BY-ND 4.0** | FBX/GLB | petit | ✅ / ✅ | 2-3 | Utilisable tel quel avec attribution, mais **sans modification** (ND) : à éviter. |
| Sketchfab, modèles CC0/CC-BY « spruce », « larch », « stone pine » (filtre *Downloadable* + licence) | https://sketchfab.com/search?features=downloadable&licenses=7c23a1ba438d4306920229c12afcb5f9&type=models | CC0/CC-BY | glTF/FBX | 5-100 Mo | ⚠️ sans LOD en général | 2-4 | Appoint ponctuel ; qualité inégale. |

**À produire soi-même (recommandé)** :
- Arbres procéduraux dans Unity : générateur maison (tronc + verticilles de branches + cartes d'aiguilles), LOD0-LOD2 + **imposteurs octaédriques** (nécessaires pour des milliers d'arbres sur le Web). Textures d'écorce et d'aiguilles depuis Poly Haven et ambientCG (CC0).
- **Blender n'est pas installé** (`ls /Applications | grep -i blender` : aucun résultat). Blender est gratuit (GPL, les fichiers produits restent à nous) : en l'installant, l'extension intégrée *Sapling Tree Gen* ou les *Geometry Nodes* permettent de produire épicéas et mélèzes.
- L'éditeur d'arbres historique d'Unity (Tree Editor) est déprécié : ne pas s'y appuyer.

## 6. Herbe et fleurs alpines

| Nom | URL | Licence | Poids | URP / Web | Qualité | Usage |
|---|---|---|---|---|---|---|
| Fab Megascans 3D Plants (graminées, « Alpine flowers », trèfle, gentiane, pissenlit, fougère, myrtillier) | https://www.fab.com | Fab Standard | 20-150 Mo chacun | ✅ / ⚠️ | 5 | Touffes de premier plan autour des décollages et atterrissages. |
| Poly Haven Models, catégorie *plants* (« grass_medium_01 », « dandelion_01 », « fern_02 », « shrub_*») | https://polyhaven.com/models/nature | CC0 | glTF/FBX/blend, 10-60 Mo | ✅ / ⚠️ | 4-5 | Herbe et petites plantes réalistes. |
| Terrain Sample Asset Pack (herbes) | voir § 2 | EULA Unity | inclus | ✅ / ✅ | 3-4 | Détails de terrain (herbe instanciée). |
| Fait maison : herbe GPU-instanciée (Shader Graph + vent) | — | — | — | ✅ / ✅ | 3-4 | Indispensable pour la densité sur le Web ; textures d'herbe en cartes alpha issues de Poly Haven. |

## 7. Rochers et falaises

| Nom | URL | Licence | Poids | URP / Web | Qualité | Usage |
|---|---|---|---|---|---|---|
| Fab Megascans 3D Assets (« Alpine Rock », « Limestone Boulder », « Granite Cliff », « Scree ») | https://www.fab.com | Fab Standard | 50-200 Mo chacun (LOD fournis) | ✅ / ⚠️ LOD2-3 + 1K-2K | 5 | Blocs erratiques, barres rocheuses, pierriers. |
| Poly Haven Models, rochers (« rock_moss_set_01/02 », « boulder_01 », « namaqualand_boulder_* », « rock_09 ») | https://polyhaven.com/models/nature | CC0 | 10-80 Mo | ✅ / ⚠️ | 5 | Rochers isolés et pierres de sentier. |
| Terrain Sample Asset Pack (rochers) | voir § 2 | EULA Unity | inclus | ✅ / ✅ | 4 | Rochers prêts pour Unity. |

## 8. Bâtiments alpins, église, mobilier

| Nom | URL | Licence | Poids | URP / Web | Qualité | Usage |
|---|---|---|---|---|---|---|
| Poly Haven Models, catégorie *furniture* et *props* (bancs, tonneaux, caisses, poteaux, « wooden_bench », « wooden_fence ») | https://polyhaven.com/models | CC0 | 5-50 Mo | ✅ / ✅ | 4-5 | Mobilier d'aire de décollage et de village. |
| Fab Megascans 3D Assets (« Wooden Fence », « Log Pile », « Wooden Barrel », « Stone wall », abreuvoir) | https://www.fab.com | Fab Standard | 20-100 Mo | ✅ / ⚠️ | 5 | Clôtures d'alpage, murets, tas de bois devant les chalets. |
| Sketchfab CC0/CC-BY « alpine chalet », « swiss chalet », « mountain hut », « chapel » | https://sketchfab.com (filtre licence) | CC0/CC-BY | 5-100 Mo | ⚠️ qualité et topologie inégales | 2-4 | Références ou bâtiments de second plan ; vérifier licence et maillage un par un. |
| Kenney (« Nature Kit », « Fantasy Town Kit ») | https://kenney.nl/assets | CC0 | < 20 Mo | ✅ / ✅ | 1-2 | Placeholders uniquement (low-poly). |
| Panneaux de randonnée | — | — | — | ✅ / ✅ | — | **À produire** : panneau jaune type « Tourisme pédestre » procédural (texte en TextMeshPro + bois Poly Haven). |

**Chalets savoyards et église baroque : pas de modèle gratuit réaliste et fiable.** À construire de façon modulaire (ProBuilder ou générateur procédural : soubassement en pierre, étage en madriers, toit à deux pans en lauzes ou tavaillons, balcons) avec des textures CC0 (bois, pierre, lauze : Poly Haven et ambientCG). Église : nef, clocher à bulbe savoyard, même méthode.

## 9. Animaux : vaches

| Nom | URL | Licence | Poids | URP / Web | Qualité | Usage |
|---|---|---|---|---|---|---|
| « Farm Cow animated (dairy cattle) » (Rukh3D) | https://sketchfab.com/3d-models/farm-cow-animated-dairy-cattle-0e780cb5ab6d457198ded7d4e191a03e | CC-BY (attribution) | ~9,5 k triangles, < 20 Mo | ✅ / ✅ | 3 (plutôt stylisé) | Troupeaux d'alpage à moyenne distance. |
| Fab, vache réaliste riggée (49 os, 65+ animations) | https://fab.com/s/8638828eac76 | **prix et licence à vérifier** | ? | ? | 4-5 ? | À vérifier : peut-être payant. |
| Fait maison | — | — | — | — | — | Tarine ou abondance (robe fauve/rouge et blanc) : retexturer une vache CC-BY ; cloches = son spatialisé. |

Aucune vache CC0 réaliste et animée n'a été trouvée.

## 10. Personnages humains et animations

| Nom | URL | Licence | Format | Poids | URP / Web | Qualité | Usage |
|---|---|---|---|---|---|---|---|
| Mixamo, personnages (~100 rigués) + animations (marche, course, idle, assis, randonnée avec sac, « hands on hips », saut, chute) | https://www.mixamo.com | Adobe : libre de droits, intégration dans un jeu autorisée, redistribution brute interdite | FBX for Unity | 5-30 Mo par personnage, 0,5-3 Mo par animation | ✅ Humanoid / ✅ | 3-4 | Randonneurs, pilotes au sol, PNJ du village, passagers du minibus. Ne **pas** mettre les FBX dans un dépôt public. |
| Starter Assets – Third Person (Unity) | https://assetstore.unity.com/packages/essentials/starter-assets-thirdperson-urp-196526 | EULA Unity « non standard » (gratuit) | unitypackage | ~71 Mo | ✅ Unity 6 / ✅ | 3 (robot neutre) | Contrôleur de marche (Hike) + Cinemachine + Input System : base du mode randonnée. |
| Unity « Starter Assets – First Person » | Asset Store | idem | unitypackage | ~50 Mo | ✅ / ✅ | 3 | Vue subjective à pied. |
| Poly Haven / Quixel MetaHuman | — | — | — | ❌ | — | MetaHuman : **licence limitée à Unreal**, exclu. |
| Animations spécifiques (mains sur les freins, gonflage, course de décollage, posture en sellette, pliage) | — | — | — | — | — | **N'existent pas gratuitement** : retargeting Mixamo (« sitting », « running », « pulling ») + IK procédural (Animation Rigging package : mains suivant les poignées de frein). |

## 11. Eau et lac (URP)

URP n'a pas de système d'eau intégré (le Water System Unity est réservé à HDRP).

| Nom | URL | Licence | Poids | URP / Web | Qualité | Usage |
|---|---|---|---|---|---|---|
| « Stylized Water Shader Pack – URP & Built-In » (gratuit) | Asset Store (recherche par nom) | EULA Unity | < 20 Mo | ✅ ; Unity 6 **à vérifier** / ✅ | 3 | Base rapide ; plutôt stylisée. |
| « Free Pack – Water Shader URP » | https://assetstore.unity.com/packages/vfx/shaders/free-pack-water-shader-urp-352382 | EULA Unity | < 20 Mo | ✅ ; Unity 6 à vérifier / ✅ | 3 | Alternative. |
| Shader d'eau maison (Shader Graph) : normales Poly Haven animées, réflexion SSR/planaire ou sonde, réfraction par texture de profondeur, couleur selon profondeur, mousse sur les berges | — | — | — | ✅ / ✅ | 4 | **Recommandé** : un lac alpin est calme, un shader soigné suffit pour un rendu réaliste. |

Exclus : KWS Water (payant, compute shaders, pas de Web), Stylized Water 2 (payant, incompatible Render Graph selon le vendeur), Crest (version URP payante).

## 12. Sons (Freesound, filtre CC0)

Recherche : https://freesound.org/search/?f=license:%22Creative+Commons+0%22 — WAV/FLAC, 0,5-20 Mo chacun ; convertir en OGG/Vorbis pour le Web.

| Besoin | Mots-clés Freesound | Licence visée | Usage |
|---|---|---|---|
| Vent en vol (léger à fort), sifflement de la voile | « wind strong », « wind howling mountain », « wind loop », « flag flapping », « fabric flutter » | CC0 | Couches de vent liées à la vitesse air. |
| Vario | — | — | **Synthèse procédurale** (oscillateur, bips selon le taux de montée) : plus juste et sans licence. |
| Pas (herbe, gravier, neige, bois) | « footsteps grass », « footsteps gravel », « footsteps snow », « footsteps wood » | CC0 | Mode randonnée. |
| Cloches de vaches | « cowbell alps », « cow bells pasture », « kuhglocken » | CC0/CC-BY | Alpages (spatialisé). |
| Oiseaux (choucas, rapaces, merle), marmottes | « alpine chough », « bird forest morning », « marmot whistle », « eagle » | CC0/CC-BY | Ambiances par altitude. |
| Ambiance de village, cloches d'église, torrent, lac | « church bells village », « mountain stream », « lake shore » | CC0 | Ambiances de vallée. |
| Téléphérique, minibus | « cable car », « gondola station », « minibus diesel idle » | CC0/CC-BY | Véhicules. |

Taille estimée pour une trentaine de sons : environ 150 Mo en WAV, 15-25 Mo en OGG dans le build.

## 13. Polices libres

| Nom | URL | Licence | Poids | Usage |
|---|---|---|---|---|
| Inter | https://fonts.google.com/specimen/Inter | SIL OFL 1.1 | ~1-2 Mo | UI générale, chiffres lisibles de l'instrumentation. |
| Noto Sans (+ Noto Sans Mono) | https://fonts.google.com/noto | SIL OFL 1.1 | ~1 Mo par graisse | Couverture fr/en/es complète, accents. |
| JetBrains Mono ou B612 Mono | https://fonts.google.com | OFL | < 1 Mo | Vario, altimètre (B612 a été conçue pour les cockpits Airbus). |
| Atkinson Hyperlegible | https://fonts.google.com | OFL | < 1 Mo | Option d'accessibilité. |

## 14. Ce qui n'existe pas gratuitement : à modéliser soi-même

Blender **n'est pas installé** sur la machine. Il est gratuit et peut être installé ; sinon tout se fait en procédural dans Unity.

| Élément | Solution proposée |
|---|---|
| **Parapente (voile)** | Maillage procédural de caissons (profil, vrillage, arc), déformation par la simulation, texture et couleurs générées. Aucun modèle libre de qualité. |
| **Suspentes** | LineRenderer ou maillages fins générés depuis les points d'attache (A/B/C/freins). |
| **Sellette** (cocon/légère Hike & Fly), sac, casque | Modélisation (Blender recommandé) ; textures de tissu CC0 (Poly Haven « fabric », ambientCG Fabric). |
| **Équipement BASE** (voilure, wingsuit éventuelle) | Même méthode que le parapente. |
| **Téléphérique / télécabine**, pylônes, gares | Cabines et pylônes modulaires (ProBuilder ou procédural) + câble par Splines ; métal et peinture CC0. |
| **Minibus** | Pas de minibus réaliste CC0 fiable : modélisation simple ou Sketchfab CC-BY à vérifier au cas par cas. |
| **Chalets savoyards, église à bulbe, panneaux de randonnée** | Kit modulaire procédural (voir § 8). |
| **Conifères alpins avec LOD** | Générateur procédural + imposteurs (voir § 5). |
| **Animations de pilotage** (freins, décollage, posture sellette) | Retargeting Mixamo + IK (Animation Rigging). |
| **Manche à air, balise météo, vario 3D** | Procédural simple. |

## 15. À télécharger en priorité

| # | Asset | Source | Licence | Taille estimée |
|---|---|---|---|---|
| 1 | Packages Unity : Terrain Tools, Shader Graph, Cinemachine, Input System, Splines, ProBuilder, Animation Rigging | Package Manager | UCL | ~100 Mo (cache) |
| 2 | Terrain Sample Asset Pack | Asset Store | EULA Unity | 1,6 Go |
| 3 | Starter Assets – Third Person | Asset Store | EULA Unity | ~71 Mo |
| 4 | ~15 matériaux de sol Poly Haven et ambientCG en 2K (herbe alpine, calcaire, granite, éboulis, neige, sentier, sol forestier, écorce, bois, lauze) | Poly Haven, ambientCG | CC0 | ~300 Mo |
| 5 | 4-5 HDRI de ciel en 4K (beau, cumulus, couchant, couvert) | Poly Haven | CC0 | ~110 Mo |
| 6 | ~10 rochers et falaises + ~8 plantes alpines | Fab Megascans (via Fab, pas Bridge) | Fab Standard | ~900 Mo (2K) |
| 7 | 3-4 personnages + ~15 animations | Mixamo | Adobe | ~150 Mo |
| 8 | UnityVolumetricCloudsURP + Unity-URP-Volumetric-Light | GitHub | MIT | ~15 Mo |
| 9 | ~30 sons CC0 | Freesound | CC0 | ~150 Mo |
| 10 | Vache animée « Farm Cow » | Sketchfab | CC-BY | ~20 Mo |
| 11 | Polices Inter, Noto Sans, B612 Mono | Google Fonts | OFL | ~10 Mo |

**Total estimé : environ 3,4 Go téléchargés** (dont 1,6 Go pour le Terrain Sample Asset Pack). Après tri, réduction en 1K-2K et compression, la part utile dans le build Web devrait rester **sous 150-250 Mo**, avec un chargement progressif (Addressables) par zone de la vallée.

## 16. Points à vérifier avant téléchargement

1. Fab : pour chaque asset Megascans, confirmer la mention « Standard License » et la disponibilité d'un export FBX (pas uniquement `.uasset` ou Nanite).
2. Terrain Sample Asset Pack v2.1 : liste exacte des espèces d'arbres et compatibilité Unity 6.5.
3. UnityVolumetricCloudsURP : compatibilité Unity 6.5 / Render Graph, et coût en WebGL/WebGPU.
4. Shaders d'eau gratuits de l'Asset Store : compatibilité Unity 6.
5. Dépôt Git : exclure du suivi les assets Asset Store, Fab et Mixamo (licences sans redistribution brute) ; ne versionner que les assets CC0 ou un script de récupération.
