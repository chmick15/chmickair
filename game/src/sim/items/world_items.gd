class_name WorldItems
extends RefCounted
## Les objets posés dans la région, et leur ramassage.
##  - Pièces : le long des sentiers (une tous les ~600 m) — prises une fois.
##  - Utilitaires : près des villages, décollages, refuges — réapparaissent
##    15 minutes après avoir été pris.
##  - Collection : à des endroits remarquables, souvent hors sentier.
## Placement déterministe (même graine → mêmes endroits).

const PICKUP_RADIUS := 2.5
const RESPAWN_S := 900.0
const COIN_SPACING := 600.0

## Pièces de collection : id → [lieu de référence, distance (m), angle (degrés)]
const COLLECTION_SPOTS := {
	"edelweiss": ["dent_brise", 60.0, 140.0],
	"eagle_feather": ["pic_cumulus", 25.0, 30.0],
	"quartz": ["deco_brise", 220.0, 80.0],
	"old_carabiner": ["secret_corniche", 15.0, 200.0],
	"postcard": ["port_thermique", 40.0, 300.0],
	"heart_stone": ["atterro_port", 160.0, 250.0],
	"old_vario": ["deco_mont_venturi", 140.0, 20.0],
	"ammonite": ["mont_venturi", 120.0, 230.0],
	"wind_ribbon": ["deco_alpages", 45.0, 100.0],
	"photo_1950": ["saint_aile", 260.0, 160.0],
	"bell": ["secret_balcon", 70.0, 320.0],
}
## Utilitaires : [id, lieu, distance, angle]
const UTILITY_SPOTS := [
	["water", "saint_aile", 30.0, 45.0], ["bar", "saint_aile", 35.0, 120.0],
	["water", "port_thermique", 30.0, 60.0], ["battery", "port_thermique", 50.0, 200.0],
	["bar", "deco_alpages", 20.0, 260.0], ["cord", "deco_alpages", 30.0, 10.0],
	["water", "deco_brise", 25.0, 300.0], ["cord", "deco_brise", 35.0, 160.0],
	["bar", "deco_cumulus", 22.0, 90.0], ["battery", "deco_mont_venturi", 30.0, 200.0],
	["water", "atterro_saint_aile", 25.0, 0.0], ["cord", "atterro_port", 30.0, 90.0],
]

var region: RegionData
## Chaque objet : {key, id, pos: Vector3, respawn: bool, taken_at: float}
var spawns: Array[Dictionary] = []


func _init(p_region: RegionData, seed_: int = 7) -> void:
	region = p_region
	var rng := RandomNumberGenerator.new()
	rng.seed = seed_
	# Pièces le long des sentiers.
	for t in region.trails:
		var pts: PackedVector2Array = t["points"]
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
	for id in COLLECTION_SPOTS:
		var spot: Array = COLLECTION_SPOTS[id]
		_add("col:" + id, id, _around(spot[0], spot[1], spot[2]), false)
	var u := 0
	for spot in UTILITY_SPOTS:
		_add("util:%d" % u, spot[0], _around(spot[1], spot[2], spot[3]), true)
		u += 1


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


func _add(key: String, id: String, xz: Vector2, respawn: bool) -> void:
	var y := region.hf.height_at(xz.x, xz.y)
	spawns.append({"key": key, "id": id, "pos": Vector3(xz.x, y + 0.6, xz.y), "respawn": respawn, "taken_at": -INF})


## Cet objet est-il présent dans le monde à l'instant t ?
func is_available(s: Dictionary, t: float, inv: Inventory) -> bool:
	if s["respawn"]:
		return t - float(s["taken_at"]) >= RESPAWN_S
	if ItemCatalog.kind(s["id"]) == ItemCatalog.Kind.COLLECTION:
		return inv.count(s["id"]) == 0
	return not inv.flags.get("taken", {}).has(s["key"])


## Fontaine d'un hameau : une gourde qui réapparaît.
func add_fountain(key: String, pos: Vector3) -> void:
	_add("fountain:" + key, "water", Vector2(pos.x, pos.z), true)


## Ramasse ce qui est à portée. Renvoie la liste des objets pris
## (et « full:<id> » pour un objet laissé faute de place dans le sac).
func pickup(pos: Vector3, t: float, inv: Inventory) -> Array[String]:
	var got: Array[String] = []
	for s in spawns:
		var p: Vector3 = s["pos"]
		if absf(p.x - pos.x) > PICKUP_RADIUS or absf(p.z - pos.z) > PICKUP_RADIUS:
			continue
		if Vector2(p.x - pos.x, p.z - pos.z).length() > PICKUP_RADIUS or not is_available(s, t, inv):
			continue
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
	return got
