extends RefCounted
## Tests du Jalon 1 : relief, région cuite, sentiers, marcheur.
## Appelés par test_runner.gd (check = fonction de vérification du runner).

var check: Callable


func run(p_check: Callable) -> void:
	check = p_check
	test_heightfield_exact()
	var region := RegionData.load_region("vallee_mickair")
	var trails := TrailNetwork.new(region)
	test_region_data(region)
	test_baked_matches_generator(region)
	test_trail_network(region, trails)
	test_walker_flat_speed(region, trails)
	test_walker_slope_and_block(region, trails)
	test_walker_fatigue(region, trails)
	test_walker_determinism(region, trails)
	test_walk_a_to_b(region, trails)


## Les sommets de la grille sont restitués exactement, et l'interpolation
## est continue de part et d'autre de la diagonale des triangles.
func test_heightfield_exact() -> void:
	var data := PackedFloat32Array([0, 10, 20, 5, 15, 40, 9, 3, 7])
	var hf := Heightfield.from_arrays(0, 0, 10, 3, data)
	var ok := true
	for j in 3:
		for i in 3:
			ok = ok and absf(hf.height_at(i * 10.0, j * 10.0) - data[j * 3 + i]) < 0.01
	check.call(ok, "heightfield : altitudes exactes aux sommets")
	var a := hf.height_at(4.999, 5.0)
	var b := hf.height_at(5.001, 5.0)
	check.call(absf(a - b) < 0.05, "heightfield : continu sur la diagonale (%.3f / %.3f)" % [a, b])
	var g := hf.gradient(2.0, 2.0)
	check.call(g.is_equal_approx(Vector2(1.0, 0.5)), "heightfield : pente du triangle (%s)" % g)


func test_region_data(region: RegionData) -> void:
	check.call(region.hf.n == 961 and region.hf.size_m() == 24000.0, "région : 24 × 24 km à 25 m (%d points)" % region.hf.n)
	var takeoffs := region.pois_of_type("takeoff")
	var secrets := takeoffs.filter(func(p): return p.get("secret", false))
	check.call(takeoffs.size() >= 5 and secrets.size() >= 2, "région : %d décollages dont %d secrets" % [takeoffs.size(), secrets.size()])
	var dry := true
	var slopes_ok := true
	for p in region.pois:
		dry = dry and region.hf.height_at(p["x"], p["z"]) > region.lake_level + 2.0
		if p["type"] == "takeoff":
			slopes_ok = slopes_ok and p["slope_deg"] >= 17.0 and p["slope_deg"] <= 33.0
	check.call(dry, "région : aucun lieu sous le niveau du lac")
	check.call(slopes_ok, "région : décollages entre 17° et 33° de pente")


## Les fichiers cuits correspondent bien au générateur actuel
## (sinon : relancer tools/bake_region.sh).
func test_baked_matches_generator(region: RegionData) -> void:
	var gen := RegionGenerator.new()
	var ok := true
	for p in [Vector2(0, 0), Vector2(3000, -2500), Vector2(-9000, 7000)]:
		ok = ok and absf(region.hf.height_at(p.x, p.y) - gen.height_at(p.x, p.y)) < 0.01
	check.call(ok, "région : données cuites à jour avec le générateur")


func test_trail_network(region: RegionData, trails: TrailNetwork) -> void:
	var reachable := true
	var missing := []
	for p in region.pois:
		if p.get("secret", false):
			continue
		if not trails.has_route(p["id"]):
			reachable = false
			missing.append(p["id"])
	check.call(reachable, "sentiers : tous les lieux non secrets sont reliés %s" % [missing])
	var start := region.poi_position("saint_aile")
	var path := trails.route_to_poi(start, "pic_cumulus")
	var st := TrailNetwork.path_stats(path)
	check.call(path.size() > 10 and st.y > 2000.0, "itinéraire Saint-Aile → Pic du Cumulus : %.1f km, D+ %d m" % [st.x / 1000.0, st.y])
	check.call(trails.is_on_trail(start.x, start.z), "sentiers : le village est sur un sentier")
	var t := TrailNetwork.hiking_time_hours(4000.0, 600.0, 0.0)
	check.call(is_equal_approx(t, 2.5), "temps DIN 33466 : 4 km / D+ 600 m = 2 h 30 (%.2f h)" % t)


func _flat_walker(region: RegionData, trails: TrailNetwork) -> Walker:
	var w := Walker.new(region, trails)
	w.teleport(Vector2(region.poi("saint_aile")["x"], region.poi("saint_aile")["z"]))
	return w


