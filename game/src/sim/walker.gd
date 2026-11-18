class_name Walker
extends RefCounted
## Le randonneur (simulation pure, pas fixe, déterministe).
##
## Vitesse : fonction de randonnée de Tobler (1993), tirée de mesures réelles :
##     v (km/h) = 6 · exp(−3,5 · |S + 0,05|)      S = pente dans le sens de la marche
## → 5,0 km/h sur le plat, maximum 6 km/h en légère descente (−3°),
##   ~1,8 km/h dans une pente de 30 % (≈ 17°) (≈ 530 m/h de dénivelé : un bon marcheur).
## Hors sentier, Tobler propose ×0,6 ; on garde ×0,75 (terrain alpin herbeux).
##
## Fatigue (optionnelle) : une réserve d'énergie 0..1 qui se vide surtout en
## montée (≈ 1 800 m de D+ avec un sac de 8 kg), plus vite en courant ou avec
## un sac lourd, et se recharge à l'arrêt (~8 min). Sous 30 %, on ralentit.

## Pente (1.0 = 45°) au-delà de laquelle on ne peut plus monter.
const MAX_CLIMB_GRADIENT := 1.0
const OFF_TRAIL_FACTOR := 0.75
const RUN_FACTOR := 1.8
const BORDER_MARGIN := 60.0
const ARRIVE_DIST := 4.0

enum Block { NONE, STEEP, WATER, BORDER, SNOW }

## Au-dessus, le sol est enneigé et glacé : impossible sans crampons (Jalon 4).
const SNOW_LINE := 2700.0

var region: RegionData
var trails: TrailNetwork

# --- Réglages (selon le mode de jeu) ---
var speed_mult: float = 1.0       ## 1 = réaliste ; 3, 8 = accéléré
var fatigue_enabled: bool = true
var pack_kg: float = 8.0          ## Sac de Hike & Fly typique : voile légère + sellette
# --- Matériel (Jalon 4) ---
var allow_snow: bool = false      ## crampons
var off_trail_factor: float = OFF_TRAIL_FACTOR  ## chaussures : meilleur hors sentier
var climb_drain_mult: float = 1.0 ## bâtons : montée moins fatigante (quand on s'en sert)
var has_poles: bool = false
## Navette : quand > 0, on suit l'itinéraire en véhicule à cette vitesse (m/s),
## sans fatigue ni obstacles de marche.
var vehicle_speed: float = 0.0
## Accélération du trajet quand on suit un itinéraire (R : ×1, ×4, ×16).
## La fatigue compte toujours : c'est le temps qui passe plus vite.
var travel_mult: float = 1.0
# --- Matériel en cours d'utilisation (pour l'affichage et les messages) ---
var using_poles: bool = false
var using_crampons: bool = false

# --- Entrées (posées par le contrôleur avant chaque tick) ---
var input_dir := Vector2.ZERO     ## Direction voulue dans le plan (x, z), longueur ≤ 1
var input_run := false

# --- État ---
var position := Vector3.ZERO
var heading: float = 0.0          ## Cap (rad) : 0 = nord (−z), π/2 = est (+x)
var speed: float = 0.0            ## Vitesse horizontale actuelle (m/s)
var energy: float = 1.0
var on_trail: bool = false
var blocked: Block = Block.NONE
## Itinéraire suivi automatiquement (vide = marche libre).
var route := PackedVector3Array()
var route_index: int = 0
var route_target_id: String = ""

# --- Statistiques ---
var distance_m: float = 0.0
var ascent_m: float = 0.0
var descent_m: float = 0.0
var moving_time_s: float = 0.0

signal arrived(poi_id: String)


func _init(p_region: RegionData, p_trails: TrailNetwork) -> void:
	region = p_region
	trails = p_trails


func teleport(pos: Vector2, face_heading: float = 0.0) -> void:
	position = Vector3(pos.x, region.hf.height_at(pos.x, pos.y), pos.y)
	heading = face_heading
	speed = 0.0
	stop_route()


func follow_route(path: PackedVector3Array, target_id: String) -> void:
	route = path
	route_index = 0
	route_target_id = target_id


func stop_route() -> void:
	route = PackedVector3Array()
	route_index = 0
	route_target_id = ""


func is_following() -> bool:
	return not route.is_empty()


