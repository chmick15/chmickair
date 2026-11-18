# Jalon 4 — Hike & Fly complet

> **Objectif du jalon.** Jusqu'au Jalon 3, la marche et le vol sont deux modes séparés : on marche dans un monde, on vole dans un autre, et rien ne relie les deux. Ici, la partie devient une **boucle** : marcher jusqu'à un décollage, s'équiper, voler dans l'air que l'on vient de modéliser, se poser, puis revenir à pied. Il faut pour cela un **sac** (inventaire), des **objets** posés dans le monde, des **personnages** qui donnent des quêtes et vendent du matériel, un **téléphérique** qu'on débloque, et une **sauvegarde** de la progression. Le modèle de vol et le modèle de vent ne changent pas : on ajoute tout ce qui les entoure.

> **Comment lire ce cours.** Chaque notion est découpée en trois blocs :
> - 🧠 **Explication** : le « pourquoi » et le « comment », avec les concepts et le code.
> - 🛠️ **Pratique** : ce que tu tapes dans le Terminal ou dans l'éditeur, et ce que tu dois voir.
> - ✏️ **Exercice** : une modification concrète, avec un résultat vérifiable.
>
> Les extraits de code viennent du dépôt, avec le chemin du fichier. Les tabulations ont été gardées quand c'est possible. Quand un extrait est raccourci, c'est signalé par `…`.

**Prérequis :** avoir suivi [jalon-03-aerologie-meteo.md](jalon-03-aerologie-meteo.md). `tools/run_tests.sh` doit se terminer par une ligne `N test(s), 0 échec(s)`. Le journal indique **104** pour ce jalon ; la partie n explique comment compter les vérifications.

**Carte du dépôt (mise à jour du Jalon 4) :**

```
chmickair/                             (Documents/Chmickair)
├── docs/                              cours FR + ES, ADR, cahier des charges, CHANGELOG
└── game/                              LE projet Godot (res://)
    ├── scenes/game/game.gd            chef d'orchestre : objets, PNJ, téléphérique, sauvegarde
    ├── shaders/
    │   ├── pickup.gdshader            NOUVEAU : objets qui tournent, flottent, luisent
    │   └── grass.gdshader             NOUVEAU : touffes d'herbe qui ondulent
    ├── src/
    │   ├── sim/items/                 SIMULATION DES OBJETS
    │   │   ├── item_catalog.gd        le catalogue : familles, poids, prix, effets
    │   │   ├── inventory.gd           le sac, la charge, l'utilisation, la sauvegarde
    │   │   └── world_items.gd         placement déterministe, ramassage, réapparition
    │   ├── sim/npc/npcs.gd            Lucie, Marcel, Anna : options, actions, messages
    │   ├── sim/cable_car.gd           téléphérique : pylônes, trajet, vitesse
    │   ├── sim/walker.gd              matériel (neige, crampons), charge, fatigue
    │   ├── world/items_view.gd        trois MultiMesh (pièces, utilitaires, collection)
    │   ├── world/npc_view.gd          les personnages et leurs abris
    │   ├── world/cable_car_view.gd    gares, pylônes, câble, cabine
    │   ├── world/ground_detail.gd     herbe et cailloux autour de la caméra
    │   └── ui/                        inventory_screen.gd (I), dialog_box.gd (E),
    │                                  main_menu.gd (onglets), hike_hud.gd (invite, pièces),
    │                                  map_screen.gd (repères), weather_bulletin.gd (compose)
    ├── tests/test_hikefly.gd          31 vérifications du Jalon 4, dont le Hike & Fly automatique
    └── i18n/strings.csv               clés ITEM_, NPC_, INV_, PROMPT_, TOAST_…
```

---

## a. Le Hike & Fly et la boucle de jeu

### 🧠 Explication

Le **Hike & Fly** est une discipline qui combine deux sports : on monte à pied jusqu'à un décollage, on déploie la voile, on vole, puis on se pose et l'on redescend à pied ou en remontée mécanique. Le jeu reproduit cette boucle, et chaque étape est un **état** de la partie.

```
 MARCHE ──E (décollage)──► VOL ──atterrissage──► MARCHE
   ▲                        │                       │
   │                        │ (crash / dépassement) │
   │                        ▼                       │
   └──── retour à pied ◄── FIN DE VOL ◄─────────────┘
 MARCHE ──E (cabine)──► TÉLÉPHÉRIQUE ──arrivée──► MARCHE
```

Le jeu n'a pas de « gestionnaire d'états » séparé : la scène `game.gd` tient une variable `flying` (vol en cours) et une variable `riding` (dans la cabine). Chaque tick de simulation et chaque image regardent ces deux drapeaux, dans cet ordre. Voici la fonction qui lance la simulation à chaque tick, avec les trois états :

```gdscript
func _on_tick(_tick: int, dt: float) -> void:
	weather.step(dt)
	game_time += dt
	if riding:
		if cable.step(dt):
			_end_ride()
		return
	if flying:
		pg_view.before_tick()
		paraglider.step(dt)
		pg_view.after_tick()
		_handle_flight_event()
		return
	hiker.before_tick()
	walker.step(dt)
```

Trois règles tiennent la boucle ensemble :

1. **Une seule simulation à la fois.** Quand on vole, le randonneur ne bouge plus : sa position est recopiée depuis le pilote (`_process_flight`). Quand on est dans la cabine, c'est la cabine qui donne la position.
2. **Le temps de jeu est commun.** `game_time` avance à chaque tick, en marche comme en vol. Il sert à faire réapparaître les objets utilitaires (partie e). Il s'arrête quand le menu est ouvert, car `SimClock` est en pause.
3. **Les transitions sont des fonctions à effet unique.** `_start_launch()` fait passer en vol, `_end_flight()` fait repasser à pied, `_start_ride()` et `_end_ride()` gèrent la cabine. Chacune règle la caméra, la visibilité des instruments et la position du joueur.

Le Hike & Fly complet n'est pas seulement une suite de fonctions. Le **critère de validation** du jalon est client : « faire un Hike & Fly complet ». La même boucle est testée par la machine (partie n) : marche du village de Saint-Aile jusqu'au décollage des Alpages, gonflage, vol avec un pilote automatique, atterrissage, retour à pied.

### 🛠️ Pratique

1. Repère les trois transitions dans `game/scenes/game/game.gd` : `grep -n "flying = true\|flying = false\|riding = true\|riding = false" game/scenes/game/game.gd`. Tu dois voir quatre lignes, dans `_start_launch`, `_end_flight`, `_start_ride` et `_end_ride`.
2. Lance le test de bout en bout : `tools/run_tests.sh`. La dernière vérification du Jalon 4 s'appelle « retour à pied au village — boucle bouclée ».

### ✏️ Exercice

Les deux états `flying` et `riding` s'excluent-ils ? Lis `_interact()` et `_unhandled_input()` : le téléphérique ne se prend qu'à pied, et les touches de marche sont bloquées dans la cabine (`elif riding: return`). Réponse attendue : oui, un seul état est actif à la fois, donc l'ordre des tests dans `_on_tick` n'a pas d'effet sur le comportement actuel. Retiens quand même la règle : garder un seul état actif évite que deux simulations avancent en même temps.

---

## b. Le catalogue d'objets : des données plutôt que des classes

### 🧠 Explication

Le jeu contient une vingtaine d'objets : des gourdes, des pièces, des souvenirs, du matériel. La tentation serait d'écrire une classe `Gourde`, une classe `Pièce`, etc. Le projet fait un autre choix : **un seul dictionnaire de données**, qui décrit chaque objet. Voici son début :

```gdscript
## id → {kind, weight (kg), color, + effet}
const ITEMS := {
	# --- Utilitaires (réapparaissent ~15 min après avoir été pris) ---
	"water": {"kind": Kind.UTILITY, "weight": 0.8, "color": Color(0.3, 0.6, 1.0), "energy": 0.4},
	"bar": {"kind": Kind.UTILITY, "weight": 0.1, "color": Color(0.85, 0.6, 0.25), "energy": 0.2},
	...
	# --- Matériel (boutique, quêtes) ---
	"crampons": {"kind": Kind.GEAR, "weight": 0.5, "color": Color(0.7, 0.7, 0.75), "price": 12},
```

Il y a **quatre familles**, déclarées dans `enum Kind` :

| Famille | Comportement | Exemples |
|---|---|---|
| `UTILITY` | se consomme ou s'utilise, **réapparaît** 15 min après avoir été pris | gourde, barre, cordelette, batterie |
| `COLLECTION` | **unique** : on ne peut en avoir qu'un exemplaire | edelweiss, plume d'aigle, cloche, insigne |
| `COIN` | compte les **pièces**, qui servent à acheter | la pièce d'or |
| `GEAR` | **matériel** : possédé ou non, il change le comportement de la marche ou du vol | chaussures, crampons, forfait téléphérique |

