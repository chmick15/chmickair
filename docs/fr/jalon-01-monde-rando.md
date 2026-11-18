# Jalon 1 — Monde & rando

> **Objectif du jalon.** Remplacer la vallée de démonstration par une **vraie région** de 24 × 24 km, qu'on parcourt à pied : relief, sentiers balisés, lieux à rejoindre, carte, marche simulée avec sa fatigue. Le joueur ne vole pas encore : le vol arrive au Jalon 2. Ce jalon pose le **monde** et le **randonneur**.

> **Comment lire ce cours.** Chaque notion est découpée en trois blocs :
> - 🧠 **Explication** : le « pourquoi » et le « comment », avec les concepts.
> - 🛠️ **Pratique** : ce que tu fais dans le Terminal ou dans l'éditeur, et ce que tu dois voir.
> - ✏️ **Exercice** : une modification concrète, avec un résultat vérifiable.
>
> Les extraits de code viennent du dépôt, avec le chemin du fichier. Quand j'ajoute des commentaires pour le cours, je le signale : le fichier réel ne les contient pas.

**Prérequis :** avoir suivi [jalon-00-fondations.md](jalon-00-fondations.md). `tools/run_tests.sh` doit afficher `30 test(s), 0 échec(s)` à la fin de ce jalon : 8 tests du Jalon 0 et 22 vérifications du Jalon 1.

**Carte du dépôt (mise à jour du Jalon 1) :**

```
chmickair/
├── CLAUDE.md                 règles du projet (lues par l'assistant de développement)
├── docs/                     documentation (cours FR + ES, cahier des charges, ADR)
├── tools/                    scripts : Godot, tests, export, serveur, cuisson de région
└── game/                     LE projet Godot (res://)
    ├── data/regions/vallee_mickair/   DONNÉES CUITES, lues par le jeu (heights.f32, far.f32, forest.u8, region.json, map.webp)
    ├── scenes/
    │   ├── boot/             démo du Jalon 0 (main.tscn + main.gd)
    │   └── game/             scène du Jalon 1 (game.tscn + game.gd)
    ├── shaders/              terrain.gdshader (J0), terrain_region.gdshader, trail.gdshader
    ├── src/
    │   ├── core/             sim_clock, settings, quality (J0), input_setup (J1)
    │   ├── sim/              heightfield, region_data, trail_network, walker : simulation PURE
    │   ├── world/
    │   │   ├── gen/          region_generator.gd : le générateur de relief
    │   │   ├── terrain/      terrain_chunks.gd (tuiles + LOD), far_terrain.gd (relief lointain)
    │   │   ├── scenery/      forest.gd, trails_view.gd, landmarks.gd
    │   │   └── hiker_view.gd, follow_camera.gd
    │   └── ui/               ui_kit, hike_hud, map_screen, main_menu
    ├── tools/bake_region.gd  la cuisson (script sans fenêtre)
    └── tests/                test_runner.gd (J0) et test_region.gd (J1)
```

Les dossiers `build/` et `docs/` ne changent pas ; `tools/bake_region.sh` est le seul nouveau script.

---

## a. Vue d'ensemble : générer, cuire, charger, afficher, simuler

### 🧠 Explication

Le Jalon 1 repose sur une boucle en cinq étapes. Les trois premières se font **hors-ligne**, une fois, sur ton Mac. Les deux dernières se font **à chaque lancement** du jeu.

```
 ┌───────────┐    ┌──────────┐    ┌───────────┐    ┌───────────┐    ┌───────────┐
 │  GÉNÉRER  │ →  │  CUIRE   │ →  │  CHARGER  │ →  │  AFFICHER │ →  │  SIMULER  │
 │ region_   │    │ bake_    │    │ RegionData│    │ terrain,  │    │ Walker    │
 │ generator │    │ region   │    │           │    │ forêt,... │    │ (120 Hz)  │
 └───────────┘    └──────────┘    └───────────┘    └───────────┘    └───────────┘
  hors-ligne, une fois ◄──────────────┤  à chaque lancement du jeu  ├──────────►
```

1. **Générer** : `game/src/world/gen/region_generator.gd` décrit la région par une fonction mathématique `height_at(x, z)`. Elle donne l'altitude de n'importe quel point, à partir d'une graine fixe (`SEED = 4242`).
2. **Cuire** : `game/tools/bake_region.gd`, lancé par `tools/bake_region.sh`, évalue cette fonction sur une grille de 961 × 961 points, trace les sentiers, place les lieux, et écrit les résultats dans `game/data/regions/vallee_mickair/`.
3. **Charger** : au démarrage, `RegionData` lit ces fichiers. Aucun calcul lourd : le jeu lit des données déjà prêtes.
4. **Afficher** : le terrain est découpé en tuiles avec des niveaux de détail, la forêt et les repères sont posés, le ruban des sentiers est dessiné.
5. **Simuler** : le randonneur (`Walker`) avance à pas fixe de 1/120 s, comme le pilote du Jalon 0. La simulation ne connaît ni l'écran ni les tuiles : elle lit seulement la hauteur du sol.

**Pourquoi séparer « cuire » et « charger » ?** Calculer 923 521 altitudes et tracer dix sentiers par A\* prend quelques secondes sur Mac, et beaucoup plus dans un navigateur. Le résultat ne change pas d'une session à l'autre : autant le calculer une fois. C'est la même idée que la compilation d'un programme : on distribue le résultat, pas la recette.

**Pourquoi un format de fichiers ?** Le même format servira plus tard aux **sites réels** (MNT Copernicus, ADR-006). Brancher Annecy ou Gijón reviendra à produire les mêmes fichiers. Le code du jeu n'aura pas à changer.

### 🛠️ Pratique

Dans le Terminal, à la racine du dépôt :

```bash
find game/src/world game/src/sim game/src/ui -name '*.gd' | sort
ls -la game/data/regions/vallee_mickair/
```

Tu dois voir cinq fichiers dans le second dossier : `heights.f32`, `far.f32`, `forest.u8`, `region.json`, `map.webp` (et `map.webp.import`, créé par Godot).

### ✏️ Exercice

Pour chacun des fichiers de `game/src/world/` et `game/src/sim/`, note à quelle étape de la boucle (générer, cuire, charger, afficher, simuler) il intervient. Un fichier peut appartenir à deux étapes : la réponse attendue est « charger et afficher » pour `region_data.gd`, par exemple.

Vérification : `heightfield.gd` appartient à « charger » (il lit `heights.f32`) et à « simuler » (le marcheur lit la hauteur du sol) ; c'est le même fichier qui sert aux deux, et c'est voulu (voir la partie e).

---

## b. Le générateur de région

### 🧠 Explication

La région s'appelle la **Vallée du Mickair**. C'est une vallée glaciaire orientée est-ouest qui serpente, avec un lac à l'ouest, des versants sur les deux rives, un massif dominant (le **Pic du Cumulus**) et une couronne de crêtes qui ferme la région. Tout est décrit par une seule fonction : `height_at(x, z)` renvoie l'altitude en mètres. Le repère est celui de Godot : `x` vers l'est, `z` vers le **sud**, et `-z` désigne le nord.

Le fichier `game/src/world/gen/region_generator.gd` contient les constantes de la région :

```gdscript
const ID := "vallee_mickair"
const NAME := "Vallée du Mickair"
const SIZE_M := 24000.0
const SPACING_M := 25.0
const LAKE_LEVEL := 452.0
const SEED := 4242
```

`SIZE_M` est la taille de la région, `SPACING_M` la distance entre deux points de la grille (25 m). Avec 24 000 m et un pas de 25 m, on obtient `24000 / 25 + 1 = 961` points par côté.

Trois générateurs de bruit (`FastNoiseLite`) sont créés dans `_init()` : `_ridges` pour les crêtes, `_detail` pour le petit relief, `_warp` pour déformer les formes. Chacun a une graine dérivée de `SEED`, pour que le résultat soit toujours le même.

**Lecture de `height_at`, ligne à ligne.** Voici la fonction, dans l'ordre où elle s'exécute.

```gdscript
func valley_center_z(x: float) -> float:
	return 1400.0 * sin(x / 4200.0) + 500.0 * sin(x / 1900.0 + 1.0)
```

**1. L'axe de la vallée.** `valley_center_z(x)` donne la ligne médiane du fond de vallée pour une abscisse `x`. Deux sinus de périodes différentes la font serpenter. Ce n'est pas une droite : la vallée tourne à gauche, puis à droite.

```gdscript
func height_at(x: float, z: float) -> float:
	var zc := valley_center_z(x)
	var d := absf(z - zc) + 300.0 * _warp.get_noise_2d(x, z)
```

**2. La distance à l'axe.** `d` est la distance (en mètres, à l'échelle de la vallée) entre le point et l'axe. Le bruit `_warp` ajoute jusqu'à 300 m de déformation : les versants ne sont pas des lignes droites parallèles.

```gdscript
	var floor_h := lerpf(470.0, 680.0, smoothstep(-12000.0, 12000.0, x))
```

**3. Le fond de vallée.** Il remonte doucement d'ouest en est : de 470 m à 680 m. `smoothstep` fait la transition en douceur entre `-12 000` et `12 000` m.

```gdscript
	var xl := x + 1100.0 * _warp.get_noise_2d(z * 0.8 + 5000.0, x * 0.8)
	var lake := smoothstep(-1500.0, -4500.0, xl) * (1.0 - smoothstep(700.0, 1800.0, d))
	floor_h -= 60.0 * lake
```

**4. Le lac.** La rive est irrégulière parce que `x` est déformé (`xl`) par un bruit lent. `smoothstep(-1500, -4500, xl)` vaut 0 à l'est de `-1500` et 1 à l'ouest de `-4500` : les bornes sont inversées, et la fonction descend. Le second facteur limite le lac au fond de vallée : il vaut 1 à moins de 700 m de l'axe, et 0 au-delà de 1 800 m. Le fond est abaissé de 60 m : le lac est une cuvette.

```gdscript
	var side := smoothstep(650.0, 7000.0, d)
	var ridge := (_ridges.get_noise_2d(x, z) + 1.0) * 0.5
	var mount := side * (1050.0 + 800.0 * ridge)
```

**5. Les versants.** `side` vaut 0 au fond de la vallée et 1 à partir de 7 km de l'axe. `ridge` est un bruit « crêté » ramené entre 0 et 1 : il crée des arêtes. Les montagnes atteignent entre 1 050 et 1 850 m au-dessus du versant.

```gdscript
	var edge := maxf(absf(x), absf(z)) / (SIZE_M * 0.5)
	mount += 400.0 * smoothstep(0.72, 1.0, edge) * (0.6 + 0.4 * ridge)
```

**6. La couronne de crêtes.** `edge` vaut 0 au centre et 1 sur le bord de la région. Au-delà de 72 % du rayon, on ajoute jusqu'à 400 m de crête : la région est fermée par des sommets, on ne voit pas la fin du monde.

```gdscript
	var dc := Vector2(x - 3500.0, z + 6500.0).length()
	mount += 700.0 * exp(-dc * dc / (2.0 * 2100.0 * 2100.0)) * side
```

**7. Le massif du Pic du Cumulus.** Une **gaussienne** (une cloche en `exp`) centrée sur `(3500, -6500)`, de largeur 2,1 km, ajoute jusqu'à 700 m. Elle est multipliée par `side` : le massif est sur les versants, pas au fond. Le sommet réel dépasse 3 000 m.

```gdscript
	var detail := _detail.get_noise_2d(x, z) * (5.0 + 95.0 * side)
	return floor_h + mount + detail
```

**8. Le petit relief.** Le bruit `_detail` ajoute de petites bosses : moins de 5 m au fond, jusqu'à 100 m sur les versants. Puis on additionne tout.

**Schéma en coupe**, de part et d'autre de la vallée (échelle indicative) :

```
 altitude
 3000 m |           ▲                                ▲
        |        ▲▲▲▲▲                           ▲▲▲▲
 1500 m |   ▲▲▲▲▲▲▲▲▲▲▲                     ▲▲▲▲▲▲▲▲▲▲
        |▲▲▲▲                                         ▲▲▲
  470 m |▁▁▁▁▁▁▁▁▁▁▁▁▁▁▁▁▁▁ fond de vallée ▁▁▁▁▁▁▁▁▁▁▁▁▁▁▁▁▁▁
        └─────────────────────────┬───────────────────────────
                             axe (valley_center_z)
```

Ce qu'il faut retenir : le fond de vallée est plat grâce à `side = 0`, les versants montent grâce à `side → 1`, et tout le reste (lac, crêtes, massif) est une correction ajoutée à ce squelette.

