class_name MeshKit
extends RefCounted
## Assemble des formes simples (boîtes, cylindres, prismes, poutres) en UN
## seul maillage à couleurs de sommets : un objet détaillé (chalet, pylône,
## minibus…) ne coûte qu'un appel de dessin. Tout est procédural.

var _st := SurfaceTool.new()
var _empty := true


func _init() -> void:
	_st.begin(Mesh.PRIMITIVE_TRIANGLES)


func add(m: PrimitiveMesh, xf: Transform3D, c: Color) -> MeshKit:
	var arr := m.get_mesh_arrays()
	var v: PackedVector3Array = arr[Mesh.ARRAY_VERTEX]
	var n: PackedVector3Array = arr[Mesh.ARRAY_NORMAL]
	var idx: PackedInt32Array = arr[Mesh.ARRAY_INDEX]
	var nb := xf.basis.inverse().transposed()
	for i in idx:
		_st.set_color(c)
		_st.set_normal((nb * n[i]).normalized())
		_st.add_vertex(xf * v[i])
	_empty = false
	return self


func box(size: Vector3, pos: Vector3, c: Color, rot := Basis.IDENTITY) -> MeshKit:
	var b := BoxMesh.new()
	b.size = size
	return add(b, Transform3D(rot, pos), c)


## Cylindre (ou cône si r_top = 0), axe vertical par défaut.
func cyl(r_top: float, r_bot: float, h: float, pos: Vector3, c: Color, rot := Basis.IDENTITY, seg: int = 10) -> MeshKit:
	var m := CylinderMesh.new()
	m.top_radius = r_top
	m.bottom_radius = r_bot
	m.height = h
	m.radial_segments = seg
	m.rings = 1
	return add(m, Transform3D(rot, pos), c)


## Prisme triangulaire (toit à deux pans) : arête de faîtage selon z.
func prism(size: Vector3, pos: Vector3, c: Color, rot := Basis.IDENTITY) -> MeshKit:
	var m := PrismMesh.new()
	m.size = size
	return add(m, Transform3D(rot, pos), c)


func sphere(r: float, pos: Vector3, c: Color, scale := Vector3.ONE) -> MeshKit:
	var m := SphereMesh.new()
	m.radius = r
	m.height = 2.0 * r
	m.radial_segments = 10
	m.rings = 6
	return add(m, Transform3D(Basis.from_scale(scale), pos), c)


## Poutre de section carrée `t` entre deux points (treillis, haubans…).
func beam(a: Vector3, b: Vector3, t: float, c: Color) -> MeshKit:
	var d := b - a
	var l := d.length()
	if l < 0.001:
		return self
	var z := d / l
	var up := Vector3.UP if absf(z.y) < 0.95 else Vector3.RIGHT
	var x := up.cross(z).normalized()
	var y := z.cross(x)
	return box(Vector3(t, t, l), (a + b) * 0.5, c, Basis(x, y, z))


func commit(roughness: float = 0.85) -> ArrayMesh:
	var mesh := _st.commit()
	var mat := StandardMaterial3D.new()
	mat.vertex_color_use_as_albedo = true
	mat.roughness = roughness
	if mesh.get_surface_count() > 0:
		mesh.surface_set_material(0, mat)
	return mesh


func instance(roughness: float = 0.85) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	mi.mesh = commit(roughness)
	return mi
