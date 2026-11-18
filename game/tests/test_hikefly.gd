extends RefCounted
## Tests du Jalon 4 : objets, inventaire, personnages, téléphérique, boucle Hike & Fly.

var check: Callable
var region: RegionData
var trails: TrailNetwork


func run(p_check: Callable) -> void:
	check = p_check
	region = RegionData.load_region("vallee_mickair")
	trails = TrailNetwork.new(region)
	test_inventory()
	test_world_items()
	test_npcs()
	test_cable_car()
	test_snow_and_crampons()
	test_hamlets_and_shuttle()
	test_poles_and_coins()
	test_travel_skip()
	test_full_hike_and_fly()


func test_inventory() -> void:
	var inv := Inventory.new()
	inv.mode = Inventory.Mode.BACKPACK
	check.call(absf(inv.pack_kg() - ItemCatalog.BASE_PACK_KG) < 0.01, "sac : %.1f kg de matériel de vol au départ" % inv.pack_kg())
	var n := 0
	while inv.add("water"):
		n += 1
	check.call(n == 9 and inv.pack_kg() <= Inventory.MAX_PACK_KG, "sac : plein après %d gourdes (%.1f kg / %d kg max)" % [n, inv.pack_kg(), Inventory.MAX_PACK_KG])
	inv.mode = Inventory.Mode.SIMPLE
	check.call(inv.add("water"), "mode simple : pas de limite de poids")
	check.call(inv.add("edelweiss") and not inv.add("edelweiss"), "collection : objet unique")
	var w := Walker.new(region, trails)
	w.energy = 0.3
	inv.use("water", w)
	check.call(absf(w.energy - 0.7) < 0.01, "gourde : +40 % d'énergie")
	inv.add("light_harness")
	inv.mode = Inventory.Mode.BACKPACK
	inv.items.clear()
	check.call(absf(inv.pack_kg() - (ItemCatalog.BASE_PACK_KG - 2.0)) < 0.01, "sellette légère : −2 kg dans le sac")
	var path := "user://test_progress.json"
	inv.coins = 7
	inv.save(path)
	var inv2 := Inventory.new()
	check.call(inv2.load_saved(path) and inv2.coins == 7 and inv2.has_gear("light_harness"), "sauvegarde : relue à l'identique")
	DirAccess.remove_absolute(ProjectSettings.globalize_path(path))


func test_world_items() -> void:
	var wi := WorldItems.new(region)
	var coins := wi.spawns.filter(func(s): return s["id"] == "coin")
	var cols := wi.spawns.filter(func(s): return ItemCatalog.kind(s["id"]) == ItemCatalog.Kind.COLLECTION)
	check.call(coins.size() >= 25, "monde : %d pièces le long des sentiers" % coins.size())
	check.call(cols.size() == WorldItems.COLLECTION_SPOTS.size(), "monde : %d objets de collection" % cols.size())
	var dry := wi.spawns.all(func(s): return (s["pos"] as Vector3).y > region.lake_level + 1.0)
	check.call(dry, "monde : aucun objet dans le lac")
	var inv := Inventory.new()
	var c: Dictionary = coins[0]
	var got := wi.pickup(c["pos"], 0.0, inv)
	check.call(got.has("coin") and inv.coins >= 1, "ramassage : pièce ramassée")
	check.call(not wi.pickup(c["pos"], 5000.0, inv).has("coin"), "pièce : ne réapparaît pas")
	var u: Dictionary = wi.spawns.filter(func(s): return s["respawn"])[0]
	wi.pickup(u["pos"], 100.0, inv)
	check.call(not wi.is_available(u, 500.0, inv) and wi.is_available(u, 100.0 + WorldItems.RESPAWN_S, inv), "utilitaire : réapparaît après 15 min")


