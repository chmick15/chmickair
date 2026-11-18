extends Node3D
## Scène principale du jeu : la Vallée du Mickair, à pied et en vol.
##
## Rôle de chef d'orchestre : charge la région, construit le décor, crée la
## simulation (Walker) et ses vues (randonneur, caméra, HUD, carte, menu),
## puis relie le tout. Aucune règle de jeu ici : elles sont dans src/sim/.

const REGION_ID := "vallee_mickair"
const TERRAIN_SHADER := preload("res://shaders/terrain_region.gdshader")
const DISCOVERY_RADIUS := 80.0
const START_POI := "saint_aile"

var region: RegionData
var trails: TrailNetwork
var walker: Walker
var terrain: TerrainChunks
var hiker: HikerView
var camera: FollowCamera
var hud: HikeHud
var map: MapScreen
var menu: MainMenu
## Décollages secrets découverts (id → true). Sauvegarde : Jalon 8.
var discovered := {}
var started := false
# --- Vol (Jalon 2) ---
var paraglider: Paraglider
var pg_view: ParagliderView
var flight_hud: FlightHud
var flight_audio: FlightAudio
var flight_controls := FlightControls.new()
var flying := false   ## true = on pilote (gonflage, course, vol, atterrissage)
var _end_timer := -1.0
# --- Météo (Jalon 3) ---
var weather: Weather
var clouds: CloudLayer
var props: WeatherProps
var bulletin: WeatherBulletin
var sun: DirectionalLight3D
var terrain_mat: ShaderMaterial
var landmarks: Landmarks
var _sun_timer := 0.0
# --- Hike & Fly (Jalon 4) ---
var inventory := Inventory.new()
var world_items: WorldItems
var npcs: Npcs
var cable: CableCar
var ground_detail: GroundDetail
var inv_screen: InventoryScreen
var dialog: DialogBox
var riding := false
var game_time := 0.0          ## temps de jeu (s), pour la réapparition des objets
var _save_timer := 0.0
var gps: GpsDevice
# --- Hameaux et navette (retours J4) ---
var hamlets: Hamlets
var shuttle: Shuttle
var shuttle_menu: ShuttleMenu
var shuttling := false
## Accélération des trajets (téléphérique, navette, itinéraire à pied) : R.
const TRAVEL_STEPS := [1.0, 4.0, 16.0]
var travel_mult := 1.0
var _was_poles := false
var _was_crampons := false
var _poles_toast_at := -INF
var _tip_at := {}           ## conseil → game_time du dernier affichage
var _climb_ref := 0.0       ## dénivelé positif au dernier conseil « bâtons »

var _loading: CanvasLayer
var _last_block_toast := 0.0
var _reached := {}


func _ready() -> void:
	_show_loading()
	# Deux images pour que l'écran de chargement s'affiche avant le gros calcul.
	await get_tree().process_frame
	await get_tree().process_frame
	var t0 := Time.get_ticks_msec()
	region = RegionData.load_region(REGION_ID)
	trails = TrailNetwork.new(region)
	weather = _make_weather()
	_build_environment()
	_build_world()
	_build_player()
	_build_ui()
	_build_hikefly()
	print("Région chargée en %d ms (%d arbres)" % [Time.get_ticks_msec() - t0, get_node("Forest").tree_count])
	_loading.queue_free()
	SimClock.ticked.connect(_on_tick)
	_open_menu()
	if "--bench" in OS.get_cmdline_user_args():
		_run_benchmark()
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--shots="):
			_run_shots(a.substr(8))
		if a.begins_with("--shots4="):
			_run_shots4(a.substr(9))


func _show_loading() -> void:
	_loading = CanvasLayer.new()
	var bg := ColorRect.new()
	bg.color = Color(0.32, 0.5, 0.7)
	bg.set_anchors_preset(Control.PRESET_FULL_RECT)
	_loading.add_child(bg)
	var l := UiKit.label(28)
	l.text = tr("LOADING")
	l.set_anchors_preset(Control.PRESET_CENTER)
	l.position = Vector2(-200, -20)
	_loading.add_child(l)
	add_child(_loading)


func _build_environment() -> void:
	# Ciel : dégradé « atmosphérique » (bleu profond au zénith, horizon pâle et
	# laiteux comme en montagne l'été) et halo du soleil. Le ciel « physique »
	# de Godot (PhysicalSkyMaterial) s'affiche noir en WebGL : on reste sur le
	# ciel procédural, réglé à la main (voir ADR-019).
	var sky_mat := ProceduralSkyMaterial.new()
	sky_mat.sky_top_color = Color(0.16, 0.36, 0.72)
	sky_mat.sky_horizon_color = Color(0.70, 0.79, 0.88)
	sky_mat.sky_curve = 0.12
	sky_mat.ground_horizon_color = Color(0.62, 0.70, 0.78)
	sky_mat.ground_bottom_color = Color(0.25, 0.3, 0.3)
	sky_mat.sun_angle_max = 25.0
	sky_mat.sun_curve = 0.08
	var sky := Sky.new()
	sky.sky_material = sky_mat
	var env := Environment.new()
	env.background_mode = Environment.BG_SKY
	env.sky = sky
	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	env.ambient_light_energy = 0.3
	env.tonemap_mode = Environment.TONE_MAPPER_ACES
	env.tonemap_exposure = 0.9
	env.fog_enabled = true
	# Perspective aérienne : les reliefs lointains bleuissent et pâlissent,
	# plus clairs du côté du soleil.
	env.fog_light_color = Color(0.62, 0.72, 0.86)
	env.fog_density = 0.000026
	env.fog_sun_scatter = 0.25
	env.fog_sky_affect = 0.0
	var we := WorldEnvironment.new()
	we.environment = env
	add_child(we)
	sun = DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-42.0, -30.0, 0.0)
	sun.light_energy = 1.15
	sun.light_color = Color(1.0, 0.97, 0.9)
	sun.shadow_enabled = true
	sun.directional_shadow_mode = DirectionalLight3D.SHADOW_PARALLEL_2_SPLITS
	sun.directional_shadow_max_distance = 600.0
	add_child(sun)


