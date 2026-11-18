class_name GroundDetail
extends Node3D
## Détails au sol autour de la caméra (direction artistique, ADR-018) :
## touffes d'herbe dans les prés, cailloux dans les pentes et en altitude.
## Régénérés quand la caméra s'est déplacée de plus de 20 m, et seulement près
## du sol (inutiles et coûteux vus de haut). Placement déterministe par case.

const RADIUS := 45.0
const CELL := 1.6
const MAX_GRASS := 3000
const MAX_ROCKS := 400

var region: RegionData
var _grass := MultiMesh.new()
var _rocks := MultiMesh.new()
var _center := Vector3(INF, 0, INF)
var grass_material: ShaderMaterial


func setup(p_region: RegionData) -> void:
	region = p_region
	name = "GroundDetail"
	grass_material = ShaderMaterial.new()
	grass_material.shader = preload("res://shaders/grass.gdshader")
	var tuft := _tuft_mesh()
	tuft.surface_set_material(0, grass_material)
	_grass.transform_format = MultiMesh.TRANSFORM_3D
	_grass.use_colors = true
	_grass.mesh = tuft
	_grass.instance_count = MAX_GRASS
	var rock := SphereMesh.new()
	rock.radial_segments = 6
	rock.rings = 3
	rock.material = HikerView._mat(Color(0.5, 0.48, 0.45))
	_rocks.transform_format = MultiMesh.TRANSFORM_3D
	_rocks.mesh = rock
	_rocks.instance_count = MAX_ROCKS
	for mm in [_grass, _rocks]:
		mm.visible_instance_count = 0
		var mmi := MultiMeshInstance3D.new()
		mmi.multimesh = mm
		mmi.custom_aabb = AABB(Vector3(-20000, -100, -20000), Vector3(40000, 5000, 40000))
		mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		add_child(mmi)


## Trois brins croisés, base sombre, pointe claire.
static func _tuft_mesh() -> ArrayMesh:
	var verts := PackedVector3Array()
	var cols := PackedColorArray()
	var normals := PackedVector3Array()
	for k in 3:
		var a := k * PI / 3.0
		var d := Vector3(cos(a), 0, sin(a)) * 0.06
		verts.append_array([-d, d, Vector3(0, 0.3, 0) + d * 0.3])
		cols.append_array([Color(0.30, 0.42, 0.14), Color(0.30, 0.42, 0.14), Color(0.62, 0.72, 0.30)])
		# Normales vers le haut : l'herbe est éclairée comme le sol (sinon noire).
		normals.append_array([Vector3.UP, Vector3.UP, Vector3.UP])
	var arrays := []
	arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX] = verts
	arrays[Mesh.ARRAY_NORMAL] = normals
	arrays[Mesh.ARRAY_COLOR] = cols
	var m := ArrayMesh.new()
	m.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
	return m


func update_around(cam: Vector3, wind: Vector2) -> void:
	grass_material.set_shader_parameter("wind", wind)
	var ground := region.hf.height_at(cam.x, cam.z) if region.hf.contains(cam.x, cam.z) else 0.0
	if cam.y - ground > 150.0:
		_grass.visible_instance_count = 0
		_rocks.visible_instance_count = 0
		_center = Vector3(INF, 0, INF)
		return
	if Vector2(cam.x - _center.x, cam.z - _center.z).length() < 20.0:
		return
	_center = cam
	var g := 0
	var r := 0
	var n := int(RADIUS / CELL)
	var ci := floori(cam.x / CELL)
	var cj := floori(cam.z / CELL)
	for dj in range(-n, n + 1):
		for di in range(-n, n + 1):
			if di * di + dj * dj > n * n:
				continue
			var i := ci + di
			var j := cj + dj
			var h := absi(hash(Vector2i(i, j)))
			var x := (i + float(h % 1000) / 1000.0) * CELL
			var z := (j + float((h / 1000) % 1000) / 1000.0) * CELL
			if not region.hf.contains(x, z, 2.0):
				continue
			var y := region.hf.height_at(x, z)
			if y < region.lake_level + 0.5:
				continue
			var slope := region.hf.gradient(x, z).length()
			var roll := float((h / 1000000) % 100) / 100.0
			if (slope > 0.45 or y > 2300.0) and roll < 0.12 and r < MAX_ROCKS:
				var s := 0.15 + roll * 2.5
				_rocks.set_instance_transform(r, Transform3D(Basis.from_scale(Vector3(s, s * 0.6, s * 1.2)).rotated(Vector3.UP, roll * 20.0), Vector3(x, y - s * 0.2, z)))
				r += 1
			elif y < 2400.0 and slope < 0.7 and roll < 0.75 and g < MAX_GRASS:
				var sc := 0.7 + roll * 0.8
				_grass.set_instance_transform(g, Transform3D(Basis(Vector3.UP, roll * 30.0).scaled(Vector3.ONE * sc), Vector3(x, y, z)))
				var tint := 0.85 + roll * 0.3
				_grass.set_instance_color(g, Color(tint, tint, tint * 0.9))
				g += 1
	_grass.visible_instance_count = g
	_rocks.visible_instance_count = r
