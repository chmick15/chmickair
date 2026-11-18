class_name RegionData
extends RefCounted
## Toutes les données d'une région, chargées depuis res://data/regions/<id>/ :
## relief (Heightfield), relief lointain, points d'intérêt et sentiers.
## Aucune dépendance au rendu : utilisable par la simulation et les tests.

const ROOT := "res://data/regions/"

var id: String
var name: String
var lake_level: float
var hf: Heightfield
var far: Heightfield
## Densité de forêt (0..255) par point de la grille, même maille que hf.
var forest := PackedByteArray()
## Points d'intérêt : {id, name, type (village|landing|summit|takeoff), x, y, z, secret?, heading_deg?, slope_deg?}
var pois: Array[Dictionary] = []
## Sentiers : {id, name, from, to, length_m, ascent_m, descent_m, points: PackedVector2Array (x, z)}
var trails: Array[Dictionary] = []

var _poi_index := {}


static func load_region(region_id: String) -> RegionData:
	var dir := ROOT + region_id
	var meta: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(dir + "/region.json"))
	var r := RegionData.new()
	r.id = meta["id"]
	r.name = meta["name"]
	r.lake_level = meta["lake_level"]
	r.hf = Heightfield.load_file(dir + "/heights.f32", meta)
	r.far = Heightfield.load_file(dir + "/far.f32", meta["far"])
	r.forest = FileAccess.get_file_as_bytes(dir + "/forest.u8")
	for p in meta["pois"]:
		r.pois.append(p)
		r._poi_index[p["id"]] = p
	for t in meta["trails"]:
		var flat: Array = t["points"]
		var pts := PackedVector2Array()
		for k in range(0, flat.size(), 2):
			pts.append(Vector2(flat[k], flat[k + 1]))
		var trail: Dictionary = t.duplicate()
		trail["points"] = pts
		r.trails.append(trail)
	return r


## Densité de forêt interpolée (0..1).
func forest_density(x: float, z: float) -> float:
	var fx := clampf((x - hf.origin_x) / hf.spacing, 0.0, hf.n - 1.0001)
	var fz := clampf((z - hf.origin_z) / hf.spacing, 0.0, hf.n - 1.0001)
	var i := int(fx)
	var j := int(fz)
	var u := fx - i
	var v := fz - j
	var n := hf.n
	var top := lerpf(forest[j * n + i], forest[j * n + i + 1], u)
	var bot := lerpf(forest[(j + 1) * n + i], forest[(j + 1) * n + i + 1], u)
	return lerpf(top, bot, v) / 255.0


func poi(poi_id: String) -> Dictionary:
	return _poi_index.get(poi_id, {})


func poi_position(poi_id: String) -> Vector3:
	var p := poi(poi_id)
	return Vector3(p["x"], hf.height_at(p["x"], p["z"]), p["z"])


func pois_of_type(type: String) -> Array[Dictionary]:
	var out: Array[Dictionary] = []
	for p in pois:
		if p["type"] == type:
			out.append(p)
	return out