func _build_world() -> void:
	var mat := ShaderMaterial.new()
	terrain_mat = mat
	mat.shader = TERRAIN_SHADER
	mat.set_shader_parameter("lake_level", region.lake_level)
	var img := Image.create_from_data(region.hf.n, region.hf.n, false, Image.FORMAT_L8, region.forest)
	mat.set_shader_parameter("forest_mask", ImageTexture.create_from_image(img))
	mat.set_shader_parameter("region_rect", Vector3(region.hf.origin_x, region.hf.origin_z, region.hf.size_m()))
	var start := region.poi_position(START_POI)
	terrain = TerrainChunks.new()
	terrain.name = "Terrain"
	add_child(terrain)
	terrain.setup(region.hf, mat, start)
	var far := FarTerrain.new()
	far.build(region.far, region.hf, mat)
	add_child(far)
	var water := MeshInstance3D.new()
	water.name = "Lake"
	var plane := PlaneMesh.new()
	plane.size = Vector2(100000.0, 100000.0)
	water.mesh = plane
	var wmat := StandardMaterial3D.new()
	wmat.albedo_color = Color(0.07, 0.2, 0.28)
	wmat.roughness = 0.2
	water.material_override = wmat
	water.position.y = region.lake_level
	add_child(water)
	var forest := Forest.new()
	forest.build(region, TerrainChunks.CHUNK_CELLS)
	add_child(forest)
	var trails_view := TrailsView.new()
	trails_view.build(region)
	add_child(trails_view)
	landmarks = Landmarks.new()
	landmarks.build(region, trails)
	add_child(landmarks)
	clouds = CloudLayer.new()
	add_child(clouds)
	clouds.setup(weather, terrain_mat)
	props = WeatherProps.new()
	add_child(props)
	props.setup(weather, landmarks)


func _build_player() -> void:
	walker = Walker.new(region, trails)
	walker.arrived.connect(_on_arrived)
	_apply_settings()
	Settings.changed.connect(_apply_settings)
	var p := region.poi(START_POI)
	walker.teleport(Vector2(p["x"], p["z"]))
	hiker = HikerView.new()
	hiker.name = "Hiker"
	add_child(hiker)
	hiker.setup(walker)
	camera = FollowCamera.new()
	camera.target = hiker
	camera.hf = region.hf
	camera.far_hf = region.far
	camera.near = 0.15
	camera.far = 90000.0
	camera.overview_center = Vector3(1000, 0, 0)
	add_child(camera)
	camera.current = true
	paraglider = Paraglider.new(WingSpec.windastur_bio_m(), region.hf, weather)
	paraglider.lake_level = region.lake_level
	pg_view = ParagliderView.new()
	pg_view.name = "Paraglider"
	pg_view.visible = false
	add_child(pg_view)
	pg_view.setup(paraglider)
	flight_audio = FlightAudio.new()
	flight_audio.pg = paraglider
	add_child(flight_audio)


func _build_ui() -> void:
	hud = HikeHud.new(walker, region)
	add_child(hud)
	flight_hud = FlightHud.new(paraglider, camera)
	flight_hud.weather = weather
	flight_hud.visible = false
	add_child(flight_hud)
	map = MapScreen.new(region, trails, walker, discovered)
	map.follow_requested.connect(_follow_to)
	map.teleport_requested.connect(func(id: String) -> void:
		_teleport_to(id)
		map.visible = false)
	add_child(map)
	menu = MainMenu.new(region, discovered)
	menu.site_chosen.connect(func(id: String) -> void:
		if flying:
			_end_flight()
		_teleport_to(id)
		_close_menu())
	menu.resumed.connect(_close_menu)
	menu.bulletin_requested.connect(func() -> void: bulletin.open(weather))
	menu.vario_test_requested.connect(func() -> void: flight_audio.test())
	menu.weather_provider = func() -> Weather: return weather
	add_child(menu)
	bulletin = WeatherBulletin.new(weather, region)
	add_child(bulletin)
	Settings.weather_changed.connect(_on_weather_changed)
	_update_sun()


func _apply_settings() -> void:
	if inventory:
		inventory.mode = Settings.inventory_mode as Inventory.Mode
		inventory.apply_to_walker(walker)
	walker.speed_mult = Settings.walk_speed_mult()
	walker.fatigue_enabled = Settings.fatigue_enabled
	if not walker.fatigue_enabled:
		walker.energy = 1.0
	if paraglider:
		paraglider.incidents_enabled = Settings.incidents_enabled and not Settings.accessible_flight
		flight_audio.volume = Settings.vario_volume
	if weather:
		weather.turbulence_scale = 0.4 if Settings.accessible_flight else 1.0


# --- Boucle ---------------------------------------------------------------------

func _on_tick(_tick: int, dt: float) -> void:
	weather.step(dt)
	game_time += dt
	if riding:
		if cable.step(dt):
			_end_ride()
		return
	if flying:
		pg_view.before_tick()
		paraglider.step(dt)
		pg_view.after_tick()
		_handle_flight_event()
		return
	hiker.before_tick()
	walker.step(dt)


