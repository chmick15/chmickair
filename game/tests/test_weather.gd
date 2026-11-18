extends RefCounted
## Tests du Jalon 3 : aérologie et météo.

var check: Callable
var region: RegionData


func run(p_check: Callable) -> void:
	check = p_check
	region = RegionData.load_region("vallee_mickair")
	test_gradient()
	test_diurnal()
	test_thermals_exist_and_deterministic()
	test_thermal_profile()
	test_ridge_lift()
	test_venturi_and_foehn()
	test_turbulence()
	test_clouds()
	test_flight_in_thermal()


func _weather(id: String, hour: float, seed_: int = 1) -> Weather:
	var preset: WeatherPreset = WeatherPreset.all().filter(func(p): return p.id == id)[0]
	preset.start_hour = hour
	var w := Weather.new(region, preset, seed_)
	w.dynamic = false
	return w


## Le vent forcit avec la hauteur au-dessus du sol (loi logarithmique).
func test_gradient() -> void:
	var w := _weather("post_frontal", 11.0)
	w.preset.turbulence = 0.0
	var p := region.poi_position("atterro_saint_aile")
	var low := Vector2(w.wind_at(p + Vector3(0, 2, 0)).x, w.wind_at(p + Vector3(0, 2, 0)).z).length()
	var mid := Vector2(w.wind_at(p + Vector3(0, 30, 0)).x, w.wind_at(p + Vector3(0, 30, 0)).z).length()
	check.call(low < mid * 0.8, "gradient : vent à 2 m (%.1f m/s) < vent à 30 m (%.1f m/s)" % [low, mid])


func test_diurnal() -> void:
	var w10 := _weather("cross_day", 10.0)
	var w14 := _weather("cross_day", 14.0)
	check.call(w10.thermal_strength_now() < w14.thermal_strength_now() * 0.5, "cycle diurne : thermiques 10 h (%.1f m/s) << 14 h (%.1f m/s)" % [w10.thermal_strength_now(), w14.thermal_strength_now()])
	check.call(w10.convection_top() < w14.convection_top(), "cycle diurne : le plafond monte (%d → %d m)" % [w10.convection_top(), w14.convection_top()])


func test_thermals_exist_and_deterministic() -> void:
	var a := _weather("cross_day", 14.0, 5)
	var b := _weather("cross_day", 14.0, 5)
	a.update(1234.0)
	b.update(1234.0)
	check.call(a.thermals.active.size() > 15, "thermiques : %d actifs à 14 h, journée de cross" % a.thermals.active.size())
	var same := a.thermals.active.size() == b.thermals.active.size()
	var pa := Vector3(1000, 1500, -2000)
	same = same and a.wind_at(pa) == b.wind_at(pa)
	check.call(same, "thermiques : même graine + même instant → même air (déterminisme)")
	var c := _weather("cross_day", 14.0, 6)
	c.update(1234.0)
	check.call(c.thermals.active.size() != a.thermals.active.size() or c.wind_at(pa) != a.wind_at(pa), "thermiques : autre graine → autre journée")
	# Les déclencheurs privilégient les pentes au soleil, pas la forêt ni l'eau.
	var bad := 0
	for t in a.thermals.triggers:
		if float(t["h"]) < region.lake_level + 1.0:
			bad += 1
	check.call(bad == 0, "thermiques : aucun déclencheur sur le lac")


## Ascendance au cœur, descendance autour ; nulle au-dessus du plafond.
func test_thermal_profile() -> void:
	var w := _weather("cross_day", 14.0)
	w.preset.turbulence = 0.0
	w.update(2000.0)
	var th := _strongest(w)
	var mid := lerpf(float(th["base"]), float(th["top"]), 0.5)
	var drift := w.free_wind(mid * 0.5 + float(th["base"]) * 0.5) * 0.9
	var c := ThermalField.center_at(th, mid)
	var core := w.thermals.vertical_at(Vector3(c.x, mid, c.y), true).x
	var r := float(th["radius0"]) + 0.1 * (mid - float(th["base"]))
	var ring := w.thermals.vertical_at(Vector3(c.x + 1.6 * r, mid, c.y), true).x
	var above := w.thermals.vertical_at(Vector3(c.x, float(th["ceiling"]) + 200.0, c.y), true).x
	check.call(core > 1.5, "thermique : %.1f m/s au cœur à mi-hauteur" % core)
	check.call(ring < 0.0, "thermique : descendance autour du cœur (%.1f m/s)" % ring)
	check.call(absf(above) < 0.01, "thermique : rien au-dessus du plafond")


func _strongest(w: Weather) -> Dictionary:
	var best := {}
	for th in w.thermals.active:
		if float(th["top"]) - float(th["bottom"]) > 600.0 and (best.is_empty() or float(th["strength"]) > float(best["strength"])):
			best = th
	return best


## Vent face à une pente : ça monte ; derrière la crête : ça descend.
func test_ridge_lift() -> void:
	var w := _weather("post_frontal", 11.0)
	w.preset.turbulence = 0.0
	w.preset.thermal_ms = 0.0
	w.update(0.0)
	var up := 0.0
	var down := 0.0
	var free := w.free_wind(1500.0).normalized()
	for k in 400:
		var x := -10000.0 + (k % 20) * 1000.0
		var z := -10000.0 + (k / 20) * 1000.0
		var g := w._local_gradient(x, z)
		if g.length() < 0.4:
			continue
		var p := Vector3(x, w.ground_height(x, z) + 30.0, z)
		var v := w.wind_at(p).y
		if free.dot(g) > 0.25:
			up = maxf(up, v)
		elif free.dot(g) < -0.25:
			down = minf(down, v)
	check.call(up > 1.0, "relief : portance dynamique au vent (+%.1f m/s)" % up)
	check.call(down < -1.0, "relief : rabattant sous le vent (%.1f m/s)" % down)


