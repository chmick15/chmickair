class_name Npcs
extends RefCounted
## Les personnages de la vallée et ce qu'on peut faire avec eux.
##  - Lucie, Mickair Shop (Saint-Aile) : boutique de matériel, forfait téléphérique.
##  - Marcel, berger (alpage des Alpages) : quête de la cloche perdue.
##  - Anna, gardienne du refuge (sentier de la Brise) : échanges, renseignements.
## Chaque interaction propose des « options » (texte + action) ; l'action
## modifie l'inventaire et renvoie un message. Logique pure, testable.

const TALK_RADIUS := 4.0
const SHOP := ["boots", "poles", "crampons", "light_harness", "cable_pass"]

## id → [lieu de référence, distance, angle]
const PLACES := {
	"lucie": ["saint_aile", 18.0, 200.0],
	"marcel": ["deco_alpages", 60.0, 180.0],
	"anna": ["deco_brise", 70.0, 200.0],
}

var region: RegionData
var positions := {}


func _init(p_region: RegionData) -> void:
	region = p_region
	for id in PLACES:
		var spot: Array = PLACES[id]
		var p := region.poi(spot[0])
		var a := deg_to_rad(spot[2])
		var xz := Vector2(p["x"], p["z"]) + Vector2(sin(a), -cos(a)) * float(spot[1])
		xz = flat_spot(xz, 120.0)
		positions[id] = Vector3(xz.x, region.hf.height_at(xz.x, xz.y), xz.y)


## Cherche, près de `xz`, l'endroit le plus plat (sur ~10 m autour : la place
## du chalet), hors de l'eau. Un chalet se construit sur un replat !
func flat_spot(xz: Vector2, radius: float) -> Vector2:
	var best := xz
	var best_score := INF
	var step := 10.0
	var x := -radius
	while x <= radius:
		var z := -radius
		while z <= radius:
			var q := xz + Vector2(x, z)
			var h := region.hf.height_at(q.x, q.y)
			if h > region.lake_level + 2.0:
				var spread := 0.0
				for o in [Vector2(8, 0), Vector2(-8, 0), Vector2(0, 8), Vector2(0, -8), Vector2(0, 8.5) + Vector2(0, 5.5)]:
					spread = maxf(spread, absf(region.hf.height_at(q.x + o.x, q.y + o.y) - h))
				var score := spread + Vector2(x, z).length() * 0.01
				if score < best_score:
					best_score = score
					best = q
			z += step
		x += step
	return best


func nearest(pos: Vector3) -> String:
	for id in positions:
		if (positions[id] as Vector3).distance_to(pos) <= TALK_RADIUS:
			return id
	return ""


## Options proposées : [{key (clé de texte), arg, action}]
func options(npc: String, inv: Inventory) -> Array[Dictionary]:
	var out: Array[Dictionary] = []
	match npc:
		"lucie":
			for g in SHOP:
				if not inv.has_gear(g):
					out.append({"key": "NPC_BUY", "arg": g, "action": "buy:" + g})
			out.append({"key": "NPC_BUY_WATER", "arg": "", "action": "buy_water"})
		"marcel":
			var q: String = inv.flags.get("bell_quest", "")
			if q == "":
				out.append({"key": "NPC_MARCEL_ACCEPT", "arg": "", "action": "bell_accept"})
			elif q == "active" and inv.count("bell") > 0:
				out.append({"key": "NPC_MARCEL_SHOW", "arg": "", "action": "bell_done"})
		"anna":
			if inv.count("battery") > 0:
				out.append({"key": "NPC_ANNA_BATTERY", "arg": "", "action": "give_battery"})
			if inv.count("cord") > 0 and not inv.flags.has("corniche_hint"):
				out.append({"key": "NPC_ANNA_CORD", "arg": "", "action": "give_cord"})
			out.append({"key": "NPC_BUY_WATER", "arg": "", "action": "buy_water"})
	return out


## Phrase d'accueil (clé de texte) selon l'avancement.
func greeting(npc: String, inv: Inventory) -> String:
	match npc:
		"lucie":
			return "NPC_LUCIE_HELLO"
		"marcel":
			var q: String = inv.flags.get("bell_quest", "")
			if q == "done":
				return "NPC_MARCEL_THANKS"
			if q == "active":
				return "NPC_MARCEL_WAITING"
			return "NPC_MARCEL_HELLO"
		"anna":
			return "NPC_ANNA_HELLO"
	return ""


## Applique une action ; renvoie [ok, clé du message, argument].
func apply(action: String, inv: Inventory, discovered: Dictionary) -> Array:
	if action.begins_with("buy:"):
		var g := action.substr(4)
		var price: int = ItemCatalog.ITEMS[g]["price"]
		if inv.has_gear(g):
			return [false, "NPC_ALREADY", g]
		if not inv.spend(price):
			return [false, "NPC_NO_MONEY", str(price)]
		inv.add(g)
		return [true, "NPC_BOUGHT", g]
	match action:
		"buy_water":
			if not inv.can_carry("water"):
				return [false, "NPC_BAG_FULL", ""]
			if not inv.spend(1):
				return [false, "NPC_NO_MONEY", "1"]
			inv.add("water")
			return [true, "NPC_BOUGHT", "water"]
		"bell_accept":
			inv.flags["bell_quest"] = "active"
			return [true, "NPC_MARCEL_QUEST", ""]
		"bell_done":
			inv.flags["bell_quest"] = "done"
			inv.add("coin", 10)
			inv.add("thermal_map")
			discovered["secret_balcon"] = true
			return [true, "NPC_MARCEL_REWARD", ""]
		"give_battery":
			inv.remove("battery")
			inv.add("coin", 4)
			return [true, "NPC_ANNA_THANKS_BATTERY", ""]
		"give_cord":
			inv.remove("cord")
			inv.flags["corniche_hint"] = true
			discovered["secret_corniche"] = true
			return [true, "NPC_ANNA_THANKS_CORD", ""]
	return [false, "", ""]
