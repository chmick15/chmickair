# Jalon R — Refonte Unity

> **Objectif du jalon.** Les jalons 0 à 4 ont fait un jeu complet dans **Godot** : une vallée, un parapente qui vole, une météo qui fait voler, une boucle Hike & Fly. Le client a validé ce jeu, puis a demandé plus : un rendu ultra-réaliste, une physique irréprochable, une vue première personne exceptionnelle (ADR-027). Ce jalon raconte la **refonte** : on reprend ce qui marche, on le reconstruit dans **Unity 6** avec le pipeline **URP**, et on pose une architecture où la simulation ne dépend plus du moteur. Le jeu Godot (`game/`) reste la référence pour les formules et les données.

> **Comment lire ce cours.** Chaque notion est découpée en trois blocs :
> - 🧠 **Explication** : le « pourquoi » et le « comment », avec les concepts et le code.
> - 🛠️ **Pratique** : ce que tu tapes dans le Terminal ou dans l'éditeur, et ce que tu dois voir.
> - ✏️ **Exercice** : une modification ou un calcul concret, avec un résultat vérifiable.
>
> Les extraits de code viennent du dépôt, avec le chemin du fichier. Quand un extrait est raccourci, c'est signalé par `…`. Les chiffres cités (nombre de tests, tailles, mesures) sont ceux du dépôt à la date de rédaction ; ils peuvent évoluer.

**Prérequis :** avoir lu [jalon-04-hike-and-fly.md](jalon-04-hike-and-fly.md) pour la boucle de jeu, et installé Unity en suivant [00-installation.md](00-installation.md), partie A.

**Carte du dépôt (jalon R) :**

```
Chmickair/                                  (Documents/Chmickair)
├── CLAUDE.md                               règles du projet (méthode, commandes)
├── docs/                                   cours FR + ES, ADR, CHANGELOG, CREDITS
│   ├── fr/decisions-techniques.md          ADR-027 à ADR-029 (le jalon R)
│   ├── recherche/                          physique de référence, captures de Ridge & Thermal
│   └── captures/                           images de contrôle (relief, végétation, parapente…)
├── game/                                   HISTORIQUE : le projet Godot (référence des formules)
├── sim-tests/                              tests NUnit de la simulation, HORS Unity
├── sim-tests-flight/  sim-tests-world/     mêmes tests, découpés par sous-ensemble
├── sim-tests-weather/
├── tools/
│   ├── unity_batch.sh                      lance Unity en ligne de commande, une instance à la fois
│   ├── bake_terrain.sh  terrain_bake/      cuit le relief fin (6,25 m)
│   ├── fetch_assets*.sh                    télécharge les textures et modèles CC0
│   └── calibrate_flight.sh …               outils de réglage de l'ancien projet Godot (historiques)
└── unity/ChMickair/                        LE PROJET UNITY 6000.5.8f1 (URP)
    ├── ProjectSettings/                    version de l'éditeur, réglages du projet
    ├── Packages/manifest.json              paquets : URP, Burst, Mathematics, Input System…
    └── Assets/
        ├── Scripts/Sim/                    SIMULATION PURE (C#, aucune référence à Unity)
        │   ├── Core/   Flight/   Weather/   World/   Items/
        ├── Scripts/Game/                   COUCHE JEU (lit la simulation, l'affiche)
        │   ├── World/ValleyBootstrap.cs    point d'entrée de la scène « Vallee »
        │   ├── Paraglider/                 voile, pilote, voile souple, vue 1re personne
        │   ├── Sky/  Audio/  UI/  Play/    ciel, sons, interface, commandes et HUD
        │   ├── HikeFly/                    objets, PNJ, navette, téléphérique
        │   └── Conv.cs                     passage du repère de la simulation à Unity
        ├── Scripts/Vegetation/ForestStreamer.cs   dessine la forêt procédurale
        ├── Editor/                         outils d'éditeur (construction, captures, build)
        ├── Editor/Vegetation/  Editor/Captures/
        ├── Tests/Editor/                   tests Unity (AudioTests)
        ├── Scenes/Vallee.unity             la scène du jeu
        ├── StreamingAssets/Regions/vallee_mickair/   relief cuit, forêt, sentiers, lieux
        ├── Resources/Audio/                mixeur audio
        ├── ThirdParty/                     assets tiers (non versionnés, récupérés par script)
        └── Generated/                      terrain, végétation, villages (non versionnés, construits)
```

---

## a. Pourquoi Unity et le pipeline URP

### 🧠 Explication

Godot 4.7 est un bon moteur, et le jeu Godot tournait dans le navigateur. Pourquoi changer ? Le client a fixé trois exigences qui dépassent ce que la version Godot pouvait faire (ADR-027) :

1. **Un rendu proche de la référence Ridge & Thermal** : ombres lointaines, nuages volumétriques, végétation dense, matériaux de sol photographiques. Le renderer Godot « Compatibility » (ADR-002) était un choix forcé par le Web, et il limitait la qualité.
2. **Une physique vérifiée sur des données réelles** : le modèle de voile doit se comparer à des fiches techniques et à des mesures publiées (dossier `docs/recherche/physique-reference.md`).
3. **Une vue première personne exceptionnelle** : mains, voile souple, suspentes qui suivent le tissu. Cela demande du calcul parallèle et un rendu fin.

**Pourquoi Unity 6 et URP ?** Le pipeline de rendu est la partie de Unity qui dessine l'image. Il existe trois pipelines : le **Built-in** (ancien), l'**URP** (Universal Render Pipeline, léger et polyvalent) et le **HDRP** (haute définition, pour les plates-formes puissantes). Le HDRP ne s'exporte pas en WebGL ; l'URP sort à la fois en application Mac et en WebGL. Le projet a donc choisi l'**URP** (version 17.5.0 du paquet, dans `unity/ChMickair/Packages/manifest.json`).

Trois paquets portent le travail lourd :

- **Burst** compile le code de calcul en code machine très rapide (le tissu de la voile souple, `WingJobs.cs`) ;
- **Mathematics** fournit les vecteurs et matrices adaptés à Burst ;
- **Input System** lit le clavier, la souris et la manette.

Le projet vit dans `unity/ChMickair/`, version **6000.5.8f1** (fichier `ProjectSettings/ProjectVersion.txt`). Licence : Unity **Personal**, gratuite (ADR-027).

### 🛠️ Pratique

1. Lis la version de l'éditeur :
   ```bash
   cat unity/ChMickair/ProjectSettings/ProjectVersion.txt
   ```
   Tu dois voir `m_EditorVersion: 6000.5.8f1`.
2. Repère les paquets clés :
   ```bash
   grep -n "universal\|burst\|mathematics\|inputsystem" unity/ChMickair/Packages/manifest.json
   ```
   Tu dois voir `com.unity.render-pipelines.universal` en `17.5.0`, `com.unity.burst` en `1.8.30`, `com.unity.mathematics` en `1.4.0`.

### ✏️ Exercice

Le pipeline URP se règle dans deux fichiers : `unity/ChMickair/Assets/Settings/ChMickair_URP.asset` et `ChMickair_Renderer.asset`. Trouve la ligne qui fixe le nombre de cascades d'ombre. Commande : `grep -n "shadowCascadeCount" unity/ChMickair/Assets/Editor/ProjectSetup.cs`. **Résultat attendu :** une ligne `urp.shadowCascadeCount = 4;`. Le réglage vient donc du script de configuration (`ProjectSetup.Run`, partie q), pas d'une modification manuelle de l'éditeur : le projet se reconstruit à l'identique.

---

## b. Deux couches : la simulation pure et le jeu

### 🧠 Explication

C'est la décision d'architecture la plus importante du jalon. Le projet se coupe en **deux couches** :

