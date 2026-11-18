class_name TrailsView
extends Node3D
## Rendu des sentiers balisés :
##  - un ruban de terre de 1,2 m de large qui épouse le relief ;
##  - des balises (piquets à bande rouge et blanche, style GR) tous les 150 m ;
##  - aux extrémités, des poteaux indicateurs jaunes avec destination et
##    temps de marche (norme DIN 33466, comme les panneaux des clubs alpins).

const TRAIL_SHADER := preload("res://shaders/trail.gdshader")
const RIBBON_STEP := 4.0
const HALF_WIDTH := 0.6
const LIFT := 0.08
const POST_EVERY := 150.0


func build(region: RegionData) -> void:
	name = "Trails"
	var hf := region.hf
	var verts := PackedVector3Array()
	var normals := PackedVector3Array()
	var uvs := PackedVector2Array()
	var indices := PackedInt32Array()
	var posts: Array[Transform3D] = []
	for t in region.trails:
		var pts := _densify(t["points"], RIBBON_STEP)
		var since_post := POST_EVERY * 0.5
		for k in pts.size():
			var p := pts[k]
			var a := pts[maxi(k - 1, 0)]
			var b := pts[mini(k + 1, pts.size() - 1)]
			var tangent := (b - a).normalized()
			var side := Vector2(-tangent.y, tangent.x)
			var base := verts.size()
			for s: float in [-1.0, 1.0]:
				var q := p + side * HALF_WIDTH * s
				verts.append(Vector3(q.x, hf.height_at(q.x, q.y) + LIFT, q.y))
				normals.append(Vector3.UP)
				uvs.append(Vector2((s + 1.0) * 0.5, 0.0))
			if k > 0:
				# Ordre des sommets choisi pour que la face avant regarde le ciel
				# (avec cull_disabled, Godot inverse la normale des faces arrière → noir).
				indices.append_array([base - 2, base, base - 1, base - 1, base, base + 1])
			if k > 0:
				since_post += p.distance_to(pts[k - 1])
			if since_post >= POST_EVERY:
				since_post = 0.0
				var q := p + side * 1.3
				var yaw := atan2(tangent.x, tangent.y)
				posts.append(Transform3D(Basis(Vector3.UP, yaw), Vector3(q.x, hf.height_at(q.x, q.y), q.y)))
	var arrays := []
	arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX] = verts
	arrays[Mesh.ARRAY_NORMAL] = normals
	arrays[Mesh.ARRAY_TEX_UV] = uvs
	arrays[Mesh.ARRAY_INDEX] = indices
	var mesh := ArrayMesh.new()
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
	var ribbon := MeshInstance3D.new()
	ribbon.name = "Ribbons"
	ribbon.mesh = mesh
	var mat := ShaderMaterial.new()
	mat.shader = TRAIL_SHADER
	ribbon.material_override = mat
	ribbon.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(ribbon)
	_build_posts(posts)
	_build_signposts(region)


static func _densify(src: PackedVector2Array, step: float) -> PackedVector2Array:
	var out := PackedVector2Array()
	for k in src.size() - 1:
		var a := src[k]
		var b := src[k + 1]
		var n := maxi(int(ceil(a.distance_to(b) / step)), 1)
		for i in n:
			out.append(a.lerp(b, float(i) / n))
	out.append(src[src.size() - 1])
	return out


func _build_posts(xforms: Array[Transform3D]) -> void:
	var mesh := ArrayMesh.new()
	var specs := [
		[Vector3(0.1, 1.1, 0.1), 0.55, Color(0.45, 0.33, 0.2)],
		[Vector3(0.11, 0.12, 0.11), 1.0, Color(0.95, 0.95, 0.95)],
		[Vector3(0.11, 0.12, 0.11), 1.12, Color(0.85, 0.1, 0.08)],
	]
	for sp in specs:
		var box := BoxMesh.new()
		box.size = sp[0]
		var arr := box.get_mesh_arrays()
		var v: PackedVector3Array = arr[Mesh.ARRAY_VERTEX]
		for i in v.size():
			v[i].y += sp[1]
		arr[Mesh.ARRAY_VERTEX] = v
		mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arr)
		var m := StandardMaterial3D.new()
		m.albedo_color = sp[2]
		# Disparition en fondu au-delà de ~600 m (motif tramé, compatible WebGL2).
		m.distance_fade_mode = BaseMaterial3D.DISTANCE_FADE_PIXEL_DITHER
		m.distance_fade_min_distance = 700.0
		m.distance_fade_max_distance = 500.0
		mesh.surface_set_material(mesh.get_surface_count() - 1, m)
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.mesh = mesh
	mm.instance_count = xforms.size()
	for i in xforms.size():
		mm.set_instance_transform(i, xforms[i])
	var mmi := MultiMeshInstance3D.new()
	mmi.name = "Waymarks"
	mmi.multimesh = mm
	add_child(mmi)


