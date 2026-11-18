class_name ItemCatalog
extends RefCounted
## Tous les objets du jeu. Trois familles (cahier des charges B.3) :
##   UTILITY    — utilitaires, ils RÉAPPARAISSENT (gourde, barre, cordelette, batterie)
##   COLLECTION — souvenirs UNIQUES, trouvés une seule fois
##   COIN       — pièces, pour débloquer du contenu (boutique, téléphérique…)
## + GEAR : matériel acheté ou gagné, qui change vraiment le jeu.

enum Kind { UTILITY, COLLECTION, COIN, GEAR }

## id → {kind, weight (kg), color, + effet}
const ITEMS := {
	# --- Utilitaires (réapparaissent ~15 min après avoir été pris) ---
	"water": {"kind": Kind.UTILITY, "weight": 0.8, "color": Color(0.3, 0.6, 1.0), "energy": 0.4},
	"bar": {"kind": Kind.UTILITY, "weight": 0.1, "color": Color(0.85, 0.6, 0.25), "energy": 0.2},
	"cord": {"kind": Kind.UTILITY, "weight": 0.1, "color": Color(0.9, 0.85, 0.2)},
	"battery": {"kind": Kind.UTILITY, "weight": 0.2, "color": Color(0.3, 0.9, 0.4)},
	# --- Collection (uniques) ---
	"edelweiss": {"kind": Kind.COLLECTION, "weight": 0.0, "color": Color(1, 1, 1)},
	"eagle_feather": {"kind": Kind.COLLECTION, "weight": 0.0, "color": Color(0.5, 0.35, 0.2)},
	"quartz": {"kind": Kind.COLLECTION, "weight": 0.1, "color": Color(0.85, 0.9, 1.0)},
	"old_carabiner": {"kind": Kind.COLLECTION, "weight": 0.1, "color": Color(0.6, 0.6, 0.65)},
	"postcard": {"kind": Kind.COLLECTION, "weight": 0.0, "color": Color(0.95, 0.85, 0.7)},
	"heart_stone": {"kind": Kind.COLLECTION, "weight": 0.2, "color": Color(0.7, 0.65, 0.6)},
	"summit_badge": {"kind": Kind.COLLECTION, "weight": 0.0, "color": Color(1.0, 0.8, 0.2)},
	"old_vario": {"kind": Kind.COLLECTION, "weight": 0.3, "color": Color(0.2, 0.2, 0.25)},
	"ammonite": {"kind": Kind.COLLECTION, "weight": 0.3, "color": Color(0.75, 0.7, 0.55)},
	"wind_ribbon": {"kind": Kind.COLLECTION, "weight": 0.0, "color": Color(1.0, 0.4, 0.3)},
	"photo_1950": {"kind": Kind.COLLECTION, "weight": 0.0, "color": Color(0.8, 0.8, 0.75)},
	"bell": {"kind": Kind.COLLECTION, "weight": 0.6, "color": Color(0.85, 0.7, 0.3)},
	# --- Pièces ---
	"coin": {"kind": Kind.COIN, "weight": 0.0, "color": Color(1.0, 0.82, 0.15)},
	# --- Matériel (boutique, quêtes) ---
	"boots": {"kind": Kind.GEAR, "weight": 0.0, "color": Color(0.5, 0.3, 0.2), "price": 5},
	"poles": {"kind": Kind.GEAR, "weight": 0.3, "color": Color(0.3, 0.3, 0.3), "price": 8},
	"crampons": {"kind": Kind.GEAR, "weight": 0.5, "color": Color(0.7, 0.7, 0.75), "price": 12},
	"light_harness": {"kind": Kind.GEAR, "weight": 0.0, "color": Color(0.2, 0.4, 0.8), "price": 15},
	"cable_pass": {"kind": Kind.GEAR, "weight": 0.0, "color": Color(0.9, 0.2, 0.2), "price": 10},
	"thermal_map": {"kind": Kind.GEAR, "weight": 0.0, "color": Color(0.9, 0.5, 0.1)},
}

## Poids du matériel de vol de base (voile 3,9 kg + sellette 3,5 kg + casque, etc.).
const BASE_PACK_KG := 8.5


static func kind(id: String) -> Kind:
	return ITEMS[id]["kind"]


static func weight(id: String) -> float:
	return ITEMS[id]["weight"]


static func color(id: String) -> Color:
	return ITEMS[id]["color"]


static func name_key(id: String) -> String:
	return "ITEM_" + id.to_upper()


static func desc_key(id: String) -> String:
	return "ITEM_" + id.to_upper() + "_DESC"


static func ids_of(k: Kind) -> Array[String]:
	var out: Array[String] = []
	for id in ITEMS:
		if ITEMS[id]["kind"] == k:
			out.append(id)
	return out
