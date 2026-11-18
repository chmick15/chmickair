class_name TerrainGenerator
extends RefCounted
## Génère un massif montagneux procédural (vallée fictive) sous forme de
## maillage unique. Jalon 0 seulement : au Jalon 1, ce module sera remplacé par
## un terrain en tuiles streamées avec LOD, alimenté par des heightmaps
## (MNT Copernicus GLO-30 pour les sites réels, procédural pour les fictifs).
##
## Unités : mètres, axe Y vers le haut, terrain centré sur l'origine.

var size_m: float = 8000.0      ## Côté du terrain (m)
var resolution: int = 256       ## Nombre de cellules par côté
var seed: int = 1337            ## Graine : même graine = même relief

var _ridges := FastNoiseLite.new()
var _detail := FastNoiseLite.new()


func _init() -> void:
	_ridges.seed = seed
	_ridges.noise_type = FastNoiseLite.TYPE_SIMPLEX_SMOOTH
	_ridges.frequency = 0.00028
	_ridges.fractal_type = FastNoiseLite.FRACTAL_RIDGED
	_ridges.fractal_octaves = 5
	_detail.seed = seed + 1
	_detail.frequency = 0.0012
	_detail.fractal_octaves = 4


## Altitude (m) en tout point (x, z). Fonction pure : réutilisable par la
## physique (sol, brises de pente) sans lire le maillage.
func height_at(x: float, z: float) -> float:
	var d := Vector2(x, z).length() / (size_m * 0.5)
	var massif := exp(-d * d * 2.2)                  # dôme central
	var ridge := (_ridges.get_noise_2d(x, z) + 1.0) * 0.5  # arêtes 0..1
	var detail := _detail.get_noise_2d(x, z)
	return 380.0 + 2100.0 * massif * (0.35 + 0.65 * ridge) + 90.0 * detail - 120.0 * (1.0 - massif)


func build_mesh() -> ArrayMesh:
	var n := resolution + 1
	var step := size_m / resolution
	var half := size_m * 0.5
	var heights := PackedFloat32Array()
	heights.resize(n * n)
	for j in n:
		for i in n:
			heights[j * n + i] = height_at(i * step - half, j * step - half)

	var verts := PackedVector3Array()
	var normals := PackedVector3Array()
	var uvs := PackedVector2Array()
	verts.resize(n * n)
	normals.resize(n * n)
	uvs.resize(n * n)
	for j in n:
		for i in n:
			var k := j * n + i
			verts[k] = Vector3(i * step - half, heights[k], j * step - half)
			# Normale par différences centrées sur la grille de hauteurs.
			var hl := heights[j * n + maxi(i - 1, 0)]
			var hr := heights[j * n + mini(i + 1, n - 1)]
			var hd := heights[maxi(j - 1, 0) * n + i]
			var hu := heights[mini(j + 1, n - 1) * n + i]
			normals[k] = Vector3(hl - hr, 2.0 * step, hd - hu).normalized()
			uvs[k] = Vector2(float(i) / resolution, float(j) / resolution)

	var indices := PackedInt32Array()
	indices.resize(resolution * resolution * 6)
	var t := 0
	for j in resolution:
		for i in resolution:
			var a := j * n + i
			var b := a + 1
			var c := a + n
			var d := c + 1
			# Ordre horaire vu du dessus = face avant chez Godot (tournée vers le ciel).
			indices[t] = a; indices[t + 1] = b; indices[t + 2] = c
			indices[t + 3] = b; indices[t + 4] = d; indices[t + 5] = c
			t += 6

	var arrays := []
	arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX] = verts
	arrays[Mesh.ARRAY_NORMAL] = normals
	arrays[Mesh.ARRAY_TEX_UV] = uvs
	arrays[Mesh.ARRAY_INDEX] = indices
	var mesh := ArrayMesh.new()
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
	return mesh


## Positions d'arbres : forêts entre 500 et 1500 m, pentes modérées.
## RandomNumberGenerator à graine fixe → forêt identique à chaque lancement.
func forest_transforms(count: int) -> Array[Transform3D]:
	var rng := RandomNumberGenerator.new()
	rng.seed = seed + 7
	var out: Array[Transform3D] = []
	var half := size_m * 0.5 * 0.95
	var tries := 0
	while out.size() < count and tries < count * 8:
		tries += 1
		var x := rng.randf_range(-half, half)
		var z := rng.randf_range(-half, half)
		var h := height_at(x, z)
		if h < 420.0 or h > 1500.0:
			continue
		var slope := absf(height_at(x + 10.0, z) - h) + absf(height_at(x, z + 10.0) - h)
		if slope > 9.0:
			continue
		# Densité modulée par un bruit : clairières et lisières naturelles.
		if _detail.get_noise_2d(x * 0.5, z * 0.5) < -0.05:
			continue
		var s := rng.randf_range(0.8, 1.5)
		var basis := Basis(Vector3.UP, rng.randf() * TAU).scaled(Vector3(s, s * rng.randf_range(0.9, 1.3), s))
		out.append(Transform3D(basis, Vector3(x, h - 0.5, z)))
	return out