func _process(_delta: float) -> void:
	if walker == null:
		return
	terrain.update_lods(camera.global_position)
	_sun_timer += _delta
	if _sun_timer > 2.0:
		_sun_timer = 0.0
		_update_sun()
	if ground_detail:
		var gw := weather.wind_at(camera.global_position)
		ground_detail.update_around(camera.global_position, Vector2(gw.x, gw.z))
	_save_timer += _delta
	if _save_timer > 20.0:
		_save_timer = 0.0
		_save()
	if riding:
		_process_ride()
		return
	if flying:
		_process_flight(_delta)
		return
	if not started or menu.visible or shuttling:
		walker.input_dir = Vector2.ZERO
		if shuttling:
			walker.vehicle_speed = Shuttle.SPEED * travel_mult * (3.0 if Input.is_action_pressed("run") else 1.0)
			hud.set_prompt(_travel_hint())
		return
	# Entrées relatives à la caméra : « avant » = là où l'on regarde.
	var move := Input.get_vector("move_left", "move_right", "move_back", "move_forward")
	if map.visible:
		move = Vector2.ZERO
	var fwd := camera.forward_flat()
	var right := Vector2(-fwd.y, fwd.x)
	walker.input_dir = fwd * move.y + right * move.x
	walker.input_run = Input.is_action_pressed("run")
	walker.travel_mult = travel_mult
	_check_places()
	_report_block()
	_process_hikefly()


func _unhandled_input(event: InputEvent) -> void:
	if walker == null:
		return
	if gps and event.is_action_pressed("gps_toggle"):
		gps.cycle_size()
		return
	if gps and event.is_action_pressed("gps_zoom_in"):
		gps.zoom(-1)
		return
	if gps and event.is_action_pressed("gps_zoom_out"):
		gps.zoom(1)
		return
	if event.is_action_pressed("bulletin"):
		if bulletin.visible:
			bulletin.visible = false
		else:
			bulletin.open(weather)
		return
	if bulletin.visible and event.is_action_pressed("menu_toggle"):
		bulletin.visible = false
		return
	if dialog.visible:
		if event.is_action_pressed("menu_toggle"):
			dialog.close()
		return
	if shuttle_menu.visible:
		if event.is_action_pressed("menu_toggle"):
			shuttle_menu.close()
		return
	if inv_screen.visible and (event.is_action_pressed("menu_toggle") or event.is_action_pressed("inventory_toggle")):
		inv_screen.visible = false
		return
	if event.is_action_pressed("menu_toggle"):
		if map.visible:
			map.visible = false
		elif menu.visible and started:
			_close_menu()
		else:
			_open_menu()
	elif not started or menu.visible:
		return
	elif flying:
		_flight_input(event)
	elif _travelling() and event.is_action_pressed("travel_fast"):
		var i := TRAVEL_STEPS.find(travel_mult)
		travel_mult = TRAVEL_STEPS[(i + 1) % TRAVEL_STEPS.size()]
		hud.toast(tr("TOAST_TRAVEL_SPEED") % int(travel_mult), 2.0)
	elif _travelling() and event.is_action_pressed("travel_skip"):
		_skip_travel()
	elif event.is_action_pressed("inventory_toggle") and not riding:
		inv_screen.open()
	elif riding or shuttling:
		return
	elif event.is_action_pressed("prepare_launch") and not map.visible:
		_interact()
	elif event.is_action_pressed("map_toggle"):
		if map.visible:
			map.visible = false
		else:
			map.read_only = false
			map.open()
	elif event.is_action_pressed("follow_trail"):
		if walker.is_following():
			walker.stop_route()
			hud.toast(tr("TOAST_FOLLOW_STOPPED"), 2.0)
		else:
			map.open()
			hud.toast(tr("TOAST_PICK_DESTINATION"), 3.0)
	elif event.is_action_pressed("view_toggle"):
		camera.toggle_view()
	elif event.is_action_pressed("lang_cycle"):
		Settings.cycle_locale()
	elif event.is_action_pressed("hud_toggle"):
		hud.toggle_help()
	elif event.is_action_pressed("quality_cycle"):
		Quality.cycle_mode()
	elif event.is_action_pressed("sim_pause"):
		SimClock.paused = not SimClock.paused


func _open_menu() -> void:
	SimClock.paused = true
	if not started:
		camera.mode = FollowCamera.Mode.OVERVIEW
	hud.visible = false
	flight_hud.visible = false
	if gps:
		gps.visible = false
	# Au lancement, on commence par le briefing météo (onglet Météo + bulletin).
	menu.open(started, MainMenu.Tab.SITES if started else MainMenu.Tab.WEATHER)


func _close_menu() -> void:
	menu.visible = false
	SimClock.paused = false
	hud.visible = not flying
	flight_hud.visible = flying
	if gps:
		gps.visible = true
	if not started:
		started = true
		camera.mode = FollowCamera.Mode.THIRD
		hiker.visible = true
		hud.toast(tr("TOAST_WELCOME") % region.name, 6.0)


# --- Actions --------------------------------------------------------------------