func test_npcs() -> void:
	var npcs := Npcs.new(region)
	var inv := Inventory.new()
	var disc := {}
	var r := npcs.apply("buy:crampons", inv, disc)
	check.call(not r[0] and r[1] == "NPC_NO_MONEY", "boutique : refus sans assez de pièces")
	inv.coins = 20
	r = npcs.apply("buy:crampons", inv, disc)
	check.call(r[0] and inv.has_gear("crampons") and inv.coins == 8, "boutique : crampons achetés (12 pièces)")
	npcs.apply("bell_accept", inv, disc)
	check.call(npcs.options("marcel", inv).is_empty(), "berger : rien à montrer sans la cloche")
	inv.add("bell")
	var opts := npcs.options("marcel", inv)
	check.call(opts.size() == 1 and opts[0]["action"] == "bell_done", "berger : on peut montrer la cloche")
	npcs.apply("bell_done", inv, disc)
	check.call(inv.has_gear("thermal_map") and disc.has("secret_balcon") and inv.coins == 18, "berger : récompense (carte des thermiques, décollage révélé, 10 pièces)")
	inv.add("cord")
	npcs.apply("give_cord", inv, disc)
	check.call(disc.has("secret_corniche"), "refuge : la cordelette révèle La Corniche")
	for id in npcs.positions:
		var p: Vector3 = npcs.positions[id]
		check.call(p.y > region.lake_level + 1.0 and npcs.nearest(p) == id, "personnage %s : bien placé" % id)


func test_cable_car() -> void:
	var cc := CableCar.new(region)
	var inv := Inventory.new()
	check.call(cc.can_board(cc.bottom, inv) == "", "téléphérique : fermé sans forfait")
	inv.add("cable_pass")
	check.call(cc.can_board(cc.bottom, inv) == "up", "téléphérique : on embarque avec le forfait")
	var ok := true
	for k in range(4, 196):
		var p := cc.point_at(cc.length * k / 200.0)
		ok = ok and p.y > region.hf.height_at(p.x, p.z) + 5.0
	check.call(ok, "téléphérique : la cabine reste au-dessus du relief (%d m de câble, %d m de D+)" % [cc.length, cc.top.y - cc.bottom.y])
	cc.board(true)
	var t := 0.0
	while not cc.step(1.0 / 120.0):
		t += 1.0 / 120.0
	check.call(absf(t - cc.length / CableCar.SPEED) < 1.0 and cc.arrival() == cc.top, "téléphérique : trajet de %d min jusqu'au Cumulus" % roundi(t / 60.0))


func test_snow_and_crampons() -> void:
	var inv := Inventory.new()
	for crampons in [false, true]:
		var w := Walker.new(region, trails)
		if crampons:
			inv.add("crampons")
		inv.apply_to_walker(w)
		w.speed_mult = 8.0
		w.teleport(Vector2(region.poi("deco_cumulus")["x"], region.poi("deco_cumulus")["z"]))
		w.follow_route(trails.route_to_poi(w.position, "pic_cumulus"), "pic_cumulus")
		var arrived := [false]
		w.arrived.connect(func(_id: String) -> void: arrived[0] = true)
		var snow := false
		for i in 120 * 3600:
			w.step(1.0 / 120.0)
			snow = snow or w.blocked == Walker.Block.SNOW
			if arrived[0] or (snow and not crampons):
				break
		if crampons:
			check.call(arrived[0], "avec crampons : on atteint le Pic du Cumulus (3 091 m)")
		else:
			check.call(snow and not arrived[0], "sans crampons : bloqué par la neige au-dessus de %d m" % Walker.SNOW_LINE)