**Les points d'intérêt.** La même classe fournit les lieux (`poi_seeds()`) et les sentiers (`trail_links()`). Ce sont des **positions approximatives** : la cuisson les « accroche » ensuite au relief réel (partie c).

```gdscript
out.append({"id": "pic_cumulus", "name": "Pic du Cumulus", "type": "summit", "x": 3500.0, "z": -6500.0, "radius": 2000.0})
```

### 🛠️ Pratique

1. Ouvre `game/src/world/gen/region_generator.gd` et repère la fonction `height_at`.
2. Vérifie la lecture avec un calcul à la main : pour `x = 0`, `valley_center_z(0)` vaut `500 · sin(1) ≈ 421 m`. C'est la ligne médiane de la vallée au milieu de la région, celle qu'il faut retrouver dans `d = absf(z - zc)`.
3. Lance `sed -n 46,67p game/src/world/gen/region_generator.gd` pour relire la fonction dans le Terminal.

Le générateur ne tourne pas dans le jeu : il tourne dans la cuisson, et dans le décor lointain. Pour le modifier, tu relances ensuite la cuisson (partie c).

### ✏️ Exercice

**Rehausse le Pic du Cumulus.**

1. Dans `region_generator.gd`, remplace `mount += 700.0 * exp(` par `mount += 900.0 * exp(` (ligne 65).
2. Lance `tools/bake_region.sh` (partie c). Le log affiche `Pic du Cumulus  summit  alt ...`.
3. Compare avec l'ancien log : l'altitude doit augmenter d'environ 200 m (le sommet est le point le plus haut dans un rayon de 2 km autour du centre du massif).
4. Lance `tools/run_tests.sh`. Le test `région : données cuites à jour avec le générateur` doit passer. Si tu avais oublié la cuisson, il échouerait : c'est son rôle.
5. Remets `700.0` pour revenir à la référence.

---

## c. La cuisson : pourquoi, les fichiers, et l'accrochage des lieux

### 🧠 Explication

**Pourquoi cuire ?** La fonction `height_at` est simple, mais la région entière demande 923 521 appels, et les sentiers demandent une recherche de chemin sur une grille de 481 × 481 nœuds. Il faut aussi placer les lieux sur un relief réel, pas sur des coordonnées approximatives. Le résultat est fixe : on le calcule une fois, on l'écrit sur disque, et le jeu le relit en 0,5 s environ (ADR-014).

**Les cinq fichiers.** Ils sont écrits dans `game/data/regions/vallee_mickair/`.

| Fichier | Taille | Contenu | Lu par |
|---|---|---|---|
| `heights.f32` | 3,7 Mo | 961 × 961 altitudes, 32 bits, ligne par ligne | `RegionData.hf` : marche, rendu du terrain, caméra |
| `far.f32` | 0,2 Mo | 241 × 241 altitudes, maille 400 m, ±48 km | `RegionData.far` : relief lointain |
| `forest.u8` | 0,9 Mo | 961 × 961 octets : densité de forêt de 0 à 255 | le shader du terrain et le placement des arbres |
| `region.json` | texte | métadonnées, lieux, sentiers (points tous les 20 m) | `RegionData.load_region()` |
| `map.webp` | 960 × 960 px | carte ombrée, teintes par altitude | `MapScreen` (touche M) |

Le nom `.f32` veut dire « flottants sur 32 bits ». Le fichier ne contient que des nombres, sans en-tête : c'est la longueur du fichier et les métadonnées de `region.json` qui disent comment le lire. La lecture se fait en une ligne :

```gdscript
var bytes := FileAccess.get_file_as_bytes(path)
var hf := from_arrays(meta["origin_x"], meta["origin_z"], meta["spacing"], int(meta["n"]), bytes.to_float32_array())
```

(`game/src/sim/heightfield.gd`, fonction `load_file`.)

**Accrocher les lieux au relief.** Les coordonnées de `poi_seeds()` sont des idées, pas des vérités. La cuisson les déplace selon leur type :

- **Sommet** (`_snap_to_summit`) : on cherche le point le plus haut dans un rayon de 2 000 à 2 500 m, sans s'approcher à moins de 500 m du bord de la région.
- **Décollage** (`_snap_to_takeoff`) : on cherche un point dont la pente est entre **17° et 32°** (`0.31 < pente < 0.62` en tan), dont la pente **regarde vers la vallée** (`facing > 0.5`), et dont l'altitude est la plus proche de la cible (`alt`). Dans un rayon de 1 500 m, le pas de recherche est de 25 m. Le cap du décollage (`heading_deg`) est la direction de la plus grande pente, en degrés, 0 = nord.
- **Bord de lac** (`_snap_to_shore`) : le point le plus proche situé entre 3 et 12 m au-dessus de l'eau, et presque plat (pente inférieure à 0,08).

Les pentes sont mesurées sur ±50 m (`_smooth_gradient`), pour ignorer les petites bosses. Chaque lieu reçoit ensuite son altitude arrondie au décimètre (`p["y"]`) et ses coordonnées arrondies à 0,1 m.

Le log de cuisson donne le résultat. Voici des lignes réelles de `region.json` au format de la cuisson :

```
  Pic du Cumulus               summit   alt 3090 m
  Décollage du Cumulus         takeoff  alt 2049 m
  Décollage des Alpages        takeoff  alt 1250 m
```

**Le format de `region.json`.** C'est un JSON ordinaire. Les champs importants sont `origin_x`, `origin_z`, `spacing`, `n` (pour la grille), `lake_level`, `far` (la grille lointaine), `pois` et `trails`. Un sentier est une liste de coordonnées plates `[x0, z0, x1, z1, ...]`, ce qui est plus compact qu'une liste de paires.

**La commande de cuisson.** `tools/bake_region.sh` fait trois choses, dans cet ordre :

```bash
"$ROOT/tools/godot.sh" --headless --path "$ROOT/game" --import >/dev/null 2>&1 || true
"$ROOT/tools/godot.sh" --headless --path "$ROOT/game" --script res://tools/bake_region.gd
"$ROOT/tools/godot.sh" --headless --path "$ROOT/game" --import >/dev/null 2>&1 || true
```

1. `--import` : Godot prépare ses fichiers d'import (sans fenêtre) ;
2. `--script res://tools/bake_region.gd` : la cuisson elle-même ;
3. un second `--import` : Godot importe l'image `map.webp` qui vient d'être écrite.

Le script `bake_region.gd` étend `SceneTree` (comme les tests) : il s'exécute sans fenêtre et se termine seul par `quit(0)`.

### 🛠️ Pratique

Dans le Terminal :

```bash
tools/bake_region.sh
```

Le log doit afficher une ligne par lieu, une ligne par sentier, et se terminer par `Cuisson terminée en … s`. Les lignes de sentier ont cette forme :

```
  sentier Montée des Alpages         4.1 km  D+  601 m  D-    4 m
```

Vérifie ensuite les dates des fichiers : `ls -la game/data/regions/vallee_mickair/` doit montrer des fichiers modifiés à l'instant.

### ✏️ Exercice

**Change la graine et recuis.**

1. Dans `region_generator.gd`, remplace `const SEED := 4242` par `const SEED := 1789`.
2. Lance `tools/bake_region.sh`. Observe les avertissements éventuels (`push_warning`, `push_error`) : un lieu peut ne plus trouver de pente de décollage, ou un sentier peut devenir impossible.
3. Lance `tools/run_tests.sh` : le test de cohérence doit toujours passer (les fichiers et le générateur sont désormais de nouveau d'accord), et le test `sentiers : tous les lieux non secrets sont reliés` dit si la nouvelle région reste praticable.
4. Remets `4242` et recuis pour revenir à la région de référence.

Réflexion : pourquoi la cuisson ne change-t-elle pas le code de `game/src/` ? Parce que le jeu ne fait que lire les données : la région est une donnée, pas une règle.

---

## d. Les sentiers par A\* : grille, coûts, lissage

### 🧠 Explication

**Le problème.** Un sentier balisé est un chemin qui évite les pentes raides, contourne les lacs, et monte en lacets. Il faut donc un algorithme de **recherche de chemin** sur une grille : c'est l'**A\*** (A étoile). Godot fournit la classe `AStarGrid2D` : une grille de cases, chacune franchissable ou non, avec un coût.

Le code de la cuisson (`game/tools/bake_region.gd`, fonction `_trace_trails`) construit cette grille.

```gdscript
var gn := (hf.n - 1) / PATH_STEP + 1
var astar := AStarGrid2D.new()
astar.region = Rect2i(0, 0, gn, gn)
astar.diagonal_mode = AStarGrid2D.DIAGONAL_MODE_ALWAYS
astar.default_compute_heuristic = AStarGrid2D.HEURISTIC_OCTILE
astar.default_estimate_heuristic = AStarGrid2D.HEURISTIC_OCTILE
```

- `PATH_STEP := 2` : une case de la grille de recherche vaut 2 cellules du relief, soit **50 m**. Le réseau est plus grossier que le relief, ce qui accélère la recherche sans gêner le tracé : le lissage (plus bas) arrondit les coudes.
- `DIAGONAL_MODE_ALWAYS` : on peut aller en diagonale, comme un marcheur qui coupe au plus court.
- `HEURISTIC_OCTILE` : l'estimation de la distance restante, adaptée à un déplacement diagonal.

**Les cases interdites.** Une case est **solide** (infranchissable) si :

```gdscript
if h < RegionGenerator.LAKE_LEVEL + 1.0 or s > TRAIL_MAX_SLOPE or gi < 4 or gj < 4 or gi > gn - 5 or gj > gn - 5:
	astar.set_point_solid(cell, true)
```

Trois raisons : elle est dans l'eau (`h` sous le niveau du lac, plus 1 m), elle est trop raide (`s > 0.85`, soit environ 40°), ou elle est à moins de 4 cases (200 m) du bord de la région.

**Les coûts.** Les autres cases ont un **poids** qui dépend de la pente :

```gdscript
astar.set_point_weight_scale(cell, 1.0 + 40.0 * s * s)
```

Une case plate coûte 1. Une pente de 10 % (`s = 0,1`) coûte `1 + 40 × 0,01 = 1,4`. Une pente de 30 % (`s = 0,3`) coûte `1 + 40 × 0,09 = 4,6`. Le coût croît comme le **carré** de la pente : une pente douce se traverse presque gratuitement, une pente raide coûte très cher. C'est ce qui fait zigzaguer le sentier. Le chiffre `40` est un réglage : c'est lui qu'on modifiera dans l'exercice.

**Les extrémités.** Un sommet ou un décollage est souvent au milieu d'une pente raide, donc entouré de cases interdites. Le code ouvre un passage dans un rayon de 300 m (6 cases) autour de chaque extrémité : elles deviennent franchissables, avec un poids élevé (`60`), pour que le sentier ne passe que si c'est nécessaire.

```gdscript
var cells := astar.get_id_path(ca, cb)
```

`get_id_path` renvoie la liste des cases, du départ à l'arrivée.

**Lissage de Chaikin.** La liste de cases donne une ligne brisée, avec des angles droits ou à 45°. Le **lissage de Chaikin** arrondit ces angles : à chaque passe, chaque segment `AB` est remplacé par deux points, à un quart et aux trois quarts du segment. Deux passes suffisent.

```gdscript
func _chaikin(pts: PackedVector2Array) -> PackedVector2Array:
	var out := PackedVector2Array([pts[0]])
	for k in pts.size() - 1:
		out.append(pts[k].lerp(pts[k + 1], 0.25))
		out.append(pts[k].lerp(pts[k + 1], 0.75))
	out.append(pts[pts.size() - 1])
	return out
```

Schéma indicatif d'un coin (le point d'angle `B` est « coupé ») :

```
   Ligne brisée de la grille                 Après une passe de Chaikin

   A ●━━━━━━━━━━━━━━━━● B                    A ●━━━━━━━━━━━━●  ╲
                       ┃                                        ●  ← à ¾ de AB
                       ┃                                      ╱
                       ● C                                 ●  C
```

(Schéma indicatif : les points exacts sont ceux de la formule `A + ¼·(B − A)` et `A + ¾·(B − A)`.)

**Rééchantillonnage.** Après le lissage, les points ne sont pas espacés régulièrement. `_resample(…, 20.0)` reprend le sentier et place un point **tous les 20 m** le long de la ligne. Ces points sont ceux qu'on stocke dans `region.json`, et ceux qui servent au rendu et au calcul d'itinéraire.

```gdscript
pts = _resample(_chaikin(_chaikin(pts)), 20.0)
```