func step(dt: float) -> void:
	var dir := input_dir
	# Toute entrée manuelle reprend la main sur le suivi automatique.
	if dir.length() > 0.2 and is_following():
		stop_route()
	if is_following():
		dir = _route_direction()
	var amount := minf(dir.length(), 1.0)
	blocked = Block.NONE
	on_trail = trails.is_on_trail(position.x, position.z)
	if amount < 0.05:
		speed = 0.0
		_recover(dt)
		return
	dir = dir / dir.length()

	var grad := region.hf.gradient(position.x, position.z)
	var s := grad.dot(dir)  # pente dans le sens de la marche
	if vehicle_speed > 0.0:
		_drive(dir, dt)
		return
	# Bâtons sortis dans les montées franches ; crampons chaussés près de la neige.
	using_poles = has_poles and s > 0.12
	using_crampons = allow_snow and position.y > SNOW_LINE - 40.0
	var v := tobler_speed(s) * (1.0 if on_trail else off_trail_factor)
	if input_run:
		v *= RUN_FACTOR
	v *= fatigue_factor() * speed_mult * amount
	if is_following():
		v *= travel_mult
	# Hors sentier, une pente > 45° ne se monte pas (il faudrait grimper).
	# Les sentiers balisés, eux, sont aménagés (lacets, marches) : toujours praticables.
	if not on_trail and not is_following() and grad.length() > MAX_CLIMB_GRADIENT and s > 0.3:
		blocked = Block.STEEP
		v = 0.0

	var next := Vector2(position.x, position.z) + dir * v * dt
	if not region.hf.contains(next.x, next.y, BORDER_MARGIN):
		blocked = Block.BORDER
		v = 0.0
		next = Vector2(position.x, position.z)
	elif region.hf.height_at(next.x, next.y) < region.lake_level + 0.3:
		blocked = Block.WATER
		v = 0.0
		next = Vector2(position.x, position.z)
	elif not allow_snow and region.hf.height_at(next.x, next.y) > SNOW_LINE and region.hf.height_at(next.x, next.y) > position.y:
		blocked = Block.SNOW
		v = 0.0
		next = Vector2(position.x, position.z)

	var new_y := region.hf.height_at(next.x, next.y)
	var dh := new_y - position.y
	var dist := v * dt
	position = Vector3(next.x, new_y, next.y)
	heading = atan2(dir.x, -dir.y)
	speed = v
	if dist > 0.0:
		distance_m += dist
		moving_time_s += dt
		if dh > 0.0:
			ascent_m += dh
		else:
			descent_m -= dh
		_drain(dist, dh)


## Arrivée immédiate (Entrée) : on saute au bout de l'itinéraire en comptant
## distance, dénivelé, fatigue et durée comme si on l'avait parcouru.
## S'arrête avant la neige sans crampons. Renvoie la durée simulée (s).
func skip_route() -> float:
	if route.is_empty():
		return 0.0
	var t := 0.0
	var p := position
	for i in range(route_index, route.size()):
		var q := route[i]
		q.y = region.hf.height_at(q.x, q.z)
		if vehicle_speed <= 0.0 and not allow_snow and q.y > SNOW_LINE and q.y > p.y:
			position = p
			stop_route()
			blocked = Block.SNOW
			speed = 0.0
			return t
		var d := Vector2(q.x - p.x, q.z - p.z).length()
		var dh := q.y - p.y
		if d > 0.01:
			heading = atan2(q.x - p.x, -(q.z - p.z))
		if vehicle_speed > 0.0:
			t += d / vehicle_speed
		else:
			var v := tobler_speed(dh / maxf(d, 0.01)) * speed_mult * fatigue_factor()
			t += d / maxf(v, 0.1)
			distance_m += d
			moving_time_s += d / maxf(v, 0.1)
			if dh > 0.0:
				ascent_m += dh
			else:
				descent_m -= dh
			_drain(d, dh)
		p = q
	position = p
	speed = 0.0
	var id := route_target_id
	stop_route()
	arrived.emit(id)
	return t


## Déplacement en véhicule (navette) : vitesse constante sur l'itinéraire.
func _drive(dir: Vector2, dt: float) -> void:
	var next := Vector2(position.x, position.z) + dir * vehicle_speed * dt
	position = Vector3(next.x, region.hf.height_at(next.x, next.y), next.y)
	heading = atan2(dir.x, -dir.y)
	speed = 14.0  # affiché : ~50 km/h (le trajet lui-même est accéléré)
	on_trail = true


## Vitesse de Tobler (m/s) pour une pente S (dh/dx, sans unité).
static func tobler_speed(s: float) -> float:
	return 6.0 * exp(-3.5 * absf(s + 0.05)) / 3.6


func fatigue_factor() -> float:
	if not fatigue_enabled or energy >= 0.3:
		return 1.0
	return 0.45 + 0.55 * energy / 0.3


func _drain(dist: float, dh: float) -> void:
	if not fatigue_enabled:
		return
	var pack := 1.0 + (pack_kg - 8.0) / 25.0
	var run := 2.2 if input_run else 1.0
	var cost := dist / 50000.0
	if dh > 0.0:
		cost += dh / 1800.0 * pack * (climb_drain_mult if using_poles else 1.0)
	else:
		cost += -dh / 8000.0
	energy = maxf(energy - cost * run, 0.0)


func _recover(dt: float) -> void:
	energy = minf(energy + dt / 480.0, 1.0)


func _route_direction() -> Vector2:
	var p := Vector2(position.x, position.z)
	while route_index < route.size():
		var t := Vector2(route[route_index].x, route[route_index].z)
		var arrive := ARRIVE_DIST if vehicle_speed <= 0.0 else vehicle_speed * 0.05
		# Dernier point : on s'arrête dessus (tolérance > un pas de tick, sinon on oscille).
		var final_tol := 1.0 if vehicle_speed <= 0.0 else vehicle_speed * 0.02
		if p.distance_to(t) > arrive or route_index == route.size() - 1 and p.distance_to(t) > final_tol:
			return (t - p).normalized()
		route_index += 1
	var id := route_target_id
	stop_route()
	arrived.emit(id)
	return Vector2.ZERO


## Empreinte de l'état (tests de déterminisme).
func state_hash() -> int:
	return hash([position.x, position.y, position.z, heading, energy, distance_m])
