class_name Shuttle
extends RefCounted
## « Navette des pilotes » : comme dans les vrais sites de vol libre, un
## minibus relie villages, hameaux et atterrissages (et ramène les pilotes
## posés à l'atterrissage). Il roule sur les chemins (le réseau de sentiers),
## trajet accéléré pour le jeu. Prix : 2 pièces.

const PRICE := 2
const SPEED := 60.0         ## m/s affichés : minibus à ~50 km/h, temps ×4 (accéléré)
const STOP_RADIUS := 8.0

var region: RegionData
var trails: TrailNetwork
## id → {name, pos}
var stops := {}


func _init(p_region: RegionData, p_trails: TrailNetwork, hamlets: Hamlets) -> void:
	region = p_region
	trails = p_trails
	for id in ["saint_aile", "port_thermique", "atterro_saint_aile", "atterro_port"]:
		var p := region.poi(id)
		stops[id] = {"name": p["name"], "pos": _on_trail(region.poi_position(id) + Vector3(-10, 0, 10))}
	for id in hamlets.list:
		stops[id] = {"name": hamlets.list[id]["name"], "pos": _on_trail(hamlets.position(id))}


## L'arrêt est posé au bord du chemin le plus proche.
func _on_trail(p: Vector3) -> Vector3:
	var n := trails.nearest_node(p)
	var q := trails.node_position(n)
	if q.distance_to(p) < 400.0:
		var side := Vector2(p.x - q.x, p.z - q.z).normalized() * 4.0 if Vector2(p.x - q.x, p.z - q.z).length() > 1.0 else Vector2(4, 0)
		return Vector3(q.x + side.x, region.hf.height_at(q.x + side.x, q.z + side.y), q.z + side.y)
	return p


func nearest_stop(pos: Vector3) -> String:
	for id in stops:
		if (stops[id]["pos"] as Vector3).distance_to(pos) < STOP_RADIUS:
			return id
	return ""


## Trajet d'un arrêt à l'autre par les chemins.
func route(from_id: String, to_id: String) -> PackedVector3Array:
	var a: Vector3 = stops[from_id]["pos"]
	var b: Vector3 = stops[to_id]["pos"]
	var path := trails.astar.get_point_path(trails.nearest_node(a), trails.nearest_node(b))
	path.insert(0, a)
	path.append(b)
	return path