**Statistiques.** `_trail_stats` parcourt les points et calcule la longueur, le dénivelé positif (D+) et le négatif (D−), à partir des altitudes du relief. C'est ce qui est écrit dans le log et affiché sur la carte.

### 🛠️ Pratique

1. Dans `game/data/regions/vallee_mickair/region.json`, cherche le sentier `"id": "alpages"`. Tu y trouves `length_m`, `ascent_m` et `descent_m` (4 086, 601 et 4 m) et la liste `points`.
2. Relance `tools/bake_region.sh` et compare la ligne `sentier Montée des Alpages` avec ces trois valeurs : elles doivent être identiques.
3. Ouvre `game/tools/bake_region.gd` et repère `TRAIL_MAX_SLOPE` et `PATH_STEP`.

### ✏️ Exercice

**Change le poids des pentes et compare.**

1. Dans `game/tools/bake_region.gd`, remplace `1.0 + 40.0 * s * s` par `1.0 + 80.0 * s * s`.
2. Relance `tools/bake_region.sh` et note les D+ de chaque sentier.
3. Attendu : les nombres changent. Un poids plus fort pour les pentes pousse l'algorithme vers des pentes plus douces, donc souvent vers un chemin plus long. Le D+ peut monter ou descendre : c'est précisément ce que la comparaison doit te montrer.
4. Remets `40.0`, recuis, et vérifie que les valeurs reviennent à 601 m.

Note : les valeurs exactes dépendent du relief et du réglage ; ce qui compte est la tendance, et le fait qu'un chiffre change à chaque cuisson.

---

## e. `Heightfield` : l'altitude exacte, au triangle près

### 🧠 Explication

`Heightfield` (`game/src/sim/heightfield.gd`) est la **grille d'altitudes** d'une région : un tableau de `n × n` nombres. C'est la « vérité terrain » : la simulation et l'affichage l'utilisent tous les deux.

Une grille ne donne que les altitudes **aux points**. Entre deux points, il faut une **interpolation** : une valeur calculée à partir des points voisins. Le choix de l'interpolation compte, car le maillage affiché est fait de triangles, et il faut que le marcheur pose les pieds **sur le triangle affiché**, pas à côté.

Chaque cellule carrée de la grille est coupée en deux triangles, toujours dans le même sens :

```
  a(i,j) ──── b(i+1,j)
    │       ╱  │
    │    ╱     │
  c(i,j+1) ── d(i+1,j+1)

  Triangle 1 : (a, b, c)        Triangle 2 : (b, d, c)
```

La fonction `height_at` détermine dans quel triangle se trouve le point `(x, z)`, puis interpole linéairement sur ce triangle :

```gdscript
func height_at(x: float, z: float) -> float:
	var fx := clampf((x - origin_x) / spacing, 0.0, n - 1.0001)
	var fz := clampf((z - origin_z) / spacing, 0.0, n - 1.0001)
	var i := int(fx)
	var j := int(fz)
	var u := fx - i
	var v := fz - j
	var a := data[j * n + i]
	var b := data[j * n + i + 1]
	var c := data[(j + 1) * n + i]
	if u + v <= 1.0:
		return a + (b - a) * u + (c - a) * v
	var d := data[(j + 1) * n + i + 1]
	return d + (c - d) * (1.0 - u) + (b - d) * (1.0 - v)
```

- `u` et `v` sont la position du point dans la cellule, entre 0 et 1.
- Si `u + v ≤ 1`, le point est dans le triangle `(a, b, c)` : on combine `a`, `b` et `c`.
- Sinon, il est dans `(b, d, c)` : on combine `d`, `c` et `b`, en partant de `d`.

**Pourquoi cette précision ?** Trois raisons.

1. **Les sommets sont exacts.** Aux points de la grille, `height_at` renvoie la valeur stockée. Le test `heightfield : altitudes exactes aux sommets` le vérifie.
2. **L'interpolation est continue**, y compris sur la diagonale qui sépare les deux triangles. Le test `continu sur la diagonale` le vérifie en comparant deux points situés de part et d'autre.
3. **Le maillage affiché coïncide.** Le rendu (partie f) découpe les cellules dans le même sens. Si la simulation utilisait une autre interpolation (par exemple bilinéaire lisse), le marcheur flotterait ou s'enfoncerait de quelques centimètres sur les pentes.

**La pente.** `gradient(x, z)` renvoie la pente du triangle sous le point, sous forme de vecteur `(dh/dx, dh/dz)`, **sans unité** : 1.0 = 45°. C'est lui qui sert à la vitesse de marche (fonction de Tobler, partie k) et à la pose des lieux.

```gdscript
func gradient(x: float, z: float) -> Vector2:
	# … mêmes calculs de cellule que height_at …
	if u + v <= 1.0:
		return Vector2(b - a, c - a) / spacing
	var d := data[(j + 1) * n + i + 1]
	return Vector2(d - c, d - b) / spacing
```

Le gradient est constant sur chaque triangle : c'est la pente exacte du plan qui porte le triangle.

**La normale** (`normal_index`) est une autre affaire : elle sert à l'éclairage, et elle est calculée **au point de grille**, par différences centrées. Elle est lissée, donc légèrement différente de la pente exacte : c'est voulu, pour que la lumière n'affiche pas de facettes trop dures.

### 🛠️ Pratique

Lance `tools/run_tests.sh` et repère les trois lignes :

```
  OK   heightfield : altitudes exactes aux sommets
  OK   heightfield : continu sur la diagonale (…)
  OK   heightfield : pente du triangle (…)
```

Le test de continuité utilise le point `(4.999, 5.0)` et `(5.001, 5.0)`, de part et d'autre de la diagonale de la cellule.

### ✏️ Exercice

**Calcule l'altitude à la main, puis vérifie-la.**

Avec les données de test du fichier (`[0, 10, 20, 5, 15, 40, 9, 3, 7]`, pas de 10 m) :

1. Calcule à la main `height_at(5, 5)`. Le point est au centre de la cellule `a = 0`, `b = 10`, `c = 5` : `u = v = 0,5`, donc `u + v ≤ 1` et le résultat est `a + (b − a)·u + (c − a)·v = 7,5`.
2. Calcule de même `height_at(15, 15)` : la cellule a pour sommets `a = 15`, `b = 40`, `c = 3`, `d = 7`, avec `u = v = 0,5`. Résultat attendu : `15 + 12,5 − 6 = 21,5`.
3. Ajoute temporairement dans `test_region.gd`, dans `test_heightfield_exact`, la ligne `check.call(absf(hf.height_at(5.0, 5.0) - 7.5) < 0.01, "exercice : centre de cellule")`.
4. Lance `tools/run_tests.sh` : la ligne doit afficher `OK`. Remplace `7.5` par `8.0` : elle doit afficher `FAIL`, avec le code de sortie `1`.
5. Retire la ligne ajoutée.

Réflexion : pourquoi le test de pente `gradient` vérifie-t-il `Vector2(1.0, 0.5)` pour le point `(2, 2)` ? Parce que dans la petite grille de test, le triangle `(a, b, c)` a pour pentes `(b − a)/10 = 1.0` et `(c − a)/10 = 0.5`.

---

## f. Terrain en tuiles, niveaux de détail et jupes

### 🧠 Explication

**Le problème.** La région compte 923 521 points. Si on construit un seul maillage, on dessine 1,8 million de triangles à chaque image : trop pour un navigateur. Mais on n'a pas besoin de tous les triangles : ceux qui sont loin de la caméra peuvent être plus gros.

**La solution : les tuiles et le LOD.** Le terrain est découpé en **15 × 15 tuiles** (`CHUNK_CELLS := 64` cellules, soit 1,6 km de côté). Chaque tuile a un **niveau de détail** (LOD, *Level of Detail*) qui dépend de sa distance à la caméra. Le LOD n garde une cellule sur `2^n` : une sur deux, une sur quatre, etc.

| LOD | Pas des cellules | Cellules par tuile | Triangles par tuile | Utilisé à partir de |
|---|---|---|---|---|
| 0 | 25 m | 64 × 64 | 8 192 | 0 m (distance < 2 400 m) |
| 1 | 50 m | 32 × 32 | 2 048 | 2 400 m |
| 2 | 100 m | 16 × 16 | 512 | 4 800 m |
| 3 | 200 m | 8 × 8 | 128 | 9 000 m |
| 4 | 400 m | 4 × 4 | 32 | 15 000 m |

Les seuils sont dans `LOD_DISTANCES` : `[2400.0, 4800.0, 9000.0, 15000.0]`. La distance d'une tuile n'est pas seulement horizontale : `_chunk_distance` ajoute la moitié de la hauteur de vol au-dessus du sol. Vu de haut, le détail compte moins, donc un pilote en altitude voit des tuiles plus grossières à distance égale.

```gdscript
func _chunk_distance(k: int, focus: Vector3) -> float:
	# … distance horizontale au rectangle de la tuile …
	var dy := maxf(focus.y - ground, 0.0) * 0.5
	return Vector3(dx, dy, dz).length()
```

**Le budget de reconstruction.** Changer de LOD exige de reconstruire le maillage d'une tuile. Ce calcul coûte cher, donc on en fait au plus **trois par image** (`rebuilds_per_frame = 3`). Les tuiles les plus proches passent en premier : `todo.sort()` trie par distance, puis `todo.slice(0, budget)` garde les premières. Au démarrage, tout est construit d'un coup (`update_lods(focus, 1 << 20)`), pendant l'écran de chargement.

**Les jupes.** Deux tuiles voisines peuvent avoir des LOD différents. Leurs bords ne coïncident donc pas : des **fissures** apparaissent. Pour les cacher, on ajoute sous chaque bord une **jupe** : une bande verticale qui descend de quelques mètres.

```
 vue de côté, à la jonction de deux tuiles de LOD différents

   tuile LOD 0            tuile LOD 1
   ●─●─●─●─●─●─●─●─●─●─●─●─●  ← bord fin (25 m)
   │ │ │ │ │ │ │ │ │ │ │ │ │
   │ │ │ │ │ │ │ │ │ │ │ │ │  jupe : bande verticale, 23 m
   ●─●─●─●─●─●─●─●─●─●─●─●─●  ← sommets dupliqués, abaissés
```

La hauteur de la jupe vaut `8 + pas × 25 × 0,6` mètres : 23 m au LOD 0, 248 m au LOD 4. Elle est plus haute quand le pas est grand, parce que les écarts entre tuiles le sont aussi.

```gdscript
var skirt := 8.0 + step * hf.spacing * 0.6
```

**Au LOD 0, le maillage est exact.** Les triangles du LOD 0 suivent exactement la découpe de `Heightfield` (partie e) : `indices[t] = ia; indices[t + 1] = ib; indices[t + 2] = ic`, puis `ib, id, ic`. Les pieds du marcheur touchent donc le sol affiché. Aux niveaux plus grossiers, le sol s'écarte de quelques mètres de la simulation : c'est accepté, parce que le marcheur ne s'approche que des tuiles de LOD 0 et 1.

**Le relief lointain.** `far_terrain.gd` construit **un seul maillage** pour tout ce qui est au-delà de la région : une grille de 241 × 241 points, espacée de 400 m, sur ±48 km. Les cellules qui se trouvent **dans** la région sont omises (`continue`), puisque la région a son propre terrain détaillé. La jonction avec la région est cachée par les jupes du terrain régional (partie f), qui descendent sous ses bords.

```gdscript
var inside := x0 >= r0.x and z0 >= r0.y and x0 + far.spacing <= r1.x and z0 + far.spacing <= r1.y
if inside:
	continue
```

### 🛠️ Pratique

1. Dans `terrain_chunks.gd`, repère `const LOD_DISTANCES` et `const CHUNK_CELLS := 64`.
2. Lance le jeu (`tools/godot.sh --path game`), et appuie sur **Échap** puis **Partir de…** : au départ, la caméra est en vue d'ensemble.
3. Le log de chargement affiche le nombre d'arbres. Pour voir le nombre de triangles, lance le banc d'essai (partie q) : il affiche `tris_terrain=…` à chaque seconde.

### ✏️ Exercice

**Fais varier la distance de détail.**

1. Dans `terrain_chunks.gd`, remplace `const LOD_DISTANCES: Array[float] = [2400.0, 4800.0, 9000.0, 15000.0]` par `[1200.0, 2400.0, 4500.0, 7500.0]`.
2. Lance le jeu et marche : le LOD 0 ne dure que 1,2 km autour du randonneur.
3. Dans le banc d'essai (`--bench`, partie q), le nombre `tris_terrain` doit baisser nettement, puisque les tuiles lointaines passent plus tôt en LOD élevé.
4. Remets la ligne d'origine. Compare la qualité visuelle : les pentes deviennent facettées à quelques centaines de mètres, c'est le prix à payer.

