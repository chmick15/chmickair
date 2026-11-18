class_name TrailNetwork
extends RefCounted
## Réseau de sentiers balisés : graphe pour calculer un itinéraire (A*),
## et index spatial pour savoir rapidement si l'on marche sur un sentier.
##
## Chaque point de sentier devient un nœud du graphe ; deux points consécutifs
## sont reliés. Les sentiers qui partent du même lieu partagent leur extrémité
## (même coordonnées) : on fusionne les nœuds à moins de 2 m.

const MERGE_DIST := 2.0
const HASH_CELL := 50.0
## Distance (m) en dessous de laquelle on considère être « sur le sentier ».
const ON_TRAIL_DIST := 4.0

var region: RegionData
var astar := AStar3D.new()
var _positions := PackedVector3Array()
## Segments (index de nœuds a, b) rangés par case de 50 m pour les requêtes de proximité.
var _grid := {}
var _poi_node := {}


func _init(p_region: RegionData) -> void:
	region = p_region
	for t in region.trails:
		var pts: PackedVector2Array = t["points"]
		var prev := -1
		for p in pts:
			var node := _node_for(Vector3(p.x, region.hf.height_at(p.x, p.y), p.y))
			if prev >= 0 and prev != node:
				astar.connect_points(prev, node)
				_index_segment(prev, node)
			prev = node
	for p in region.pois:
		var pos := Vector3(p["x"], p["y"], p["z"])
		var nearest := nearest_node(pos)
		if nearest >= 0 and _positions[nearest].distance_to(pos) < 30.0:
			_poi_node[p["id"]] = nearest


func _node_for(pos: Vector3) -> int:
	var key := _key(pos.x, pos.z)
	for dk in [Vector2i(0, 0), Vector2i(1, 0), Vector2i(-1, 0), Vector2i(0, 1), Vector2i(0, -1)]:
		for seg in _grid.get(key + dk, []):
			for idx in [seg.x, seg.y]:
				if _positions[idx].distance_to(pos) < MERGE_DIST:
					return idx
	var id := _positions.size()
	_positions.append(pos)
	astar.add_point(id, pos)
	# Nœud isolé (un seul point) : on l'indexe comme un segment dégénéré.
	_grid.get_or_add(key, []).append(Vector2i(id, id))
	return id


func _key(x: float, z: float) -> Vector2i:
	return Vector2i(floori(x / HASH_CELL), floori(z / HASH_CELL))


func _index_segment(a: int, b: int) -> void:
	var pa := _positions[a]
	var pb := _positions[b]
	var k0 := _key(minf(pa.x, pb.x), minf(pa.z, pb.z))
	var k1 := _key(maxf(pa.x, pb.x), maxf(pa.z, pb.z))
	for kx in range(k0.x, k1.x + 1):
		for kz in range(k0.y, k1.y + 1):
			_grid.get_or_add(Vector2i(kx, kz), []).append(Vector2i(a, b))


## Distance horizontale au sentier le plus proche (INF si aucun à moins de 100 m).
func distance_to_trail(x: float, z: float) -> float:
	var p := Vector2(x, z)
	var best := INF
	var key := _key(x, z)
	for dx in range(-1, 2):
		for dz in range(-1, 2):
			for seg in _grid.get(key + Vector2i(dx, dz), []):
				var a := Vector2(_positions[seg.x].x, _positions[seg.x].z)
				var b := Vector2(_positions[seg.y].x, _positions[seg.y].z)
				best = minf(best, p.distance_to(Geometry2D.get_closest_point_to_segment(p, a, b)))
	return best


func is_on_trail(x: float, z: float) -> bool:
	return distance_to_trail(x, z) <= ON_TRAIL_DIST


func nearest_node(pos: Vector3) -> int:
	if _positions.is_empty():
		return -1
	return astar.get_closest_point(pos)


func node_position(id: int) -> Vector3:
	return _positions[id]


## Itinéraire depuis une position quelconque jusqu'à un lieu (id de POI).
## Renvoie la liste des points à suivre (le premier = rejoindre le sentier).
## Vide si le lieu n'est pas relié au réseau (ex. décollage secret).
func route_to_poi(from: Vector3, poi_id: String) -> PackedVector3Array:
	if not _poi_node.has(poi_id):
		return PackedVector3Array()
	var start := nearest_node(from)
	var path := astar.get_point_path(start, _poi_node[poi_id])
	if path.is_empty():
		return path
	var end := region.poi_position(poi_id)
	if path[path.size() - 1].distance_to(end) > 1.0:
		path.append(end)
	return path


func has_route(poi_id: String) -> bool:
	return _poi_node.has(poi_id)


## Longueur, D+ et D- d'une suite de points.
static func path_stats(path: PackedVector3Array) -> Vector3:
	var length := 0.0
	var up := 0.0
	var down := 0.0
	for k in path.size() - 1:
		var a := path[k]
		var b := path[k + 1]
		length += Vector2(a.x, a.z).distance_to(Vector2(b.x, b.z))
		var dh := b.y - a.y
		if dh > 0.0:
			up += dh
		else:
			down -= dh
	return Vector3(length, up, down)


## Temps de marche indicatif des panneaux (norme DIN 33466, utilisée par les
## clubs alpins) : 4 km/h à plat, 300 m/h en montée, 500 m/h en descente ;
## on prend le plus grand des deux temps + la moitié du plus petit.
static func hiking_time_hours(length_m: float, ascent_m: float, descent_m: float) -> float:
	var t_h := length_m / 4000.0
	var t_v := ascent_m / 300.0 + descent_m / 500.0
	return maxf(t_h, t_v) + minf(t_h, t_v) * 0.5


static func format_duration(hours: float) -> String:
	var minutes := roundi(hours * 60.0 / 5.0) * 5  # arrondi à 5 min comme les panneaux
	if minutes < 60:
		return "%d min" % maxi(minutes, 5)
	return "%d h %02d" % [minutes / 60, minutes % 60]