- **La simulation** (`unity/ChMickair/Assets/Scripts/Sim/`) calcule l'état du monde : le vent, les thermiques, la voile, le randonneur, les objets. Elle est écrite en C# pur, avec `System.Numerics` au lieu de `Vector3` de Unity. Son fichier d'assembly (`Sim/ChMickair.Sim.asmdef`) contient `"noEngineReferences": true` : Unity **refuse** de la compiler si elle référence un élément du moteur. Résultat : **zéro** ligne `UnityEngine` dans `Sim/` (on peut le vérifier, pratique 1).
- **La couche Game** (`unity/ChMickair/Assets/Scripts/Game/`) lit l'état de la simulation et l'affiche : caméras, modèles 3D, son, interface. Elle n'invente aucune physique ; elle transmet les commandes du joueur à la simulation.

**Pourquoi séparer ?**

1. **Tester hors Unity.** La simulation se compile avec le SDK .NET, sans ouvrir l'éditeur. `dotnet test` lance environ 170 tests en une quarantaine de secondes (37 s à la rédaction). Un test qui casse se voit immédiatement.
2. **Déterminisme.** La simulation avance par pas fixe de **1/120 s** (`SimClock.TickRate = 120`, fichier `Sim/Core/SimClock.cs`), indépendamment de l'image affichée. Mêmes entrées, mêmes résultats, sur n'importe quelle machine. Les tests le vérifient.
3. **Changer de moteur, ou de rendu, sans toucher à la physique.** La version Godot a montré que la physique et l'affichage se mélangent vite. Ici, la frontière est écrite dans le code.

Quatre projets de tests compilent des sous-ensembles de `Sim/`. Chacun est un `.csproj` qui inclut les fichiers par chemin relatif :

| Projet | Compile | Tests (rédaction) |
|---|---|---|
| `sim-tests/SimTests.csproj` | toute la simulation (`Sim/**`) | 171 : 138 réussis, 33 ignorés |
| `sim-tests-flight/FlightTests.csproj` | noyau, relief, `Sim/Flight` | 106 : 73 réussis, 33 ignorés |
| `sim-tests-world/WorldTests.csproj` | noyau, `Sim/World`, `Sim/Items` | 69 réussis |
| `sim-tests-weather/WeatherTests.csproj` | aérologie | 11 réussis |

Les « ignorés » sont des critères **non atteints**, marqués `[Ignore]` avec leur écart mesuré. On ne baisse jamais une cible pour faire passer un test (partie i).

La couche Game a ses propres tests : `unity/ChMickair/Assets/Tests/Editor/AudioTests.cs` (12 tests, lancés dans Unity).

### 🛠️ Pratique

1. Vérifie que la simulation ne dépend pas de Unity :
   ```bash
   grep -rl "UnityEngine" unity/ChMickair/Assets/Scripts/Sim | wc -l
   ```
   Tu dois voir `0`.
2. Lance les tests de la simulation complète. Le SDK est installé dans `/usr/local/share/dotnet` ; si `dotnet` n'est pas dans ton `PATH`, utilise le chemin complet :
   ```bash
   /usr/local/share/dotnet/dotnet test sim-tests
   ```
   La dernière ligne doit ressembler à `Réussi!  - échec : 0, réussite : 138, ignorée(s) : 33, total : 171`. Les nombres peuvent changer à mesure que le projet avance ; l'essentiel est **`échec : 0`**.

### ✏️ Exercice

Ouvre `unity/ChMickair/Assets/Scripts/Sim/Core/SimClock.cs` et trouve la constante `TickRate`. Calcule la durée d'un tick (`DT = 1 / TickRate`). **Résultat attendu :** `0,00833… s`, soit 8,33 ms. Puis calcule combien de ticks couvrent 10 secondes : **1 200**. C'est le même chiffre que le test de déterminisme de Godot (jalon 0).

---

## c. Le repère : passer de la simulation à Unity (`Conv.cs`)

### 🧠 Explication

La simulation a été écrite pour Godot, et Godot est en **main droite** : x vers la droite, y vers le haut, et **−z vers l'avant** (le nord). Unity est en **main gauche** : +z vers l'avant. Si l'on ne fait rien, toute la vallée est vue en miroir.

La solution tient en une règle : **un miroir sur l'axe z**. Un point de la simulation `(x, y, z)` devient `(x, y, −z)` dans Unity. Le fichier `Game/Conv.cs` contient ces conversions :

```csharp
public static class Conv
{
    public static Vector3 ToUnity(SN.Vector3 v) => new Vector3(v.X, v.Y, -v.Z);
    public static SN.Vector3 ToSim(Vector3 v) => new SN.Vector3(v.x, v.y, -v.z);
    public static Quaternion ToUnity(SN.Quaternion q) => new Quaternion(-q.X, -q.Y, q.Z, q.W);
    public static SN.Quaternion ToSim(Quaternion q) => new SN.Quaternion(-q.x, -q.y, q.z, q.w);
    public static Vector3 ToUnityXZ(SN.Vector2 xz, float y) => new Vector3(xz.X, y, -xz.Y);
    public static Quaternion Heading(float headingRad) => Quaternion.Euler(0f, headingRad * Mathf.Rad2Deg, 0f);
}
```

Deux détails à retenir :

