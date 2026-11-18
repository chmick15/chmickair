class_name ThermalField
extends RefCounted
## Les thermiques de la région.
##
## DÉCLENCHEURS : au chargement, on repère les endroits où le sol chauffe le
## plus — pentes tournées vers le soleil, éboulis, champs ; peu en forêt, pas
## sur l'eau ni la neige. Chaque déclencheur « respire » à son rythme : une
## bulle d'air chaud se détache, monte, s'alimente (colonne), puis se coupe du
## sol et finit de monter (bulle détachée) avant de disparaître.
##
## DÉTERMINISME : l'état des thermiques est une fonction pure de
## (graine, préréglage, temps). Deux joueurs avec la même graine voient les
## mêmes thermiques au même endroit au même moment (multijoueur, Jalon 7).

const TRIGGER_GRID := 100.0     ## Maille d'analyse du terrain (m)
const MAX_TRIGGERS := 170
const CELL := 1000.0            ## Grille de recherche des thermiques actifs

var region: RegionData
var seed: int = 1
var triggers: Array[Dictionary] = []
## Thermiques actifs : {x, z, base, top, bottom, strength, radius0, rise, cloud_age, id}
var active: Array[Dictionary] = []
var _grid := {}


func _init(p_region: RegionData, p_seed: int) -> void:
	region = p_region
	seed = p_seed
	_find_triggers()


## Repère les déclencheurs : un tirage pondéré par l'aptitude du sol à chauffer.
func _find_triggers() -> void:
	var hf := region.hf
	var rng := RandomNumberGenerator.new()
	rng.seed = seed * 7919 + 13
	var candidates: Array[Dictionary] = []
	var cumulative := PackedFloat64Array()
	var n := int(hf.size_m() / TRIGGER_GRID)
	var total := 0.0
	for j in range(2, n - 2):
		for i in range(2, n - 2):
			var x := hf.origin_x + (i + rng.randf()) * TRIGGER_GRID
			var z := hf.origin_z + (j + rng.randf()) * TRIGGER_GRID
			var h := hf.height_at(x, z)
			var soil := soil_factor(x, z, h)
			if soil <= 0.05:
				continue
			var g := _smooth_gradient(x, z)
			var normal := Vector3(-g.x, 1.0, -g.y).normalized()
			# Les reliefs (pentes, crêtes) déclenchent mieux que le plat.
			var relief := clampf(g.length() / 0.5, 0.0, 1.0)
			var w := soil * (0.5 + relief)
			total += w
			cumulative.append(total)
			candidates.append({"x": x, "z": z, "h": h, "n": normal, "soil": soil})
	# Tirage pondéré déterministe (recherche dichotomique dans les cumuls).
	for k in MAX_TRIGGERS:
		var idx := mini(cumulative.bsearch(rng.randf() * total), candidates.size() - 1)
		var t: Dictionary = candidates[idx].duplicate()
		t["period"] = rng.randf_range(900.0, 1800.0)  # un cycle toutes les 15-30 min
		t["phase"] = rng.randf() * 1800.0
		t["id"] = k
		triggers.append(t)


## Aptitude du sol à produire des thermiques (0..1).
func soil_factor(x: float, z: float, h: float) -> float:
	if h < region.lake_level + 1.0 or h > 2850.0:
		return 0.0  # eau, neige
	var forest := region.forest_density(x, z)
	var slope := region.hf.gradient(x, z).length()
	var rock := smoothstep(0.35, 0.6, slope)
	return clampf(1.0 - 0.55 * forest + 0.25 * rock, 0.05, 1.2)


func _smooth_gradient(x: float, z: float) -> Vector2:
	var e := 60.0
	var hf := region.hf
	return Vector2(hf.height_at(x + e, z) - hf.height_at(x - e, z), hf.height_at(x, z + e) - hf.height_at(x, z - e)) / (2.0 * e)