---

## g. Le shader de terrain régional

### 🧠 Explication

Le terrain de la région n'a pas de textures : tout est **calculé** dans le shader `game/shaders/terrain_region.gdshader`. C'est voulu : aucun fichier image à télécharger, et le rendu reste léger (ADR-007). Le shader décide de la couleur de chaque pixel en fonction de **l'altitude** (`h`), de la **pente** (`slope`) et d'un **masque de forêt** lu dans une texture.

Le shader est écrit en **GLSL** simplifié, interprété par Godot. Il commence par les uniformes, c'est-à-dire les paramètres que le code GDScript règle :

```glsl
uniform float lake_level = 452.0;
uniform float tree_line = 1750.0;
uniform float snow_line = 2850.0;
uniform sampler2D forest_mask : filter_linear, repeat_enable;
uniform vec3 region_rect = vec3(-12000.0, -12000.0, 24000.0); // origine x, z, taille
```

`region_rect` indique où se trouve la région dans le monde. `forest_mask` est la texture créée à partir de `forest.u8` (`game/scenes/game/game.gd`, fonction `_build_world`).

**Le bruit.** Trois versions du bruit de valeur (`vnoise`) à trois échelles, mélangées en `var` : `big` (grandes taches), `mid` (formes moyennes), `fine` (détails). La variable `var` mélange ces trois bruits. Elle décale les seuils d'altitude et de pente, pour que les frontières entre couches ne soient jamais des lignes droites.

**Les couches**, de la plus basse à la plus haute :

| Couche | Où | Comment |
|---|---|---|
| Prairie | partout | vert (`meadow`) modulé par le bruit |
| Champs | fond de vallée, pente faible, jusqu'à environ 260 m au-dessus du lac (fondu de 120 à 260 m) | un damier de parcelles (cellules de 120 × 80 m), trois teintes choisies par `hash` |
| Sous-bois | étage forestier, `forest_mask` > 0,35-0,6 | vert très sombre (`forest_floor`) |
| Alpages | au-dessus de la limite des arbres (1 650-1 950 m) | vert-brun (`alpine`) |
| Éboulis | pentes entre 0,30 et 0,42 de pente | gris (`scree`) |
| Roche | pentes de 0,45 à 0,6 | brun-gris (`rock`) |
| Neige | vers 2 850 m, et seulement là où la pente la retient | blanc (`snow`) |
| Grève | au ras du lac (à moins de 3 m) | éboulis clair |

Le champ des parcelles est un damier déformé : `floor(world_pos.xz / vec2(120.0, 80.0) + …)`. Chaque cellule reçoit une teinte au hasard grâce à `hash(cell)`. Le quadrillage reste donc lisible depuis le ciel, ce qui aide à se repérer en vol (Jalon 2).

**Le masque de forêt.** C'est le lien entre le sol et les arbres. Le shader lit la densité au point du monde :

```glsl
float density = texture(forest_mask, (world_pos.xz - region_rect.xy) / region_rect.z).r;
```

Les coordonnées du monde sont ramenées dans `[0, 1]` par la soustraction de l'origine puis la division par la taille de la région. La valeur lue (de 0 à 1) indique si le sol est forestier. Les arbres sont placés avec **la même** valeur (partie h) : le sol sombre et les arbres coïncident.

**La neige** combine une altitude et une pente : elle tient sur les faces peu raides, elle glisse sur les pentes fortes.

```glsl
float snow_amt = smoothstep(snow_line - 150.0, snow_line + 150.0, h + var * 300.0)
		* (1.0 - smoothstep(0.42, 0.62, slope));
```

Le bruit `var * 300.0` décale le seuil d'altitude de quelques centaines de mètres : la limite de neige n'est pas une courbe de niveau parfaite.

Enfin, la grève est une dernière couche, par-dessus tout le reste : `c = mix(c, scree * 1.1, 1.0 - smoothstep(lake_level + 0.5, lake_level + 3.0, h));`.

### 🛠️ Pratique

1. Ouvre `game/shaders/terrain_region.gdshader` et repère les lignes `uniform` : ce sont les paramètres que le jeu peut régler sans toucher au code du shader.
2. Dans `game/scenes/game/game.gd`, fonction `_build_world`, repère les trois `set_shader_parameter` : `lake_level`, `forest_mask`, `region_rect`.
3. Lance le jeu et regarde le fond de vallée depuis la vue d'ensemble : tu dois voir les parcelles en damier.

### ✏️ Exercice

**Repousse la neige.**

1. Dans `game/scenes/game/game.gd`, ajoute une ligne après `mat.set_shader_parameter("lake_level", region.lake_level)` : `mat.set_shader_parameter("snow_line", 3000.0)`.
2. Lance le jeu et place-toi au Pic du Cumulus (3 090 m) via la carte.
3. Le sommet doit se teinter de neige moins franchement qu'avant : la neige ne couvre plus que la partie haute, parce que la limite est remontée à 3 000 m.
4. Supprime la ligne ajoutée pour revenir à la valeur de référence (2 850 m dans le shader).

---

## h. La forêt en MultiMesh, cohérente avec le sol

### 🧠 Explication

Une région a des milliers d'arbres : environ 17 500 au total (ADR-015). Les dessiner un par un coûterait autant d'appels de dessin. On utilise un **MultiMesh** (cf. Jalon 0, partie h) **par tuile** : chaque tuile de 1,6 km a son propre lot d'arbres, dessiné en un seul appel.

Le modèle d'arbre est un **conifère low-poly** de quelque 40 triangles : un tronc et deux étages de cônes (`_tree_mesh`). Il combine deux matériaux : le tronc brun, et les feuilles teintées **par instance**, grâce à `vertex_color_use_as_albedo` et `use_colors = true` : chaque arbre a sa propre teinte.

Le placement est **déterministe** : chaque tuile a une graine dérivée de son indice, `rng.seed = 1000003 * (cj * per_side + ci) + 17`. Le même monde donne donc toujours les mêmes arbres, même si on relance le jeu.

Pour chacun des 650 essais par tuile (`CANDIDATES_PER_CHUNK`), on tire une position au hasard, et on la garde seulement si elle respecte quatre règles :

| Règle | Code | Pourquoi |
|---|---|---|
| Pas dans l'eau, ni sur la rive | `h < region.lake_level + 40.0` → rejeté | pas d'arbres dans le lac |
| Sous la limite des arbres | `h > TREE_LINE - 80.0 + keep * 150.0` → rejeté | la limite varie entre 1 670 et 1 820 m |
| Pas trop raide | `hf.gradient(x, z).length() > 0.65` → rejeté | pas d'arbres sur les parois (environ 33°) |
| Dans la forêt | `region.forest_density(x, z) < 0.45 + keep * 0.25` → rejeté | le **même** masque que le shader |

La règle la plus importante est la dernière. Elle relie les arbres au sol : `region.forest_density` lit le même `forest.u8` que `terrain_region.gdshader`. Une clairière dessinée dans le sol (sans arbres) est une clairière cuite, donc vraie partout.

La couleur de chaque arbre baisse un peu avec l'altitude : les arbres d'altitude sont plus sombres et bleutés (épicéas, mélèzes).

```gdscript
var alt := clampf((h - 600.0) / 1200.0, 0.0, 1.0)
colors.append(Color(0.75 + tint - alt * 0.1, 0.95 + tint, 0.8 + alt * 0.1))
```

Chaque MultiMesh reçoit `visibility_range_end = VISIBLE_RANGE` (7 000 m) : au-delà, le moteur ne dessine plus la tuile. C'est le même principe que le LOD, appliqué aux arbres qui sont trop petits pour être vus de loin.

```gdscript
mmi.visibility_range_end = VISIBLE_RANGE
mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
```

Les arbres ne projettent pas d'ombre : le coût serait élevé, et l'ombre du terrain suffit.

### 🛠️ Pratique

1. Dans `game/src/world/scenery/forest.gd`, repère `TREE_LINE`, `CANDIDATES_PER_CHUNK` et `VISIBLE_RANGE`.
2. Lance le jeu : dans la console (la sortie du Terminal), la ligne `Région chargée en … ms (… arbres)` donne le nombre d'arbres placés.
3. Marche dans une forêt et regarde la lisière : le sol sombre et les arbres doivent s'arrêter au même endroit.

### ✏️ Exercice

**Abaisse la limite des arbres.**

1. Dans `forest.gd`, remplace `const TREE_LINE := 1750.0` par `const TREE_LINE := 1500.0`.
2. Relance le jeu : la ligne `Région chargée … (… arbres)` doit afficher un nombre plus petit qu'avant.
3. Attention : le shader a sa propre limite (`tree_line` dans `terrain_region.gdshader`, réglée à 1750). Les deux ne coïncident donc plus : il y a des zones de sol sombre sans arbres entre 1 500 et 1 750 m. C'est un bon exemple de ce qui arrive quand deux parties du code décrivent la même chose à deux endroits.
4. Remets 1750.0 dans `forest.gd`.

---

## i. Les sentiers à l'écran : ruban, balises, poteaux

### 🧠 Explication