func _teleport_to(poi_id: String) -> void:
	if shuttling:
		shuttling = false
		walker.vehicle_speed = 0.0
		hiker.set_in_vehicle(false)
	var p := region.poi(poi_id)
	# On se pose à 12 m du point exact, face à la pente pour un décollage.
	var face := deg_to_rad(p.get("heading_deg", 0.0))
	var back := Vector2(-sin(face), cos(face)) * (12.0 if p["type"] == "takeoff" else 0.0)
	walker.teleport(Vector2(p["x"], p["z"]) + back, face)
	hiker.snap()
	if p["type"] == "takeoff":
		camera.yaw = -face  # caméra derrière le pilote, regard vers la vallée
	terrain.update_lods(walker.position, 1 << 20)
	_reached[poi_id] = true
	if p.get("secret", false):
		discovered[poi_id] = true
	hud.set_destination("")
	hud.toast(_place_text(p), 5.0)


func _follow_to(poi_id: String) -> void:
	var path := trails.route_to_poi(walker.position, poi_id)
	if path.is_empty():
		return
	walker.follow_route(path, poi_id)
	travel_mult = 1.0
	hud.set_destination(region.poi(poi_id)["name"])
	if gps:
		gps.dest_name = region.poi(poi_id)["name"]
	_reached.erase(poi_id)
	map.visible = false
	hud.toast(tr("TOAST_FOLLOWING") % region.poi(poi_id)["name"], 4.0)


func _on_arrived(poi_id: String) -> void:
	if poi_id.begins_with("shuttle:"):
		_end_shuttle(poi_id.substr(8))
		return
	hud.set_destination("")
	_reached[poi_id] = true
	hud.toast(_place_text(region.poi(poi_id)), 6.0)


func _place_text(p: Dictionary) -> String:
	var t := "%s — %d m" % [p["name"], roundi(p["y"])]
	if p["type"] == "takeoff":
		t += "\n" + tr("TOAST_TAKEOFF_REACHED")
	elif p["type"] == "summit":
		t += "\n" + tr("TOAST_SUMMIT_REACHED")
	return t


## Découverte des décollages secrets et annonce des lieux atteints à pied.
func _check_places() -> void:
	for p in region.pois:
		var d := Vector2(p["x"] - walker.position.x, p["z"] - walker.position.z).length()
		if d > DISCOVERY_RADIUS:
			if d > DISCOVERY_RADIUS * 3.0:
				_reached.erase(p["id"])
			continue
		if p.get("secret", false) and not discovered.has(p["id"]):
			discovered[p["id"]] = true
			_reached[p["id"]] = true
			inventory.add("coin", 2)
			hud.toast(tr("TOAST_SECRET_FOUND") % p["name"] + "\n" + tr("TOAST_TAKEOFF_REACHED") + "  +" + UiKit.coins(2), 7.0)
		elif not _reached.has(p["id"]) and (p["type"] == "takeoff" or p["type"] == "summit") and d < 25.0:
			_reached[p["id"]] = true
			var extra := ""
			var key := "summit_" + str(p["id"])
			if p["type"] == "summit" and not inventory.flags.has(key):
				inventory.flags[key] = true
				inventory.add("coin", 3)
				extra = "  +" + UiKit.coins(3)
				var all_done := region.pois_of_type("summit").all(func(q): return inventory.flags.has("summit_" + str(q["id"])))
				if all_done and inventory.add("summit_badge"):
					extra += "\n" + tr("TOAST_SUMMIT_BADGE")
			hud.toast(_place_text(p) + extra, 6.0)


func _report_block() -> void:
	if walker.blocked == Walker.Block.NONE:
		return
	var now := Time.get_ticks_msec() / 1000.0
	if now - _last_block_toast < 3.0:
		return
	_last_block_toast = now
	var key: String = {Walker.Block.STEEP: "TOAST_TOO_STEEP", Walker.Block.WATER: "TOAST_WATER", Walker.Block.BORDER: "TOAST_BORDER", Walker.Block.SNOW: "TOAST_SNOW"}[walker.blocked]
	hud.toast(tr(key), 2.5)


# --- Banc d'essai (développeurs) --------------------------------------------------

## Lancement : tools/godot.sh --path game -- --bench
## Qualité forcée au maximum, marche express vers le Pic du Cumulus avec la
## caméra derrière, mesure des IPS chaque seconde pendant 30 s, puis quitte.
func _run_benchmark() -> void:
	Settings.set_walk_speed_index(2)
	while Quality.mode != Quality.Mode.HIGH:
		Quality.cycle_mode()
	# Pire cas visuel : depuis un décollage en altitude, panorama sur toute la vallée.
	_teleport_to("deco_cumulus")
	_close_menu()
	camera.distance = 12.0
	var samples: Array[float] = []
	for i in 30:
		await get_tree().create_timer(1.0).timeout
		camera.yaw += TAU / 30.0
		var fps := Engine.get_frames_per_second()
		samples.append(fps)
		print("BENCH t=%02d fps=%d tris_terrain=%d alt=%d" % [i, fps, terrain.triangle_count, roundi(walker.position.y)])
	samples.sort()
	print("BENCH résultat : médiane %d IPS, pire %d IPS (%s)" % [samples[samples.size() / 2], samples[0], get_viewport().get_visible_rect().size])
	get_tree().quit()


# --- Vol ------------------------------------------------------------------------