func test_walker_flat_speed(_region: RegionData, _trails: TrailNetwork) -> void:
	var v := Walker.tobler_speed(0.0) * 3.6
	check.call(absf(v - 5.04) < 0.01, "Tobler : 5,04 km/h sur le plat (%.2f)" % v)
	var up := Walker.tobler_speed(0.3) * 3.6
	var down := Walker.tobler_speed(-0.05) * 3.6
	check.call(up < 2.0 and is_equal_approx(down, 6.0), "Tobler : %.2f km/h en montée à 17°, 6 km/h en légère descente" % up)


func test_walker_slope_and_block(region: RegionData, trails: TrailNetwork) -> void:
	# Cherche une paroi > 45° loin des sentiers et essaie de la gravir.
	var found := false
	var x := -11000.0
	while x < 11000.0 and not found:
		var z := -11000.0
		while z < 11000.0 and not found:
			var g := region.hf.gradient(x, z)
			if g.length() > 1.3 and trails.distance_to_trail(x, z) > 50.0:
				var w := Walker.new(region, trails)
				w.teleport(Vector2(x, z))
				w.input_dir = g.normalized()  # droit dans la pente, vers le haut
				w.step(1.0 / 120.0)
				check.call(w.blocked == Walker.Block.STEEP and w.speed == 0.0, "marcheur : bloqué face à une paroi > 45° hors sentier")
				found = true
			z += 250.0
		x += 250.0
	check.call(found, "terrain : il existe des parois > 45°")


func test_walker_fatigue(region: RegionData, trails: TrailNetwork) -> void:
	var w := _flat_walker(region, trails)
	w.follow_route(trails.route_to_poi(w.position, "deco_alpages"), "deco_alpages")
	for i in 120 * 2400:  # 40 min de marche dont la montée
		w.step(1.0 / 120.0)
	var after_climb := w.energy
	check.call(after_climb < 1.0 and w.ascent_m > 50.0, "fatigue : l'énergie baisse en montée (%.0f %%, D+ %d m)" % [after_climb * 100.0, w.ascent_m])
	w.stop_route()
	w.input_dir = Vector2.ZERO
	for i in 120 * 120:  # 2 min de pause
		w.step(1.0 / 120.0)
	check.call(w.energy > after_climb, "fatigue : l'énergie remonte à l'arrêt")
	var w2 := _flat_walker(region, trails)
	w2.fatigue_enabled = false
	w2.follow_route(trails.route_to_poi(w2.position, "deco_alpages"), "deco_alpages")
	for i in 120 * 600:
		w2.step(1.0 / 120.0)
	check.call(w2.energy == 1.0, "fatigue désactivée : énergie constante")


func test_walker_determinism(region: RegionData, trails: TrailNetwork) -> void:
	var a := _flat_walker(region, trails)
	var b := _flat_walker(region, trails)
	for i in 6000:
		var d := Vector2(cos(i * 0.001), sin(i * 0.0013))
		a.input_dir = d
		b.input_dir = d
		a.step(1.0 / 120.0)
		b.step(1.0 / 120.0)
	check.call(a.state_hash() == b.state_hash(), "marcheur : mêmes entrées → même état")


## Critère de validation du Jalon 1 : marcher d'un point A à un point B.
## Saint-Aile → Décollage des Alpages en suivant le sentier, vitesse réaliste.
func test_walk_a_to_b(region: RegionData, trails: TrailNetwork) -> void:
	var w := _flat_walker(region, trails)
	var arrived := [""]
	w.arrived.connect(func(id: String) -> void: arrived[0] = id)
	var path := trails.route_to_poi(w.position, "deco_alpages")
	var st := TrailNetwork.path_stats(path)
	var din := TrailNetwork.hiking_time_hours(st.x, st.y, st.z)
	w.follow_route(path, "deco_alpages")
	var ticks := 0
	while arrived[0] == "" and ticks < 120 * 3600 * 4:
		w.step(1.0 / 120.0)
		ticks += 1
	var hours := ticks / 120.0 / 3600.0
	var end := region.poi_position("deco_alpages")
	check.call(arrived[0] == "deco_alpages" and w.position.distance_to(end) < 2.0, "A → B : Saint-Aile → Décollage des Alpages atteint")
	check.call(hours > din * 0.6 and hours < din * 1.6, "A → B : %s de marche simulée (panneau DIN : %s)" % [TrailNetwork.format_duration(hours), TrailNetwork.format_duration(din)])