**Le ruban.** Un sentier est dessiné comme un **ruban** : une bande de triangles qui suit la ligne du sentier, à 1,2 m de large (`HALF_WIDTH := 0.6`, de part et d'autre de la ligne). `trails_view.gd` le construit point par point, à un pas de 4 m (`RIBBON_STEP`), en lisant la hauteur du sol sous chaque point.

```gdscript
var tangent := (b - a).normalized()
var side := Vector2(-tangent.y, tangent.x)
for s: float in [-1.0, 1.0]:
	var q := p + side * HALF_WIDTH * s
	verts.append(Vector3(q.x, hf.height_at(q.x, q.y) + LIFT, q.y))
```

Pour chaque point, la direction de marche est `tangent` ; `side` est la perpendiculaire. Les deux sommets du bord sont posés à `HALF_WIDTH` de part et d'autre. `LIFT` (8 cm) les soulève un peu au-dessus du sol.

**Le problème du z-fighting.** Le ruban et le terrain sont presque au même endroit. Quand deux surfaces coïncident, le GPU ne sait pas laquelle est devant : il alterne, et on voit des pixels qui clignotent. C'est le **z-fighting**. Les 8 cm de `LIFT` ne suffisent pas à 1 km, où la précision du tampon de profondeur est faible.

**L'astuce du décalage vers la caméra.** Le shader `trail.gdshader` rapproche chaque sommet de la caméra de 0,15 % de sa distance :

```glsl
vec3 to_cam = CAMERA_POSITION_WORLD - VERTEX;
VERTEX += to_cam * 0.0015;
```

À 1 km, le ruban avance de 1,5 m vers la caméra : il gagne toujours le test de profondeur, même loin. C'est un décalage **relatif**, donc il reste discret de près et efficace de loin.

**Le rejet au-delà de 2,3 km.** Le fragment shader supprime les pixels trop loin : `if (length(VERTEX) > fade_end) { discard; }`, avec `fade_end = 2300.0`. Au-delà, le terrain est dessiné avec un niveau de détail plus grossier, et le ruban flotterait ou s'enfoncerait. Mieux vaut ne pas le dessiner du tout.

**Le piège du ruban noir.** Au début, le ruban apparaissait **noir**. La cause : le shader utilise `cull_disabled`, c'est-à-dire qu'il dessine les deux faces d'un triangle. Or Godot inverse la normale d'une face vue par l'arrière. Si l'ordre des sommets fait que le triangle est vu « à l'envers » depuis le ciel, sa normale pointe vers le sol, l'éclairage ne le touche pas, et il devient noir. La correction est dans l'ordre des indices :

```gdscript
# Ordre des sommets choisi pour que la face avant regarde le ciel
# (avec cull_disabled, Godot inverse la normale des faces arrière → noir).
indices.append_array([base - 2, base, base - 1, base - 1, base, base + 1])
```

Ce commentaire est dans le code. La leçon : **avec `cull_disabled`, l'ordre des sommets compte toujours**, même si l'on voit les deux faces.

**Les balises.** Tous les 150 m (`POST_EVERY`), un petit **piquet** à bande blanche et rouge est posé à côté du sentier, à 1,3 m du tracé. Ils sont dessinés en un MultiMesh unique (`_build_posts`) : trois boîtes par piquet, chacune avec son matériau (bois, bande blanche, bande rouge). Au-delà d'environ 600 m, ils disparaissent en **fondu tramé** (`DISTANCE_FADE_PIXEL_DITHER`) : le moteur dessine des points qui se raréfient, sans transparence, ce qui reste compatible WebGL 2.

**Les poteaux indicateurs.** Un poteau jaune est posé au départ et à l'arrivée de chaque sentier, avec une plaque par direction. Chaque plaque donne la destination et le temps de marche. La plaque est orientée vers la destination :

```gdscript
plate.rotation.y = atan2(-dir.y, dir.x)  # la plaque pointe vers la destination
```

Le texte est un `Label3D` : c'est un texte en 3D, qui se lit de face. Sa taille est réglée par `pixel_size`. La largeur de la plaque dépend du nombre de caractères : `0.3 + text.length() * 0.062`. Les poteaux ne sont visibles que jusqu'à 250 m (`visibility_range_end = 250.0`) : au-delà, le texte serait illisible.

**Le temps de marche : norme DIN 33466.** Le temps affiché sur les panneaux suit la norme allemande DIN 33466, utilisée par les clubs alpins : 4 km/h à plat, 300 m/h de montée, 500 m/h de descente. Le temps est le plus grand des deux (plat et dénivelé) plus la moitié du plus petit :

```
t_plat   = longueur / 4 km/h
t_dénivelé = D+ / 300 m/h  +  D- / 500 m/h
t = max(t_plat, t_dénivelé) + min(t_plat, t_dénivelé) / 2
```

Exemple réel : le sentier « Montée des Alpages » fait 4,086 km, avec D+ 601 m et D− 4 m.

- `t_plat` = 4,086 / 4 = 1,022 h ;
- `t_dénivelé` = 601 / 300 + 4 / 500 = 2,003 + 0,008 = 2,011 h ;
- `t` = 2,011 + 1,022 / 2 = 2,522 h, soit 151 min.

`format_duration` arrondit à 5 minutes, comme les panneaux : 150 min, affiché « 2 h 30 ». Le test `temps DIN 33466 : 4 km / D+ 600 m = 2 h 30` vérifie la même chose.

### 🛠️ Pratique

1. Dans `game/src/world/scenery/trails_view.gd`, repère `HALF_WIDTH`, `POST_EVERY` et la fonction `hiking_time_hours` dans `trail_network.gd`.
2. Lance le jeu, marche sur le sentier de la Montée des Alpages (touche **M**, clic sur Saint-Aile, puis **Suivre le sentier balisé**). Repère les balises rouges et blanches et, à l'arrivée, le poteau jaune.
3. Dans un terminal Python, vérifie le calcul DIN :

```bash
python3 -c "L=4.086; Dp=601; Dm=4; th=L/4; tv=Dp/300+Dm/500; print(round((max(th,tv)+min(th,tv)/2)*60), 'min')"
```

Résultat attendu : `151 min`.

### ✏️ Exercice

**Élargis le ruban.**

1. Dans `trails_view.gd`, remplace `const HALF_WIDTH := 0.6` par `const HALF_WIDTH := 1.0`.
2. Lance le jeu et marche sur un sentier : le ruban fait maintenant 2 m de large.
3. Observe l'effet sur le z-fighting : le ruban est plus large, donc moins sujet au clignotement sur ses bords.
4. Remets `0.6`.

---

## j. Repères : villages, manches à air, croix, noms

### 🧠 Explication

Le monde compte quatre types de repères, gérés par `game/src/world/scenery/landmarks.gd` : les **villages**, les **manches à air** (aux décollages et aux atterrissages), les **croix** (aux sommets) et les **noms** flottants. Tout est fait de primitives : boîtes, cylindres, prismes. Aucun fichier externe.

**Les villages.** Chaque village est un MultiMesh de **34 maisons** (`while xforms.size() < 34`), posées au hasard dans un disque de 25 à 345 m autour du centre. Une maison n'est acceptée que si :

- le terrain est presque plat (pente inférieure à 0,18) ;
- elle n'est pas dans le lac ;
- elle est à plus de 9 m d'un sentier (`trails.distance_to_trail(q.x, q.y) < 9.0`) ;
- elle est à plus de 20 m des autres maisons.

Le tirage est déterministe : `rng.seed = hash(p["id"])`. Le même village a toujours les mêmes maisons.

La **couleur** de chaque maison est tirée au hasard dans une palette de quatre teintes claires, grâce à `set_instance_color` (le même mécanisme que pour les arbres).

L'orientation d'une maison est donnée par la pente : `var yaw := atan2(g.x, g.y)`. L'axe long de la maison (son axe z, 12 m) s'aligne sur la **ligne de plus grande pente**. Le commentaire du code dit « faîtage parallèle aux courbes de niveau » : c'est une différence entre le commentaire et le comportement réel, signalée dans le rapport de rédaction.

L'**église** est posée à part, au centre du village, avec une nef (une boîte) et un clocher pointu (un cylindre à quatre côtés, `radial_segments = 4`). Elle est décalée de `(-30, 0, -20)`.

**Les manches à air.** Une manche est un mât blanc de 6 m, surmonté d'un cône orange tronqué, incliné à 60° pour rester « tombant » : le vent est faible (le vent réel arrive au Jalon 3). Au décollage, la manche est posée **en aval** : elle pend vers la vallée, à 15 m du point de décollage (`pos + _downslope(p) * 15.0`).

**Les croix des sommets.** Une croix en bois, de 4 m de haut et 2 m de bras. Elle est visible jusqu'à 2 km, et son nom reste lisible jusqu'à 6 km (`6000.0` dans `landmarks.gd`).

**Les noms.** Chaque lieu porte un `Label3D` avec un contour noir :

```gdscript
l.billboard = BaseMaterial3D.BILLBOARD_ENABLED
l.fixed_size = true  # taille constante à l'écran, lisible de loin
l.pixel_size = 0.0009 * scale_k
```

- `BILLBOARD_ENABLED` : le texte fait toujours face à la caméra ;
- `fixed_size` : sa taille à l'écran ne dépend pas de la distance. Un nom reste lisible à 6 km, comme à 100 m ;
- `visibility_range_end` : le nom disparaît au-delà d'une portée (9 km pour un village, 2,5 km pour un décollage).

### 🛠️ Pratique

1. Dans `landmarks.gd`, repère `while xforms.size() < 34`, et le paramètre `rng.seed = hash(p["id"])`.
2. Lance le jeu et sélectionne Saint-Aile dans le menu (**Échap**, puis **Partir de…**). Le village est sous tes pieds : le sentier du fond de vallée le traverse.
3. Depuis la vue d'ensemble, repère le village de Port-Thermique au bord du lac : ses maisons sont sur la rive plate.

### ✏️ Exercice

**Agrandis le village de Saint-Aile.**

1. Dans `landmarks.gd`, remplace `while xforms.size() < 34 and tries < 900:` par `while xforms.size() < 60 and tries < 2000:`.
2. Lance le jeu, sélectionne Saint-Aile : le nombre de maisons passe de 34 à environ 60, si le terrain le permet.
3. Si le village reste plus petit, c'est que la place manque : les pentes et les sentiers réduisent les endroits libres. Augmente le rayon (`sqrt(rng.randf()) * 320.0 + 25.0`) pour voir l'effet.
4. Remets les valeurs d'origine.

---

## k. Le randonneur (`Walker`) : vitesse, pente, fatigue, itinéraire

### 🧠 Explication

Le randonneur est une **simulation pure** (`game/src/sim/walker.gd`) : un objet `RefCounted` sans nœud, avancé uniquement par `step(dt)` à pas fixe, comme le pilote du Jalon 0. Il ne lit ni le clavier ni l'écran : le jeu lui pose une direction (`input_dir`) avant chaque tick. Il ne sait pas non plus s'il est affiché : la vue (`HikerView`) le lit seulement.

**La vitesse : la fonction de Tobler.** En randonnée, la vitesse dépend de la pente. Waldo Tobler a publié en 1993 une fonction ajustée sur des mesures réelles :

```
v (km/h) = 6 · exp(−3,5 · |S + 0,05|)
```

où `S` est la pente **dans le sens de la marche** (positive en montée, négative en descente). Le code l'écrit en m/s :

```gdscript
static func tobler_speed(s: float) -> float:
	return 6.0 * exp(-3.5 * absf(s + 0.05)) / 3.6
```

Les valeurs (calculées avec la formule, pente en degrés, marche réaliste, sur sentier) :

| Pente | S | Vitesse sur sentier | Hors sentier (×0,75) | En courant (×1,8) |
|---|---|---|---|---|
| 0° (plat) | 0 | 5,0 km/h | 3,8 km/h | 9,1 km/h |
| +5° (montée) | 0,087 | 3,7 km/h | 2,8 km/h | 6,7 km/h |
| −5° (descente) | −0,087 | 5,3 km/h | 4,0 km/h | 9,5 km/h |
| +10° | 0,176 | 2,7 km/h | 2,0 km/h | 4,9 km/h |
| +17° | 0,306 | 1,7 km/h | 1,3 km/h | 3,1 km/h |
| +30° | 0,577 | 0,7 km/h | 0,5 km/h | 1,2 km/h |
| −30° (descente raide) | −0,577 | 0,9 km/h | 0,7 km/h | 1,7 km/h |

Lecture : le maximum est atteint en légère descente (`S = −0,05`, soit environ −3°), à 6 km/h. Le plat donne 5 km/h, la montée à 17° donne moins de 2 km/h. Le test `Tobler : 5,04 km/h sur le plat` vérifie la première valeur.

**Hors sentier et course.** Tobler propose un facteur de 0,6 hors sentier. Le jeu prend 0,75 (`OFF_TRAIL_FACTOR`), parce que le terrain alpin herbeux est moins difficile que les pistes de l'étude. Courir multiplie la vitesse par 1,8 (`RUN_FACTOR`), mais coûte beaucoup d'énergie (voir plus bas). Le mode de vitesse (réaliste, rapide, express) multiplie encore le tout : ×1, ×3 ou ×8 (`Settings.WALK_SPEEDS`).

**Les blocages.** Le marcheur peut être bloqué de trois façons, codées par l'énumération `Block` :

```gdscript
enum Block { NONE, STEEP, WATER, BORDER }
```

- **STEEP** : hors sentier, une pente de plus de 45° ne se monte pas (`grad.length() > MAX_CLIMB_GRADIENT` avec `MAX_CLIMB_GRADIENT := 1.0`, et `s > 0.3` : on monte). Les sentiers balisés restent toujours praticables : ils sont aménagés, avec lacets et marches.
- **WATER** : le pas suivant serait sous le niveau du lac, plus 0,3 m. On reste sur place.
- **BORDER** : on approche des bords de la région (marge de 60 m).

Le jeu affiche un message quand un blocage survient, au plus toutes les 3 secondes (`_report_block` dans `game.gd`).

**La fatigue.** C'est une option (`fatigue_enabled`). Une réserve d'énergie `energy` vaut 1 au départ, et se vide selon le chemin parcouru :

```gdscript
func _drain(dist: float, dh: float) -> void:
	var pack := 1.0 + (pack_kg - 8.0) / 25.0
	var run := 2.2 if input_run else 1.0
	var cost := dist / 50000.0
	if dh > 0.0:
		cost += dh / 1800.0 * pack
	else:
		cost += -dh / 8000.0
	energy = maxf(energy - cost * run, 0.0)
```

Lecture de la formule :

- le plat coûte `distance / 50 km` : 2 % pour 1 km ;
- la montée coûte `dénivelé / 1 800 m`, multiplié par le facteur de sac : avec un sac de 8 kg (`pack_kg`), le facteur vaut 1, et 1 800 m de D+ vident la réserve ;
- la descente coûte `dénivelé / 8 000 m` : beaucoup moins, mais non nul ;
- courir multiplie le coût par 2,2.

Le facteur de sac vaut `1 + (kg − 8) / 25` : avec 15 kg, il vaut 1,28, et la réserve se vide après 1 800 / 1,28 ≈ 1 406 m de D+.

La **récupération** se fait à l'arrêt : `energy = minf(energy + dt / 480.0, 1.0)`, soit 100 % en 8 minutes.

Sous 30 % d'énergie, la vitesse baisse :

```gdscript
func fatigue_factor() -> float:
	if not fatigue_enabled or energy >= 0.3:
		return 1.0
	return 0.45 + 0.55 * energy / 0.3
```

À 0 %, le facteur vaut 0,45 : on marche à moins de la moitié de la vitesse normale.

**Le suivi d'itinéraire.** `follow_route(path, target_id)` donne au marcheur une liste de points à suivre. À chaque tick, `_route_direction` vise le prochain point (4 m de tolérance, 1 m pour le dernier), et passe au suivant quand il est atteint. Dès que tu donnes une direction manuelle (plus de 0,2 de longueur), le suivi s'arrête : tu reprends la main.

Quand le dernier point est atteint, le marcheur émet un signal :

```gdscript
signal arrived(poi_id: String)
```

`game.gd` le relie à `_on_arrived`, qui affiche le nom du lieu et l'altitude. C'est ainsi que la simulation parle au reste du jeu, sans le connaître.

### 🛠️ Pratique

1. Dans `walker.gd`, repère `tobler_speed` et `_drain`. Recalcule à la main la vitesse sur 10° : `6 · exp(−3,5 · |0,176 + 0,05|) / 3,6 ≈ 0,76 m/s`, soit 2,7 km/h.
2. Lance le jeu, active la fatigue (**Échap**, puis **Réglages → Fatigue**), et marche sur la Montée des Alpages : la barre d'énergie (HUD, en bas à gauche) doit baisser en montée, et remonter à l'arrêt.
3. Teste **Vitesse de marche → Express** : en express, chaque seconde couvre huit fois plus de distance. La fatigue se mesure à la distance et au dénivelé parcourus : elle baisse donc aussi huit fois plus vite par seconde, alors que son coût par mètre ne change pas.

### ✏️ Exercice

**Mets un sac de 15 kg.**

1. Dans `game/scenes/game/game.gd`, fonction `_build_player`, ajoute une ligne juste après `walker = Walker.new(region, trails)` : `walker.pack_kg = 15.0`.
2. Lance le jeu, active la fatigue, et monte depuis Saint-Aile vers le Décollage des Alpages.
3. L'énergie doit atteindre 0 après environ 1 400 m de D+ au lieu de 1 800 m (rapport 1,28).
4. Remets la ligne en `pack_kg = 8.0` ou supprime-la (la valeur par défaut est 8).

---

## l. `TrailNetwork` : le graphe des sentiers et l'index spatial

### 🧠 Explication

Le randonneur doit savoir deux choses : **s'il est sur un sentier**, et **quel est le chemin jusqu'à un lieu**. `TrailNetwork` (`game/src/sim/trail_network.gd`) répond aux deux questions, à partir des sentiers stockés dans `region.json`.

**Le graphe.** Chaque point de sentier devient un **nœud** d'un graphe `AStar3D` (la version 3D de l'algorithme de la partie d) ; deux points consécutifs sont reliés par une **arête**. Le graphe sert à calculer l'itinéraire.

