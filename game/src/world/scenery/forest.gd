class_name Forest
extends Node3D
## Forêt de conifères : un MultiMesh par tuile de terrain (1 appel de dessin
## par tuile, invisible au-delà de 7 km grâce à visibility_range).
## Placement déterministe (graine par tuile) suivant le masque de forêt cuit :
## les arbres tombent exactement là où le sol est teinté « sous-bois ».

const TREE_LINE := 1750.0
const CANDIDATES_PER_CHUNK := 650
const VISIBLE_RANGE := 7000.0

var tree_count: int = 0
## Matériau du feuillage partagé par tous les arbres : on y met le vent.
static var leaf_material: ShaderMaterial


func build(region: RegionData, chunk_cells: int) -> void:
	name = "Forest"
	var hf := region.hf
	var mesh := _tree_mesh()
	var per_side := (hf.n - 1) / chunk_cells
	var size := chunk_cells * hf.spacing
	for cj in per_side:
		for ci in per_side:
			var rng := RandomNumberGenerator.new()
			rng.seed = 1000003 * (cj * per_side + ci) + 17
			var xforms: Array[Transform3D] = []
			var colors: Array[Color] = []
			var x0 := hf.origin_x + ci * size
			var z0 := hf.origin_z + cj * size
			for k in CANDIDATES_PER_CHUNK:
				var x := x0 + rng.randf() * size
				var z := z0 + rng.randf() * size
				var s := rng.randf_range(0.7, 1.35)
				var rot := rng.randf() * TAU
				var tint := rng.randf_range(-0.06, 0.06)
				var keep := rng.randf()
				var h := hf.height_at(x, z)
				if h < region.lake_level + 40.0 or h > TREE_LINE - 80.0 + keep * 150.0:
					continue
				if hf.gradient(x, z).length() > 0.65:
					continue
				if region.forest_density(x, z) < 0.45 + keep * 0.25:
					continue
				var basis := Basis(Vector3.UP, rot).scaled(Vector3(s, s * rng.randf_range(0.9, 1.25), s))
				xforms.append(Transform3D(basis, Vector3(x, h - 0.3, z)))
				# Les arbres d'altitude sont plus sombres et bleutés (épicéas, mélèzes).
				var alt := clampf((h - 600.0) / 1200.0, 0.0, 1.0)
				colors.append(Color(0.75 + tint - alt * 0.1, 0.95 + tint, 0.8 + alt * 0.1))
			if xforms.is_empty():
				continue
			var mm := MultiMesh.new()
			mm.transform_format = MultiMesh.TRANSFORM_3D
			mm.use_colors = true
			mm.mesh = mesh
			mm.instance_count = xforms.size()
			for i in xforms.size():
				mm.set_instance_transform(i, xforms[i])
				mm.set_instance_color(i, colors[i])
			var mmi := MultiMeshInstance3D.new()
			mmi.multimesh = mm
			mmi.visibility_range_end = VISIBLE_RANGE
			mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			add_child(mmi)
			tree_count += xforms.size()


## Conifère low-poly : tronc + deux étages de cônes (≈ 40 triangles).
static func _tree_mesh() -> ArrayMesh:
	var mesh := ArrayMesh.new()
	var trunk_mat := StandardMaterial3D.new()
	trunk_mat.albedo_color = Color(0.30, 0.22, 0.15)
	var leaf_mat := ShaderMaterial.new()
	leaf_mat.shader = preload("res://shaders/tree_leaf.gdshader")  # teinte par arbre + balancement
	leaf_material = leaf_mat
	var parts := [
		[_cylinder(0.25, 0.3, 3.0, 5, 1.5), trunk_mat],
		[_cylinder(0.0, 3.2, 8.0, 7, 6.0), leaf_mat],
		[_cylinder(0.0, 2.2, 6.0, 7, 10.5), leaf_mat],
	]
	for part in parts:
		mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, part[0])
		mesh.surface_set_material(mesh.get_surface_count() - 1, part[1])
	return mesh


static func _cylinder(top: float, bottom: float, height: float, segments: int, center_y: float) -> Array:
	var cyl := CylinderMesh.new()
	cyl.top_radius = top
	cyl.bottom_radius = bottom
	cyl.height = height
	cyl.radial_segments = segments
	cyl.rings = 0
	cyl.cap_top = false
	cyl.cap_bottom = false
	var arrays := cyl.get_mesh_arrays()
	var verts: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
	for i in verts.size():
		verts[i].y += center_y
	arrays[Mesh.ARRAY_VERTEX] = verts
	return arrays