## E : on étale la voile et on se prépare à décoller face à la pente
## (cap du décollage si l'on est dessus, sinon direction de la caméra).
func _start_launch() -> void:
	var heading := atan2(camera.forward_flat().x, -camera.forward_flat().y)
	for p in region.pois_of_type("takeoff"):
		if Vector2(p["x"] - walker.position.x, p["z"] - walker.position.z).length() < 80.0:
			heading = deg_to_rad(p["heading_deg"])
	walker.stop_route()
	paraglider.prepare_launch(walker.position, heading)
	_apply_settings()
	flying = true
	_end_timer = -1.0
	pg_view.snap()
	pg_view.visible = true
	hiker.visible = false
	hud.visible = false
	flight_hud.visible = true
	camera.flight = true
	camera.target = pg_view.pilot_root
	camera.set_mode(FollowCamera.Mode.THIRD)
	camera.yaw = -heading  # derrière le pilote, regard vers la vallée
	camera.pitch = -0.2
	camera.distance = 16.0
	flight_audio.start()
	flight_hud.show_event(tr("EVENT_LAUNCH_READY"), 6.0)
	if gps:
		gps.flying = true


func _end_flight() -> void:
	flying = false
	var w := paraglider.pilot_world_position()
	walker.teleport(Vector2(w.x, w.z), deg_to_rad(paraglider.heading_deg))
	hiker.snap()
	hiker.visible = true
	pg_view.visible = false
	hud.visible = true
	flight_hud.visible = false
	camera.flight = false
	camera.target = hiker
	camera.set_mode(FollowCamera.Mode.THIRD)
	camera.distance = 7.0
	flight_audio.stop()
	if gps:
		gps.flying = false


func _process_flight(delta: float) -> void:
	if menu.visible or map.visible:
		return
	flight_controls.apply(paraglider, delta, Settings.accessible_flight)
	# La carte suit le pilote.
	var w := paraglider.pilot_world_position()
	walker.position = w
	walker.heading = deg_to_rad(paraglider.heading_deg)
	if _end_timer >= 0.0:
		_end_timer -= delta
		if _end_timer < 0.0:
			_end_flight()


func _flight_input(event: InputEvent) -> void:
	if event.is_action_pressed("map_toggle"):
		if map.visible:
			map.visible = false
		else:
			map.read_only = true
			map.open()
	elif event.is_action_pressed("view_toggle"):
		camera.toggle_view()
		flight_hud.show_event(tr(camera.mode_key()), 1.5)
	elif event.is_action_pressed("collapse_left"):
		paraglider.provoke_collapse(-1)
	elif event.is_action_pressed("collapse_right"):
		paraglider.provoke_collapse(1)
	elif event.is_action_pressed("lang_cycle"):
		Settings.cycle_locale()
	elif event.is_action_pressed("hud_toggle"):
		flight_hud.toggle_help()
	elif event.is_action_pressed("quality_cycle"):
		Quality.cycle_mode()
	elif event.is_action_pressed("sim_pause"):
		SimClock.paused = not SimClock.paused
	elif event.is_action_pressed("prepare_launch") and paraglider.state == Paraglider.State.ABORTED:
		_start_launch()


func _handle_flight_event() -> void:
	var ev := paraglider.event_text
	if ev == "":
		return
	match ev:
		"EVENT_LANDED", "EVENT_HARD_LANDING":
			flight_hud.show_event(tr(ev) % [paraglider.touchdown_vz, paraglider.touchdown_speed * 3.6], 5.0)
			_end_timer = 4.0
			_landing_reward()
		"EVENT_CRASH":
			flight_hud.show_event(tr(ev), 5.0)
			_end_timer = 4.0
		"EVENT_OVERSHOOT":
			flight_hud.show_event(tr(ev), 5.0)
			_end_timer = 3.0
		_:
			flight_hud.show_event(tr(ev), 3.0)


## Captures d'écran automatiques (développeurs) :
##   tools/godot.sh --path game -- --shots=/chemin/dossier
## Décolle du Cumulus, vole, et enregistre une image par vue.
func _run_shots(dir: String) -> void:
	await get_tree().create_timer(1.0).timeout
	await _shot(dir, "m0_menu_weather")
	Settings.set_weather(1, 14.5, false, 3)
	_teleport_to("saint_aile")
	_close_menu()
	bulletin.open(weather)
	await get_tree().create_timer(1.0).timeout
	await _shot(dir, "w0_bulletin")
	bulletin.visible = false
	camera.yaw = 2.6
	camera.pitch = -0.05
	camera.distance = 30.0
	await get_tree().create_timer(3.0).timeout
	await _shot(dir, "w1_village")
	_teleport_to("deco_cumulus")
	_close_menu()
	_start_launch()
	await get_tree().create_timer(0.5).timeout
	_shot(dir, "0_launch_ready")
	Input.action_press("move_forward")
	for i in 4000:
		await get_tree().process_frame
		if paraglider.state == Paraglider.State.FLYING:
			break
	Input.action_release("move_forward")
	await get_tree().create_timer(1.0).timeout
	_shot(dir, "1_takeoff")
	var fps_sum := 0.0
	for k in 6:
		await get_tree().create_timer(1.0).timeout
		fps_sum += Engine.get_frames_per_second()
	print("SHOTS IPS moyen en vol : %.0f" % (fps_sum / 6.0))
	for m in [FollowCamera.Mode.THIRD, FollowCamera.Mode.CHASE, FollowCamera.Mode.FIRST, FollowCamera.Mode.SPECTATOR]:
		camera.set_mode(m)
		await get_tree().create_timer(1.5).timeout
		_shot(dir, "2_view_%d" % m)
	camera.set_mode(FollowCamera.Mode.THIRD)
	camera.yaw += 1.2
	paraglider.cmd_brake_right = 0.4
	await get_tree().create_timer(4.0).timeout
	_shot(dir, "3_turn")
	paraglider.cmd_brake_right = 0.0
	paraglider.provoke_collapse(-1)
	await get_tree().create_timer(0.6).timeout
	_shot(dir, "4_collapse")
	paraglider.cmd_brake_right = 0.0
	camera.set_mode(FollowCamera.Mode.THIRD)
	camera.distance = 90.0
	camera.pitch = -0.35
	await get_tree().create_timer(10.0).timeout
	_shot(dir, "5_sky_overview")
	get_tree().quit()