## Critère du Jalon 4 : un Hike & Fly complet, du village au village.
## Marche Saint-Aile → Décollage des Alpages, gonflage, vol, atterrissage
## au terrain de Saint-Aile, retour à pied — tout en simulation.
func test_hamlets_and_shuttle() -> void:
	var npcs := Npcs.new(region)
	var hamlets := Hamlets.new(region, npcs)
	var ok := true
	for id in hamlets.list:
		var p := hamlets.position(id)
		var tilt := 0.0
		for o in [Vector2(8, 0), Vector2(-8, 0), Vector2(0, 8), Vector2(0, -8)]:
			tilt = maxf(tilt, absf(region.hf.height_at(p.x + o.x, p.z + o.y) - p.y))
		if p.y < region.lake_level + 2.0 or tilt > 5.0:
			ok = false
	check.call(ok and hamlets.list.size() >= 4, "hameaux : %d, au sec et sur replat" % hamlets.list.size())
	var shuttle := Shuttle.new(region, trails, hamlets)
	check.call(shuttle.nearest_stop(shuttle.stops["saint_aile"]["pos"]) == "saint_aile", "navette : arrêt trouvé à Saint-Aile")
	var path := shuttle.route("saint_aile", "granges")
	var w := Walker.new(region, trails)
	var a: Vector3 = shuttle.stops["saint_aile"]["pos"]
	w.teleport(Vector2(a.x, a.z))
	w.vehicle_speed = Shuttle.SPEED * 3.0
	var arrived := [false]
	w.arrived.connect(func(id: String) -> void: arrived[0] = id == "shuttle:granges")
	w.follow_route(path, "shuttle:granges")
	var e0 := w.energy
	var t := 0.0
	while not arrived[0] and t < 600.0:
		w.step(1.0 / 120.0)
		t += 1.0 / 120.0
	var b: Vector3 = shuttle.stops["granges"]["pos"]
	check.call(arrived[0] and Vector2(w.position.x - b.x, w.position.z - b.z).length() < 5.0 and w.energy == e0,
		"navette Saint-Aile → Les Granges : %.0f s (Maj), sans fatigue" % t)


func test_poles_and_coins() -> void:
	var w := Walker.new(region, trails)
	w.has_poles = true
	w.climb_drain_mult = 0.85
	# Un point en pente franche : on monte, puis on descend.
	var p := region.poi_position("deco_alpages")
	w.teleport(Vector2(p.x, p.z))
	var g := region.hf.gradient(p.x, p.z).normalized()
	w.input_dir = g
	w.step(1.0 / 120.0)
	var up := w.using_poles
	w.input_dir = -g
	w.step(1.0 / 120.0)
	check.call(up and not w.using_poles, "bâtons : sortis en montée, rangés en descente")
	check.call(UiKit.coins(1).contains("1") and UiKit.coins(1) != UiKit.coins(2).replace("2", "1"), "pièce au singulier : « %s » / « %s »" % [UiKit.coins(1), UiKit.coins(2)])


func test_travel_skip() -> void:
	var w := Walker.new(region, trails)
	var a := region.poi_position("saint_aile")
	w.teleport(Vector2(a.x, a.z))
	var got := [""]
	w.arrived.connect(func(id: String) -> void: got[0] = id)
	w.follow_route(trails.route_to_poi(w.position, "deco_alpages"), "deco_alpages")
	var t := w.skip_route()
	var b := region.poi_position("deco_alpages")
	check.call(got[0] == "deco_alpages" and Vector2(w.position.x - b.x, w.position.z - b.z).length() < 30.0,
		"trajet sauté : arrivé au Décollage des Alpages")
	check.call(w.ascent_m > 400.0 and w.energy < 1.0 and t > 1800.0,
		"trajet sauté : D+ %d m, énergie %d %%, durée %s comptés" % [roundi(w.ascent_m), roundi(w.energy * 100.0), UiKit.duration(t)])
	# Accélération ×4 sur un itinéraire : on va 4 fois plus vite.
	var w2 := Walker.new(region, trails)
	w2.teleport(Vector2(a.x, a.z))
	w2.follow_route(trails.route_to_poi(w2.position, "deco_alpages"), "deco_alpages")
	w2.step(1.0 / 120.0)
	var v1 := w2.speed
	w2.travel_mult = 4.0
	w2.step(1.0 / 120.0)
	check.call(absf(w2.speed / v1 - 4.0) < 0.3, "itinéraire accéléré ×4 : %.1f → %.1f m/s" % [v1, w2.speed])