```gdscript
var astar := AStar3D.new()
```

**La fusion des nœuds.** Les sentiers qui partent du même lieu se rejoignent à la même coordonnée. Si on créait un nœud par point, on aurait deux nœuds superposés, et l'itinéraire ne passerait pas d'un sentier à l'autre. Le code fusionne donc les nœuds situés à moins de 2 m (`MERGE_DIST`) :

```gdscript
func _node_for(pos: Vector3) -> int:
	var key := _key(pos.x, pos.z)
	for dk in [Vector2i(0, 0), Vector2i(1, 0), Vector2i(-1, 0), Vector2i(0, 1), Vector2i(0, -1)]:
		for seg in _grid.get(key + dk, []):
			for idx in [seg.x, seg.y]:
				if _positions[idx].distance_to(pos) < MERGE_DIST:
					return idx
	# … sinon : nouveau nœud …
```

Pour éviter de comparer chaque point à tous les autres, la recherche n'examine que les cases voisines de l'index spatial (partie suivante).

**L'index spatial.** Le plan est découpé en **cases de 50 m** (`HASH_CELL`). Chaque case contient la liste des segments qui la traversent. Pour savoir si le randonneur est sur un sentier, on ne regarde que les quelques cases autour de lui, au lieu de tous les segments (environ 2 500 pour les 50 km de sentiers) :

```gdscript
func distance_to_trail(x: float, z: float) -> float:
	var p := Vector2(x, z)
	var best := INF
	var key := _key(x, z)
	for dx in range(-1, 2):
		for dz in range(-1, 2):
			for seg in _grid.get(key + Vector2i(dx, dz), []):
				# … distance du point au segment …
```

`Geometry2D.get_closest_point_to_segment` donne le point du segment le plus proche : on prend la distance minimale. Le randonneur est « sur le sentier » à moins de 4 m (`ON_TRAIL_DIST`). Cette distance sert aussi au placement des maisons (partie j) et à la vitesse hors sentier (partie k).

**L'itinéraire vers un lieu.** `route_to_poi(from, poi_id)` :

1. cherche le nœud le plus proche de la position du randonneur (`nearest_node`) ;
2. demande à A\* le chemin jusqu'au nœud du lieu ;
3. ajoute le lieu lui-même à la fin, si le dernier point du chemin est à plus d'un mètre de lui.

Un lieu n'a un nœud que s'il se trouve à moins de 30 m d'un point de sentier (`_poi_node`). Un **décollage secret** n'est pas relié au réseau : `route_to_poi` renvoie une liste vide, et la carte affiche « Aucun sentier balisé n'y mène ». C'est une règle du jeu, pas un bug.

**Les statistiques.** `path_stats(path)` renvoie un vecteur `(longueur, D+, D−)` pour une suite de points. `hiking_time_hours` applique la norme DIN (partie i) et `format_duration` l'écrit en « 2 h 30 ». Ce sont des fonctions `static` : on peut les appeler sans créer d'objet.

### 🛠️ Pratique

1. Dans `trail_network.gd`, repère `MERGE_DIST`, `HASH_CELL` et `ON_TRAIL_DIST`.
2. Lance le jeu, ouvre la carte (**M**), clique sur « Décollage des Alpages » (depuis Saint-Aile, où tu démarres). La fiche affiche « Par les sentiers : 4,1 km », « D+ 601 m » et un temps « panneau ». Ces valeurs viennent de `route_to_poi`, puis de `path_stats`.
3. Clique sur « La Corniche » (un décollage secret, une fois découvert) : la fiche affiche « Aucun sentier balisé n'y mène ».

### ✏️ Exercice

**Ajoute un sentier.**

1. Dans `game/src/world/gen/region_generator.gd`, fonction `trail_links`, ajoute une ligne avant le `]` final :

```gdscript
{"id": "essai", "name": "Sentier d'essai", "from": "saint_aile", "to": "dent_brise"},
```

2. Lance `tools/bake_region.sh`. Le log doit afficher une ligne `sentier Sentier d'essai …` avec ses D+ et sa longueur.
3. Lance le jeu, ouvre la carte, et clique sur la Dent de la Brise : la fiche donne maintenant un itinéraire par les sentiers, et le temps « panneau » associé.
4. Lance `tools/run_tests.sh` : tous les tests doivent passer.
5. Retire la ligne et recuis pour revenir à la référence.

---

## m. La vue du randonneur et la caméra

### 🧠 Explication

**Ce que voit le joueur.** `HikerView` (`game/src/world/hiker_view.gd`) est une silhouette faite de primitives : un corps (capsule), une tête (sphère), un gros sac orange (boîte) et deux jambes (capsules pivotantes). Elle lit l'état du `Walker` et l'**interpole** entre deux ticks, comme le pilote du Jalon 0 (partie d du Jalon 0).

Avant chaque tick, `game.gd` appelle `hiker.before_tick()`, qui mémorise la position et le cap précédents. Puis `_process` place la silhouette au milieu :

```gdscript
func _process(delta: float) -> void:
	var a := SimClock.alpha
	position = _prev_pos.lerp(walker.position, a)
	rotation.y = -lerp_angle(_prev_heading, walker.heading, a)
```

`lerp` est l'interpolation linéaire, `lerp_angle` l'interpolation d'angle (elle prend le plus court chemin autour du cercle). `a` est `SimClock.alpha`, la fraction de tick en cours (partie c du Jalon 0).

**L'animation des jambes.** La vitesse commande le balancement. `stride` est la vitesse réelle, divisée par le multiplicateur de mode : à ×8, les jambes ne battent pas huit fois plus vite, sinon la marche paraîtrait folle.

```gdscript
var stride := walker.speed / maxf(walker.speed_mult, 1.0)
_phase += delta * stride * 4.2
var swing := sin(_phase) * clampf(stride, 0.0, 1.6) * 0.5
_legs[0].rotation.x = swing
_legs[1].rotation.x = -swing
```

Les deux jambes oscillent en opposition. Le corps se soulève légèrement à chaque pas (`_body.position.y`), de 4 cm au maximum.

**La caméra.** `FollowCamera` (`game/src/world/follow_camera.gd`) a trois modes, définis par l'énumération `Mode` :

| Mode | Touche | Comportement |
|---|---|---|
| `THIRD` | par défaut | orbite autour du randonneur, à une distance de 2,5 m à 400 m (molette) |
| `FIRST` | **V** | à hauteur des yeux (1,75 m), regarde dans la direction de `yaw` et `pitch` |
| `OVERVIEW` | menu au démarrage | à 16 km, à 7 km d'altitude, tourne lentement au-dessus du centre de la région |

En **3e personne**, la position de la caméra se calcule à partir d'une tête visée (1,6 m au-dessus du randonneur) :

```gdscript
var head := target.global_position + Vector3(0, 1.6, 0)
var dir := Vector3(sin(yaw) * cos(pitch), -sin(pitch), cos(yaw) * cos(pitch))
var pos := head + dir * distance
```

**Ne jamais passer sous le sol.** Après le calcul, la caméra vérifie l'altitude du terrain à sa position et se relève si besoin :

```gdscript
var ground := _ground(pos.x, pos.z) + 0.6
if pos.y < ground:
	pos.y = ground
```

`_ground` interroge le `Heightfield` de la région, ou le relief lointain hors région (`far_hf`). Sans cette règle, une colline entre le randonneur et la caméra coupait la vue, et la caméra pouvait passer sous le terrain.

**Les déplacements sont relatifs à la caméra.** Quand on appuie sur « avancer », on veut aller **là où l'on regarde**, pas vers le nord. `forward_flat()` donne la direction « avant » projetée au sol, et `game.gd` combine les axes :

```gdscript
var fwd := camera.forward_flat()
var right := Vector2(-fwd.y, fwd.x)
walker.input_dir = fwd * move.y + right * move.x
```

`move` est le vecteur des touches (avant, arrière, gauche, droite). Le résultat est une direction dans le plan horizontal, de longueur au plus égale à 1 : c'est ce que lit `Walker.step`.

### 🛠️ Pratique

1. Lance le jeu et appuie sur **V** : tu passes en 1re personne. Tourne la tête avec la souris (glisser) : `yaw` et `pitch` changent.
2. Reviens en 3e personne (**V** à nouveau), et zoome avec la molette jusqu'à 400 m : la caméra ne passe jamais sous le relief.
3. Marche vers la droite de l'écran puis vers la gauche : le randonneur suit la direction de la caméra, pas les points cardinaux.

### ✏️ Exercice

**Change la distance de départ.**

1. Dans `follow_camera.gd`, remplace `var distance: float = 7.0` par `var distance: float = 15.0`.
2. Lance le jeu : la caméra est plus loin, le randonneur plus petit à l'écran.
3. Remets 7.0. Réfléchis à ce qui se passerait si la caméra était au-dessus d'une crête : c'est la règle de la partie précédente qui la relève.

---

## n. Les entrées : clavier, AZERTY, manette

### 🧠 Explication

**Les actions d'entrée.** Le code ne regarde pas les touches, mais des **actions** : `move_forward`, `map_toggle`, `quality_cycle`… Une action est reliée à une ou plusieurs touches. Ainsi, changer une touche ne demande aucune modification du code du jeu.

Dans le Jalon 0, les actions étaient déclarées dans `project.godot`. Au Jalon 1, les nouvelles actions sont déclarées **par code**, dans `game/src/core/input_setup.gd`, autoload lu au démarrage. C'est plus lisible qu'une dizaine de lignes `Object(InputEventKey, …)` dans `project.godot`, et le fichier se documente tout seul.

```gdscript
const KEYS := {
	"move_forward": [KEY_W, KEY_UP],
	"move_back": [KEY_S, KEY_DOWN],
	"move_left": [KEY_A, KEY_LEFT],
	"move_right": [KEY_D, KEY_RIGHT],
	"run": [KEY_SHIFT],
	"map_toggle": [KEY_M, KEY_TAB],
	"menu_toggle": [KEY_ESCAPE],
	"follow_trail": [KEY_F],
	"view_toggle": [KEY_V],
	"quality_cycle": [KEY_G],
}
```

**Touches physiques ou lettres ?** Le clavier AZERTY (français, belge…) place Z, Q, S, D là où un clavier QWERTY (anglais, américain…) place W, A, S, D. Les déplacements doivent donc utiliser la **position physique** de la touche, pas la lettre imprimée. Le code distingue donc deux cas :

