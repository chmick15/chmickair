class_name Hamlets
extends RefCounted
## Hameaux d'altitude : de petits groupes de chalets près des décollages et
## des gares, pour que tout ne soit pas concentré à Saint-Aile. Chacun a une
## fontaine (gourde gratuite qui réapparaît) et un arrêt de la navette.

## id → [nom, lieu de référence, distance (m), angle (°), nombre de chalets]
const DEFS := {
	"granges": ["Les Granges", "deco_alpages", 240.0, 200.0, 7],
	"brise": ["Hameau de la Brise", "deco_brise", 260.0, 210.0, 6],
	"venturi": ["Venturi-le-Haut", "deco_mont_venturi", 260.0, 190.0, 6],
	"plan_cumulus": ["Plan du Cumulus", "deco_cumulus", 180.0, 220.0, 4],
}

var region: RegionData
## id → {name, pos: Vector3, houses}
var list := {}


func _init(p_region: RegionData, npcs: Npcs) -> void:
	region = p_region
	for id in DEFS:
		var d: Array = DEFS[id]
		var p := region.poi(d[1])
		var a := deg_to_rad(d[3])
		var xz := Vector2(p["x"], p["z"]) + Vector2(sin(a), -cos(a)) * float(d[2])
		xz = npcs.flat_spot(xz, 150.0)
		list[id] = {"name": d[0], "pos": Vector3(xz.x, region.hf.height_at(xz.x, xz.y), xz.y), "houses": d[4]}


func position(id: String) -> Vector3:
	return list[id]["pos"]