Les effets ne sont pas dans le code qui les applique, mais dans le dictionnaire : `"energy": 0.4` dit « rend 40 % d'énergie », `"price": 12` dit « coûte 12 pièces ». Le code ne fait que **lire** ces champs. Trois fonctions de lecture suffisent : `kind()`, `weight()` et `color()`. Les textes ne sont pas stockés ici : `name_key()` et `desc_key()` fabriquent la clé de traduction (`ITEM_CRAMPONS`, `ITEM_CRAMPONS_DESC`) à partir de l'identifiant, et `strings.csv` donne le texte dans les trois langues.

**Pourquoi des données plutôt que des classes ?**

1. **Ajouter un objet = ajouter une ligne.** Pas de nouveau fichier, pas de nouvelle scène, pas de nouveau script à enregistrer.
2. **Les systèmes travaillent sur des familles, pas sur des types.** Le sac, le placement dans le monde et l'affichage ne demandent que `kind` ; ils ne connaissent pas les gourdes.
3. **Les données se testent.** `test_world_items` compte les objets de chaque famille, sans rien instancier.
4. **Le jeu reste déterministe.** Un dictionnaire constant ne change pas d'un lancement à l'autre, ce qui simplifie la sauvegarde (partie d) : on ne sauve que des identifiants et des nombres.

Le matériel de vol de base a un poids fixe, `BASE_PACK_KG := 8.5` (voile, sellette, casque), que l'on compte à part des objets.

### 🛠️ Pratique

1. Compte les objets de chaque famille : `grep -c '"kind": Kind.UTILITY' game/src/sim/items/item_catalog.gd` doit afficher **4** (eau, barre, cordelette, batterie). Remplace `UTILITY` par `COLLECTION` : tu dois lire **12**.
2. Vérifie qu'un identifiant a bien ses traductions : `grep "^ITEM_CRAMPONS" game/i18n/strings.csv`. Tu dois voir la clé, puis sa version descriptive (`_DESC`).

### ✏️ Exercice

Calcule le poids de base du sac, à partir des valeurs de la partie c : 8,5 kg. Ajoute 5 gourdes (0,8 kg chacune) : quel est le poids ? Réponse : **12,5 kg**. Vérifie en lisant `ItemCatalog.ITEMS["water"]["weight"]` dans `item_catalog.gd`.

---

## c. L'inventaire : deux modes, poids, fatigue et consommables

### 🧠 Explication

L'inventaire est la classe `Inventory` (`game/src/sim/items/inventory.gd`). Elle contient **le sac** du pilote, sa **progression** (pièces, matériel, drapeaux de quête) et ses règles. Elle n'affiche rien : l'écran s'en charge (partie n).

**Deux modes**, choisis dans le menu (onglet Réglages) :

```gdscript
enum Mode { SIMPLE, BACKPACK }

const MAX_PACK_KG := 16.0
```

- **SIMPLE** : on emporte tout, le poids ne compte pas. `can_carry()` renvoie toujours `true`.
- **BACKPACK** : le sac est limité à 16 kg, matériel de vol compris. Chaque objet pèse dans le sac, et le poids total alourdit la marche.

Le poids se calcule dans `pack_kg()` :

```gdscript
func pack_kg() -> float:
	var kg := ItemCatalog.BASE_PACK_KG
	if has_gear("light_harness"):
		kg -= 2.0  # sellette légère réversible : -2 kg
	for id in items:
		kg += ItemCatalog.weight(id) * items[id]
	for id in gear:
		kg += ItemCatalog.weight(id)
	return kg
```

Un détail : la **sellette légère** retire 2 kg au poids de base. C'est un matériel, mais aussi un allègement. Le sac peut donc accueillir plus d'objets.

**Ajouter un objet.** `add()` choisit la règle selon la famille. Une pièce s'ajoute au compteur, un matériel est marqué possédé, un objet de collection n'entre qu'une fois, et un utilitaire n'entre que si le sac le permet :

```gdscript
func add(id: String, n: int = 1) -> bool:
	match ItemCatalog.kind(id):
		ItemCatalog.Kind.COIN:
			coins += n
		ItemCatalog.Kind.GEAR:
			gear[id] = true
		ItemCatalog.Kind.COLLECTION:
			if items.has(id):
				return false
			if not can_carry(id):
				return false
			items[id] = 1
		_:
			if not can_carry(id, n):
				return false
			items[id] = count(id) + n
	changed.emit()
	return true
```

Un `false` ne fait rien d'autre qu'un refus : le ramassage le signale (`full:<id>`, « Sac plein : … laissé sur place »). L'objet reste dans le monde.

**Consommer.** `use()` ne prend que les objets qui ont un champ `energy` dans le catalogue, et rend de l'énergie au marcheur, plafonnée à 1 :

```gdscript
func use(id: String, walker: Walker) -> bool:
	var data: Dictionary = ItemCatalog.ITEMS[id]
	if not data.has("energy") or count(id) == 0:
		return false
	remove(id)
	walker.energy = minf(walker.energy + float(data["energy"]), 1.0)
	return true
```

Le bouton « Utiliser » de l'écran du sac n'apparaît donc que pour la gourde et la barre.

**Le matériel modifie la marche.** `apply_to_walker()` copie les effets du matériel dans le randonneur. Elle est appelée à chaque changement d'inventaire et à chaque changement de réglage :

```gdscript
func apply_to_walker(walker: Walker) -> void:
	walker.allow_snow = has_gear("crampons")
	walker.off_trail_factor = 0.85 if has_gear("boots") else Walker.OFF_TRAIL_FACTOR
	walker.climb_drain_mult = 0.85 if has_gear("poles") else 1.0
	walker.pack_kg = pack_kg() if mode == Mode.BACKPACK else 8.0
```

- les **crampons** autorisent la neige (partie h) ;
- les **chaussures** baissent la pénalité hors sentier de 0,75 à 0,85 ;
- les **bâtons** réduisent la fatigue de montée de 15 % ;
- le **poids du sac** alimente la fatigue (`_drain()` dans `walker.gd`). En mode SIMPLE, la valeur fixe de 8 kg est utilisée.

La fatigue elle-même est décrite au Jalon 1 (partie f) ; ce jalon ne fait que lui donner un poids réel.

### 🛠️ Pratique

1. Lis la règle de la gourde dans `item_catalog.gd` : `grep -n '"energy"' game/src/sim/items/item_catalog.gd`. Deux lignes doivent apparaître (eau et barre).
2. Dans le jeu, passe le sac en « Limité à 16 kg » (menu, onglet Réglages). Ouvre le sac avec **I** : l'en-tête affiche le poids, par exemple `8.5 / 16 kg`.

### ✏️ Exercice

Dans `test_inventory`, le test attend **9 gourdes** avant que le sac soit plein. Vérifie-le à la main : 8,5 + 9 × 0,8 = 15,7 kg ≤ 16 kg ; avec 10 gourdes, 16,5 kg. Modifie `MAX_PACK_KG` de 16,0 à 15,0, puis calcule le nouveau nombre de gourdes (réponse : **8**, car 8,5 + 8 × 0,8 = 14,9). Note que le test échouerait : son attendu (9 gourdes) doit changer avec le nouveau plafond. Remets ensuite 16,0.

---

## d. Sauvegarde JSON dans `user://` et sauvegarde automatique

### 🧠 Explication

La progression doit survivre à la fermeture du jeu. Godot fournit un dossier réservé à chaque jeu, désigné par le préfixe **`user://`**. Le projet y écrit un fichier JSON :

```gdscript
const SAVE_PATH := "user://progress.json"

func to_dict() -> Dictionary:
	return {"version": 1, "mode": mode, "items": items, "gear": gear, "coins": coins, "flags": flags}

func save(path: String = SAVE_PATH) -> void:
	var f := FileAccess.open(path, FileAccess.WRITE)
	if f:
		f.store_string(JSON.stringify(to_dict()))
```

Le format JSON est lisible, et ses types sont simples : nombres, chaînes, listes, dictionnaires. Il suffit donc de convertir l'inventaire en dictionnaire, puis de le recopier. Un détail à retenir : **JSON ne connaît qu'un seul type de nombre**. Au retour, les quantités arrivent donc comme des décimaux (`2.0`). C'est pourquoi `from_dict()` les reconvertit :

```gdscript
func from_dict(d: Dictionary) -> void:
	items = d.get("items", {})
	for k in items:
		items[k] = int(items[k])
	gear = d.get("gear", {})
	coins = int(d.get("coins", 0))
	flags = d.get("flags", {})
	changed.emit()
```

**Ce qui est sauvé.** Le sac (`items`), le matériel (`gear`), les pièces (`coins`) et les drapeaux (`flags`). Les drapeaux contiennent les quêtes (`bell_quest`), les sommets visités (`summit_<id>`), les pièces déjà ramassées sur les sentiers (`taken`) et les décollages secrets découverts (`discovered`, ajouté par `_save()` dans `game.gd`).

**Ce qui n'est pas sauvé.** La position du randonneur : le jeu repart toujours de Saint-Aile. Les réglages (`Settings`) ne sont pas non plus écrits sur le disque : ils reviennent à leurs valeurs par défaut à chaque lancement. Le champ `mode` est bien écrit, mais `from_dict()` ne le relit pas : c'est le réglage qui décide (écart signalé dans le rapport du jalon).

**Quand sauver.** Deux déclencheurs, tous deux dans `game.gd` :

