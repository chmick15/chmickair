class_name CableCar
extends RefCounted
## Téléphérique Saint-Aile → Cumulus : un raccourci de ~1 360 m de dénivelé,
## à débloquer avec le forfait (boutique de Lucie).
## Le câble est tendu entre des pylônes posés sur le relief ; la cabine le
## parcourt à vitesse constante (accélérable pendant le trajet).

const SPEED := 8.0          ## m/s, vitesse réelle d'une grande télécabine
const BOARD_RADIUS := 6.0
const PYLON_SPACING := 700.0
const CLEARANCE := 25.0     ## hauteur minimale du câble au-dessus du relief

var region: RegionData
var bottom := Vector3.ZERO  ## gare aval (sol)
var top := Vector3.ZERO     ## gare amont (sol)
var path := PackedVector3Array()   ## points du câble (gares + sommets de pylônes)
var length: float = 0.0

# État du trajet
var riding := false
var going_up := true
var s: float = 0.0          ## distance parcourue sur le câble
var speed_mult: float = 1.0


func _init(p_region: RegionData) -> void:
	region = p_region
	var a := region.poi_position("saint_aile")
	var b := region.poi_position("deco_cumulus")
	var d := Vector2(b.x - a.x, b.z - a.z).normalized()
	bottom = _ground(Vector2(a.x, a.z) + d * 140.0 + Vector2(-d.y, d.x) * 60.0)
	top = _ground(Vector2(b.x, b.z) - d * 90.0)
	_build_path()


func _ground(xz: Vector2) -> Vector3:
	return Vector3(xz.x, region.hf.height_at(xz.x, xz.y), xz.y)


## Pylônes : on part du câble tendu entre les deux gares ; tant qu'une portée
## passe à moins de CLEARANCE du relief, on plante un pylône au point le plus
## critique (assez haut pour dégager le sol) et on recommence sur chaque moitié.
func _build_path() -> void:
	# Pylônes réguliers d'abord (une portée de plusieurs km serait irréaliste)…
	path = PackedVector3Array([bottom + Vector3(0, 8, 0)])
	var total := Vector2(top.x - bottom.x, top.z - bottom.z).length()
	var n := maxi(int(total / PYLON_SPACING), 1)
	for k in range(1, n):
		var t := float(k) / n
		var xz := Vector2(bottom.x, bottom.z).lerp(Vector2(top.x, top.z), t)
		var straight := lerpf(bottom.y, top.y, t) + 8.0
		path.append(Vector3(xz.x, maxf(straight, region.hf.height_at(xz.x, xz.y) + CLEARANCE + 12.0), xz.y))
	path.append(top + Vector3(0, 8, 0))
	# … puis des pylônes supplémentaires là où une portée frôle le relief.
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
	length = 0.0
	for i in range(1, path.size()):
		length += path[i].distance_to(path[i - 1])


func can_board(pos: Vector3, inv: Inventory) -> String:
	if not inv.has_gear("cable_pass"):
		return ""
	if pos.distance_to(bottom) < BOARD_RADIUS:
		return "up"
	if pos.distance_to(top) < BOARD_RADIUS:
		return "down"
	return ""


func near_station(pos: Vector3) -> bool:
	return pos.distance_to(bottom) < BOARD_RADIUS or pos.distance_to(top) < BOARD_RADIUS


func board(up: bool) -> void:
	riding = true
	going_up = up
	s = 0.0
	speed_mult = 1.0


## Avance le trajet ; renvoie true à l'arrivée.
func step(dt: float) -> bool:
	if not riding:
		return false
	s += SPEED * speed_mult * dt
	if s >= length:
		riding = false
		return true
	return false


## Position de la cabine du joueur (sur la voie montante ou descendante).
func cabin_position() -> Vector3:
	var d := s if going_up else length - s
	return line_point(d, going_up)


## Deux câbles parallèles écartés de LINE_GAP : montée à droite, descente à gauche.
const LINE_GAP := 3.0


func line_point(d: float, up: bool) -> Vector3:
	var dir := dir_at(d)
	var right := Vector3(-dir.z, 0.0, dir.x).normalized()
	return point_at(d) + right * (LINE_GAP * 0.5 * (1.0 if up else -1.0))


## Direction du câble (de la gare aval vers l'amont) à la distance d.
func dir_at(d: float) -> Vector3:
	var acc := 0.0
	for i in range(1, path.size()):
		var seg := path[i].distance_to(path[i - 1])
		if acc + seg >= d or i == path.size() - 1:
			return (path[i] - path[i - 1]).normalized()
		acc += seg
	return Vector3.FORWARD


func point_at(d: float) -> Vector3:
	var acc := 0.0
	for i in range(1, path.size()):
		var seg := path[i].distance_to(path[i - 1])
		if acc + seg >= d:
			return path[i - 1].lerp(path[i], (d - acc) / seg) - Vector3(0, 3.0, 0)
		acc += seg
	return path[path.size() - 1] - Vector3(0, 3.0, 0)


## Où l'on descend de la cabine.
func arrival() -> Vector3:
	return top if going_up else bottom