```gdscript
var ev := InputEventKey.new()
ev.physical_keycode = k
InputMap.action_add_event(action, ev)
if not action.begins_with("move_"):
	var logical := InputEventKey.new()
	logical.keycode = k
	InputMap.action_add_event(action, logical)
```

- Pour les **déplacements**, seule la position physique est ajoutée : **W** en QWERTY et **Z** en AZERTY sont la même touche, en haut à gauche. Aucun réglage nécessaire.
- Pour les **autres actions**, on ajoute aussi la lettre (`keycode`) : **M** reste « carte » sur tous les claviers, et certains navigateurs n'envoient que l'une des deux informations.

Le HUD fait mieux encore : il affiche les **lettres du clavier du joueur**. `DisplayServer.keyboard_get_label_from_physical` demande au système quelle lettre est imprimée sur la touche physique. Un joueur AZERTY voit donc « Z Q S D », et non « W A S D » :

```gdscript
var k := DisplayServer.keyboard_get_label_from_physical(physical)
return OS.get_keycode_string(k if k != KEY_NONE else physical)
```

**La touche qualité passe de Q à G.** Au Jalon 0, la qualité graphique était sur **Q**. En AZERTY, Q sert à marcher vers la gauche (Z Q S D) : le conflit est direct. La qualité passe donc sur **G**, touche libre sur les deux dispositions. Cette décision est consignée dans [CHANGELOG](../CHANGELOG.md), version 0.1.0, et l'action est désormais déclarée dans `input_setup.gd` (`"quality_cycle": [KEY_G]`).

**La manette.** Les boutons et les axes sont déclarés de la même façon (`PAD_BUTTONS` et `PAD_AXES`) :

| Action | Manette |
|---|---|
| marcher | stick gauche |
| regarder | stick droit |
| courir | bouton A |
| suivre un sentier | bouton Y |
| menu | bouton Start |
| carte | bouton Select (Back) |
| vue 1re/3e personne | clic sur le stick droit |

Le code sait lire un axe analogique : `InputEventJoypadMotion` avec un `axis_value` de −1 ou +1. `Input.get_vector` combine les quatre axes (gauche, droite, haut, bas) en un vecteur propre.

**Les actions du Jalon 0 restent.** `project.godot` déclare encore `cam_toggle` (V), `lang_cycle` (L), `hud_toggle` (H) et `sim_pause` (P). La démo du Jalon 0 les utilise. Le Jalon 1 ajoute `view_toggle` (V) dans `input_setup.gd` : deux actions pour la même touche, sans conflit, puisque chaque scène n'utilise que les siennes.

### 🛠️ Pratique

1. Lance le jeu et appuie sur **H** : l'aide s'affiche en haut à gauche, avec les lettres de **ton** clavier.
2. Dans `game/src/core/input_setup.gd`, repère `KEYS` et `PAD_BUTTONS`.
3. Si tu as un clavier AZERTY, vérifie que l'aide affiche « Z Q S D » pour marcher. Sur un clavier QWERTY, elle affiche « W A S D ».

### ✏️ Exercice

**Ajoute une touche de secours pour la carte.**

1. Dans `input_setup.gd`, dans `KEYS`, remplace `"map_toggle": [KEY_M, KEY_TAB],` par `"map_toggle": [KEY_M, KEY_TAB, KEY_C],`.
2. Lance le jeu : **C** ouvre maintenant la carte, comme **M** et **Tab**.
3. Vérifie que la touche **C** n'a pas d'effet sur les déplacements (`move_*`) : elle n'est pas dans leur liste.
4. Retire `KEY_C` pour revenir à la configuration d'origine.

---

## o. L'interface : HUD, carte, menu de sites, décollages secrets

### 🧠 Explication

L'interface est entièrement créée par code, avec des `Control` (boutons, étiquettes, panneaux). Le style commun est dans `UiKit` (`game/src/ui/ui_kit.gd`) : des panneaux sombres translucides, du texte avec ombre, des fonctions `km()` et `duration()` pour formater les nombres.

**Le HUD de randonnée** (`hike_hud.gd`) est divisé en quatre zones :

- **en haut à gauche** : le titre, et l'aide des touches (`HELP_HIKE`, traduite) ;
- **en haut à droite** : une ligne technique (IPS, qualité, échelle du rendu 3D), masquée avec l'aide (**H**) ;
- **en bas à gauche** : le panneau des chiffres : altitude, vitesse, distance, D+ et D−, temps de marche, sentier ou hors-sentier, et la barre d'énergie ;
- **au centre** : le **guidage** (quand un itinéraire est suivi : destination, distance restante, cap, D+ et D− restants) et les **messages** qui apparaissent puis s'effacent.

Le HUD ne fait aucun calcul de règle : il **lit** le `Walker` et l'affiche. Par exemple, le cap du guidage vient de la position du randonneur et de la destination :

```gdscript
var to := Vector2(end.x - walker.position.x, end.z - walker.position.z)
var bearing := fposmod(rad_to_deg(atan2(to.x, -to.y)), 360.0)
```

**La carte** (`map_screen.gd`) est un `Control` qui se dessine lui-même : c'est la fonction `_draw_map`, appelée via le signal `draw` à chaque image où la carte est ouverte (`queue_redraw`). Elle dessine :

1. l'image `map.webp` (le relief ombré, cuit en partie f du Jalon 0) ;
2. les sentiers, en rouge (`draw_polyline`) ;
3. l'itinéraire en cours, en jaune et plus épais ;
4. les lieux, avec une icône par type : cercle pour les villages et décollages (avec un point blanc), triangle pour les sommets, cercle pour les atterrissages ;
5. la position et le cap du randonneur, en flèche rose ;
6. une échelle de 2 km et l'indication du nord.

La **conversion monde → écran** est une seule fonction :

```gdscript
func _to_screen(x: float, z: float) -> Vector2:
	var r := _map_rect()
	var s := region.hf.size_m()
	return r.position + Vector2((x - region.hf.origin_x) / s, (z - region.hf.origin_z) / s) * r.size
```

La position est ramenée entre 0 et 1 sur la région (`(x − origine) / taille`), puis mise à l'échelle du rectangle de la carte. La conversion inverse (écran → monde) n'est pas nécessaire : le clic cherche le lieu le plus proche de la souris, dans un rayon de 22 pixels.

```gdscript
func _on_input(event: InputEvent) -> void:
	# … pour chaque lieu visible : distance entre le centre du lieu et la souris …
```

**La fiche d'un lieu.** Un clic sur un lieu affiche sa fiche : nom, type, altitude, et pour un décollage son cap et sa pente. Si un sentier y mène, la fiche donne la distance, le D+ et D− et le temps « panneau » de l'itinéraire **depuis la position actuelle**. Deux boutons en découlent : **Suivre le sentier balisé** (si un itinéraire existe) et **S'y rendre directement** (téléportation, qui pose le randonneur sur le lieu, face à la pente pour un décollage).

**Le menu de sites** (`main_menu.gd`) s'ouvre avec **Échap**. À gauche, la liste des lieux, groupée par type (villages, décollages, sommets, atterrissages). À droite, les réglages : vitesse de marche (réaliste, rapide, express), fatigue, langue, qualité graphique, et un résumé des commandes.

Les **décollages secrets** (La Corniche, Le Balcon caché) sont cachés dans la liste tant qu'ils ne sont pas découverts. La liste affiche « ? ? ? (décollage secret à découvrir) ». Un secret est découvert de deux façons : en passant à moins de 80 m (`DISCOVERY_RADIUS`) à pied, ou en se téléportant depuis la carte. Un message annonce la découverte. Les secrets n'ont pas de sentier : on ne peut pas les rejoindre par l'itinéraire.

### 🛠️ Pratique

1. Ouvre la carte (**M**) et clique sur Saint-Aile. La fiche doit afficher l'altitude (653 m) et, si l'itinéraire existe, « Par les sentiers : … » avec le temps « panneau ».
2. Clique sur **Suivre le sentier balisé** : la carte se ferme, et le bandeau au centre de l'écran affiche le nom de la destination, la distance restante, le cap et les D+ et D− restants.
3. Ouvre le menu (**Échap**), passe la langue en espagnol avec la liste déroulante : toute l'interface change, sans redémarrer.

### ✏️ Exercice

**Ajoute un bouton d'échelle sur la carte.**

Ce n'est pas un exercice de code à rendre complet ; c'est une lecture guidée :

1. Dans `map_screen.gd`, fonction `_draw_map`, repère le bloc `# Échelle : barre de 2 km.`.
2. Remplace `2000.0` par `5000.0` dans la ligne `var two_km := 2000.0 / region.hf.size_m() * r.size.x`, et remplace `"2 km"` par `"5 km"` dans le texte.
3. Ouvre la carte : la barre d'échelle représente maintenant 5 km.
4. Remets les deux valeurs d'origine.

---

## p. Le chef d'orchestre : `game.gd`

### 🧠 Explication

`game/scenes/game/game.gd` est la scène principale du Jalon 1. Son rôle est de **relier** les morceaux : il charge la région, construit le décor, crée la simulation et ses vues, et connecte les signaux. Il ne contient **aucune règle du jeu** : les règles sont dans `src/sim/`. Si tu cherches la vitesse de marche, tu la trouves dans `walker.gd`, pas ici.

**Le chargement en deux images.** Pendant le chargement, le jeu affiche un écran bleu « Chargement de la vallée… ». Il ne peut pas l'afficher pendant le calcul, puisque le calcul bloque l'image : le code attend donc deux images avant de commencer.

```gdscript
func _ready() -> void:
	_show_loading()
	# Deux images pour que l'écran de chargement s'affiche avant le gros calcul.
	await get_tree().process_frame
	await get_tree().process_frame
```

**L'ordre de construction.** Chaque étape dépend de la précédente :

1. `RegionData.load_region(REGION_ID)` : lit les fichiers cuits ;
2. `TrailNetwork.new(region)` : construit le graphe des sentiers, qui sert au randonneur et à la carte ;
3. `_build_environment()` : le ciel, la brume, la lumière du soleil ;
4. `_build_world()` : le terrain en tuiles, le relief lointain, le lac, la forêt, les sentiers, les repères ;
5. `_build_player()` : le `Walker`, sa silhouette, la caméra ;
6. `_build_ui()` : le HUD, la carte, le menu ;
7. puis `_loading.queue_free()`, qui retire l'écran de chargement.

Le `Walker` est créé après le graphe (il en a besoin), et l'interface après le joueur (le HUD lit le joueur). L'ordre compte.

**La boucle : deux entrées.** Le jeu a deux points d'entrée dans la boucle, comme au Jalon 0.

- `_on_tick`, appelée par `SimClock` à 120 Hz, fait avancer la simulation :

```gdscript
func _on_tick(_tick: int, dt: float) -> void:
	hiker.before_tick()
	walker.step(dt)
```

- `_process`, appelée à chaque image, fait tout le reste : mettre à jour le LOD du terrain, lire les touches de déplacement, vérifier les lieux atteints, afficher les messages de blocage.

```gdscript
func _process(_delta: float) -> void:
	terrain.update_lods(camera.global_position)
	if not started or menu.visible:
		walker.input_dir = Vector2.ZERO
		return
	var move := Input.get_vector("move_left", "move_right", "move_back", "move_forward")
	# …
	walker.input_dir = fwd * move.y + right * move.x
```

La règle est la même qu'au Jalon 0 : la simulation n'est avancée que par `_on_tick`, jamais par `_process` (ADR-004). `_process` ne fait que **poser des entrées** (`input_dir`) et **lire** l'état pour l'affichage.

**Les signaux.** Le jeu relie les composants par des signaux, sans les connaître directement :

- `walker.arrived` → `_on_arrived` : le randonneur est arrivé à un lieu ;
- `map.follow_requested` → `_follow_to` : on suit un itinéraire ;
- `map.teleport_requested` → `_teleport_to` : on se téléporte ;
- `menu.site_chosen` → `_teleport_to` : on part d'un site ;
- `Settings.changed` → `_apply_settings` : les réglages de marche sont appliqués au randonneur.

**Les actions d'entrée.** `_unhandled_input` traite les touches qui ne sont pas consommées par l'interface : Échap, M, F, V, L, H, G, P. Il les traduit en actions, comme on l'a vu en partie n, et appelle la fonction correspondante.

### 🛠️ Pratique

