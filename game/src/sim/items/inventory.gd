class_name Inventory
extends RefCounted
## Le sac du pilote et sa progression.
##
## Deux modes (réglage) :
##   SIMPLE — on emporte tout, le poids ne compte pas ;
##   BACKPACK — sac limité à MAX_PACK_KG (matériel de vol compris) ; le poids
##              total alourdit la marche (fatigue, Jalon 1).
## Sauvegarde : JSON dans user:// (dans le navigateur : stockage local).

enum Mode { SIMPLE, BACKPACK }

const MAX_PACK_KG := 16.0
const SAVE_PATH := "user://progress.json"

signal changed
signal message(text_key: String, arg: String)

var mode: Mode = Mode.SIMPLE
var items := {}          ## id → nombre (utilitaires, collection)
var gear := {}           ## id → true (matériel possédé)
var coins: int = 0
var flags := {}          ## progression : quêtes, sommets visités, etc.


func count(id: String) -> int:
	return items.get(id, 0)


func has_gear(id: String) -> bool:
	return gear.has(id)


func pack_kg() -> float:
	var kg := ItemCatalog.BASE_PACK_KG
	if has_gear("light_harness"):
		kg -= 2.0  # sellette légère réversible : -2 kg
	for id in items:
		kg += ItemCatalog.weight(id) * items[id]
	for id in gear:
		kg += ItemCatalog.weight(id)
	return kg


## Peut-on ajouter cet objet sans dépasser la charge maximale ?
func can_carry(id: String, n: int = 1) -> bool:
	if mode == Mode.SIMPLE:
		return true
	return pack_kg() + ItemCatalog.weight(id) * n <= MAX_PACK_KG + 0.001


## Ajoute un objet ; renvoie false si le sac est trop lourd ou si la pièce
## de collection est déjà possédée.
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


func remove(id: String, n: int = 1) -> bool:
	if count(id) < n:
		return false
	items[id] = count(id) - n
	if items[id] == 0 and ItemCatalog.kind(id) != ItemCatalog.Kind.COLLECTION:
		items.erase(id)
	changed.emit()
	return true


## Utiliser un consommable (gourde, barre) : rend de l'énergie au marcheur.
func use(id: String, walker: Walker) -> bool:
	var data: Dictionary = ItemCatalog.ITEMS[id]
	if not data.has("energy") or count(id) == 0:
		return false
	remove(id)
	walker.energy = minf(walker.energy + float(data["energy"]), 1.0)
	return true


## Le matériel et la charge changent vraiment la marche.
func apply_to_walker(walker: Walker) -> void:
	walker.allow_snow = has_gear("crampons")
	walker.off_trail_factor = 0.85 if has_gear("boots") else Walker.OFF_TRAIL_FACTOR
	walker.has_poles = has_gear("poles")
	walker.climb_drain_mult = 0.85 if has_gear("poles") else 1.0
	walker.pack_kg = pack_kg() if mode == Mode.BACKPACK else 8.0


func spend(n: int) -> bool:
	if coins < n:
		return false
	coins -= n
	changed.emit()
	return true


func collection_count() -> int:
	var n := 0
	for id in ItemCatalog.ids_of(ItemCatalog.Kind.COLLECTION):
		if items.has(id):
			n += 1
	return n


# --- Sauvegarde -------------------------------------------------------------------

func to_dict() -> Dictionary:
	return {"version": 1, "mode": mode, "items": items, "gear": gear, "coins": coins, "flags": flags}


func from_dict(d: Dictionary) -> void:
	items = d.get("items", {})
	for k in items:
		items[k] = int(items[k])
	gear = d.get("gear", {})
	coins = int(d.get("coins", 0))
	flags = d.get("flags", {})
	changed.emit()


func save(path: String = SAVE_PATH) -> void:
	var f := FileAccess.open(path, FileAccess.WRITE)
	if f:
		f.store_string(JSON.stringify(to_dict()))


func load_saved(path: String = SAVE_PATH) -> bool:
	if not FileAccess.file_exists(path):
		return false
	var d = JSON.parse_string(FileAccess.get_file_as_string(path))
	if d is Dictionary:
		from_dict(d)
		return true
	return false