func _shot(dir: String, name_: String) -> void:
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png(dir + "/" + name_ + ".png")


# --- Météo ------------------------------------------------------------------------

func _make_weather() -> Weather:
	var presets := WeatherPreset.all()
	var preset: WeatherPreset = presets[clampi(Settings.weather_index, 0, presets.size() - 1)]
	if Settings.weather_hour > 0.0:
		preset.start_hour = Settings.weather_hour
	var w := Weather.new(region, preset, Settings.weather_seed)
	w.dynamic = Settings.weather_dynamic
	w.turbulence_scale = 0.4 if Settings.accessible_flight else 1.0
	return w


func _on_weather_changed() -> void:
	weather = _make_weather()
	paraglider.atmosphere = weather
	clouds.set_weather(weather)
	props.set_weather(weather)
	bulletin.weather = weather
	flight_hud.weather = weather
	if gps:
		gps.weather = weather
	_update_sun()


## Le soleil suit l'heure de la journée simulée ; il rougit le soir.
func _update_sun() -> void:
	var d := weather.sun_direction()
	sun.global_transform = Transform3D(Basis.looking_at(-d, Vector3.UP if absf(d.y) < 0.99 else Vector3.FORWARD), Vector3.ZERO)
	var low := 1.0 - clampf(d.y / 0.5, 0.0, 1.0)
	sun.light_color = Color(1.0, 0.97, 0.9).lerp(Color(1.0, 0.7, 0.45), low)
	sun.light_energy = lerpf(1.15, 0.7, low)


# --- Hike & Fly : objets, personnages, téléphérique (Jalon 4) ------------------------

func _build_hikefly() -> void:
	inventory.load_saved()
	for id in inventory.flags.get("discovered", {}):
		discovered[id] = true
	world_items = WorldItems.new(region)
	npcs = Npcs.new(region)
	cable = CableCar.new(region)
	hamlets = Hamlets.new(region, npcs)
	shuttle = Shuttle.new(region, trails, hamlets)
	for id in hamlets.list:
		var h: Dictionary = hamlets.list[id]
		landmarks.build_hamlet(region, trails, id, h["name"], h["pos"], h["houses"])
		world_items.add_fountain(id, h["pos"] + Vector3(1.6, 0, 0))
	for id in shuttle.stops:
		landmarks.add_bus_stop(shuttle.stops[id]["pos"], tr("SHUTTLE_SIGN"))
	var iv := ItemsView.new()
	add_child(iv)
	iv.setup(world_items, inventory, func() -> float: return game_time)
	var nv := NpcView.new()
	nv.build(npcs)
	add_child(nv)
	var cv := CableCarView.new()
	cv.build(cable)
	add_child(cv)
	ground_detail = GroundDetail.new()
	add_child(ground_detail)
	ground_detail.setup(region)
	inv_screen = InventoryScreen.new(inventory, walker)
	add_child(inv_screen)
	dialog = DialogBox.new(npcs, inventory, discovered)
	add_child(dialog)
	shuttle_menu = ShuttleMenu.new(shuttle, inventory)
	shuttle_menu.departed.connect(_start_shuttle)
	add_child(shuttle_menu)
	inventory.changed.connect(func() -> void:
		inventory.apply_to_walker(walker)
		_save())
	map.markers = func() -> Array: return _map_markers()
	gps = GpsDevice.new(region, trails, walker, paraglider, weather, discovered)
	gps.markers = map.markers
	add_child(gps)
	flight_hud.set_compact(true)
	menu.test_coins_requested.connect(func() -> void:
		inventory.add("coin", 50)
		inventory.add("thermal_map")
		UiSounds.play("purchase")
		hud.toast(tr("TOAST_TEST_COINS"), 3.0))
	_apply_settings()


func _save() -> void:
	inventory.flags["discovered"] = discovered.duplicate()
	inventory.save()


## Ramassage, invites d'action, état du sac (appelé à chaque image en rando).
func _process_hikefly() -> void:
	for got in world_items.pickup(walker.position, game_time, inventory):
		if got.begins_with("full:"):
			hud.toast(tr("TOAST_BAG_FULL") % tr(ItemCatalog.name_key(got.substr(5))), 3.0)
		elif got == "coin":
			UiSounds.play("coin")
			hud.toast("+" + UiKit.coins(1), 1.5)
		else:
			UiSounds.play("pickup")
			var col := ItemCatalog.kind(got) == ItemCatalog.Kind.COLLECTION
			hud.toast((tr("TOAST_FOUND_COLLECTION") if col else tr("TOAST_FOUND")) % tr(ItemCatalog.name_key(got)), 4.0)
	var bag := ""
	if inventory.mode == Inventory.Mode.BACKPACK:
		bag = "·  %.1f / %d kg" % [inventory.pack_kg(), Inventory.MAX_PACK_KG]
	hud.set_status(inventory.coins, bag)
	hud.set_prompt(_prompt_text())
	_gear_feedback()