## Recalcule la liste des thermiques actifs à l'instant `t` (secondes depuis
## le début de la journée simulée). Appelé ~2 fois par seconde.
func update(t: float, weather: Weather) -> void:
	active.clear()
	_grid.clear()
	var w_day := weather.thermal_strength_now()
	if w_day < 0.2:
		return
	var sun := weather.sun_direction()
	var ceiling := weather.convection_top()
	for trig in triggers:
		var heating := float(trig["soil"]) * (0.35 + 0.65 * maxf((trig["n"] as Vector3).dot(sun), 0.0))
		var period: float = trig["period"]
		var tt: float = t + float(trig["phase"])
		var cycle := floori(tt / period)
		for c: int in [cycle, cycle - 1]:
			var rng := RandomNumberGenerator.new()
			rng.seed = hash([seed, trig["id"], c])
			var t_start: float = c * period - float(trig["phase"]) + rng.randf() * period * 0.3
			var life := period * rng.randf_range(0.35, 0.7)
			var k := rng.randf_range(0.6, 1.3)
			if rng.randf() > weather.preset.thermal_density:
				continue  # ce cycle-là, le déclencheur ne part pas
			var strength := w_day * heating * k
			if strength < 0.4:
				continue
			var base: float = trig["h"]
			if base > ceiling - 150.0:
				continue
			var rise := 0.8 * strength + 0.5
			var top := minf(base + rise * maxf(t - t_start, 0.0), ceiling)
			var bottom: float = base if t < t_start + life else base + rise * (t - t_start - life)
			if t < t_start or bottom >= top - 20.0:
				continue
			var reached := (ceiling - base) / rise
			var th := {
				"id": int(trig["id"]) * 1000 + (c & 511),
				"x": trig["x"], "z": trig["z"], "base": base, "top": top, "bottom": bottom,
				"ceiling": ceiling, "strength": strength, "rise": rise,
				"radius0": rng.randf_range(35.0, 60.0),
				"cloud_age": t - t_start - reached,  # > 0 : le thermique a atteint le plafond
				"end_age": t - t_start - life,       # > 0 : coupé du sol
			}
			# Dérive de la colonne : l'écoulement réel (vent + brises) à mi-hauteur.
			var mid := (base + top) * 0.5
			th["drift"] = weather.horizontal_flow(Vector3(trig["x"], mid, trig["z"]))
			active.append(th)
			var key := Vector2i(floori(float(th["x"]) / CELL), floori(float(th["z"]) / CELL))
			_grid.get_or_add(key, []).append(th)


## Centre du thermique à l'altitude h : la colonne penche avec le vent.
static func center_at(th: Dictionary, h: float) -> Vector2:
	var climb_time := (h - float(th["base"])) / float(th["rise"])
	return Vector2(th["x"], th["z"]) + (th["drift"] as Vector2) * maxf(climb_time, 0.0)


## Vitesse verticale due aux thermiques au point (x, h, z).
func vertical_at(p: Vector3, humid: bool) -> Vector2:
	# Renvoie (vitesse verticale m/s, « bord de thermique » 0..1 pour la turbulence).
	var w := 0.0
	var edge := 0.0
	# La colonne dérive : on cherche autour du point remonté face au vent.
	var key := Vector2i(floori(p.x / CELL), floori(p.z / CELL))
	for dx in range(-2, 3):
		for dz in range(-2, 3):
			for th in _grid.get(key + Vector2i(dx, dz), []):
				if p.y < float(th["bottom"]) or p.y > float(th["top"]) + 30.0:
					continue
				var c := center_at(th, p.y)
				var d := Vector2(p.x, p.z).distance_to(c)
				var radius := float(th["radius0"]) + 0.1 * (p.y - float(th["base"]))
				if d > radius * 2.6:
					continue
				var rr := d / radius
				# Profil vertical : faible au sol, maximum vers 60 % de la hauteur,
				# s'éteint sous le plafond (inversion ou base des nuages).
				var zs := clampf((p.y - float(th["base"])) / maxf(float(th["ceiling"]) - float(th["base"]), 1.0), 0.0, 1.0)
				var prof := (0.35 + pow(zs, 0.4)) * (1.0 - 0.85 * pow(zs, 3.0))
				if humid and zs > 0.85:
					prof *= 1.2  # « aspiration » sous le cumulus
				var ends := smoothstep(float(th["bottom"]), float(th["bottom"]) + 60.0, p.y) * (1.0 - smoothstep(float(th["top"]) - 40.0, float(th["top"]) + 30.0, p.y))
				# Cœur ascendant + anneau descendant autour (l'air redescend).
				var core := 1.1 * exp(-2.0 * rr * rr)
				var ring := 0.22 * exp(-pow((rr - 1.6) / 0.5, 2.0))
				w += float(th["strength"]) * prof * ends * (core - ring)
				edge = maxf(edge, exp(-pow((rr - 1.0) / 0.35, 2.0)) * ends)
	return Vector2(w, edge)