- **Une rotation n'est pas un vecteur.** Pour un miroir, la rotation se transforme en `R' = M·R·M`. Pour un quaternion, cela donne `(−x, −y, z, w)` : c'est la ligne `ToUnity(SN.Quaternion)`.
- **Le cap.** La simulation compte le cap en radians, `0` pour le nord et `π/2` pour l'est. `Conv.Heading` le convertit en rotation autour de l'axe vertical. Le nord de la simulation (−z) devient donc le **+z** d'Unity : « cap 0 = +z », comme l'indique le commentaire d'en-tête du fichier.

### 🛠️ Pratique

1. Repère les appels à `Conv` dans le jeu :
   ```bash
   grep -rl "Conv\." unity/ChMickair/Assets/Scripts | wc -l
   ```
   Tu obtiens `10` : les objets qui se placent dans le monde passent par ce fichier.
2. Vérifie le sens du cap : `grep -n "Heading" unity/ChMickair/Assets/Scripts/Game/Conv.cs`.

### ✏️ Exercice

Un point de la simulation est à `(x = 120, y = 800, z = −300)`, c'est-à-dire **300 m au nord** de l'origine. Où est-il en Unity ? **Résultat attendu :** `(120, 800, 300)`. Il est donc à +300 sur z : **+z est bien le nord** dans Unity. Vérifie avec `ToUnity` : `new Vector3(v.X, v.Y, -v.Z)` avec `Z = −300` donne `+300`.

---

## d. Le relief : cuit à 25 m, affiné à 6,25 m

### 🧠 Explication

Le relief est la **vérité partagée** du jeu (ADR-027, ADR-029) : la marche, le vol, les décollages, les collisions et le rendu lisent la **même grille**. Si le rendu montrait une crête qui n'existe pas dans la simulation, le pilote « volerait » dans le vide.

L'histoire du relief tient en trois étapes.

1. **La cuisson hors ligne (jalon 1).** La vallée fictive, « Vallée du Mickair », fait 24 × 24 km. Son relief de départ est une grille de **961 × 961 points**, soit un pas de **25 m** (24 000 / 960). Le fichier `heights.f32` pèse 3,7 Mo (961² × 4 octets). Il est versionné.
2. **L'affinage à 6,25 m (ADR-029).** Le relief de 25 m est trop lisse : la référence veut des crêtes, des ravines et des parois. Le programme `Sim/World/TerrainRefiner.cs` produit une grille de **3 841 × 3 841 points**, soit un pas de **6,25 m** (24 000 / 3 840). Il procède en quatre passes déterministes :
   - un suréchantillonnage **bicubique** (courbes de Catmull-Rom) qui passe par les points d'origine ;
   - un **détail « ridged »** (crêtes), étiré dans le sens de la pente et plus fort en altitude ;
   - une **érosion** : thermique (les talus trop raides s'écroulent) puis hydraulique (6 millions de gouttes qui creusent les ravines) ;
   - des **contraintes** : le lac, les villages et les sentiers restent praticables, les décollages gardent leur pente, les atterrissages restent plats.
3. **La cuisson et le chargement.** Le programme `tools/terrain_bake/` (un petit projet .NET) s'appelle par `tools/bake_terrain.sh`. Il écrit `heights_hi.f32` (59 Mo, des flottants de 32 bits) et ajoute un bloc `"hi"` dans `region.json`. Au lancement, `RegionData.Load` lit ce fichier s'il existe.

Côté simulation, `RegionData.Hf` est le relief fin, utilisé partout. `RegionData.Coarse` garde le relief de 25 m : c'est la source de l'affinage, la grille de la forêt (`forest.u8`) et celle de la météo.

Côté rendu, `Editor/ValleyBuilder.cs` construit **5 × 5 tuiles** de Terrain Unity de 4 800 m, chacune avec 1 025 points (un point tous les 4,69 m). Chaque point de Unity est pris **exactement** sur le relief fin de la simulation (`Heightfield.HeightAt`). Les couches de sol (roche, éboulis, prairie, neige) se peignent selon la pente, la courbure et l'altitude.

Les coordonnées restent en flottants de 32 bits : à 6 ou 8 km de l'origine, un flottant n'a plus qu'environ 0,5 à 1 mm de précision. C'est une limite à garder en tête (partie m).

### 🛠️ Pratique

1. Vérifie la taille du relief fin :
   ```bash
   ls -l unity/ChMickair/Assets/StreamingAssets/Regions/vallee_mickair/heights_hi.f32
   ```
   Tu dois voir environ `59013124` octets. Ce fichier est **ignoré par Git** (il est trop gros et se régénère) : après un clone, il faut le cuire.
2. Relance la cuisson (environ une minute sur 8 cœurs) :
   ```bash
   tools/bake_terrain.sh
   ```
   Le script écrit le bloc `hi` de `region.json`, avec la durée de cuisson. Les options de diagnostic utiles : `--no-erode`, `--no-detail`, `--png <fichier>` (image d'ombrage pour contrôle).

### ✏️ Exercice

Vérifie les trois nombres du relief. (a) Le pas de la grille fine est `24 000 m / 3 840 intervalles` : **6,25 m**. (b) Le pas de la grille de 25 m est `24 000 / 960` : **25 m**. (c) Le pas d'une tuile Unity est `4 800 m / 1 024 intervalles` : **4,69 m** (1 025 points par côté). Mesure ensuite l'écart de taille : 3 841² × 4 = 59 013 124 octets, contre 961² × 4 = 3 694 084 octets : la grille fine **pèse environ 16 fois plus** (3 841² / 961² ≈ 16). Pourquoi 16 et non 4 ? Parce que la grille a 4 fois plus de points **dans chaque direction** : 4 × 4 = **16** fois plus de points au total.

---

## e. Construire la scène : ValleyBuilder, VegetationBuilder, VillageBuilder

### 🧠 Explication

La scène `unity/ChMickair/Assets/Scenes/Vallee.unity` ne contient presque rien à la main. Elle est **construite par des outils d'éditeur**, des scripts C# qui s'exécutent dans Unity et créent les objets. Ce choix a deux avantages : la scène est reproductible (on la reconstruit à l'identique), et elle se versionne en code plutôt qu'en clics.

Les trois constructeurs s'enchaînent dans cet ordre :

```
ProjectSetup.Run          configure le projet (URP, rendu, copie de profondeur)
   │
ValleyBuilder.Build       terrain 5 × 5 tuiles, couches de sol, lac, soleil, brume
   │
VegetationBuilder.Build   pose la forêt (ForestStreamer), l'herbe, les fleurs et les rochers
   │
