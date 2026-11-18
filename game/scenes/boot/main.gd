extends Node3D
## Scène d'entrée du Jalon 0 : une vallée alpine fictive, un ciel, une forêt,
## un lac, et un pilote fantôme qui enroule un thermique. Tout est généré par
## code (aucun asset externe) pour valider la chaîne Godot → Web.

const OrbitCamera := preload("res://src/world/orbit_camera.gd")
const GhostPilotView := preload("res://src/world/ghost_pilot_view.gd")
const DebugHud := preload("res://src/ui/debug_hud.gd")
const TERRAIN_SHADER := preload("res://shaders/terrain.gdshader")

const WATER_LEVEL := 300.0

var terrain := TerrainGenerator.new()
var camera: Camera3D
var hud: CanvasLayer
var pilot_view: Node3D


func _ready() -> void:
	_build_environment()
	_build_terrain()
	_build_water()
	_build_forest()
	_build_pilot()
	_build_camera()
	hud = DebugHud.new()
	hud.pilot = pilot_view.pilot
	add_child(hud)


func _unhandled_input(event: InputEvent) -> void:
	if event.is_action_pressed("cam_toggle"):
		camera.set_follow(null if camera.follow else pilot_view)
	elif event.is_action_pressed("lang_cycle"):
		Settings.cycle_locale()
	elif event.is_action_pressed("hud_toggle"):
		hud.toggle()
	elif event.is_action_pressed("quality_cycle"):
		Quality.cycle_mode()
	elif event.is_action_pressed("sim_pause"):
		SimClock.paused = not SimClock.paused


func _build_environment() -> void:
	var sky_mat := ProceduralSkyMaterial.new()
	sky_mat.sky_top_color = Color(0.22, 0.45, 0.82)
	sky_mat.sky_horizon_color = Color(0.68, 0.80, 0.92)
	sky_mat.ground_horizon_color = Color(0.55, 0.67, 0.78)
	sky_mat.ground_bottom_color = Color(0.12, 0.26, 0.36)
	var sky := Sky.new()
	sky.sky_material = sky_mat
	var env := Environment.new()
	env.background_mode = Environment.BG_SKY
	env.sky = sky
	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	env.ambient_light_energy = 0.25
	env.tonemap_mode = Environment.TONE_MAPPER_ACES
	env.tonemap_exposure = 0.9
	# Brume atmosphérique légère : profondeur et horizon flou, sans délaver le relief.
	env.fog_enabled = true
	env.fog_light_color = Color(0.62, 0.74, 0.88)
	env.fog_density = 0.000035
	env.fog_sky_affect = 0.0
	var we := WorldEnvironment.new()
	we.environment = env
	add_child(we)

	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-38.0, -35.0, 0.0)
	sun.light_energy = 1.15
	sun.light_color = Color(1.0, 0.97, 0.90)
	sun.shadow_enabled = true
	# 2 cascades sur 2 km : ombres nettes près de la caméra, coût GPU maîtrisé.
	sun.directional_shadow_mode = DirectionalLight3D.SHADOW_PARALLEL_2_SPLITS
	sun.directional_shadow_max_distance = 2000.0
	add_child(sun)


func _build_terrain() -> void:
	var mi := MeshInstance3D.new()
	mi.name = "Terrain"
	mi.mesh = terrain.build_mesh()
	var mat := ShaderMaterial.new()
	mat.shader = TERRAIN_SHADER
	mi.material_override = mat
	add_child(mi)


func _build_water() -> void:
	var mi := MeshInstance3D.new()
	mi.name = "Lake"
	var plane := PlaneMesh.new()
	# Lac bien plus grand que le terrain : le massif devient une île, et la
	# limite du monde disparaît dans la brume.
	plane.size = Vector2(60000.0, 60000.0)
	mi.mesh = plane
	var mat := StandardMaterial3D.new()
	mat.albedo_color = Color(0.06, 0.18, 0.26)
	mat.roughness = 0.25
	mat.metallic = 0.0
	mi.material_override = mat
	mi.position.y = WATER_LEVEL
	add_child(mi)


## Forêt : un seul MultiMesh (1 draw call pour des milliers d'arbres).
func _build_forest() -> void:
	var transforms := terrain.forest_transforms(6000)
	var cone := CylinderMesh.new()
	cone.top_radius = 0.0
	cone.bottom_radius = 4.0
	cone.height = 16.0
	cone.radial_segments = 6
	cone.rings = 1
	var mat := StandardMaterial3D.new()
	mat.albedo_color = Color(0.13, 0.25, 0.12)
	mat.roughness = 1.0
	cone.material = mat
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.mesh = cone
	mm.instance_count = transforms.size()
	for i in transforms.size():
		var t := transforms[i]
		t.origin.y += 8.0
		mm.set_instance_transform(i, t)
	var mmi := MultiMeshInstance3D.new()
	mmi.name = "Forest"
	mmi.multimesh = mm
	mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(mmi)


func _build_pilot() -> void:
	# Thermique déclenché sur un épaulement à l'est du sommet.
	var center := Vector3(900.0, 0.0, -400.0)
	var pilot := DemoThermalPilot.new(center)
	pilot.floor_alt = terrain.height_at(center.x, center.z) + 250.0
	pilot.ceiling_alt = pilot.floor_alt + 900.0
	pilot.position.y = pilot.floor_alt
	pilot_view = GhostPilotView.new()
	pilot_view.name = "GhostPilot"
	add_child(pilot_view)
	pilot_view.setup(pilot)


func _build_camera() -> void:
	camera = OrbitCamera.new()
	camera.far = 30000.0
	camera.near = 0.5
	camera.target = Vector3(0, 900, 0)
	add_child(camera)
	camera.current = true