```gdscript
inventory.changed.connect(func() -> void:
	inventory.apply_to_walker(walker)
	_save())
```

- à **chaque changement** d'inventaire (un ramassage, un achat, une quête) ;
- **toutes les 20 secondes**, depuis `_process()`, comme filet de sécurité.

**Où est `user://` ?** Cela dépend de la plateforme.
- En exécution native ou dans l'éditeur, sur macOS, le fichier est dans `~/Library/Application Support/Godot/app_userdata/Ch'Mickair/` (le nom vient de `config/name` dans `project.godot`).
- **Dans le navigateur**, il n'y a pas de dossier système. Godot relie `user://` à un système de fichiers virtuel, stocké dans **IndexedDB**, la base de données du navigateur. Cette base est **propre à chaque origine** : l'adresse complète (protocole, nom de domaine et port) compte. `http://localhost:8060` n'a donc pas la même sauvegarde que `http://localhost:8061`, ni que le site déployé plus tard. Effacer les données du site dans le navigateur efface la sauvegarde, et une fenêtre de navigation privée repart de zéro.

> La documentation précédente parle de « stockage local ». C'est l'expression courante ; le mécanisme réel est IndexedDB, comme décrit ci-dessus.

**Lecture au démarrage.** `_build_hikefly()` appelle `inventory.load_saved()` avant tout le reste, puis remet les pièces découvertes dans le dictionnaire `discovered`. `load_saved()` renvoie `false` s'il n'y a pas de fichier, ce qui laisse un sac neuf.

### 🛠️ Pratique

1. Lance le jeu, ramasse une pièce, attends 20 secondes (ou ramasse un objet, ce qui sauve tout de suite). Sur macOS, regarde le dossier indiqué plus haut : `ls ~/Library/Application\ Support/Godot/app_userdata/`. Tu dois y voir un dossier au nom du jeu, qui contient `progress.json`.
2. Lis le fichier : `cat "$HOME/Library/Application Support/Godot/app_userdata/Ch'Mickair/progress.json"`. Tu dois voir une ligne JSON qui commence par `{"version":1,"mode":0,…`.
3. Le test `test_inventory` écrit et relit `user://test_progress.json` : il apparaît dans le même dossier après `tools/run_tests.sh`.

### ✏️ Exercice

Ouvre `inventory.gd` et explique la ligne `items[k] = int(items[k])`. Réponse attendue : après un aller-retour JSON, `2` redevient un nombre décimal (`float`) ; sans cette ligne, les quantités du sac resteraient des décimaux, et `count()` ne renverrait plus un entier. Vérifie avec `print(typeof(JSON.parse_string('{"a": 2}')["a"]))` dans un script temporaire : la sortie est `3` (TYPE_FLOAT). Supprime ensuite ce script.

---

## e. Objets dans le monde : placement, ramassage, réapparition et mémoire

### 🧠 Explication

`WorldItems` (`game/src/sim/items/world_items.gd`) place les objets dans la région. Il n'utilise **aucun hasard non graîné** : le même monde a toujours les mêmes objets, aux mêmes endroits. Le générateur `RandomNumberGenerator` reçoit une graine fixe (7 par défaut).

Il y a trois sortes de placement.

**1. Les pièces, le long des sentiers.** Pour chaque sentier, le code marche le long de ses points et place une pièce tous les **600 m** (`COIN_SPACING`). La première est placée à mi-intervalle, soit à 300 m du départ. Chaque pièce est décalée de 2,5 à 6 m sur le côté, d'un côté ou de l'autre, pour ne pas être posée exactement sur la trace :

```gdscript
var acc := COIN_SPACING * 0.5
var k := 0
for i in range(1, pts.size()):
	acc += pts[i].distance_to(pts[i - 1])
	if acc >= COIN_SPACING:
		acc = 0.0
		var dir := (pts[i] - pts[i - 1]).normalized()
		var side := Vector2(-dir.y, dir.x) * rng.randf_range(2.5, 6.0) * (1.0 if rng.randf() < 0.5 else -1.0)
		_add("coin:%s:%d" % [t["id"], k], "coin", pts[i] + side, false)
		k += 1
```

**2. Les objets de collection, à des endroits remarquables.** La table `COLLECTION_SPOTS` donne pour chaque objet un **lieu de référence** (un identifiant de la région, comme `dent_brise` ou `pic_cumulus`), une distance et un angle :

```gdscript
const COLLECTION_SPOTS := {
	"edelweiss": ["dent_brise", 60.0, 140.0],
	"eagle_feather": ["pic_cumulus", 25.0, 30.0],
	...
	"bell": ["secret_balcon", 70.0, 320.0],
}
```

La position est calculée par `_around()`. Un angle de 0° pointe vers le nord (−z), 90° vers l'est. Si le point tombe dans le lac, la fonction le ramène vers le lieu de référence, par petits pas, jusqu'à le trouver sur la terre ferme :

```gdscript
func _around(poi_id: String, dist: float, deg: float) -> Vector2:
	var p := region.poi(poi_id)
	var a := deg_to_rad(deg)
	var q := Vector2(p["x"], p["z"]) + Vector2(sin(a), -cos(a)) * dist
	# Jamais dans le lac : on recule vers le lieu de référence si besoin.
	for k in 10:
		if region.hf.height_at(q.x, q.y) > region.lake_level + 1.0:
			break
		q = q.lerp(Vector2(p["x"], p["z"]), 0.3)
	return q
```

Le test `test_world_items` vérifie ensuite que **aucun** objet n'est sous le niveau du lac.

**3. Les utilitaires, près des villages et des décollages.** `UTILITY_SPOTS` suit la même logique : une liste `[id, lieu, distance, angle]`. Ces objets sont marqués `respawn` : ils réapparaissent.

**Ramasser.** `pickup()` regarde les objets à moins de **2,5 m** (`PICKUP_RADIUS`). Il vérifie la disponibilité, tente l'ajout au sac, et marque l'objet :

```gdscript
var id: String = s["id"]
if not inv.add(id):
	if not got.has("full:" + id):
		got.append("full:" + id)
	continue
got.append(id)
if s["respawn"]:
	s["taken_at"] = t
elif ItemCatalog.kind(id) == ItemCatalog.Kind.COIN:
	inv.flags.get_or_add("taken", {})[s["key"]] = true
```

**Réapparition.** Un utilitaire est disponible quand `t - taken_at >= RESPAWN_S`, soit 900 secondes (15 minutes) de **temps de jeu**. Ce temps est en pause quand le menu est ouvert. Comme `taken_at` vaut `-INF` au départ, tous les utilitaires sont présents au lancement.

**Unicité de la collection.** Un objet de collection est disponible tant que le sac n'en contient pas : `inv.count(id) == 0`. Une fois pris, il disparaît du monde pour toujours, et `Inventory.add()` refuse un second exemplaire.

**Mémoire des pièces.** Une pièce ne réapparaît jamais. Son identifiant (`coin:<tronçon>:<rang>`) est noté dans `inv.flags["taken"]`, donc il est sauvé (partie d). C'est pour cette raison que la clé doit être stable : elle ne dépend que de l'identifiant du sentier et du rang, jamais de l'ordre de ramassage.

**Au-delà du sac.** Si le sac est plein, l'objet reste sur place, et le joueur voit « Sac plein : … laissé sur place ».

### 🛠️ Pratique

1. Vérifie le nombre d'objets : `tools/run_tests.sh` doit afficher les lignes `monde : N pièces le long des sentiers` (N au moins égal à 25), `monde : 11 objets de collection` et `utilitaire : réapparaît après 15 min`. Les nombres exacts sont dans la sortie : lis-les.
2. Repère les pièces sur la carte : ouvre la carte (**M**) et suis un sentier. Les pièces ne sont pas affichées sur la carte, mais tu dois en trouver environ une tous les 600 m.

### ✏️ Exercice

**Ajouter un objet de collection et son emplacement.** Ajoute la « pomme de pin » :

1. Dans `item_catalog.gd`, dans la famille des objets de collection, ajoute la ligne : `"pine_cone": {"kind": Kind.COLLECTION, "weight": 0.1, "color": Color(0.5, 0.35, 0.2)},`
2. Dans `world_items.gd`, dans `COLLECTION_SPOTS`, ajoute : `"pine_cone": ["saint_aile", 90.0, 270.0],`
3. Dans `strings.csv`, ajoute une ligne `ITEM_PINE_CONE,Pomme de pin,Pine cone,Piña` (les trois colonnes).
4. Relance `tools/run_tests.sh` : la ligne devient `monde : 12 objets de collection`. Le test `test_world_items` compare le nombre d'objets au nombre d'emplacements, donc il reste vert. Dans le jeu, le carnet (I) affiche désormais « Collection 0 / 13 ».

---

## f. Rendu des objets : MultiMesh par famille, shader qui tourne et flotte

### 🧠 Explication

Un objet n'est pas un nœud. Il y en a des centaines (pièces, utilitaires, souvenirs), et chaque nœud aurait son propre appel de dessin. `ItemsView` (`game/src/world/items_view.gd`) crée donc **trois `MultiMesh`** : un pour les pièces, un pour les utilitaires, un pour les objets de collection. Un MultiMesh dessine une même forme plusieurs fois, en un seul appel, avec une transformation et une couleur par instance.