1. Ouvre `game.gd` et repère la fonction `_ready`, puis les appels de `_build_*` dans l'ordre.
2. Lance le jeu : l'écran de chargement apparaît brièvement, puis le menu s'ouvre. Le log affiche `Région chargée en … ms (… arbres)`.
3. Dans `_unhandled_input`, repère la chaîne `if … elif … elif` : chaque touche n'est traitée qu'une fois.

### ✏️ Exercice

**Ajoute une touche de pause pour la marche.**

Il existe déjà **P** pour suspendre la simulation, mais pas pour arrêter le randonneur sans suspendre le monde. Cette lecture guidée te montre où la brancher :

1. Dans `game.gd`, la branche `elif event.is_action_pressed("sim_pause"):` suspend `SimClock.paused`.
2. Pour une pause du seul randonneur, il faudrait ajouter une variable `var hiker_frozen := false` et une branche qui la bascule.
3. Dans `_on_tick`, ajoute `if hiker_frozen: return` avant `walker.step(dt)`.

Réflexion : pourquoi faut-il bloquer `_on_tick` et non `_process` ? Parce que la simulation n'avance que par ticks : bloquer `_process` ne ferait qu'arrêter les entrées, et le marcheur continuerait sur sa lancée.

---

## q. Les tests du Jalon 1 et le banc d'essai

### 🧠 Explication

**Les 22 vérifications du Jalon 1.** Elles sont dans `game/tests/test_region.gd`, appelées par `test_runner.gd` après les 8 tests du Jalon 0. Le total passe donc à **30 tests**. Le fichier `test_region.gd` étend `RefCounted` et reçoit la fonction `check` du runner.

| Vérification | Ce qu'elle prouve |
|---|---|
| `heightfield : altitudes exactes aux sommets` | la grille restitue ses valeurs |
| `heightfield : continu sur la diagonale` | l'interpolation ne saute pas entre les deux triangles |
| `heightfield : pente du triangle` | le gradient vaut la pente exacte du triangle |
| `région : 24 × 24 km à 25 m` | les dimensions cuites sont correctes (961 points) |
| `région : N décollages dont M secrets` | il y a au moins 5 décollages dont 2 secrets |
| `région : aucun lieu sous le niveau du lac` | aucun lieu n'est posé dans l'eau |
| `région : décollages entre 17° et 33° de pente` | les décollages sont bien dans la fourchette de la cuisson |
| `région : données cuites à jour avec le générateur` | les fichiers correspondent au générateur (sinon : relancer la cuisson) |
| `sentiers : tous les lieux non secrets sont reliés` | le réseau atteint tous les lieux publics |
| `itinéraire Saint-Aile → Pic du Cumulus` | un itinéraire existe, de plus de 10 points et 2 000 m de D+ |
| `sentiers : le village est sur un sentier` | Saint-Aile est accroché au réseau |
| `temps DIN 33466 : 4 km / D+ 600 m = 2 h 30` | la formule des panneaux est correcte |
| `Tobler : 5,04 km/h sur le plat` | la vitesse de base est exacte |
| `Tobler : … km/h en montée à 17°, 6 km/h en légère descente` | la courbe a la bonne forme |
| `terrain : il existe des parois > 45°` | le relief contient de vraies parois (test du blocage) |
| `marcheur : bloqué face à une paroi > 45° hors sentier` | le randonneur ne grimpe pas une paroi |
| `fatigue : l'énergie baisse en montée` | la montée vide la réserve |
| `fatigue : l'énergie remonte à l'arrêt` | la récupération fonctionne |
| `fatigue désactivée : énergie constante` | l'option désactivée ne consomme rien |
| `marcheur : mêmes entrées → même état` | le marcheur est déterministe |
| `A → B : Saint-Aile → Décollage des Alpages atteint` | le randonneur atteint le lieu |
| `A → B : … de marche simulée (panneau DIN : …)` | le temps simulé est entre 0,6 et 1,6 fois le temps des panneaux |

**Le test A → B** est le **critère de validation** du Jalon 1, fixé par le cahier des charges (partie D) : marcher d'un point A à un point B. Il prend Saint-Aile comme départ, le Décollage des Alpages comme arrivée, et fait marcher le randonneur à vitesse réaliste jusqu'à ce que le signal `arrived` soit émis. Il vérifie l'arrivée, puis la durée simulée : elle doit être comprise entre 0,6 et 1,6 fois le temps indiqué par les panneaux. Les deux bornes sont larges, parce que la fonction de Tobler et la norme DIN ne sont pas la même chose.

```gdscript
var ticks := 0
while arrived[0] == "" and ticks < 120 * 3600 * 4:
	w.step(1.0 / 120.0)
	ticks += 1
```

La boucle est bornée à 4 heures simulées : si le randonneur n'arrive jamais, le test échoue au lieu de tourner indéfiniment.

**Le banc d'essai natif (`--bench`).** Le test vérifie la logique. Le banc d'essai vérifie la **performance**. `game.gd` contient une fonction `_run_benchmark` qui se lance avec l'argument `--bench` :

```bash
tools/godot.sh --path game -- --bench
```

Le banc force la qualité au maximum, passe la vitesse en express, se téléporte au Décollage du Cumulus, et tourne la caméra autour de lui pendant 30 secondes. Chaque seconde, il affiche les IPS et le nombre de triangles du terrain. À la fin, il affiche la médiane et le pire résultat.

**Le résultat.** Le banc d'essai natif (sur Mac, qualité maximale, panorama depuis le Décollage du Cumulus) donne **145 IPS**, soit le plafond de l'écran de la machine de développement (ADR-015) ; ce chiffre ne représente pas la cadence de la simulation, qui reste à 120 Hz. Il s'agit d'un résultat natif, pas du navigateur : la mesure dans Chrome et Safari viendra au Jalon 8.

### 🛠️ Pratique

1. Lance `tools/run_tests.sh`. Le total doit être `30 test(s), 0 échec(s)`, et les lignes `OK` de la section « Jalon 1 : région et randonnée » apparaissent après celles du Jalon 0.
2. Lance le banc d'essai : `tools/godot.sh --path game -- --bench`. Pendant 30 secondes, la console affiche `BENCH t=00 fps=…`, puis `BENCH résultat : médiane … IPS`.
3. Ne ferme pas la fenêtre pendant le banc : il se termine seul.

### ✏️ Exercice

**Ajoute un test de distance.**

1. Dans `test_region.gd`, dans la fonction `test_trail_network`, ajoute avant la dernière ligne :

```gdscript
check.call(st.x > 5000.0 and st.x < 20000.0, "itinéraire : longueur plausible (%.1f km)" % (st.x / 1000.0))
```

2. Lance `tools/run_tests.sh` : la nouvelle ligne `OK` doit apparaître, et le total passer à `31 test(s)`.
3. Bonus : mets la borne haute à `3000.0` et vérifie que le test échoue, avec le code de sortie `1`. Remets la borne d'origine.

---

## r. Export : ce qui part dans le navigateur

### 🧠 Explication

Le Jalon 0 a exporté le projet pour le navigateur (ADR-003 : sans threads). Le Jalon 1 ajoute des **fichiers de données** qui ne sont pas des ressources Godot : `heights.f32`, `forest.u8`, `region.json`. L'export par défaut (`all_resources`) n'inclut que les ressources reconnues par Godot, c'est-à-dire les images, les scènes, les scripts ; il faut donc **ajouter** les fichiers de données.

`game/export_presets.cfg` contient les deux filtres :

```ini
export_filter="all_resources"
include_filter="data/regions/*.f32,data/regions/*.u8,data/regions/*.json"
exclude_filter="tests/*,tools/*"
```

- `export_filter="all_resources"` : toutes les ressources reconnues par Godot, dont `map.webp` (une image, donc une ressource importée) ;
- `include_filter` : les fichiers de données des régions, qui ne sont pas des ressources ;
- `exclude_filter` : pas les tests, ni les outils (`game/tools/bake_region.gd` ne sert qu'à cuire, il ne doit pas partir dans le navigateur).

Les chemins sont relatifs à `game/` : `data/regions/*.f32` désigne `game/data/regions/…f32`.

Les données partent donc dans le fichier `index.pck`, et le jeu les lit comme des fichiers ordinaires avec `FileAccess`. Le fichier `map.webp`, lui, est lu avec `load()`, comme une ressource.

**La taille.** La région pèse environ 5 Mo de données (`heights.f32` pour l'essentiel), à quoi s'ajoute le moteur. C'est encore raisonnable pour un téléchargement. Si la taille devient un problème, on pourra compresser ces données plus tard : ce n'est pas nécessaire aujourd'hui.

### 🛠️ Pratique

```bash
tools/export_web.sh
tools/serve_web.py    # ou : python3 tools/serve_web.py
```

Ouvre http://localhost:8060 : la démo devient le jeu, qui affiche le menu de la Vallée du Mickair. Pour vérifier la présence des données, cherche le chemin d'un fichier dans le paquet :

```bash
strings build/web/index.pck | grep "heights.f32"
```

Si la commande affiche une ligne contenant `data/regions/vallee_mickair/heights.f32`, le fichier est bien dans le paquet. Si elle ne trouve rien, vérifie `export_presets.cfg` (partie suivante).

### ✏️ Exercice

**Constate ce qui manque sans le filtre.**

1. Dans `export_presets.cfg`, retire `,data/regions/*.json` du `include_filter`.
2. Lance `tools/export_web.sh`, puis ouvre le jeu dans le navigateur.
3. La région ne se charge pas : `region.json` est absent du paquet, `FileAccess.get_file_as_string` renvoie une chaîne vide, et `JSON.parse_string` renvoie `null`. La console du navigateur affiche une erreur sur `meta["id"]`.
4. Remets le filtre, réexporte, et vérifie que le jeu se charge.

---

## ✅ Récapitulatif

À la fin du Jalon 1, tu sais :

- décrire un **relief** par une fonction (`height_at`) : axe de vallée, lac, versants, crêtes, massif gaussien, petit relief bruité ;
- **cuire** un monde hors-ligne : écrire des données binaires et JSON, accrocher les lieux au relief (sommet, décollage à 17-32°, rive) ;
- tracer des **sentiers** avec A\* sur une grille de pentes, puis les lisser avec Chaikin et les rééchantillonner ;
- interpoler une grille d'altitudes **exactement au triangle**, et garder cette interpolation cohérente avec le maillage affiché ;
- découper un terrain en **tuiles**, avec des **niveaux de détail** et un **budget** de reconstruction, et cacher les fissures avec des **jupes** ;
- écrire un **shader** de terrain qui lit un masque de forêt et décide des couches (champs, sous-bois, alpages, éboulis, roche, neige, grève) ;
- placer une **forêt** déterministe en MultiMesh, dont la densité suit le même masque que le sol ;
- dessiner un **ruban** de sentier sans z-fighting, avec l'astuce du décalage vers la caméra, et corriger un ruban noir par l'ordre des sommets ;
- calculer un **temps de marche** selon la norme DIN 33466 ;
- simuler un **randonneur** : vitesse par la fonction de Tobler, blocages, fatigue, suivi d'itinéraire, signal d'arrivée ;
- représenter un **graphe** de sentiers et un **index spatial** par cases ;
- faire suivre la caméra sans passer sous le sol, et déplacer le randonneur **par rapport à la caméra** ;
- déclarer des **actions d'entrée** par code, distinguer touches **physiques** et **lettres**, et gérer la manette ;
- construire une interface : HUD, carte dessinée à la main, menu, secrets ;
- orchestrer le tout dans une scène qui relie la simulation et ses vues sans y ajouter de règles ;
- écrire **22 vérifications** automatiques, dont le test A → B, et mesurer les performances avec `--bench` ;
- exporter des **données** pour le navigateur avec `include_filter`.

**Les décisions prises** sont consignées dans [decisions-techniques.md](decisions-techniques.md) (ADR-013 à ADR-017) : la région fictive, la cuisson, le terrain en tuiles, le modèle de marche, les touches. Les corrections sont dans [CHANGELOG.md](../CHANGELOG.md).

## ➡️ Prochain jalon

**Jalon 2 — Physique parapente.** Le randonneur marche ; au Jalon 2, il vole. On remplace le pilote fantôme par une **simulation de voile** : polaire de la voile, vitesse horizontale et verticale, inclinaison dans les virages, et une première version de la thermique. Le décollage de la carte (décollage du Cumulus, par exemple) devient le point de départ d'un vol réel. Le module `src/sim/` accueille la nouvelle physique, toujours à pas fixe de 120 Hz, toujours testée.

**Critère de validation client** (cahier des charges, partie D) : voler 10 minutes et ressentir la voile. Le jalon couvre aussi le décollage, l'atterrissage, les incidents désactivables, le vario sonore et les caméras.