## Un poteau par lieu de départ de sentier, une plaque par direction.
func _build_signposts(region: RegionData) -> void:
	var by_poi := {}
	for t in region.trails:
		var pts: PackedVector2Array = t["points"]
		# Plaque au départ (direction de l'arrivée) et à l'arrivée (direction du départ).
		by_poi.get_or_add(t["from"], []).append({"to": t["to"], "dir": (pts[mini(3, pts.size() - 1)] - pts[0]).normalized(),
			"time": TrailNetwork.hiking_time_hours(t["length_m"], t["ascent_m"], t["descent_m"])})
		var last := pts.size() - 1
		by_poi.get_or_add(t["to"], []).append({"to": t["from"], "dir": (pts[maxi(last - 3, 0)] - pts[last]).normalized(),
			"time": TrailNetwork.hiking_time_hours(t["length_m"], t["descent_m"], t["ascent_m"])})
	var wood := StandardMaterial3D.new()
	wood.albedo_color = Color(0.45, 0.33, 0.2)
	var yellow := StandardMaterial3D.new()
	yellow.albedo_color = Color(0.98, 0.78, 0.1)
	for poi_id in by_poi:
		var p := region.poi(poi_id)
		var root := Node3D.new()
		root.name = "Sign_" + str(poi_id)
		# Le poteau est posé à 6 m du point exact, pour ne pas gêner l'arrivée.
		var pos := Vector2(p["x"], p["z"]) + Vector2(4.0, 4.5)
		root.position = Vector3(pos.x, region.hf.height_at(pos.x, pos.y), pos.y)
		add_child(root)
		var pole := MeshInstance3D.new()
		var cyl := CylinderMesh.new()
		cyl.top_radius = 0.06
		cyl.bottom_radius = 0.07
		cyl.height = 2.8
		pole.mesh = cyl
		pole.material_override = wood
		pole.position.y = 1.4
		root.add_child(pole)
		var k := 0
		for e in by_poi[poi_id]:
			var dest := region.poi(e["to"])
			var dir: Vector2 = e["dir"]
			var plate := Node3D.new()
			plate.position.y = 2.5 - k * 0.32
			plate.rotation.y = atan2(-dir.y, dir.x)  # la plaque pointe vers la destination
			root.add_child(plate)
			var text := "%s  %s" % [dest["name"], TrailNetwork.format_duration(e["time"])]
			# Largeur de la plaque adaptée au texte (~6 cm par caractère).
			var width := 0.3 + text.length() * 0.062
			var board := MeshInstance3D.new()
			var box := BoxMesh.new()
			box.size = Vector3(width, 0.26, 0.04)
			board.mesh = box
			board.material_override = yellow
			board.position.x = width * 0.5 + 0.05
			plate.add_child(board)
			for face: float in [1.0, -1.0]:
				var label := Label3D.new()
				label.text = text
				label.font_size = 40
				label.pixel_size = 0.0028
				label.modulate = Color(0.1, 0.08, 0.05)
				label.outline_size = 0
				label.double_sided = false
				label.position = Vector3(width * 0.5 + 0.05, 0.0, 0.025 * face)
				label.rotation.y = 0.0 if face > 0.0 else PI
				plate.add_child(label)
			k += 1
		for c in root.find_children("*", "GeometryInstance3D", true, false):
			(c as GeometryInstance3D).visibility_range_end = 250.0