func _prompt_text() -> String:
	var who := npcs.nearest(walker.position)
	if who != "":
		return tr("PROMPT_TALK") % NpcView.NAMES[who]
	if walker.is_following():
		return _travel_hint()
	if cable.near_station(walker.position):
		return tr("PROMPT_CABLE") if inventory.has_gear("cable_pass") else tr("PROMPT_CABLE_LOCKED")
	if shuttle.nearest_stop(walker.position) != "":
		return tr("PROMPT_SHUTTLE") % UiKit.coins(Shuttle.PRICE)
	for p in region.pois_of_type("takeoff"):
		if Vector2(p["x"] - walker.position.x, p["z"] - walker.position.z).length() < 80.0:
			return tr("PROMPT_LAUNCH")
	return ""


## E : parler, prendre le téléphérique, ou étaler la voile (selon l'endroit).
func _interact() -> void:
	var who := npcs.nearest(walker.position)
	if who != "":
		walker.stop_route()
		dialog.open(who)
		return
	if cable.near_station(walker.position):
		var dir := cable.can_board(walker.position, inventory)
		if dir == "":
			hud.toast(tr("PROMPT_CABLE_LOCKED"), 3.0)
		else:
			_start_ride(dir == "up")
		return
	var stop := shuttle.nearest_stop(walker.position)
	if stop != "":
		walker.stop_route()
		shuttle_menu.open(stop)
		return
	_start_launch()


func _travelling() -> bool:
	return riding or shuttling or walker.is_following()


func _travel_hint() -> String:
	return tr("PROMPT_TRAVEL") % int(travel_mult)


## Entrée : arrivée immédiate. Le temps de trajet passe quand même (objets
## qui réapparaissent) et, à pied, la fatigue et le dénivelé sont comptés.
func _skip_travel() -> void:
	var t := 0.0
	if riding:
		t = (cable.length - cable.s) / CableCar.SPEED
		cable.s = cable.length
	else:
		t = walker.skip_route()
		hiker.snap()
		terrain.update_lods(walker.position, 1 << 20)
		if walker.blocked == Walker.Block.SNOW:
			hud.toast(tr("TOAST_SNOW"), 4.0)
			return
	game_time += t
	hud.toast(tr("TOAST_SKIPPED") % UiKit.duration(t), 4.0)


func _start_ride(up: bool) -> void:
	travel_mult = 1.0
	walker.stop_route()
	cable.board(up)
	riding = true
	hud.set_prompt("")
	hud.toast(tr("TOAST_CABLE_START"), 5.0)


func _process_ride() -> void:
	cable.speed_mult = travel_mult * (6.0 if Input.is_action_pressed("run") else 1.0)
	hud.set_prompt(_travel_hint())
	var p := cable.cabin_position()
	# Le randonneur est DANS la cabine : on cale aussi son état « précédent »,
	# sinon l'affichage interpole entre la gare au sol et la cabine (image qui saute).
	walker.position = p + Vector3(0, -1.0, 0)
	hiker.snap()


func _end_ride() -> void:
	riding = false
	var a := cable.arrival()
	walker.teleport(Vector2(a.x + 6.0, a.z + 6.0))
	hiker.snap()
	hud.toast(tr("TOAST_CABLE_ARRIVED"), 4.0)


func _start_shuttle(to_id: String) -> void:
	travel_mult = 1.0
	var path := shuttle.route(shuttle_menu.from_id, to_id)
	walker.vehicle_speed = Shuttle.SPEED
	walker.follow_route(path, "shuttle:" + to_id)
	shuttling = true
	hiker.set_in_vehicle(true)
	hud.set_prompt("")
	hud.set_destination(shuttle.stops[to_id]["name"])
	gps.dest_name = shuttle.stops[to_id]["name"]
	hud.toast(tr("TOAST_SHUTTLE_START") % shuttle.stops[to_id]["name"], 5.0)


func _end_shuttle(to_id: String) -> void:
	shuttling = false
	walker.vehicle_speed = 0.0
	walker.speed = 0.0
	hiker.set_in_vehicle(false)
	hud.set_destination("")
	gps.dest_name = ""
	hud.toast(tr("TOAST_SHUTTLE_ARRIVED") % shuttle.stops[to_id]["name"], 5.0)


## Matériel : il se met en place tout seul (et on le dit) ; s'il manque, un
## conseil apparaît au bon moment (longue montée, approche de la neige).
func _gear_feedback() -> void:
	if walker.using_crampons != _was_crampons:
		_was_crampons = walker.using_crampons
		hud.toast(tr("TOAST_CRAMPONS_ON") if _was_crampons else tr("TOAST_CRAMPONS_OFF"), 3.0)
	if walker.using_poles and not _was_poles and game_time - _poles_toast_at > 120.0:
		_poles_toast_at = game_time
		hud.toast(tr("TOAST_POLES_OUT"), 3.0)
	_was_poles = walker.using_poles
	if not walker.has_poles:
		if walker.ascent_m - _climb_ref > 200.0:
			_climb_ref = walker.ascent_m
			_tip("TIP_POLES", 600.0)
	if not walker.allow_snow and walker.position.y > Walker.SNOW_LINE - 120.0:
		_tip("TIP_CRAMPONS", 300.0)


func _tip(key: String, every_s: float) -> void:
	if game_time - float(_tip_at.get(key, -INF)) < every_s:
		return
	_tip_at[key] = game_time
	hud.toast(tr(key), 6.0)


## Atterrissage précis sur un terrain officiel (< 40 m de la manche à air) : +2 pièces.
func _landing_reward() -> void:
	var w := paraglider.pilot_world_position()
	for p in region.pois_of_type("landing"):
		if Vector2(p["x"] - w.x, p["z"] - w.z).length() < 40.0:
			inventory.add("coin", 2)
			flight_hud.show_event(tr("TOAST_PRECISION_LANDING"), 5.0)
			return


