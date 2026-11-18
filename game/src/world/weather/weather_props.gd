class_name WeatherProps
extends Node3D
## Ce qui rend le vent VISIBLE au sol (les vrais pilotes s'en servent tous) :
##  - manches à air : orientées vers l'aval du vent, plus gonflées s'il forcit,
##    qui battent dans les rafales ;
##  - fumées de cheminée : elles montent puis se couchent avec le vent ;
##  - arbres : balancement proportionnel au vent.

var weather: Weather
var landmarks: Landmarks
var _smokes: Array[CPUParticles3D] = []
var _timer := 0.0


func setup(w: Weather, p_landmarks: Landmarks) -> void:
	weather = w
	landmarks = p_landmarks
	name = "WeatherProps"
	var smoke_mat := StandardMaterial3D.new()
	smoke_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	smoke_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	smoke_mat.vertex_color_use_as_albedo = true
	smoke_mat.billboard_mode = BaseMaterial3D.BILLBOARD_PARTICLES
	# Bouffée ronde et floue : dégradé radial (aucune image à télécharger).
	var puff := GradientTexture2D.new()
	puff.fill = GradientTexture2D.FILL_RADIAL
	puff.fill_from = Vector2(0.5, 0.5)
	puff.fill_to = Vector2(1.0, 0.5)
	var g := Gradient.new()
	g.set_color(0, Color(1, 1, 1, 1))
	g.set_color(1, Color(1, 1, 1, 0))
	puff.gradient = g
	puff.width = 64
	puff.height = 64
	smoke_mat.albedo_texture = puff
	var quad := QuadMesh.new()
	quad.size = Vector2(2.0, 2.0)
	quad.material = smoke_mat
	var fade := Gradient.new()
	fade.set_color(0, Color(0.75, 0.75, 0.78, 0.55))
	fade.set_color(1, Color(0.85, 0.85, 0.9, 0.0))
	var grow := Curve.new()
	grow.add_point(Vector2(0, 0.6))
	grow.add_point(Vector2(1, 4.0))
	for c in landmarks.chimneys:
		var p := CPUParticles3D.new()
		p.mesh = quad
		p.amount = 24
		p.lifetime = 14.0
		p.direction = Vector3.UP
		p.spread = 8.0
		p.initial_velocity_min = 1.2
		p.initial_velocity_max = 1.8
		p.color_ramp = fade
		p.scale_amount_curve = grow
		p.position = c
		p.visibility_range_end = 4000.0
		add_child(p)
		_smokes.append(p)


func set_weather(w: Weather) -> void:
	weather = w


func _process(delta: float) -> void:
	if weather == null:
		return
	_timer += delta
	if _timer < 0.2:
		return
	_timer = 0.0
	for ws in landmarks.windsocks:
		var root: Node3D = ws[0]
		var wind := weather.wind_at(root.global_position + Vector3(0, 6, 0))
		var hv := Vector2(wind.x, wind.z)
		var speed := hv.length()
		if speed > 0.3:
			# La manche pointe vers l'aval : −z local aligné sur le vent.
			root.rotation.y = lerp_angle(root.rotation.y, atan2(-hv.x, -hv.y), 0.3)
		var lift := clampf(speed / 7.0, 0.0, 1.0)  # ~25 km/h : manche à l'horizontale
		var k := 0
		for seg in ws[1]:
			var flap := 0.06 * sin(Time.get_ticks_msec() * 0.012 + k) * lift
			(seg as Node3D).rotation.x = deg_to_rad(lerpf(-12.0, -88.0, lift)) - (1.0 - lift) * 0.9 + flap
			(seg as Node3D).position = Vector3(0.0, 5.7 - k * 0.32 * (1.0 - lift), -0.35 - k * 0.6 * (0.4 + 0.6 * lift))
			k += 1
	for p in _smokes:
		var w := weather.wind_at(p.global_position + Vector3(0, 20, 0))
		# La fumée monte (air chaud) puis est emportée par le vent.
		p.gravity = Vector3(w.x * 0.5, 0.25, w.z * 0.5)
	if Forest.leaf_material:
		var g := weather.wind_at(Vector3(0, weather.ground_height(0, 0) + 10.0, 0))
		Forest.leaf_material.set_shader_parameter("wind", Vector2(g.x, g.z))
		Forest.leaf_material.set_shader_parameter("gust", clampf(weather.preset.turbulence * 0.4, 0.0, 1.0))