func test_full_hike_and_fly() -> void:
	var w := Walker.new(region, trails)
	w.speed_mult = 8.0
	w.teleport(Vector2(region.poi("saint_aile")["x"], region.poi("saint_aile")["z"]))
	w.follow_route(trails.route_to_poi(w.position, "deco_alpages"), "deco_alpages")
	var at_takeoff := [false]
	w.arrived.connect(func(_id: String) -> void: at_takeoff[0] = true)
	for i in 120 * 1200:
		w.step(1.0 / 120.0)
		if at_takeoff[0]:
			break
	check.call(at_takeoff[0], "Hike & Fly : montée à pied jusqu'au décollage (D+ %d m)" % w.ascent_m)
	var p := region.poi("deco_alpages")
	var pg := Paraglider.new(WingSpec.windastur_bio_m(), region.hf, Atmosphere.new())
	pg.lake_level = region.lake_level
	pg.prepare_launch(w.position, deg_to_rad(p["heading_deg"]))
	var target := region.poi_position("atterro_saint_aile")
	var events: Array[String] = []
	for i in 120 * 900:
		var flying := pg.state == Paraglider.State.FLYING
		pg.run_input = 0.0 if flying else 1.0
		if flying:
			_autopilot(pg, target)
		pg.step(1.0 / 120.0)
		if pg.event_text != "":
			events.append(pg.event_text)
		if pg.state in [Paraglider.State.LANDED, Paraglider.State.CRASHED]:
			break
	var landing := pg.pilot_world_position()
	var dist := Vector2(landing.x - target.x, landing.z - target.z).length()
	check.call(events.has("EVENT_TAKEOFF"), "Hike & Fly : décollage")
	check.call(pg.state == Paraglider.State.LANDED, "Hike & Fly : atterrissage (%s)" % ", ".join(events.filter(func(e): return e.contains("LAND"))))
	check.call(dist < 300.0, "Hike & Fly : posé à %d m du terrain de Saint-Aile" % dist)
	# Retour à pied au village.
	var w2 := Walker.new(region, trails)
	w2.speed_mult = 8.0
	w2.teleport(Vector2(landing.x, landing.z))
	w2.follow_route(trails.route_to_poi(w2.position, "saint_aile"), "saint_aile")
	var home := [false]
	w2.arrived.connect(func(_id: String) -> void: home[0] = true)
	for i in 120 * 600:
		w2.step(1.0 / 120.0)
		if home[0]:
			break
	check.call(home[0], "Hike & Fly : retour à pied au village — boucle bouclée")


## Pilote automatique très simple : cap vers la cible ; au-dessus d'elle trop
## haut, on spirale pour perdre de la hauteur ; en finale, on arrondit.
func _autopilot(pg: Paraglider, target: Vector3) -> void:
	var me := pg.pilot_world_position()
	var to := Vector2(target.x - me.x, target.z - me.z)
	var agl := pg.height_above_ground()
	var hdg := deg_to_rad(pg.heading_deg)
	var fwd := Vector2(sin(hdg), -cos(hdg))
	var cross := fwd.x * to.y - fwd.y * to.x  # > 0 : cible à droite
	var bl := 0.0
	var br := 0.0
	if to.length() < 350.0 and agl > 90.0:
		br = 0.4  # on enroule pour descendre
	else:
		var turn := clampf(cross / maxf(to.length(), 1.0) * 1.5, -0.35, 0.35)
		if fwd.dot(to) < 0.0:
			turn = 0.35 * signf(cross if cross != 0.0 else 1.0)
		br = maxf(turn, 0.0)
		bl = maxf(-turn, 0.0)
	if agl < 3.0:
		var flare := clampf((3.0 - agl) / 2.6, 0.0, 0.85)
		bl = flare
		br = flare
	pg.cmd_brake_left = bl
	pg.cmd_brake_right = br