## Repères supplémentaires sur la carte : personnages, gares, et (avec la
## carte du berger) les meilleurs déclencheurs de thermiques.
func _map_markers() -> Array:
	var out := []
	for id in npcs.positions:
		out.append({"pos": npcs.positions[id], "color": Color(0.9, 0.3, 0.6), "label": NpcView.NAMES[id]})
	out.append({"pos": cable.bottom, "color": Color(0.85, 0.15, 0.12), "label": tr("MAP_CABLE")})
	out.append({"pos": cable.top, "color": Color(0.85, 0.15, 0.12), "label": tr("MAP_CABLE")})
	for id in hamlets.list:
		out.append({"pos": hamlets.position(id), "color": Color(0.95, 0.9, 0.75), "label": hamlets.list[id]["name"]})
	for id in shuttle.stops:
		out.append({"pos": shuttle.stops[id]["pos"], "color": Color(1.0, 0.8, 0.1), "label": ""})
	if inventory.has_gear("thermal_map"):
		var trig := weather.thermals.triggers.duplicate()
		trig.sort_custom(func(a, b): return float(a["soil"]) > float(b["soil"]))
		for t in trig.slice(0, 40):
			out.append({"pos": Vector3(t["x"], t["h"], t["z"]), "color": Color(1.0, 0.55, 0.1, 0.8), "label": ""})
	return out


## Captures du Jalon 4 : boutique, sac, téléphérique, herbe au sol.
func _run_shots4(dir: String) -> void:
	Settings.set_weather(1, 14.0, false, 3)
	_teleport_to("saint_aile")
	_close_menu()
	inventory.coins = 30
	inventory.add("water")
	inventory.add("edelweiss")
	var lucie: Vector3 = npcs.positions["lucie"]
	walker.teleport(Vector2(lucie.x + 2.0, lucie.z - 2.5))
	hiker.snap()
	camera.yaw = 0.6
	camera.pitch = -0.15
	camera.distance = 8.0
	await get_tree().create_timer(1.5).timeout
	await _shot(dir, "a_npc_prompt")
	dialog.open("lucie")
	await get_tree().create_timer(0.5).timeout
	await _shot(dir, "b_shop")
	dialog._do("buy:cable_pass")
	await get_tree().create_timer(0.3).timeout
	await _shot(dir, "c_bought")
	dialog.close()
	inv_screen.open()
	await get_tree().create_timer(0.5).timeout
	await _shot(dir, "d_inventory")
	inv_screen.visible = false
	walker.teleport(Vector2(cable.bottom.x + 3.0, cable.bottom.z + 3.0))
	hiker.snap()
	camera.distance = 25.0
	await get_tree().create_timer(1.0).timeout
	_interact()
	cable.s = cable.length * 0.45
	camera.distance = 60.0
	camera.pitch = -0.1
	await get_tree().create_timer(1.5).timeout
	await _shot(dir, "e_cable_ride")
	camera.distance = 9.0
	camera.pitch = -0.05
	camera.yaw = 1.2
	await get_tree().create_timer(1.0).timeout
	await _shot(dir, "e2_gondola_close")
	var py := cable.path[2]
	walker.position = Vector3(py.x + 25.0, region.hf.height_at(py.x + 25.0, py.z + 25.0), py.z + 25.0)
	hiker.snap()
	cable.riding = false
	riding = false
	camera.distance = 30.0
	camera.pitch = -0.08
	terrain.update_lods(walker.position, 1 << 20)
	for k in 4:
		camera.yaw = k * PI / 2.0
		await get_tree().create_timer(1.0).timeout
		await _shot(dir, "e4_pylon_%d" % k)
	var vil := region.poi_position("saint_aile")
	walker.position = vil + Vector3(-120, 0, 140)
	walker.position.y = region.hf.height_at(walker.position.x, walker.position.z)
	hiker.snap()
	camera.distance = 70.0
	camera.pitch = -0.25
	camera.yaw = 2.4
	cable.riding = false
	riding = false
	await get_tree().create_timer(1.5).timeout
	await _shot(dir, "e3_village")
	cable.riding = false
	riding = false
	var marcel: Vector3 = npcs.positions["marcel"]
	walker.teleport(Vector2(marcel.x - 6.0, marcel.z - 8.0))
	hiker.snap()
	camera.yaw = 2.6
	camera.pitch = -0.2
	camera.distance = 18.0
	await get_tree().create_timer(1.5).timeout
	await _shot(dir, "f_marcel_hut")
	_teleport_to("saint_aile")
	_follow_to("deco_alpages")
	camera.distance = 8.0
	await get_tree().create_timer(4.0).timeout
	await _shot(dir, "g_gps_walk")
	# Hameau des Granges, arrêt de navette, menu, trajet en minibus.
	walker.stop_route()
	var st: Vector3 = shuttle.stops["granges"]["pos"]
	walker.teleport(Vector2(st.x + 2.0, st.z + 2.0))
	hiker.snap()
	terrain.update_lods(walker.position, 1 << 20)
	camera.yaw = 0.3
	camera.pitch = -0.25
	camera.distance = 40.0
	await get_tree().create_timer(2.0).timeout
	await _shot(dir, "h_hamlet_stop")
	gps.cycle_size()
	_interact()
	await get_tree().create_timer(0.5).timeout
	await _shot(dir, "i_shuttle_menu")
	shuttle_menu._go("saint_aile")
	camera.distance = 14.0
	await get_tree().create_timer(3.0).timeout
	await _shot(dir, "j_shuttle_ride")
	get_tree().quit()