func test_venturi_and_foehn() -> void:
	var w := _weather("post_frontal", 11.0)
	var found := false
	for k in 900:
		var x := -11000.0 + (k % 30) * 750.0
		var z := -11000.0 + (k / 30) * 750.0
		var p := Vector3(x, w.ground_height(x, z) + 40.0, z)
		var horiz := w.free_wind(p.y)
		if w._venturi(p, horiz, w.ground_height(x, z)) > 1.25:
			found = true
			break
	check.call(found, "Venturi : accélération du vent dans un resserrement")
	var f := _weather("foehn", 12.0)
	check.call(f.thermal_strength_now() < 1.0 and f.lenticulars().size() > 0, "fœhn : convection étouffée, nuages lenticulaires")


func test_turbulence() -> void:
	var w := _weather("post_frontal", 12.0)
	var p := region.poi_position("deco_brise") + Vector3(0, 40, 0)
	var vals: Array[float] = []
	for k in 50:
		w.time_s = k * 0.5
		vals.append(w.wind_at(p).y)
	var mn: float = vals.min()
	var mx: float = vals.max()
	check.call(mx - mn > 0.5, "turbulence : l'air bouge dans le temps (écart %.1f m/s)" % (mx - mn))
	var calm := _weather("calm", 12.0)
	var cmn := INF
	var cmx := -INF
	for k in 50:
		calm.time_s = k * 0.5
		var v := calm.wind_at(p).y
		cmn = minf(cmn, v)
		cmx = maxf(cmx, v)
	check.call(cmx - cmn < mx - mn, "turbulence : calme plat bien plus calme que la traîne")


func test_clouds() -> void:
	var w := _weather("cross_day", 15.0)
	w.update(3000.0)
	var cl := w.clouds()
	check.call(cl.size() > 3, "nuages : %d cumulus à 15 h, journée de cross" % cl.size())
	var ok := true
	for c in cl:
		ok = ok and absf(float(c["base"]) - w.convection_top()) < 1.0
	check.call(ok, "nuages : tous à la base des cumulus (%d m)" % w.convection_top())
	var blue := _weather("blue_morning", 14.0)
	blue.update(3000.0)
	check.call(blue.clouds().is_empty(), "thermiques bleus : pas de nuage")


## Le geste du pilote qui enroule : virage efficace (frein intérieur,
## un peu de frein extérieur, sellette), et quand on fait face au cœur en
## étant décentré, on ouvre le virage pour s'en rapprocher.
func _center(pg: Paraglider, th: Dictionary, _drift: Vector2) -> void:
	var p := pg.pilot_world_position()
	var core := ThermalField.center_at(th, p.y)
	var off := Vector2(p.x, p.z) - core
	var d := off.length()
	var air := Vector2(pg.pilot.velocity.x, pg.pilot.velocity.z) - (th["drift"] as Vector2)
	var radial := air.dot(off / maxf(d, 0.1))  # > 0 : on s'éloigne du cœur
	# Le thermique « pousse dehors » (l'aile intérieure porte plus) : comme un
	# pilote, on resserre quand on s'éloigne du cœur, on ouvre quand on y plonge.
	var brake := clampf(0.36 + 0.06 * radial + 0.006 * (d - 25.0), 0.18, 0.6)
	pg.cmd_brake_right = brake
	pg.cmd_brake_left = 0.1
	pg.weight_shift = 0.5


## Critère du Jalon 3 : enrouler un thermique fait monter.
func test_flight_in_thermal() -> void:
	var w := _weather("cross_day", 14.0, 3)
	w.update(1800.0)
	var th := _strongest(w)
	var h := lerpf(float(th["base"]), float(th["top"]), 0.4)
	var drift := w.free_wind(h * 0.5 + float(th["base"]) * 0.5) * 0.9
	var c := ThermalField.center_at(th, h)
	var pg := Paraglider.new(WingSpec.windastur_bio_m(), region.hf, w)
	# Cap au nord en virant à droite : le cercle (~26 m de rayon) est centré
	# sur le thermique si l'on part 26 m à l'ouest du cœur.
	pg.start_in_flight(Vector3(c.x - 26.0, h, c.y), 0.0)
	var h0 := pg.altitude()
	for i in 60 * 120:
		_center(pg, th, drift)
		w.step(1.0 / 120.0)
		pg.step(1.0 / 120.0)
	var gain := pg.altitude() - h0
	check.call(gain > 50.0, "en thermique : enrouler 60 s fait monter de %d m (thermique %.1f m/s)" % [gain, th["strength"]])
	# Même vol hors thermique (air calme) : on descend.
	var pg2 := Paraglider.new(WingSpec.windastur_bio_m(), FlightBench.flat_world(), Atmosphere.new())
	pg2.start_in_flight(Vector3(0, 2000, 0), 0.0)
	for i in 60 * 120:
		pg2.cmd_brake_right = 0.35
		pg2.step(1.0 / 120.0)
	check.call(pg2.altitude() < 2000.0 - 60.0, "sans thermique : le même virage fait descendre de %d m" % (2000.0 - pg2.altitude()))