```gdscript
for kind in [["coin", coin], ["utility", bag], ["collection", star]]:
	var m: Mesh = kind[1]
	m.surface_set_material(0, mat)
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.use_colors = true
	mm.mesh = m
	mm.instance_count = world.spawns.size()
	mm.visible_instance_count = 0
	...
```

Les formes sont simples : une pièce est un cylindre plat, un utilitaire un petit sac cubique, un objet de collection une sphère facettée (`radial_segments = 4`). La couleur de chaque objet vient du catalogue (`ItemCatalog.color()`).

`refresh()` reconstruit les trois listes **toutes les 0,5 seconde** : il ne dessine que les objets disponibles (`is_available()`), et règle `visible_instance_count` pour cacher les autres. Une pièce est dressée (rotation de 90° autour de l'axe X), les autres restent droites :

```gdscript
var basis := Basis(Vector3.RIGHT, PI * 0.5) if k == "coin" else Basis.IDENTITY
mm.set_instance_transform(i, Transform3D(basis, s["pos"]))
mm.set_instance_color(i, ItemCatalog.color(id))
```

**Le shader.** Les objets doivent se voir dans l'herbe. Le fichier `shaders/pickup.gdshader` les fait tourner sur eux-mêmes, flotter, et luire :

```glsl
void vertex() {
	tint = COLOR.rgb;
	float phase = MODEL_MATRIX[3].x * 0.37 + MODEL_MATRIX[3].z * 0.61;
	float a = TIME * 1.6 + phase;
	VERTEX.xz = mat2(vec2(cos(a), -sin(a)), vec2(sin(a), cos(a))) * VERTEX.xz;
	VERTEX.y += 0.12 * sin(TIME * 2.0 + phase);
}

void fragment() {
	ALBEDO = tint;
	EMISSION = tint * 0.35;
	METALLIC = 0.4;
	ROUGHNESS = 0.35;
}
```

- `TIME` est le temps écoulé depuis le lancement du shader. Il ne dépend pas du jeu : il avance même en pause. Les objets continuent donc de tourner quand le menu est ouvert, ce qui est voulu.
- `phase` décale chaque objet à partir de sa position dans le monde (`MODEL_MATRIX[3]`, la position de l'instance) : les objets ne tournent pas tous en même temps.
- `VERTEX.xz` est tourné d'un angle `a` autour de l'axe vertical : l'objet tourne sur lui-même.
- `EMISSION = tint * 0.35` ajoute une lueur légère, sans éclairer les autres objets. C'est elle qui aide à repérer un objet dans l'herbe.

> Remarque : le shader tourne les sommets, mais pas les normales. L'éclairage reste donc celui d'un objet immobile. Pour une lueur aussi faible, l'effet n'est pas visible ; c'est un raccourci assumé, noté ici pour mémoire.

### 🛠️ Pratique

1. Repère le shader dans le dossier `shaders/` : `grep -n "TIME" game/shaders/pickup.gdshader`. Tu dois voir trois lignes qui utilisent `TIME`.
2. Dans le jeu, approche-toi d'une pièce près d'un sentier : elle tourne et flotte. Un objet de collection, plus loin, est une étoile dorée ou blanche.

### ✏️ Exercice

Change la vitesse de rotation : `TIME * 1.6` devient `TIME * 3.0` dans `pickup.gdshader`. Relance le jeu (`tools/export_web.sh`, puis `python3 tools/serve_web.py`) et observe : les objets tournent deux fois plus vite. Remets 1,6 ensuite. Le changement ne touche pas la simulation, donc `tools/run_tests.sh` reste identique.

---

## g. Personnages : données, options, actions, quête du berger et boutique

### 🧠 Explication

Les personnages sont décrits par `Npcs` (`game/src/sim/npc/npcs.gd`). Ils n'ont ni script ni animation : chacun est une **position** et une **liste d'options**. Trois personnages habitent la vallée :

| Personnage | Lieu | Rôle |
|---|---|---|
| Lucie | 18 m au sud-ouest de Saint-Aile (`saint_aile`, 200°) | boutique : matériel, forfait, gourde |
| Marcel | 60 m de l'alpage des Alpages (`deco_alpages`, 180°) | berger : quête de la cloche |
| Anna | 70 m du refuge de la Brise (`deco_brise`, 200°) | gardienne : échanges, renseignements |

Les positions sont calculées à la création, comme les objets (`_init`). Une seule fonction détermine le personnage proche : `nearest()`, dans un rayon de **4 m** (`TALK_RADIUS`).

**Options.** `options()` renvoie la liste des choix proposés, chacun sous la forme `{key, arg, action}` : une clé de traduction, un argument pour le texte, et une **action** sous forme de chaîne. La logique est donc testable sans interface :

```gdscript
"anna":
	if inv.count("battery") > 0:
		out.append({"key": "NPC_ANNA_BATTERY", "arg": "", "action": "give_battery"})
	if inv.count("cord") > 0 and not inv.flags.has("corniche_hint"):
		out.append({"key": "NPC_ANNA_CORD", "arg": "", "action": "give_cord"})
	out.append({"key": "NPC_BUY_WATER", "arg": "", "action": "buy_water"})
```

**Actions.** `apply()` exécute l'action choisie et renvoie `[ok, clé du message, argument]`. Elle modifie l'inventaire et les drapeaux de quête, puis ne fait rien d'autre. Exemple, la remise de la batterie :

```gdscript
"give_battery":
	inv.remove("battery")
	inv.add("coin", 4)
	return [true, "NPC_ANNA_THANKS_BATTERY", ""]
```

**La quête du berger.** L'état de la quête tient dans un drapeau, `inv.flags["bell_quest"]`, qui prend trois valeurs :

| Valeur | Signification | Ce que dit Marcel |
|---|---|---|
| `""` (absent) | pas commencée | « Ma vieille cloche s'est envolée… Tu m'aides ? » (option : accepter) |
| `"active"` | acceptée, cloche pas encore montrée | « Alors, cette cloche ? » (option : montrer, si la cloche est dans le sac) |
| `"done"` | terminée | « Bon vol ! Regarde ma carte… » (aucune option) |

Accepter fait passer à `"active"`. Montrer la cloche (`bell_done`) fait passer à `"done"`, donne 10 pièces et la carte des thermiques, et **révèle** le décollage secret `secret_balcon` sur la carte :

```gdscript
"bell_done":
	inv.flags["bell_quest"] = "done"
	inv.add("coin", 10)
	inv.add("thermal_map")
	discovered["secret_balcon"] = true
	return [true, "NPC_MARCEL_REWARD", ""]
```

Le dictionnaire `discovered` est celui de la scène : `apply()` le reçoit en paramètre, ce qui permet de révéler un lieu sans que `Npcs` connaisse la carte.

**La boutique de Lucie.** Les options d'achat viennent de la liste `SHOP` (bottes, bâtons, crampons, sellette, forfait). Un article déjà possédé n'est plus proposé. Le prix vient du catalogue, et `buy:` vérifie la somme avant de la dépenser :

```gdscript
if action.begins_with("buy:"):
	var g := action.substr(4)
	var price: int = ItemCatalog.ITEMS[g]["price"]
	if inv.has_gear(g):
		return [false, "NPC_ALREADY", g]
	if not inv.spend(price):
		return [false, "NPC_NO_MONEY", str(price)]
	inv.add(g)
	return [true, "NPC_BOUGHT", g]
```

**La boîte de dialogue.** `DialogBox` (`game/src/ui/dialog_box.gd`) est un `CanvasLayer` ancré en bas de l'écran. Elle n'a aucune règle : elle affiche la phrase d'accueil (`greeting()`), reconstruit les boutons à partir de `options()` à chaque action, et envoie le clic à `apply()`. Le bouton « Au revoir » ou la touche **Échap** ferme la boîte. Quand une option contient un argument (le prix d'un article), `_rebuild()` le formate :

```gdscript
var label := tr(o["key"])
if o["arg"] != "":
	var g: String = o["arg"]
	label = label % [tr(ItemCatalog.name_key(g)), ItemCatalog.ITEMS[g].get("price", 0)]
```

**La touche E contextuelle.** Une seule touche sert à trois choses. `_interact()` regarde ce qui est proche, dans cet ordre : un personnage (4 m), une gare du téléphérique (6 m), sinon le décollage (on étale la voile). Une invite, affichée en bas de l'écran par `_prompt_text()`, annonce l'action possible à chaque image : « E : parler à Lucie », « E : prendre le téléphérique », « E : étaler la voile et décoller ».

Les textes d'invite et de réponse sont dans `strings.csv`, sous les préfixes `PROMPT_` et `NPC_`.

### 🛠️ Pratique

1. Liste les options de Marcel selon la quête : `grep -n "bell_quest" game/src/sim/npc/npcs.gd`. Tu dois voir les trois états.
2. Dans le jeu, va voir Lucie (repère le personnage rouge devant le chalet « Mickair Shop ») et appuie sur **E**. Achète les crampons si tu as 12 pièces : la phrase de réponse est « Et voilà : Crampons légers. »

### ✏️ Exercice

**Ajouter une option de dialogue à Anna.** Anna accepte une **barre de céréales** (utilitaire, présente dans les sentiers) en échange de 2 pièces. Ajoute :

1. Dans `npcs.gd`, dans le `match` de `options()`, pour `"anna"` : `if inv.count("bar") > 0: out.append({"key": "NPC_ANNA_BAR", "arg": "", "action": "give_bar"})`.
2. Dans `apply()`, avant le `return [false, "", ""]` final : `"give_bar": inv.remove("bar") ; inv.add("coin", 2) ; return [true, "NPC_ANNA_THANKS_BAR", ""]`, écrit sur plusieurs lignes comme les autres actions.
3. Dans `strings.csv`, ajoute `NPC_ANNA_BAR,Donner une barre de céréales (+2 pièces),Give a cereal bar (+2 coins),Dar una barrita de cereales (+2 monedas)` et `NPC_ANNA_THANKS_BAR,"Merci, ça me tiendra jusqu'au soir ! Voilà 2 pièces.","Thanks, that will last me until evening! Here are 2 coins.","¡Gracias! Toma 2 monedas."`.
4. Lance le jeu, ramasse une barre, va voir Anna : l'option apparaît, et disparaît quand il n'y a plus de barre dans le sac.

---

## h. Matériel qui change le jeu : chaussures, bâtons, crampons, sellette et la ligne de neige

### 🧠 Explication

Le matériel n'est pas seulement une ligne de compte : il change ce que le randonneur peut faire. Il y a quatre effets, tous décrits au Jalon 4 :

| Matériel | Prix | Effet dans `Walker` |
|---|---|---|
| Chaussures d'approche (`boots`) | 5 pièces | pénalité hors sentier : 0,75 → **0,85** |
| Bâtons (`poles`) | 8 pièces | fatigue de montée × **0,85** (−15 %) |
| Crampons légers (`crampons`) | 12 pièces | autorisent la **neige** (`allow_snow`) |
| Sellette légère (`light_harness`) | 15 pièces | **−2 kg** dans le sac |

Le plus important est celui qui **bloque** le jeu : les crampons. Au-dessus de la **ligne de neige**, fixée à 2 700 m, le sol est enneigé et glacé. Sans crampons, le randonneur ne peut pas monter plus haut :

```gdscript
## Au-dessus, le sol est enneigé et glacé : impossible sans crampons (Jalon 4).
const SNOW_LINE := 2700.0
```

Le test est dans `Walker.step()`. Il bloque **seulement** une montée vers la neige, pas la marche sur la neige déjà atteinte : si le sol au pas suivant est au-dessus de la ligne et plus haut que la position actuelle, le déplacement est refusé et le blocage est noté.

```gdscript
elif not allow_snow and region.hf.height_at(next.x, next.y) > SNOW_LINE and region.hf.height_at(next.x, next.y) > position.y:
	blocked = Block.SNOW
	v = 0.0
	next = Vector2(position.x, position.z)
```

Le blocage produit une aide : `_report_block()` affiche « Neige et glace : il faut des crampons (Mickair Shop) », au plus une fois toutes les 3 secondes.

Le **test** de ce comportement est le plus parlant. `test_snow_and_crampons` marche deux fois jusqu'au Pic du Cumulus (3 091 m), en accéléré : sans crampons, la neige bloque ; avec crampons, le sommet est atteint. C'est le même trajet, la même carte, seul l'inventaire change.

**Pourquoi le matériel est-il vendu ?** Parce que c'est la première raison de dépenser les pièces : tant qu'on n'a pas les crampons, une partie des sommets est hors d'atteinte. Le matériel est donc à la fois une récompense (il ouvre le monde) et un besoin (il faut le gagner, sur les sentiers, en Hike & Fly).

### 🛠️ Pratique

1. Observe le blocage sans crampons : téléporte-toi au Cumulus (menu, onglet Partir), puis marche vers le Pic du Cumulus. Au-dessus de 2 700 m, la neige arrête le joueur et l'invite s'affiche.
2. Lance le test : `tools/run_tests.sh`. Les deux vérifications « sans crampons : bloqué par la neige… » et « avec crampons : on atteint le Pic du Cumulus » doivent être vertes.

### ✏️ Exercice

**Changer le prix des crampons.** Passe le prix de 12 à 15 pièces dans `item_catalog.gd` (`"price": 15`). Relance `tools/run_tests.sh` : le test « boutique : crampons achetés (12 pièces) » échoue, car il attend 8 pièces restantes (20 − 12) et en trouve 5. Corrige le test en conséquence (attendu : 5 pièces restantes ; et son libellé, qui cite encore 12 pièces). Le prix est affiché automatiquement dans la boutique, car il vient du catalogue.

**Changer `SNOW_LINE`.** Passe `SNOW_LINE` de 2700 à 2900 dans `walker.gd`. Ce changement touche deux endroits : la constante, et le texte `ITEM_CRAMPONS_DESC` (« au-dessus de 2 700 m ») dans les trois langues. Relance les tests : le test de neige peut changer de résultat selon la hauteur du Pic (3 091 m). Note le résultat et explique-le dans une phrase.

---

## i. Le téléphérique : gares, pylônes, algorithme d'insertion, trajet et accélération

### 🧠 Explication

Le téléphérique relie **Saint-Aile** (la gare du bas) au **Cumulus** (la gare du haut). Il raccourcit le trajet de plus de mille mètres de dénivelé, sans marche. Il ne s'achète pas à la gare : il faut le **forfait**, vendu par Lucie (partie g).

**Les gares.** `CableCar._init()` pose la gare du bas à 140 m de Saint-Aile, décalée de 60 m sur le côté, et la gare du haut à 90 m avant le Cumulus, toutes deux sur le relief :

```gdscript
var a := region.poi_position("saint_aile")
var b := region.poi_position("deco_cumulus")
var d := Vector2(b.x - a.x, b.z - a.z).normalized()
bottom = _ground(Vector2(a.x, a.z) + d * 140.0 + Vector2(-d.y, d.x) * 60.0)
top = _ground(Vector2(b.x, b.z) - d * 90.0)
```

**Les pylônes, d'abord réguliers.** Le câble est une suite de portées. La première passe est régulière : un pylône tous les **700 m** (`PYLON_SPACING`), chacun posé à la hauteur de la ligne droite entre les gares, mais jamais plus bas que le relief plus 37 m :

```gdscript
path = PackedVector3Array([bottom + Vector3(0, 8, 0)])
var total := Vector2(top.x - bottom.x, top.z - bottom.z).length()
var n := maxi(int(total / PYLON_SPACING), 1)
for k in range(1, n):
	var t := float(k) / n
	var xz := Vector2(bottom.x, bottom.z).lerp(Vector2(top.x, top.z), t)
	var straight := lerpf(bottom.y, top.y, t) + 8.0
	path.append(Vector3(xz.x, maxf(straight, region.hf.height_at(xz.x, xz.y) + CLEARANCE + 12.0), xz.y))
path.append(top + Vector3(0, 8, 0))
```

**… puis des pylônes adaptés au relief.** Une portée entre deux pylônes peut frôler une crête : le câble passerait trop près du sol. `CLEARANCE` (25 m) est la hauteur minimale du câble au-dessus du relief. L'algorithme cherche, sur chaque portée, le point le plus critique, et y ajoute un pylône. Il recommence ensuite sur la moitié de portée qui précède, puis avance :

```gdscript
var seg := 0
while seg < path.size() - 1 and path.size() < 40:
	var a := path[seg]
	var b := path[seg + 1]
	var worst := 0.0
	var worst_t := -1.0
	for k in range(1, 40):
		var t := k / 40.0
		var p := a.lerp(b, t)
		# Près des gares, le câble est forcément bas : marge réduite.
		var near := minf(Vector2(p.x - bottom.x, p.z - bottom.z).length(), Vector2(p.x - top.x, p.z - top.z).length())
		var need := CLEARANCE * clampf(near / 200.0, 0.0, 1.0)
		var lack := region.hf.height_at(p.x, p.z) + need - (p.y - 3.0)
		if lack > worst:
			worst = lack
			worst_t = t
	if worst_t < 0.0:
		seg += 1
		continue
	var q := a.lerp(b, worst_t)
	path.insert(seg + 1, Vector3(q.x, region.hf.height_at(q.x, q.z) + CLEARANCE + 12.0, q.z))
```

Trois points à retenir :

1. **Le point le plus critique** est celui où le relief dépasse le plus le câble (`lack` maximal). Un pylône y est planté, à la hauteur du sol plus 37 m.
2. **Marge réduite près des gares.** Un câble bas à l'arrivée est normal : la marge passe de 25 m à zéro sur les 200 premiers mètres, linéairement (`clampf(near / 200.0, 0, 1)`).
3. **Une limite de sécurité.** La boucle s'arrête à 40 points. Sans cette limite, un relief très accidenté pourrait faire grandir la liste sans fin.

Le résultat est un câble dont chaque portée reste au-dessus du sol. Le test `test_cable_car` le vérifie par échantillonnage : 192 points sont contrôlés, tous à plus de 5 m au-dessus du relief.

**Le trajet.** `board()` démarre la cabine, `step()` avance le long du câble à `SPEED` = 8 m/s, et `cabin_position()` donne la position (dans le sens montée ou descente). La cabine est 3 m sous le câble (`point_at`), pour être visible.

```gdscript
func step(dt: float) -> bool:
	if not riding:
		return false
	s += SPEED * speed_mult * dt
	if s >= length:
		riding = false
		return true
	return false
```

**L'accélération.** Maintenir **Maj** (action `run`) multiplie la vitesse par 6 (`_process_ride`). Le trajet dure alors environ 2 minutes au lieu de 12.

**La vue.** Pendant le trajet, `game.gd` place le randonneur dans la cabine (`_process_ride`), et la caméra le suit. `CableCarView` construit les deux gares (boîtes blanches étiquetées), les pylônes (cylindres du sol jusqu'au câble), le câble (une poutre fine par portée) et la cabine rouge. Hors trajet, la cabine fait des allers-retours pour animer la gare.

### 🛠️ Pratique

1. Lance les tests : `tools/run_tests.sh`. La vérification « téléphérique : la cabine reste au-dessus du relief (… m de câble, … m de D+) » affiche la longueur réelle du câble et le dénivelé : note-les.
2. Dans le jeu, sans forfait, va à la gare de Saint-Aile : l'invite dit « Téléphérique : forfait en vente au Mickair Shop ». Achète le forfait chez Lucie (10 pièces), puis reviens : la gare est ouverte.

### ✏️ Exercice

**Changer l'espacement des pylônes.** Remplace `PYLON_SPACING := 700.0` par `500.0` dans `cable_car.gd`. Le nombre de pylônes réguliers passe de `int(total / 700)` à `int(total / 500)`. Calcule-le à partir de la longueur du câble, affichée par le test (`length`) : par exemple, pour un câble de 5 700 m (ordre de grandeur de l'ADR-023), on passe de 8 à 11 portées régulières, soit de 7 à 10 pylônes réguliers. Vérifie le total dans la sortie de `tools/run_tests.sh`. Remets 700.

---

## j. Récompenses : sommets, insigne, décollages secrets, atterrissage précis

### 🧠 Explication

Le jeu récompense trois gestes : **atteindre un sommet**, **découvrir un décollage secret**, **se poser précisément**. Toutes les règles sont dans `game.gd`, dans les fonctions `_check_places()` et `_landing_reward()`, car elles touchent à la carte et à l'interface autant qu'à l'inventaire.

**Les sommets.** Quand le randonneur est à moins de **25 m** d'un sommet, pour la première fois, le sommet est noté (`_reached`) et la pièce d'or est comptée une fois, grâce à un drapeau `summit_<id>` :

```gdscript
if p["type"] == "summit" and not inventory.flags.has(key):
	inventory.flags[key] = true
	inventory.add("coin", 3)
	extra = "  +3 " + tr("HUD_COINS")
	var all_done := region.pois_of_type("summit").all(func(q): return inventory.flags.has("summit_" + str(q["id"])))
	if all_done and inventory.add("summit_badge"):
		extra += "\n" + tr("TOAST_SUMMIT_BADGE")
```

Quand les trois sommets de la région ont été atteints, l'**insigne des trois sommets** (`summit_badge`, un objet de collection) est ajouté au carnet. Il n'a pas d'emplacement dans le monde : il ne s'obtient que par le sommet.

**Les décollages secrets.** Ce sont des décollages qui n'apparaissent pas sur la carte tant qu'on ne les a pas trouvés. Dans un rayon de **80 m** (`DISCOVERY_RADIUS`), le lieu est révélé, ajouté à `discovered`, et deux pièces sont données :

```gdscript
if p.get("secret", false) and not discovered.has(p["id"]):
	discovered[p["id"]] = true
	_reached[p["id"]] = true
	inventory.add("coin", 2)
```

Certains secrets sont aussi révélés par des personnages : le décollage du balcon par Marcel, celui de la corniche par Anna (partie g). Dans ce cas, la pièce n'est pas donnée deux fois : la découverte passe par `discovered`, qui est partagé.

**L'atterrissage précis.** Quand le pilote se pose, `_landing_reward()` regarde si un terrain officiel (une manche à air, type `landing`) est à moins de **40 m**. Si oui, deux pièces sont données, et le message de précision est affiché :

```gdscript
func _landing_reward() -> void:
	var w := paraglider.pilot_world_position()
	for p in region.pois_of_type("landing"):
		if Vector2(p["x"] - w.x, p["z"] - w.z).length() < 40.0:
			inventory.add("coin", 2)
			flight_hud.show_event(tr("TOAST_PRECISION_LANDING"), 5.0)
			return
```

La récompense ne s'accorde qu'une fois par atterrissage, car le `return` arrête la boucle. Elle n'est pas limitée dans le temps : on peut la gagner à chaque vol.

**Le rôle des pièces.** Elles achètent le matériel et le forfait (partie g). Une économie simple et lisible : marcher rapporte peu, et les sommets, les secrets et les atterrissages précis rapportent davantage.

### 🛠️ Pratique

1. Repère les récompenses : `grep -n "inventory.add(\"coin\"" game/scenes/game/game.gd`. Tu dois voir trois lignes : sommet (3), secret (2), atterrissage précis (2). Les pièces des sentiers, elles, viennent de `world_items.gd` (partie e).
2. Dans le jeu, approche un sommet (par exemple le Pic du Cumulus) : un message affiche « +3 pièces ». Le second passage ne donne rien.

### ✏️ Exercice

**Changer la récompense d'atterrissage précis de 2 à 3 pièces.** Attention : le texte affiché contient aussi le nombre de pièces. Dans `game.gd`, change `inventory.add("coin", 2)` **dans `_landing_reward()` seulement** (les deux autres `add("coin", 2)` sont ceux des décollages secrets). Dans `strings.csv`, change `TOAST_PRECISION_LANDING` : « +2 pièces » devient « +3 pièces » dans les trois langues. Vérifie que le texte et la récompense concordent, en lisant les deux lignes avant de terminer.

---

## k. La carte : repères supplémentaires et carte des thermiques

### 🧠 Explication

La carte (touche **M**, `game/src/ui/map_screen.gd`) dessine la région, les sentiers, les lieux et le randonneur. Elle ne connaît pas les personnages ni le téléphérique : ils ne sont pas dans `MapScreen`, mais fournis par `game.gd`. C'est une **fonction de rappel** (`Callable`) :

```gdscript
var markers: Callable      ## fonction qui renvoie [{pos, color, label}]
```

La carte appelle cette fonction à chaque image, puis dessine chaque repère comme un petit carré coloré, avec son nom si elle en a un :

```gdscript
if markers.is_valid():
	for m in markers.call():
		var ms := _to_screen((m["pos"] as Vector3).x, (m["pos"] as Vector3).z)
		_canvas.draw_rect(Rect2(ms - Vector2(4, 4), Vector2(8, 8)), m["color"])
```

Le branchement se fait dans `_build_hikefly()` :

```gdscript
map.markers = func() -> Array: return _map_markers()
```

`_map_markers()` renvoie trois sortes de repères :

- **les personnages**, en rose, avec leur prénom ;
- **les deux gares du téléphérique**, en rouge, libellées « Téléphérique » ;
- **la carte des thermiques du berger** (si `thermal_map` est possédé) : les 40 meilleurs déclencheurs de thermiques, en orange, classés par aptitude du sol.

```gdscript
if inventory.has_gear("thermal_map"):
	var trig := weather.thermals.triggers.duplicate()
	trig.sort_custom(func(a, b): return float(a["soil"]) > float(b["soil"]))
	for t in trig.slice(0, 40):
		out.append({"pos": Vector3(t["x"], t["h"], t["z"]), "color": Color(1.0, 0.55, 0.1, 0.8), "label": ""})
```

Le classement se fait sur `soil`, l'aptitude du sol à chauffer (partie f du Jalon 3). Les repères sont donc ceux qui ont le plus de chances de faire décoller une thermique. Le berger dit lui-même « les thermiques partent toujours au même endroit » : c'est le sens de l'objet.

**Pourquoi un `Callable` ?** `MapScreen` est construit avant les personnages et le téléphérique. Plutôt que de lui passer une liste figée, on lui passe une fonction qui va chercher les données **à chaque affichage** : si le sac change (carte du berger obtenue), la carte suit sans être reconstruite.

**En vol.** La carte s'ouvre en lecture seule (`read_only = true`) : on la consulte, sans itinéraire ni téléportation. Les repères sont les mêmes.

### 🛠️ Pratique

1. Ouvre la carte (**M**) : tu dois voir les carrés roses (personnages) et les carrés rouges (gares).
2. Lis le classement : `grep -n "slice(0, 40)" game/scenes/game/game.gd`. C'est la seule ligne qui fixe le nombre de repères thermiques.

### ✏️ Exercice

Change le nombre de repères thermiques de 40 à 15 (`trig.slice(0, 15)`). Ouvre la carte après avoir obtenu la carte du berger (`bell_done`, ou le test `test_npcs` pour le principe) : le nombre de points orange passe à 15. Note que la fonction est appelée à chaque image : une boucle plus longue coûterait plus de temps.

---

## l. Détails au sol : herbe et cailloux autour de la caméra

### 🧠 Explication

Une prairie vide est triste. La direction artistique (ADR-018) demande de l'herbe et des cailloux **près du joueur**, et seulement là : des milliers de brins répartis sur toute la région coûteraient trop cher. `GroundDetail` (`game/src/world/ground_detail.gd`) ne place donc des touffes que dans un **rayon de 45 m** autour de la caméra.

Le placement est **déterministe**, par case. Le sol est découpé en cases de **1,6 m**. Pour chaque case, un nombre entier est tiré de ses coordonnées, à l'aide de `hash()` : le même nombre sort toujours pour la même case, et deux cases voisines ne se ressemblent pas.

```gdscript
var h := absi(hash(Vector2i(i, j)))
var x := (i + float(h % 1000) / 1000.0) * CELL
var z := (j + float((h / 1000) % 1000) / 1000.0) * CELL
...
var roll := float((h / 1000000) % 100) / 100.0
```

Le même entier sert à trois décisions : la position dans la case (`h % 1000`, `h / 1000`), et une valeur `roll` entre 0 et 1 qui choisit le type d'objet. Ainsi, déplacer la caméra et revenir au même endroit redonne exactement le même paysage.

**Règles de placement.** Une case donne :
- un **caillou** si la pente est forte (plus de 0,45) ou si l'altitude dépasse 2 300 m, avec une chance de 12 % (`roll < 0.12`) ;
- sinon, une **touffe d'herbe** si le sol est sous 2 400 m, en pente douce (moins de 0,7), avec une chance de 75 % ;
- rien dans le lac (`y < lake_level + 0.5`) ni au-dessus de 150 m au-dessus du sol : vu de haut, le détail est inutile et coûteux.

**Régénération.** Le détail n'est recalculé que si la caméra a bougé de plus de **20 m** (`update_around()`). Entre deux régénérations, rien ne se passe.

**L'herbe.** Une touffe est formée de trois brins croisés, sombres à la base et clairs à la pointe. Le shader `grass.gdshader` les fait onduler avec le vent (la valeur `wind` vient de la météo, partie f du Jalon 3). Il n'y a pas de culling : les brins sont vus des deux côtés.

**Le bug de l'herbe noire.** Au premier essai, les touffes apparaissaient **noires**. La cause : le mesh de la touffe n'avait pas de **normales**. Sans normale, la lumière ne sait pas quelle face est éclairée, et le rendu tombe sur du noir. La correction est une ligne par sommet :

```gdscript
# Normales vers le haut : l'herbe est éclairée comme le sol (sinon noire).
normals.append_array([Vector3.UP, Vector3.UP, Vector3.UP])
```

Leçon à retenir : un mesh construit à la main (`ArrayMesh`) n'a pas de normales par défaut. Il faut les fournir, sinon l'éclairage échoue sans erreur visible.

### 🛠️ Pratique

1. Vérifie la régénération : `grep -n "20.0" game/src/world/ground_detail.gd`. La ligne `< 20.0` doit apparaître dans `update_around()`.
2. Dans le jeu, marche sur un pré : les touffes sont autour de toi, et disparaissent quand tu t'éloignes de 45 m. Monte à 150 m au-dessus du sol : elles disparaissent.

### ✏️ Exercice

Réduis le rayon de 45 à 30 m (`const RADIUS := 30.0`). Justifie le changement : on économise environ 56 % des cases (le rayon est divisé par 1,5, donc la surface par 2,25 : il reste environ 44 % des cases). Vérifie dans le jeu, en marchant : l'herbe s'arrête plus près. Remets 45.

---

## m. Retours client du Jalon 3

Le client a testé le Jalon 3 et a relevé quatre problèmes. Chacun est traité dans ce jalon, et le détail est au journal des modifications (`CHANGELOG.md`, entrée « Retours client sur le Jalon 3 »). Cette partie explique le mécanisme de chaque correction.

### 🧠 Explication

**1. Le bulletin était caché derrière le menu.** Godot dessine les interfaces par **couches** : un `CanvasLayer` a une propriété `layer`, et une couche de numéro plus élevé s'affiche au-dessus. Avant la correction, le bulletin était sous le menu. Les numéros de couches du jeu sont maintenant :

| Couche | Élément | Fichier |
|---|---|---|
| 5 | HUD de randonnée | `hike_hud.gd` |
| 6 | HUD de vol | `flight_hud.gd` |
| 10 | Carte | `map_screen.gd` |
| 18 | Sac et carnet (I) | `inventory_screen.gd` |
| 19 | Boîte de dialogue | `dialog_box.gd` |
| 20 | Menu principal | `main_menu.gd` |
| 25 | Bulletin météo (T) | `weather_bulletin.gd` |

Le bulletin est à 25, donc au-dessus de tout (`layer = 25  # au-dessus du menu (20)`). De plus, la touche **T** est traitée en premier dans `_unhandled_input()`, avant le menu : elle fonctionne même menu ouvert.

**2. Le menu était une longue page.** Il est refait en **onglets** avec un `TabContainer` : Partir, Météo, Pilotage, Réglages. Chaque onglet est une page construite par `_page()`, qui crée un `MarginContainer` ajouté au conteneur d'onglets. Au lancement, le menu s'ouvre sur l'onglet Météo : c'est le briefing.

```gdscript
func _page(tab_name: String) -> VBoxContainer:
	var margin := MarginContainer.new()
	margin.name = tab_name
	...
	_tabs.add_child(margin)
```

**3. Le bulletin est intégré au menu.** Le texte du bulletin n'est plus seulement dans sa fenêtre : `WeatherBulletin.compose()` est une fonction **statique**, qui renvoie le BBCode (le texte enrichi) à partir de la météo et de la région. La fenêtre du bulletin et l'onglet Météo l'appellent toutes les deux. L'onglet se met à jour en direct quand un réglage de météo change :

```gdscript
static func compose(weather: Weather, region: RegionData) -> String:
	var p := weather.preset
	var hr := weather.hour()
	...
```

Une fonction statique n'a pas d'état : elle ne dépend que de ses arguments. On peut donc l'appeler depuis deux endroits sans créer d'objet, et la tester sans scène.

**4. Le vario était muet dans le navigateur.** Godot, dans le navigateur, joue les sons par défaut en mode **samples** (WebAudio), qui ne suit pas bien les changements continus de hauteur et de volume. Le vario, qui doit monter en fréquence et en cadence avec la montée, restait silencieux. La correction force le mode **stream** (le mélangeur classique) sur chaque lecteur :

```gdscript
for p in [_beep, _sink, _wind]:
	p.volume_db = -80.0
	# Dans le navigateur, Godot joue par défaut les sons en mode « samples »
	# (WebAudio), qui ne suit pas bien nos changements continus de hauteur et
	# de volume : on force le mélangeur classique (« stream »).
	p.playback_type = AudioServer.PLAYBACK_TYPE_STREAM
	add_child(p)
```

**Le bouton « Tester le son ».** L'onglet Pilotage le propose : `FlightAudio.test()` joue une démonstration de 5,5 secondes, qui permet de vérifier le son sans voler. La démonstration commence à −1,5 m/s, monte jusqu'à +2,5 m/s, puis chute à −4 m/s pendant 1,5 s.

> Précision sur le commentaire de `test()` : il annonce « de 0 à +4 m/s », alors que le calcul donne une valeur qui va de −1,5 à +2,5 m/s. Le son est correct ; c'est le commentaire qui est inexact (écart signalé).

**5. Le projet a été déplacé dans `Documents/Chmickair`.** Le dépôt Git est conservé. Les commandes se lancent depuis ce dossier (voir `docs/fr/00-installation.md`, section « Où est le projet ? »).

### 🛠️ Pratique

1. Vérifie les couches : `grep -rn "layer = " game/src/ui/`. Tu dois retrouver les sept valeurs du tableau.
2. Dans le jeu, ouvre le menu (**Échap**) : il s'ouvre sur l'onglet Météo, avec le bulletin à droite. Appuie sur **T** menu ouvert : le bulletin passe au-dessus du menu.
3. Onglet Pilotage, clique sur « Tester le son » : tu dois entendre une montée de bips, puis une tonalité grave.

### ✏️ Exercice

Compte les appels à `compose` : `grep -n "compose(" game/src/ui/*.gd`. Tu dois trouver **trois** lignes : la définition, l'appel de la fenêtre et l'appel du menu. Explique pourquoi la définition apparaît aussi dans la recherche.

---

## n. Tests du Jalon 4 et captures

### 🧠 Explication

Le jalon ajoute **31 vérifications** dans `game/tests/test_hikefly.gd`. Elles sont lancées par `test_runner.gd`, après celles des jalons précédents, sous le titre « Jalon 4 : Hike & Fly complet ». Chaque vérification compare une valeur à une cible. Le tableau suivant liste les six tests et ce qu'ils prouvent.

| Test | Vérifications | Ce qu'elles prouvent |
|---|---|---|
| `test_inventory` | 7 | sac de 8,5 kg au départ ; 9 gourdes avant que le sac soit plein ; mode simple sans limite ; objet de collection unique ; gourde à +40 % ; sellette à −2 kg ; sauvegarde relue à l'identique |
| `test_world_items` | 6 | au moins 25 pièces ; autant d'objets de collection que d'emplacements ; aucun objet dans le lac ; une pièce se ramasse et ne réapparaît pas ; un utilitaire réapparaît après 15 min |
| `test_npcs` | 7 | boutique refusée sans pièces ; crampons achetés (12 pièces) ; Marcel n'a rien à montrer sans la cloche, puis la reçoit ; récompense (carte, décollage, 10 pièces) ; la cordelette révèle La Corniche ; chaque personnage est bien placé |
| `test_cable_car` | 4 | fermé sans forfait ; embarquement avec forfait ; cabine au-dessus du relief sur 192 points ; trajet de la durée attendue |
| `test_snow_and_crampons` | 2 | sans crampons, la neige bloque ; avec crampons, le Pic du Cumulus est atteint |
| `test_full_hike_and_fly` | 5 | montée à pied jusqu'au décollage ; décollage ; atterrissage ; posé à moins de 300 m du terrain ; retour à pied au village |

**Le compte.** 7 + 6 + 7 + 4 + 2 + 5 = **31**. C'est le nombre de lignes `check.call` de `test_hikefly.gd` (`grep -c "check.call"`).

**Le test de bout en bout.** `test_full_hike_and_fly()` est le critère du jalon. Il ne lance pas le jeu : il assemble les mêmes objets que le jeu (`Walker`, `Paraglider`, `WingSpec`, `Atmosphere`), puis avance le temps par pas de 1/120 s :

1. le randonneur suit l'itinéraire de Saint-Aile au décollage des Alpages (`follow_route`), à vitesse 8 fois réelle ;
2. le pilote est préparé au décollage (`prepare_launch`) ;
3. à chaque tick, un **pilote automatique** pilote la voile (`_autopilot`) ;
4. le test vérifie le décollage, l'atterrissage, la distance au terrain, puis le retour à pied.

Le pilote automatique est volontairement simple : il vise la cible, tourne en rond pour perdre de l'altitude quand il est trop haut, et arrondit près du sol. Il n'a pas à être bon : il doit seulement prouver que la boucle se ferme.

```gdscript
if to.length() < 350.0 and agl > 90.0:
	br = 0.4  # on enroule pour descendre
```

**Les captures.** L'option `--shots4` lance `_run_shots4()` (`game.gd`). La scène place le joueur devant Lucie, ouvre la boîte de dialogue, fait un achat, ouvre le sac, puis monte dans le téléphérique. Elle enregistre cinq images :

- `a_npc_prompt` : l'invite « E : parler à Lucie » ;
- `b_shop` : la boutique ;
- `c_bought` : après l'achat du forfait ;
- `d_inventory` : le sac et le carnet ;
- `e_cable_ride` : la cabine en trajet.

### 🛠️ Pratique

1. Lance les tests : `tools/run_tests.sh`. La sortie se termine par `N test(s), 0 échec(s)`, avec les lignes d'en-tête des quatre jalons. Le journal indique **104** au total ; si ta sortie affiche un autre nombre, lis le total réel et note l'écart, il ne doit pas y avoir d'échec.
2. Fais les captures, depuis la racine du dépôt :

   ```bash
   mkdir -p "$PWD/captures/jalon4"
   tools/godot.sh --path game --rendering-driver opengl3 --resolution 1280x720 -- --shots4="$PWD/captures/jalon4"
   ```

   Utilise un chemin absolu, comme aux jalons précédents.

### ✏️ Exercice

Compte les vérifications : `grep -c "check.call" game/tests/test_hikefly.gd` doit afficher **31**. Ajoute ensuite, juste après la ligne de `test_full_hike_and_fly` qui vérifie le décollage (`check.call(events.has("EVENT_TAKEOFF")…`), la ligne :

```gdscript
	check.call(true, "exercice : vérification de contrôle")
```

Relance `tools/run_tests.sh` : le nombre total augmente de 1 et il n'y a toujours pas d'échec. Retire la ligne ensuite.

---

## ✅ Récapitulatif

À la fin du Jalon 4, tu sais :

- décrire la **boucle** marche → décollage → vol → atterrissage → retour à pied, et le rôle des drapeaux `flying` et `riding` dans `_on_tick` ;
- expliquer pourquoi le **catalogue** est un dictionnaire de données, avec ses quatre familles, et ajouter un objet en une ligne ;
- gérer l'**inventaire** : les deux modes, le poids du sac, `add()`, `use()`, et `apply_to_walker()` qui relie le matériel à la marche ;
- sauver la progression en **JSON dans `user://`**, relire les entiers après JSON, et savoir ce que devient `user://` dans un navigateur (IndexedDB, propre à l'origine) ;
- placer les objets de façon **déterministe** (pièces le long des sentiers, spots autour des lieux, jamais dans le lac), les ramasser, les faire réapparaître, garantir l'**unicité** de la collection et mémoriser les pièces prises ;
- rendre les objets avec des **MultiMesh** par famille, et écrire un shader qui fait tourner et flotter un objet à partir de `TIME` ;
- écrire les **personnages** comme des données (positions, options, actions, messages), gérer la **quête du berger** par son drapeau à trois états, et ouvrir une **boîte de dialogue** ;
- expliquer la **touche E contextuelle** et l'invite à l'écran ;
- faire du **matériel** un élément de jeu, dont les crampons face à la **ligne de neige** (`SNOW_LINE`) ;
- construire un **téléphérique** : gares, pylônes réguliers, puis adaptatifs par insertion au point le plus critique, avec marge réduite près des gares, trajet et accélération ;
- attribuer des **récompenses** (sommets, secrets, atterrissage précis) sans les donner deux fois ;
- relier la **carte** au reste du jeu par un `Callable`, et la **carte des thermiques** ;
- placer l'**herbe** et les **cailloux** par hachage de case, régénérer sur 20 m, et corriger l'herbe noire par des normales ;
- expliquer les **quatre retours client** du Jalon 3 : couches de `CanvasLayer`, menu en `TabContainer`, fonction statique `compose`, mode `stream` pour le vario ;
- décrire les **31 vérifications** et le **Hike & Fly automatique**, et produire les captures `--shots4`.

**Les décisions prises** sont consignées dans [decisions-techniques.md](decisions-techniques.md) (ADR-023). Les corrections sont dans [CHANGELOG.md](../CHANGELOG.md).

## ➡️ Prochain jalon

**Jalon 5 — BASE jump.** Jusqu'ici, la discipline est le Hike & Fly. Au Jalon 5, une deuxième région s'ouvre, avec une chute libre, une ouverture de parachute réaliste, des incidents propres au BASE jump et des sites d'un autre type : une grue, une falaise, un toit. Le choix de discipline devient un élément du menu. Le modèle de vent, le catalogue et le système de sauvegarde sont réutilisés tels quels.

**Critère de validation client** : voir le cahier des charges, partie D (« Sauts de test réussis »).

## Complément (retours client) : hameaux, navette, matériel automatique

**Explication.** Quatre hameaux (Les Granges, Hameau de la Brise, Venturi-le-Haut, Plan du Cumulus) sont posés près des décollages, chacun avec une fontaine et un arrêt de **navette des pilotes** (panneau jaune). La navette suit les chemins (même recherche A* que le suivi d'itinéraire) à vitesse constante et sans fatigue : `Walker.vehicle_speed > 0` fait passer la marche en « mode véhicule ». Les bâtons et crampons se mettent tout seuls quand ils servent (`using_poles`, `using_crampons`) et un message le dit.

**Pratique.** À Saint-Aile, approchez-vous du panneau jaune « Navette », appuyez sur E, choisissez « Les Granges » (2 pièces). Maintenez Maj pour aller plus vite. Le Décollage des Alpages est à ~250 m de l'arrêt.

**Exercice.** Dans `src/sim/shuttle.gd`, passez `PRICE` à 1 et relancez : le menu affiche « 1 pièce » au singulier. Pourquoi `UiKit.coins` teste-t-il `absi(n) == 1` ?

## Complément : accélérer ou sauter un trajet, objets en un seul maillage

**Explication.** Pendant un trajet (téléphérique, navette, itinéraire à pied), R multiplie la vitesse (×1, ×4, ×16) et Entrée fait arriver tout de suite. À pied, `Walker.skip_route()` additionne pour chaque tronçon restant la distance, le dénivelé, la fatigue et la durée (vitesse de Tobler) : on saute l'attente, pas l'effort. Les décors détaillés (chalets, pylônes, minibus) sont fabriqués avec `MeshKit`, qui fusionne des dizaines de formes simples en un seul maillage.

**Pratique.** À Saint-Aile, M puis F vers le Décollage des Alpages, puis Entrée : l'énergie baisse et le dénivelé (~600 m) est compté.

**Exercice.** Dans `Landmarks.chalet_mesh`, ajoutez une deuxième cheminée (une `k.box` de plus) et relancez : tous les chalets du village changent d'un coup. Pourquoi ?
