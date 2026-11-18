class_name FarTerrain
extends MeshInstance3D
## Relief lointain autour de la région (maille 400 m, ±48 km), en un seul
## maillage. Les cellules situées dans la région sont omises (la région a
## son propre terrain détaillé) ; les jupes des tuiles de la région cachent la jonction.


func build(far: Heightfield, region: Heightfield, p_material: Material) -> void:
	name = "FarTerrain"
	material_override = p_material
	cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	var n := far.n
	var verts := PackedVector3Array()
	var normals := PackedVector3Array()
	verts.resize(n * n)
	normals.resize(n * n)
	for j in n:
		for i in n:
			verts[j * n + i] = Vector3(far.origin_x + i * far.spacing, far.data[j * n + i], far.origin_z + j * far.spacing)
			normals[j * n + i] = far.normal_index(i, j)
	var r0 := Vector2(region.origin_x, region.origin_z)
	var r1 := r0 + Vector2.ONE * region.size_m()
	var indices := PackedInt32Array()
	for j in n - 1:
		for i in n - 1:
			var x0 := far.origin_x + i * far.spacing
			var z0 := far.origin_z + j * far.spacing
			var inside := x0 >= r0.x and z0 >= r0.y and x0 + far.spacing <= r1.x and z0 + far.spacing <= r1.y
			if inside:
				continue
			var a := j * n + i
			var b := a + 1
			var c := a + n
			var d := c + 1
			indices.append_array([a, b, c, b, d, c])
	var arrays := []
	arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX] = verts
	arrays[Mesh.ARRAY_NORMAL] = normals
	arrays[Mesh.ARRAY_INDEX] = indices
	var m := ArrayMesh.new()
	m.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
	mesh = m
