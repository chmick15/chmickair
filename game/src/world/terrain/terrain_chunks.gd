class_name TerrainChunks
extends Node3D
## Terrain de la région découpé en tuiles (chunks) avec niveaux de détail (LOD).
##
## - La région (960 × 960 cellules de 25 m) est coupée en 15 × 15 tuiles de
##   64 cellules (1,6 km).
## - Chaque tuile choisit son niveau de détail selon sa distance à la caméra :
##   LOD 0 = toutes les cellules (25 m), LOD 1 = une sur deux (50 m), … LOD 4 = 400 m.
## - Les tuiles ne sont reconstruites que lorsque leur LOD change, avec un
##   budget de quelques tuiles par image (pas de saccade).
## - Des « jupes » (skirts) verticales sous les bords cachent les petites
##   fissures entre deux tuiles de LOD différents.
## - Au LOD 0, le maillage est identique à Heightfield.height_at() : le marcheur
##   pose les pieds exactement sur le sol affiché.

const CHUNK_CELLS := 64
## Distance (m) au-delà de laquelle on passe au LOD suivant.
const LOD_DISTANCES: Array[float] = [2400.0, 4800.0, 9000.0, 15000.0]
const MAX_LOD := 4

var hf: Heightfield
var material: Material
var chunks_per_side: int = 0
var rebuilds_per_frame: int = 3

var _instances: Array[MeshInstance3D] = []
var _lods := PackedInt32Array()
## Statistique pour le HUD de diagnostic.
var triangle_count: int = 0


func setup(p_hf: Heightfield, p_material: Material, focus: Vector3) -> void:
	hf = p_hf
	material = p_material
	chunks_per_side = (hf.n - 1) / CHUNK_CELLS
	for cj in chunks_per_side:
		for ci in chunks_per_side:
			var mi := MeshInstance3D.new()
			mi.name = "Chunk_%d_%d" % [ci, cj]
			mi.material_override = material
			add_child(mi)
			_instances.append(mi)
			_lods.append(-1)
	update_lods(focus, 1 << 20)  # premier passage : tout construire


## À appeler chaque image avec la position de la caméra.
func update_lods(focus: Vector3, budget: int = -1) -> void:
	if budget < 0:
		budget = rebuilds_per_frame
	var todo: Array[Vector2] = []  # (distance, index)
	for k in _instances.size():
		var want := _desired_lod(k, focus)
		if want != _lods[k]:
			todo.append(Vector2(_chunk_distance(k, focus), k))
	if todo.is_empty():
		return
	todo.sort()  # les plus proches d'abord
	for t in todo.slice(0, budget):
		var k := int(t.y)
		var lod := _desired_lod(k, focus)
		_lods[k] = lod
		_instances[k].mesh = _build_mesh(k % chunks_per_side, k / chunks_per_side, lod)
	triangle_count = 0
	for k in _instances.size():
		var cells := CHUNK_CELLS >> _lods[k]
		triangle_count += cells * cells * 2


func lod_of(k: int) -> int:
	return _lods[k]


func _desired_lod(k: int, focus: Vector3) -> int:
	var d := _chunk_distance(k, focus)
	for l in LOD_DISTANCES.size():
		if d < LOD_DISTANCES[l]:
			return l
	return MAX_LOD


## Distance horizontale de la caméra au rectangle de la tuile (0 si dedans),
## combinée à la hauteur de vol : vu de haut, le détail compte moins.
func _chunk_distance(k: int, focus: Vector3) -> float:
	var ci := k % chunks_per_side
	var cj := k / chunks_per_side
	var size := CHUNK_CELLS * hf.spacing
	var x0 := hf.origin_x + ci * size
	var z0 := hf.origin_z + cj * size
	var dx := maxf(maxf(x0 - focus.x, 0.0), focus.x - (x0 + size))
	var dz := maxf(maxf(z0 - focus.z, 0.0), focus.z - (z0 + size))
	var ground := hf.height_at(clampf(focus.x, x0, x0 + size), clampf(focus.z, z0, z0 + size))
	var dy := maxf(focus.y - ground, 0.0) * 0.5
	return Vector3(dx, dy, dz).length()


func _build_mesh(ci: int, cj: int, lod: int) -> ArrayMesh:
	var step := 1 << lod
	var cells := CHUNK_CELLS / step
	var row := cells + 1
	var i0 := ci * CHUNK_CELLS
	var j0 := cj * CHUNK_CELLS
	var skirt := 8.0 + step * hf.spacing * 0.6

	var verts := PackedVector3Array()
	var normals := PackedVector3Array()
	var indices := PackedInt32Array()
	verts.resize(row * row)
	normals.resize(row * row)
	for b in row:
		for a in row:
			var i := i0 + a * step
			var j := j0 + b * step
			verts[b * row + a] = Vector3(hf.origin_x + i * hf.spacing, hf.data[j * hf.n + i], hf.origin_z + j * hf.spacing)
			normals[b * row + a] = hf.normal_index(i, j)
	indices.resize(cells * cells * 6)
	var t := 0
	for b in cells:
		for a in cells:
			var ia := b * row + a
			var ib := ia + 1
			var ic := ia + row
			var id := ic + 1
			indices[t] = ia; indices[t + 1] = ib; indices[t + 2] = ic
			indices[t + 3] = ib; indices[t + 4] = id; indices[t + 5] = ic
			t += 6

	# Jupes : on duplique chaque sommet de bord, abaissé de `skirt` mètres,
	# et on relie les deux rangées (dans les deux sens : visibles des deux côtés).
	var border: Array[int] = []
	for a in row:
		border.append(a)                       # bord nord
	for b in range(1, row):
		border.append(b * row + cells)         # bord est
	for a in range(cells - 1, -1, -1):
		border.append(cells * row + a)         # bord sud
	for b in range(cells - 1, 0, -1):
		border.append(b * row)                 # bord ouest
	border.append(0)
	var base := verts.size()
	for k in border.size():
		var src := border[k]
		verts.append(verts[src] - Vector3(0.0, skirt, 0.0))
		normals.append(normals[src])
	for k in border.size() - 1:
		var top0 := border[k]
		var top1 := border[k + 1]
		var bot0 := base + k
		var bot1 := base + k + 1
		indices.append_array([top0, top1, bot0, top1, bot1, bot0, top0, bot0, top1, top1, bot0, bot1])

	var arrays := []
	arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX] = verts
	arrays[Mesh.ARRAY_NORMAL] = normals
	arrays[Mesh.ARRAY_INDEX] = indices
	var mesh := ArrayMesh.new()
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
	return mesh