VillageBuilder.Build      villages, chalets, église, téléphérique, mobilier, PNJ
```

Chaque constructeur est une classe statique avec une méthode `Build()`, déclarée dans `unity/ChMickair/Assets/Editor/` :

| Classe | Fichier | Entrée de menu |
|---|---|---|
| `ProjectSetup.Run` | `Editor/ProjectSetup.cs` | Ch'Mickair › Configurer le projet |
| `ValleyBuilder.Build` | `Editor/ValleyBuilder.cs` | Ch'Mickair › Construire la vallée |
| `VegetationBuilder.Build` | `Editor/Vegetation/VegetationBuilder.cs` | Ch'Mickair › Végétation |
| `VillageBuilder.Build` | `Editor/VillageBuilder.cs` | Ch'Mickair › Villages |

Le **runtime** (le jeu lui-même) ne construit que ce qui doit bouger ou réagir. `Scripts/Game/World/ValleyBootstrap.cs` est le point d'entrée de la scène : il charge la région, crée la simulation (horloge, marcheur, météo, parapente), puis choisit la caméra et l'interface. Son commentaire d'en-tête donne la boucle de jeu : menu, commandes, pas de simulation, visuels, interface.

Pourquoi ne pas tout faire au runtime ? Un terrain de 24 km construit à chaque lancement prendrait du temps, et l'éditeur permet de voir le résultat et de le corriger avant le build.

### 🛠️ Pratique

1. Ouvre le projet dans Unity (partie A de l'installation), puis le menu **Ch'Mickair › Construire la vallée**. Attends la fin de chaque étape (la durée dépend de la machine), puis lance le menu **Végétation** et **Villages** dans cet ordre.
2. En ligne de commande, chaque étape se lance avec `tools/unity_batch.sh` :
   ```bash
   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.ProjectSetup.Run
   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.ValleyBuilder.Build
   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.Vegetation.VegetationBuilder.Build
   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.VillageBuilder.Build
   ```
   Chaque commande se termine par `[unity_batch] code de sortie 0`. Le dossier `Assets/Generated/` (terrains, couches, villages) est créé par ces étapes : il n'est pas versionné.

### ✏️ Exercice

Compte les menus de construction : `grep -rn "MenuItem(\"Ch'Mickair" unity/ChMickair/Assets/Editor | wc -l`. **Résultat attendu :** `6`. Puis explique pourquoi `ValleyBuilder` doit passer avant `VegetationBuilder` : la végétation se pose « sur la scène Vallee.unity déjà construite », comme l'indique son commentaire d'en-tête.

---

## f. Disposition du monde et collisions dans la simulation

### 🧠 Explication

Le client a posé une exigence simple : **« impossible de passer à travers des objets »**, à pied comme en vol (ADR-028). Dans la version Godot, la position des chalets, des arbres et des pylônes était calculée par le code d'**affichage**. La simulation ne les connaissait pas, donc elle ne pouvait pas les éviter.

La règle du jalon R : **la simulation décide où sont les objets.** `Sim/World/WorldLayout.cs` calcule la disposition une fois, de façon déterministe (graines fixes, comme `FNV-1a` de l'identifiant d'un village). Il produit les maisons, églises, abris, gares, pylônes, arrêts de navette, manches à air, panneaux et balises. Le rendu Unity lit ces listes, il ne les recalcule pas.

Les collisions reposent sur `Sim/World/ObstacleField.cs`, qui implémente l'interface `IObstacles`. Chaque objet est remplacé par une **forme convexe simple et exacte** :

- **prisme** : un polygone extrudé et tourné (une boîte, un toit à deux pans) ;
- **solide de révolution** : un profil convexe tourné autour de la verticale (tronc, couronne, pylône, personne) ;
- **capsule** : une ligne épaissie (câble, montant).

Les formes sont rangées dans une **grille de 16 m** (format CSR, sans allocation). Le test de collision est `Overlap` (un point est-il dans une forme ?) et le balayage `SweepSphere` avance le long d'un déplacement sans « effet tunnel ». Un marcheur est représenté par deux sphères de 0,3 m (à 0,75 m et à 1,35 m du sol) : on enjambe les obstacles de moins de 0,45 m.

Trois mots pour la suite : **ce que la simulation sait, le rendu le montre**. Le même arbre est à la même place pour le marcheur et pour l'œil.

### 🛠️ Pratique

1. Repère les règles de placement : `grep -n "AcceptTree\|sentier\|Trail" unity/ChMickair/Assets/Scripts/Sim/World/WorldLayout.cs | head`. Tu dois voir les règles « rien sur un sentier ».
2. Lance les tests de disposition et de collisions :
   ```bash
   /usr/local/share/dotnet/dotnet test sim-tests --filter "FullyQualifiedName~LayoutTests"
   ```
   Tous doivent réussir (`échec : 0`).

### ✏️ Exercice

La portée d'une requête de forêt est le rayon de la sphère plus 7,25 m (ADR-028, révision). Pour une sphère de 0,3 m, la portée vaut donc 0,3 + 7,25 = **7,55 m**. Une cellule de 16 m mesure 8 m de demi-côté. Si la sphère est au centre de sa cellule, la portée reste dans cette cellule : **une** cellule suffit. Si elle est près d'un bord, la portée déborde dans les voisines : au maximum **quatre** cellules (deux en x, deux en z). **Résultat attendu :** de une à quatre cellules, selon la position de la sphère.

---

## g. La forêt procédurale : définie, pas stockée

### 🧠 Explication

Une forêt alpine compte **300 à 600 arbres par hectare**. Sur 576 km², cela fait des millions d'arbres. La version intermédiaire stockait 17 639 arbres dans une liste : elle donnait des points épars sur de la terre brune, pas une forêt (ADR-028, révision).

La solution : **l'arbre n'est pas stocké, il est défini**. `Sim/World/ForestField.cs` découpe le monde en **cellules de 16 m**. Chaque cellule contient **4 × 4 emplacements de 4 m**, soit 16 emplacements. Pour chaque emplacement, un tirage déterministe (hash de la cellule et de l'emplacement, graine `4242`) décide :

- s'il y a un arbre (la densité dépend de la carte de forêt, de l'altitude, de la pente et de clairières tirées par bruit) ;
- sa position exacte dans l'emplacement ;
- son espèce (feuillus sous 1 250 m, épicéas, mélèzes, pins cembro plus haut) ;
- sa taille et sa rotation.

Le maximum de densité est de **0,06 arbre par m²** (environ 600 par hectare). Une cellule de 16 m (256 m²) en contient donc au plus une quinzaine. Les exclusions (sentiers, bâtiments, zones libres) s'appliquent à la génération de la cellule : `WorldLayout.AcceptTree`.

**Le rendu** est `Scripts/Vegetation/ForestStreamer.cs`. Il ne crée pas un objet par arbre : il dessine les arbres par **instanciation GPU** (`Graphics.RenderMeshInstanced`, 1 023 instances par appel). Trois niveaux de détail : tronc et feuillage complet jusqu'à 170 m (avec ombres), feuillage allégé jusqu'à 420 m, silhouettes jusqu'à 1 100 m. Les listes sont reconstruites par blocs de 64 m, au fil des déplacements de la caméra.

Limite assumée : au-delà de 1,1 km, la forêt n'est plus dessinée ; elle se lit par la couleur du sol, peint sombre sous le couvert dense.

### 🛠️ Pratique

1. Vérifie que les Terrains ne contiennent aucun arbre : `grep -n "AUCUN arbre" unity/ChMickair/Assets/Editor/Vegetation/VegetationBuilder.cs`. Tu dois voir la ligne qui le dit.
2. Lance les tests de densité et de déterminisme :
   ```bash
   /usr/local/share/dotnet/dotnet test sim-tests --filter "FullyQualifiedName~LayoutTests"
   ```

### ✏️ Exercice

Calcule le nombre d'emplacements par cellule : 4 × 4 = **16**. Puis le nombre maximal d'arbres par cellule : 0,06 arbre/m² × 256 m² = **15,36**, soit au plus 15 arbres. Enfin, l'hectare : 0,06 × 10 000 = **600 arbres par hectare**, ce qui correspond au plafond annoncé par la documentation. Explique pourquoi le fait de **ne pas stocker** les arbres sauve de la mémoire : il suffit de connaître la graine et les règles.

---

## h. Le modèle de vol : la Windtech Bios S et ses critères chiffrés

### 🧠 Explication

Le modèle de vol (`Sim/Flight/`) est le cœur du parapente. Il reprend le modèle **v2** décrit au chapitre « Modèle de vol v2 » de `docs/recherche/physique-reference.md`, porté en C#, avec une voile de 49 cellules modélisée par **suspentes et nervures** (XPBD, avancé par l'horloge de 1/120 s).

Le modèle est **étalonné sur une voile réelle**, la **Windtech Bios S**. Sa géométrie vient de la fiche constructeur et se lit dans `Sim/Flight/WingSpec.cs` :

```csharp
public static WingSpec BiosS() => Bios("S", 25.33f, 22.02f, 11.55f, 9.32f, 2.72f, 6.92f, 239f, 4.2f, 75f, 95f);
```

Les arguments sont la surface à plat (25,33 m²), la surface projetée (22,02 m²), l'envergure à plat (11,55 m), l'envergure projetée (9,32 m), la corde à la racine (2,72 m), la longueur des suspentes depuis les mousquetons (6,92 m), la longueur totale de suspentes (239 m), la masse de la voile (4,2 kg) et la plage de poids total volant (75 à 95 kg). Le commentaire du fichier indique la **source** de chaque valeur, avec une étiquette :

| Étiquette | Sens |
|---|---|
| `[C]` | fiche constructeur |
| `[M]` | mesure publiée |
| `[N]` | norme EN 926-2 (certification) |
| `[T]` | théorie (physique) |
| `[E]` | estimation dans une plage physique connue |

**Les critères d'acceptation.** Le dossier `docs/recherche/physique-reference.md` (§ 12) liste des critères chiffrés. Chacun est un test, nommé par son identifiant et sa source. `sim-tests/FlightCriteriaTests.cs` les implémente :

- **P** : polaire et performances (vitesse de trim, vitesse max, vitesse mini, chute mini, finesse, course de frein) ;
- **V** : virages (taux de virage, facteur de charge, chute en virage, spirales) ;
- **D** : dynamique (période courte, pendule de tangage, roulis, élévateurs arrière, robustesse des commandes) ;
- **I** : incidents (décrochage, parachutal, fermetures, « B » qui décroche, tendance à la spirale) ;
- **L** : décollage et pénétration dans les obstacles ;
- **A** : aérologie avancée (profil du vent, thermique d'Allen, turbulence de Dryden) ;
- **N** : numérique (indépendance au pas de temps, invariance galiléenne, origine flottante, déterminisme, bilan d'énergie).

Un exemple, le critère de chute minimale (`P4_MinSink`, source `[M]`) : il calcule la polaire aux freins (de 0 à 80 cm par pas de 2,5 cm), prend la plus faible chute non décrochée et doit trouver environ **1,02 m/s** (mesurée sur la Hook 3, voile de référence du dossier). Le test est dans le code, il se lit comme un texte.

Conditions par défaut : Bios S, pilote de 85 kg, air calme, 1 000 m (atmosphère standard), vitesses vraies, 40 s de mise en régime, moyenne sur 15 s.

### 🛠️ Pratique

1. Repère la géométrie de la voile dans le code :
   ```bash
   grep -n "BiosS()" unity/ChMickair/Assets/Scripts/Sim/Flight/WingSpec.cs
   ```
2. Lance les critères de vol :
   ```bash
   /usr/local/share/dotnet/dotnet test sim-tests --filter "FullyQualifiedName~FlightCriteriaTests"
   ```
   Le résumé doit donner `échec : 0`. Les critères non atteints sont **ignorés** (`ignorée(s)`), avec leur écart écrit dans l'attribut `[Ignore("…")]`.

### ✏️ Exercice

Calcule la **surface projetée**, à partir de la surface à plat : 22,02 / 25,33 = **0,87** (87 %). Le rapport vient de la fiche constructeur : vue de dessus, l'arc de la voile est plus court que la voile à plat. Puis calcule la **charge alaire** au poids minimal : (75 kg) / 25,33 m² = **2,96 kg/m²**. Explique pourquoi une voile plus chargée vole plus vite : la vitesse de trim croît avec la racine de la charge alaire.

---

## i. Ce qui est atteint, ce qui reste

### 🧠 Explication

Un jalon ne se juge pas à la couleur de ses images. Le critère de validation est **la physique mesurée**, et le dépôt donne des chiffres. Le principe : un critère **non atteint** n'est jamais affaibli. Il reste `[Ignore]` avec la mesure exacte, pour qu'on sache ce qui manque.

**Atteint** (tests qui passent) :

- la polaire et les vitesses (P1 à P13) ;
- les formules de virage et de facteur de charge (V1 à V4, V8) ;
- le pendule de tangage et la course de frein (D2, D3, D6) ;
- le décrochage complet (I1), le parachutal (I2), la fermeture asymétrique à 50 % (I3), la fermeture frontale (I6), la tendance à la spirale (I9) et les incidents désactivés (I10) ;
- les deux critères de décollage (L1, L4) ;
- le numérique (N2 à N5).

**Reste** (tests `[Ignore]`, chiffres du code à la date de rédaction) :

| Critère | Écart mesuré | Cible |
|---|---|---|
| V5 spirale : facteur de charge | 5,53 G | ≤ 5,5 G |
| V6 sortie de spirale | 1 596° | < 720° |
| V7 spirale douce | non obtenue (360° en 33 s) | spirale douce à 3-5 m/s |
| D1 période courte, amortissement | ζ = 0,12 | 0,2 à 0,6 |
| D4 amortissement en roulis | pics de roulis non décroissants | décroissance |
| D5 élévateurs arrière | 180° en 28,2 s | < 20 s |
| I4 grande fermeture accélérée | chute max 2,4 m/s | 15 à 24 m/s |
| I5 fermeture maintenue | marge de frein 11 % | vol droit possible |
| I7 oreilles + accélérateur | 3,11 m/s | 3,5 à 4,5 m/s |
| I8 décrochage en B | abattée 33° ; sortie 3,6 s | ≤ 30° ; < 3 s |
| N1 indépendance au pas de temps | −3,3 % à 1/240 s | faible écart |
| A1 à A7 aérologie avancée | non implémenté | profil log., Allen, Dryden… |

Le virage au frein 30 % est un cas à part : les tests annoncent environ **34 s** pour un tour complet, contre une cible de **15 à 20 s** dans `FlightTests.cs` (l'autre commentaire indique « 10 à 22 s »). Les deux cibles ne sont pas harmonisées ; c'est un point à trancher.

**Ce qui reste hors de la physique**, mais dans le jalon :

- pas d'**aérodynamique sur le tissu** de la voile souple (elle ne gonfle pas au vent seul) ;
- pas d'**auto-collision** du tissu (un pli peut traverser un autre) ;
- les **redécollages face au vent** ne sont pas atteints (CHANGELOG, § 15.14) ;
- un **rangement** n'est qu'un paquet posé au sol, pas une housse.

### 🛠️ Pratique

1. Compte les critères ignorés dans la simulation :
   ```bash
   grep -c "\[Ignore" sim-tests/FlightCriteriaTests.cs
   ```
   Tu obtiens `20`, mais deux lignes sont des commentaires qui citent le mot : **18** critères réellement ignorés.
2. Lis l'écart d'un critère, par exemple l'indépendance au pas de temps : `grep -n "N1_TimeStepIndependence" -B1 sim-tests/FlightCriteriaTests.cs`.

### ✏️ Exercice

Le critère **D5** demande moins de 20 s pour tourner de 180° aux élévateurs arrière. La mesure est de 28,2 s. Calcule l'écart : (28,2 − 20) / 20 = **41 %** de trop. Puis calcule la vitesse de rotation nécessaire pour y arriver : 180° / 20 s = **9° par seconde** au minimum. Réponse : la physique doit tourner **plus vite** de 41 %. Ne baisse pas la cible : l'en-tête de `sim-tests/FlightCriteriaTests.cs` pose la règle, un critère non atteint n'est jamais affaibli.

---

## j. L'état du pilote : étalage, vol, posé, rangement, redécollage

### 🧠 Explication

Le parapente n'est pas seulement une voile qui vole. Il y a le **cycle complet** : on étale la voile, on la gonfle, on vole, on se pose, on la plie, on repart à pied. La simulation modélise ce cycle comme une **machine à états** (`Sim/Flight/Paraglider.cs`) :

```csharp
public enum State { Inflating, Ground, Flying, Landed, Crashed, Aborted, InTree, Settling }
public enum WingStowage { Spread, Folding, Packed, Spreading }
```

- `Inflating` : gonflage au sol ; `Ground` : pieds au sol, voile portante ; `Flying` : en vol ;
- `Settling` : pieds au sol, la voile retombe après le toucher (rangement refusé) ;
- `Landed` : posé, voile couchée, rangement permis (physique figée) ;
- `Crashed`, `Aborted`, `InTree` : les fins de vol manquées.

L'**étalage** (`WingStowage`) va de `Spreading` (on déroule) à `Spread` (voile à plat), puis `Folding` (on plie) et `Packed` (dans le sac). Un détail important : le **pilote crashe, la voile non**. Une voile qui touche le sol se pose, puis s'affaisse en 2 à 4 secondes (`Settling`) ; le redécollage se fait par la course, sur une pente d'environ 15°, avec la vitesse air conservée.

La **position** du pilote n'est pas un détail. Pendant l'étalage, la simulation garde le pilote à son ancien point. La caméra doit donc viser la voile là où elle est vraiment : `ValleyBootstrap` ancre la caméra au sol pendant l'étalage et le pliage (partie l).

### 🛠️ Pratique

1. Lis les états dans le code :
   ```bash
   grep -n "public enum State\|public enum WingStowage" unity/ChMickair/Assets/Scripts/Sim/Flight/Paraglider.cs
   ```
2. Lance les tests du sol et du posé :
   ```bash
   /usr/local/share/dotnet/dotnet test sim-tests --filter "FullyQualifiedName~FlightGroundTests"
   ```

### ✏️ Exercice

Compte les états de la machine : il y en a **8** dans `State` et **4** dans `WingStowage`. Un parapente en vol est donc dans **un** état de chaque liste à la fois : par exemple `(Flying, Spread)`. Explique pourquoi `Settling` et `Landed` sont distincts : dans le premier, la physique tourne encore (la voile retombe), dans le second elle est figée et le rangement est permis.

---

## k. La voile souple : le tissu qui se plie et retombe

### 🧠 Explication

La voile de la simulation est un **modèle de nervures**, pas un tissu. Pour le rendu et le ressenti, le jalon ajoute une **voile souple** (`Game/Paraglider/SoftCanopy.cs`) : un tissu de **500 points** (nervures et bords), modélisé en **masses-ressorts** par la méthode XPBD (la même famille que la simulation).

- La **forme de la simulation** est la cible du tissu : le tissu tend vers elle.
- La **raideur** dépend de la pression de chaque nervure : gonflée, la voile est rigide ; fermée, elle est lâche.
- Le tissu **se replie, se froisse, tombe** sous la gravité, **se pose sur le relief** (`GroundWorld`, jamais sous le sol) et **se regonfle**.
- Les **suspentes** (`LineRig.cs`) suivent le tissu : couchées, elles font une chaînette ; tendues, elles restent droites.

Le calcul lourd est fait par **Burst** (`Game/Paraglider/WingJobs.cs`) : `WingPointsJob` calcule les sommets, `DisplaceJob` déplace le tissu par interpolation bilinéaire entre quatre points voisins. Burst est là pour que ce calcul tienne dans le budget d'une image.

Les mesures du projet, faites sur le build joueur (`ParagliderBench`) : **1,41 ms** par image en vol (cible ≤ 1,5 ms), **1,74 ms** pendant l'étalage et le rangement (cible ≤ 1,8 ms). Avant l'optimisation, l'étalage prenait 7,4 ms en éditeur.

Limites connues : pas d'aérodynamique sur le tissu, pas d'auto-collision, obstacles testés seulement sous 3 m du sol.

### 🛠️ Pratique

1. Lance la mesure de performance du parapente dans le build joueur (après l'étape Mac, partie q) :
   ```bash
   unity/ChMickair/Builds/Mac/ChMickair.app/Contents/MacOS/ChMickair -batchmode -nographics -logFile /tmp/bench.log --bench-parapente
   ```
   Le journal affiche les temps moyens. Le drapeau `--bench-parapente` est lu dans `Game/Paraglider/ParagliderBench.cs`.
2. Repère les tâches Burst : `grep -n "struct .*Job" unity/ChMickair/Assets/Scripts/Game/Paraglider/WingJobs.cs`.

### ✏️ Exercice

Le budget d'une image à 60 IPS est de **1 000 / 60 = 16,7 ms**. La voile souple prend 1,41 ms en vol : elle occupe **8,4 %** du budget. Calcule la même part pour l'étalage (1,74 ms) : **10,4 %**. Explique pourquoi on mesure en **build joueur** plutôt qu'en éditeur : l'éditeur ajoute ses propres coûts (outils, vérifications) : seule la mesure du build joueur dit ce que coûte le jeu.

---

## l. Caméras et vue première personne

### 🧠 Explication

Il y a plusieurs caméras, et elles sont **choisies par le code**, pas posées à la main dans la scène. `ValleyBootstrap.SetupCamera` crée la caméra du jeu, lui ajoute un `AudioListener` (partie n) et la place selon le mode :

- **Poursuite** : derrière le pilote, à 15 m et 7 m de haut pendant l'étalage ;
- **Troisième personne** : à pied, la caméra revient doucement derrière le randonneur après une seconde sans mouvement de souris (τ 0,6 s) ;
- **Première personne** : `Game/Paraglider/FirstPersonView.cs` place la caméra aux yeux du pilote, liée à la sellette.

La vue première personne a ses réglages propres. Le champ de vision **horizontal** est de **105°** par défaut (réglable de 75° à 120°). La caméra est reculée de **26 cm** par rapport aux yeux, pour que les élévateurs se voient en V de chaque côté et que les mains tenues sous les poulies apparaissent au bas du cadre. Le code convertit le champ horizontal en champ vertical :

```csharp
_cam.fieldOfView = Camera.HorizontalToVerticalFieldOfView(HorizontalFov, Mathf.Max(0.1f, _cam.aspect));
```

Le casque du pilote est masqué dans cette vue, sinon la caméra verrait l'intérieur de la coque. Le code vérifie cela **à chaque image**, car la tête du pilote peut changer (voile créée au décollage).

Les mains sont posées sur les poignées de frein, sous la poulie C (`PilotRig.cs`). Leur course réelle (0 à 80 cm) vient de la simulation. Limite : le bras (0,57 m) ne peut pas tenir la poignée plus haut que 0,78 m environ.

### 🛠️ Pratique

1. Repère le champ de vision : `grep -n "HorizontalFov" unity/ChMickair/Assets/Scripts/Game/Paraglider/FirstPersonView.cs | head -3`.
2. Dans l'application, appuie sur **V** pour changer de vue (voir le menu d'aide) et regarde les mains en première personne.

### ✏️ Exercice

Calcule le champ vertical correspondant à un champ horizontal de 105° pour un écran 16:9. Formule : `tan(v/2) = tan(h/2) / aspect`. Avec `tan(52,5°) = 1,303` et `aspect = 1,778` : `tan(v/2) = 0,733`, donc `v/2 ≈ 36,3°`, soit **≈ 72,5°** vertical. C'est le chiffre donné par le commentaire de `FirstPersonView.cs` (« ≈ 72° vertical en 16:9 »).

---

## m. Interface : vario e-ink, TextMesh Pro, canevas en superposition

### 🧠 Explication

L'interface a posé un problème précis, et sa cause est instructive : **le texte tremblait**. À chaque image, les lettres se décalaient de 1 à 15 pixels, même immobiles. Les lettres « manquaient » aussi dans les captures (« pèces », « Selette »).

La cause tient à la **précision des flottants** (CHANGELOG, entrée « Interface : textes qui bougent »). Le canevas de l'interface était en mode **« Screen Space – Camera »** : il se plaçait à 0,1 m devant la caméra du jeu. Or cette caméra est à **6 à 8 km** de l'origine du monde. À cette distance, un flottant de 32 bits n'a plus qu'environ **0,5 à 1 mm** de précision. Le canevas héritait donc de cette imprécision, et les positions sautaient d'une image à l'autre.

**La correction** : le HUD passe en **« Screen Space – Overlay »**. Un canevas en superposition ne dépend plus de la caméra : il se dessine directement à l'écran, en pixels, sans passer par la position du monde. Le code le règle dans `Game/Play/PlayHud.cs` :

```csharp
canvas.renderMode = RenderMode.ScreenSpaceOverlay;
```

Les captures d'éditeur font l'inverse (`Editor/Captures/HudCapture.cs`) : elles mettent le canevas en « Screen Space – Camera » sur une caméra placée **à l'origine**, pour le dessiner correctement dans les images.

**TextMesh Pro** remplace les anciens textes uGUI (qui perdaient des lettres avec la police LegacyRuntime). Le paquet TMP fournit une police SDF, nette à toute taille. L'atlas de la police est pré-rempli avec les 178 caractères de l'interface (`Editor/Ui/TmpSetup.cs`). Les chiffres sont à **chasse fixe** (`<mspace>`), pour que le vario ne « danse » pas.

**Le vario « e-ink »** (`Game/UI/VarioInstrument.cs`) reprend l'esprit de l'écran de la référence du client : boîtier sombre, écran gris clair, chiffre de vario avec flèche, histogramme des 30 dernières secondes, ALT, AGL et GS. Les valeurs sont mises à jour **5 fois par seconde**, avec un lissage de 0,4 s.

### 🛠️ Pratique

1. Vérifie que le HUD est en superposition :
   ```bash
   grep -rn "ScreenSpaceOverlay" unity/ChMickair/Assets/Scripts/Game | cut -c1-160
   ```
   Tu dois voir `PlayHud.cs` et `HikeFlyUi.cs`.
2. Vérifie la stabilité des textes avec la capture dédiée : `tools/unity_batch.sh -executeMethod ChMickair.EditorTools.TextStabilityCapture.Run -captureDir <dossier>` (le script mesure les déplacements sur 30 images).

### ✏️ Exercice

Calcule la précision d'un flottant de 32 bits à 6 km de l'origine : un flottant a 23 bits de mantisse, donc une précision relative d'environ 2⁻²³ ≈ 1,2 × 10⁻⁷. À 6 000 m : 6 000 × 1,2 × 10⁻⁷ = **0,7 mm**, ce qui correspond à la valeur citée (0,5 à 1 mm). Un canevas placé à 0,1 m de la caméra voit cette erreur sous un angle de 0,7 mm / 0,1 m = 0,007 rad, soit **0,4°**. Sur un écran de 1 600 px couvrant 60°, 1° vaut environ 27 px : l'erreur fait donc environ **11 px** de saut. C'est la cause du tremblement mesuré (1 à 15 px).

---

## n. Le son : pourquoi le jeu était silencieux

### 🧠 Explication

Le son ne marchait pas, et la cause est une règle de Unity : **sans `AudioListener`, aucun son n'est émis**. La scène `Vallee.unity` n'a pas de caméra ; la caméra est créée par le code. Elle n'avait donc pas d'`AudioListener`, et tous les sons (vario, vent, pas, interface) restaient muets.

La correction est dans `ValleyBootstrap.SetupCamera` :

```csharp
if (cam.GetComponent<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
```

Et `Game/Audio/GameAudio.cs` garantit la présence d'un seul `AudioListener` à chaque image : c'est un filet de sécurité.

Les sons sont **générés par code** (`Synth.cs`, `SoundBank.cs`), sans fichier audio. Le vario suit une loi (`VarioLaw.cs`) : bips de 700 Hz à plat, fréquence qui monte de 120 Hz par m/s, cadence de 0,6 s à 0,14 s, silence entre −2,5 et +0,1 m/s, tonalité grave continue sous −2,5 m/s. Le mixeur `Resources/Audio/ChMickairMixer.mixer` a quatre groupes : **Vario**, **Ambiance**, **Effets**, **Interface**. Le réglage « Volume du vario » ne pilote que le groupe Vario.

Les **12 tests** de `Tests/Editor/AudioTests.cs` vérifient l'amplitude, la fréquence, la loi du vario, les groupes du mixeur et l'unicité de l'`AudioListener`.

Limite : le son réel n'a pas été écouté sur le poste de rédaction. Les tests vérifient les nombres, pas l'oreille.

### 🛠️ Pratique

1. Vérifie que la caméra porte un écouteur : `grep -rn "AudioListener" unity/ChMickair/Assets/Scripts/Game | cut -c1-170`.
2. Lance les tests Unity en ligne de commande : `tools/unity_batch.sh -executeMethod ChMickair.EditorTools.RunEditTests.Run`. Les résultats sont écrits dans `unity/ChMickair/Library/chmickair_tests.txt`, et le code de sortie vaut `0` si tout passe.

### ✏️ Exercice

Calcule la fréquence du vario à **+3 m/s** : 700 Hz + 120 × 3 = **1 060 Hz**. Puis calcule l'intervalle entre deux bips à **+3 m/s**, sachant que la cadence va de 0,6 s (faible montée) à 0,14 s (forte montée) : tu dois trouver un intervalle compris entre 0,14 s et 0,6 s, en pratique le bip est le plus rapide à la cadence maximale de 0,14 s. Explique pourquoi ce calcul ne peut pas être remplacé par un fichier audio joué en boucle : le vario doit suivre la vitesse verticale réelle, qui change à chaque tick.

---

## o. Hike & Fly : objets, personnages, navette, téléphérique

### 🧠 Explication

Le jalon 4 faisait une boucle complète (marche, vol, retour). Le jalon R la porte dans Unity (ADR-023 à ADR-026, pour la logique). La **logique** reste dans la simulation ; le composant `Game/HikeFly/HikeFlyGame.cs` ne fait que la relier à la marche, aux fenêtres et aux visuels.

Quatre sous-systèmes :

- **Objets** : `Sim/Items/ItemCatalog.cs` décrit chaque objet par des données (famille, poids, prix, effet), `Inventory.cs` gère le sac (poids, matériel, consommables), `WorldItems.cs` place les objets dans le monde. Le catalogue est un dictionnaire de données, et non une classe par objet : ajouter un objet, c'est ajouter une ligne.
- **Personnages** : `Sim/World/Npcs.cs` contient Lucie (boutique et forfait du téléphérique), Marcel (quête de la cloche) et Anna (refuge). Chaque interaction propose des **options** (texte et action), et l'action modifie l'inventaire. `NpcFigures.cs` et `NpcAnchor.cs` les placent dans le monde, au sol et à l'abri qui leur est réservé.
- **Navette** : `Sim/World/Shuttle.cs` roule sur le réseau de sentiers entre villages, hameaux et atterrissages, et ramène les pilotes posés. Le minibus (`HikeFlyMinibus.cs`) est suspendu sur le relief : chaque moyeu est posé sur le sol sous lui (écart mesuré : 1 mm). Vitesse : en pente montante, plus lente ; dans les virages, plus lente encore (`Walker.VehicleTarget`).
- **Navette à la demande (v29)** : un seul minibus, garé à Saint-Aile au lancement, roule par les chemins. Si tu attends à un arrêt, il part de l'endroit où il est garé et vient te chercher (`Sim/World/ShuttleBus.cs`, sans état à sauver : il repart de Saint-Aile au chargement). À l'arrêt, « Le minibus arrive dans … » ou « est à l'arrêt » (horaires simples). Le trajet est accéléré ×4 par défaut ; R alterne ×1, ×4, ×16, Entrée arrive tout de suite. Pendant le trajet, la caméra est à l'extérieur et suit le minibus (`ValleyBootstrap.UpdateCamera`, `IHikeExtension.VehicleView`) ; une ligne « Navette vers … · reste … » remplace l'indicateur à pied, sans vent ni verdict de décollage.
- **Téléphérique en vue (v29)** : dans la cabine, la caméra est à l'extérieur et suit la cabine le long du câble (ce n'est plus la paroi rouge). La ligne du trajet indique la destination et le temps restant.
- **Téléphérique** : `Sim/World/CableCar.cs` est une **boucle** : la montée et la descente sont les deux moitiés d'un même anneau. Toutes les cabines tournent à la même vitesse, donc aucune ne dépasse une autre. La cabine du joueur est l'une des cabines de l'anneau (`CableCar.Ring`).

**Sauvegarde.** La progression (pièces, sac, matériel, collection, drapeaux) est écrite dans `progress.json`, dans le dossier `Application.persistentDataPath` de Unity. Le nom de l'éditeur et du produit est « Ch'Mickair ».

**Les lieux.** `Sim/World/Hamlets.cs` place les hameaux près des décollages et des gares. Chacun a une fontaine (une gourde gratuite qui réapparaît) et un arrêt de navette.

### 🛠️ Pratique

1. Compte les familles d'objets (la règle Godot se retrouve dans le catalogue C#) :
   ```bash
   grep -n "enum ItemKind" unity/ChMickair/Assets/Scripts/Sim/Items/ItemCatalog.cs
   ```
   Tu dois voir `enum ItemKind { Utility, Collection, Coin, Gear }` : les quatre familles du jalon 4, portées en C#.
2. Lance les tests des objets et de la navette :
   ```bash
   /usr/local/share/dotnet/dotnet test sim-tests-world
   ```
   Le résumé doit donner `échec : 0`, avec 69 réussis.

### ✏️ Exercice

Le téléphérique de Saint-Aile est un raccourci d'environ 1 360 m de dénivelé. Les cabines sont espacées d'environ **200 m** sur l'anneau, dont la longueur vaut 2 × `Length`. Calcule le nombre de cabines que contiendrait un anneau de 2 × 3 000 m : **6 000 / 200 = 30** cabines. Explique pourquoi accélérer le trajet accélère toute la boucle à la fois, et pourquoi aucune cabine ne peut rattraper une autre.

---

## p. Ciel et nuages : le bug de profondeur de l'URP

### 🧠 Explication

Le ciel est piloté par la météo de la simulation (`Game/Sky/SkyRig.cs`) : skybox, nuages volumétriques, soleil, ambiance, brume, post-traitement. `SkySystem.cs` installe le ciel dans la scène sans la modifier. Les nuages (`Clouds.shader`) lisent un bruit 3D tileable calculé au premier besoin (`CloudNoise.cs`), sans fichier externe. Les shaders vivent dans des dossiers `Resources` (`Game/Sky/Resources/`) : sans ce dossier, ils ne sont pas inclus dans le build (c'est ce qui a fait disparaître le ciel dans une version précédente).

**Le bug.** Les nuages dessinés **par-dessus** les bâtiments et les montagnes, alors qu'ils devaient passer **derrière**. Cause : les nuages sont des objets **transparents**. Pour savoir s'ils sont derrière le relief, ils lisent la **profondeur** de la scène. Or l'URP copiait cette profondeur **après les transparents** : pendant leur rendu, la copie était vide, et les nuages passaient donc partout.

**La correction** (commit `18137ca`) : copier la profondeur **après les opaques**. Le réglage vit dans le renderer URP, et `ProjectSetup.Run` le fixe pour que le projet le reproduise :

```csharp
rd.copyDepthMode = CopyDepthMode.AfterOpaques;
```

Le fichier `Assets/Settings/ChMickair_Renderer.asset` contient la valeur correspondante.

Morale : un réglage qui n'est **pas dans le code** se perd. Ici, il a été mis dans le script de configuration, donc il survit à une reconstruction du projet.

### 🛠️ Pratique

1. Vérifie le réglage dans le fichier d'asset :
   ```bash
   grep -n "m_CopyDepthMode" unity/ChMickair/Assets/Settings/ChMickair_Renderer.asset
   ```
   Tu dois voir `m_CopyDepthMode: 0`. La valeur `0` correspond à `AfterOpaques` dans l'URP ; la valeur `1` (`AfterTransparents`) était celle du bug.
2. Compare l'image avant et après la correction, dans `docs/captures/jeu/` : `fix_nuages_batiment.png` et `fix_nuages_montagne.png`.

### ✏️ Exercice

Dans l'URP, la copie de profondeur peut se faire après les opaques (`AfterOpaques`) ou après les transparents (`AfterTransparents`). Explique en une phrase pourquoi les nuages ont besoin de la première. **Réponse attendue :** les nuages sont transparents, ils sont dessinés après les opaques ; ils doivent lire une profondeur déjà copiée à ce moment. Avec `AfterTransparents`, la copie arrive trop tard et la profondeur est vide pendant leur rendu : c'est le bug.

---

## q. Outils : lancer Unity, capturer, construire, télécharger

### 🧠 Explication

Le projet a plusieurs outils. Ils ont tous la même forme : une **classe statique** avec une méthode `Run()` ou `Build()`, que Unity appelle en ligne de commande.

**Lancer Unity : `tools/unity_batch.sh`.** Unity ne peut être ouvert qu'une fois à la fois sur un projet. Plusieurs agents ou scripts peuvent donc entrer en conflit. Le script prend un **verrou** (un dossier `/tmp/chmickair_unity.lock`) : il attend son tour, et libère le verrou à la fin, même en cas d'erreur (`trap`). Il lance Unity en mode batch (`-batchmode -quit`), écrit le journal complet dans `$UNITY_LOG` (par défaut dans `/tmp`), puis affiche les erreurs de compilation et les lignes `[Ch'Mickair]`.

```bash
UNITY="${UNITY:-/Applications/Unity/Hub/Editor/6000.5.8f1/Unity.app/Contents/MacOS/Unity}"
```

**Captures.** Les captures sont des méthodes `Run()` qui placent la caméra, prennent des images et les écrivent dans un dossier passé en argument `-captureDir`. Exemples : `UiCaptures`, `ValleyCaptures`, `VillageCaptures`, `ParagliderCaptures`, `SoftCanopyCaptures`, `HikeFlyCaptures`. Elles vivent dans `Editor/Captures/` et `Editor/Vegetation/`.

**Construire le jeu Mac : `BuildMac`.** `Editor/BuildMac.cs` construit `Assets/Scenes/Vallee.unity` pour macOS, dans `unity/ChMickair/Builds/Mac/ChMickair.app` (git-ignoré). Il affiche le résultat et chaque avertissement de compilation.

**Télécharger les assets : `tools/fetch_assets*.sh`.** Trois scripts récupèrent les textures et modèles **CC0** dans `Assets/ThirdParty/` :

| Script | Contenu |
|---|---|
| `tools/fetch_assets.sh` | matériaux de sol (Poly Haven, ambientCG), HDRI du ciel |
| `tools/fetch_assets_vegetation.sh` | rochers, buissons, fougères, herbes, fleurs, textures d'arbres |
| `tools/fetch_assets_buildings.sh` | textures des bâtiments (chalets, église, gares, pylônes) |

Les scripts sont **idempotents** : un fichier déjà présent n'est pas retéléchargé. Le dossier `ThirdParty/` n'est pas versionné.

**Crédits.** Chaque asset a sa source et sa licence dans `docs/CREDITS.md`, section « Unity — assets tiers ». Règle du projet : assets gratuits uniquement, licence notée.

### 🛠️ Pratique

1. Lance les tests Unity, pour voir la sortie standard : `tools/unity_batch.sh -executeMethod ChMickair.EditorTools.RunEditTests.Run`. La sortie finale affiche `[unity_batch] code de sortie 0 — journal : …`.
2. Repère la construction Mac : `grep -n "BuildTarget\|locationPathName" unity/ChMickair/Assets/Editor/BuildMac.cs`.
3. Vérifie les crédits : `grep -n "^## \|^### " docs/CREDITS.md | tail -8`.

### ✏️ Exercice

Le script `unity_batch.sh` attend la fin d'un autre Unity avant de démarrer. Explique pourquoi il lit un `pid` dans le verrou : si le processus qui tient le verrou est mort (son `pid` ne répond pas à `kill -0`), le verrou est **orphelin** et il est supprimé. Réponse attendue : sans ce test, un crash laisserait le verrou en place pour toujours, et plus aucun lancement de Unity ne pourrait passer.

---

## r. Bilan et suite

### 🧠 Explication

Le jalon R n'est pas terminé. Le plan de l'ADR-027 le découpe en étapes :

- **R-A** : terrain, ciel, lumière, marche et collisions (fait : relief fin, forêt, villages) ;
- **R-B** : parapente, modèle 3D, physique sur données réelles, vue première personne, rangement (fait en grande partie ; reste la liste du chapitre i) ;
- **R-C** : météo, nuages, thermiques (en cours) ;
- **R-D** : objets, personnages, villages, navette, téléphérique (fait, à valider par le client) ;
- **R-E** : **version Web** (non commencée : il faut un build WebGL et le tester dans le navigateur, avec le budget de performance associé).

Le jalon se valide comme les autres : le jeu tourne, les tests passent, la documentation est à jour, et le client donne son accord après une démonstration. Ce cours prépare le terrain : il explique l'architecture, les chiffres et les outils, pour qu'un débutant motivé puisse reconstruire le projet.

### 🛠️ Pratique

1. Relance la suite complète pour vérifier l'état du dépôt : les quatre commandes `dotnet test` (partie b), puis `tools/unity_batch.sh -executeMethod ChMickair.EditorTools.RunEditTests.Run`.
2. Relis le journal des modifications pour le détail par retour client : `docs/CHANGELOG.md`, entrées datées du 13 novembre 2026 (« Refonte Unity, en cours », puis les retours client).

### ✏️ Exercice

Tu veux ajouter un nouveau mode de vol : un **parachute** (BASE jump) qui ralentit la chute. Dis dans quel dossier tu mets (a) la physique, (b) la scène, (c) les tests. **Réponse attendue :** (a) `unity/ChMickair/Assets/Scripts/Sim/Flight/` (aucune référence à Unity) ; (b) `Scripts/Game/Paraglider/` ou un nouveau dossier de `Scripts/Game/`, qui lit l'état et l'affiche ; (c) `sim-tests-flight/` ou `sim-tests/`, avec un critère `[Ignore]` tant que la mesure n'est pas atteinte.
