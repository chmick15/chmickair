class_name CloudLayer
extends Node3D
## Rendu des nuages et de leurs ombres.
##  - Cumulus : chaque nuage = 9 à 14 « bouffées » (sphères) disposées en dôme
##    au-dessus d'une base plate ; tous les nuages = UN MultiMesh (1 appel de
##    dessin). Ils naissent, grossissent et se dissipent avec leur thermique.
##  - Lenticulaires (fœhn) : grandes lentilles aplaties, immobiles.
##  - Ombres : une petite image vue de dessus (512²) où l'on peint l'ombre de
##    chaque nuage, décalée selon la position du soleil ; le shader du terrain
##    s'en sert pour assombrir le sol. Mise à jour toutes les 2 s.

const MAX_PUFFS := 1800
const SHADOW_RES := 512
const CLOUD_SHADER := preload("res://shaders/cloud.gdshader")

var weather: Weather
var terrain_material: ShaderMaterial
var mm := MultiMesh.new()
var shadow_img := Image.create(SHADOW_RES, SHADOW_RES, false, Image.FORMAT_L8)
var shadow_tex: ImageTexture
var _mat := ShaderMaterial.new()
var _timer := 0.0
var _shadow_timer := 0.0
var _lenticulars: Array[MeshInstance3D] = []


func setup(w: Weather, p_terrain_material: ShaderMaterial) -> void:
	weather = w
	terrain_material = p_terrain_material
	name = "Clouds"
	var sphere := SphereMesh.new()
	sphere.radius = 1.0
	sphere.height = 2.0
	sphere.radial_segments = 12
	sphere.rings = 6
	_mat.shader = CLOUD_SHADER
	sphere.material = _mat
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.use_custom_data = true
	mm.mesh = sphere
	mm.instance_count = MAX_PUFFS
	mm.visible_instance_count = 0
	var mmi := MultiMeshInstance3D.new()
	mmi.multimesh = mm
	mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	mmi.custom_aabb = AABB(Vector3(-60000, 0, -60000), Vector3(120000, 12000, 120000))
	add_child(mmi)
	shadow_img.fill(Color(0, 0, 0))
	shadow_tex = ImageTexture.create_from_image(shadow_img)
	terrain_material.set_shader_parameter("cloud_shadow", shadow_tex)
	var hf := weather.region.hf
	terrain_material.set_shader_parameter("shadow_rect", Vector3(hf.origin_x, hf.origin_z, hf.size_m()))
	_build_lenticulars()
	refresh()


func set_weather(w: Weather) -> void:
	weather = w
	for l in _lenticulars:
		l.queue_free()
	_lenticulars.clear()
	_build_lenticulars()
	refresh()


func _process(delta: float) -> void:
	if weather == null:
		return
	_timer += delta
	_shadow_timer += delta
	if _timer > 0.5:
		_timer = 0.0
		_update_puffs()
	if _shadow_timer > 2.0:
		_shadow_timer = 0.0
		_update_shadows()


func refresh() -> void:
	_update_puffs()
	_update_shadows()


func _update_puffs() -> void:
	_mat.set_shader_parameter("sun_dir", weather.sun_direction())
	var k := 0
	for c in weather.clouds():
		var rng := RandomNumberGenerator.new()
		rng.seed = int(c["id"])
		var r: float = c["radius"]
		var th: float = maxf(c["thickness"], r * 0.3)
		var base: float = c["base"]
		var count := 9 + rng.randi() % 6
		for i in count:
			if k >= MAX_PUFFS:
				break
			var a := rng.randf() * TAU
			var d := sqrt(rng.randf()) * r * 0.75
			var s := r * rng.randf_range(0.35, 0.6) * (1.0 - 0.4 * d / r)
			# Dôme : les bouffées centrales sont plus hautes.
			var y := base + s * 0.6 + (1.0 - d / r) * th * rng.randf_range(0.3, 0.8)
			var pos := Vector3(float(c["x"]) + cos(a) * d, y, float(c["z"]) + sin(a) * d)
			var basis := Basis.from_scale(Vector3(s, s * rng.randf_range(0.7, 1.0), s))
			mm.set_instance_transform(k, Transform3D(basis, pos))
			mm.set_instance_custom_data(k, Color(base, float(c["alpha"]), 0, 0))
			k += 1
	mm.visible_instance_count = k


func _update_shadows() -> void:
	shadow_img.fill(Color(0, 0, 0))
	var hf := weather.region.hf
	var sun := weather.sun_direction()
	var px := hf.size_m() / SHADOW_RES
	for c in weather.clouds():
		# L'ombre tombe à l'opposé du soleil, d'autant plus loin que le nuage est haut.
		var drop := float(c["base"]) - weather.ground_height(float(c["x"]), float(c["z"]))
		var off := Vector2(-sun.x, -sun.z) / maxf(sun.y, 0.2) * drop
		var cx := (float(c["x"]) + off.x - hf.origin_x) / px
		var cz := (float(c["z"]) + off.y - hf.origin_z) / px
		var rr := float(c["radius"]) * 0.9 / px
		var dark := 0.75 * float(c["alpha"])
		for j in range(maxi(int(cz - rr), 0), mini(int(cz + rr) + 1, SHADOW_RES)):
			for i in range(maxi(int(cx - rr), 0), mini(int(cx + rr) + 1, SHADOW_RES)):
				var d := Vector2(i - cx, j - cz).length() / rr
				if d < 1.0:
					var v := dark * (1.0 - smoothstep(0.55, 1.0, d))
					var old := shadow_img.get_pixel(i, j).r
					shadow_img.set_pixel(i, j, Color(maxf(old, v), 0, 0))
	shadow_tex.update(shadow_img)


func _build_lenticulars() -> void:
	var mat := StandardMaterial3D.new()
	mat.albedo_color = Color(0.95, 0.96, 1.0)
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_PER_VERTEX
	for l in weather.lenticulars():
		var mi := MeshInstance3D.new()
		var sphere := SphereMesh.new()
		sphere.radial_segments = 24
		sphere.rings = 8
		mi.mesh = sphere
		mi.material_override = mat
		var r: float = l["radius"]
		mi.scale = Vector3(r, r * 0.12, r * 0.45)
		mi.position = Vector3(l["x"], float(l["base"]) + r * 0.12, l["z"])
		mi.rotation.y = -float(l["yaw"])
		mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		add_child(mi)
		_lenticulars.append(mi)
