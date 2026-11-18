class_name Heightfield
extends RefCounted
## Grille d'altitudes régulière (MNT) d'une région : la « vérité terrain »
## partagée par la simulation (marche, plus tard vol et brises de pente) et
## par le rendu (maillage des tuiles).
##
## Format sur disque (identique pour sites réels et fictifs) :
##   heights.f32  : n × n flottants 32 bits little-endian, ligne par ligne (z puis x)
##   region.json  : {"origin_x", "origin_z", "spacing", "n", ...}
##
## Interpolation « exacte au triangle » : chaque cellule est coupée en deux
## triangles (a,b,c) et (b,d,c), EXACTEMENT comme le maillage affiché. Ainsi
## les pieds du randonneur touchent toujours le sol visible.
##
##   a(i,j) ──── b(i+1,j)
##     │       ╱  │
##     │    ╱     │
##   c(i,j+1) ── d(i+1,j+1)

var origin_x: float = 0.0   ## Coordonnée x du point (0, 0)
var origin_z: float = 0.0
var spacing: float = 25.0   ## Pas de la grille (m)
var n: int = 0              ## Nombre de points par côté
var data := PackedFloat32Array()


static func from_arrays(p_origin_x: float, p_origin_z: float, p_spacing: float, p_n: int, p_data: PackedFloat32Array) -> Heightfield:
	var hf := Heightfield.new()
	hf.origin_x = p_origin_x
	hf.origin_z = p_origin_z
	hf.spacing = p_spacing
	hf.n = p_n
	hf.data = p_data
	return hf


## Charge une grille depuis un fichier .f32 et ses métadonnées
## (dictionnaire avec origin_x, origin_z, spacing, n).
static func load_file(path: String, meta: Dictionary) -> Heightfield:
	var bytes := FileAccess.get_file_as_bytes(path)
	var hf := from_arrays(meta["origin_x"], meta["origin_z"], meta["spacing"], int(meta["n"]), bytes.to_float32_array())
	assert(hf.data.size() == hf.n * hf.n, path + " : taille incohérente")
	return hf


func size_m() -> float:
	return (n - 1) * spacing


func h_index(i: int, j: int) -> float:
	return data[clampi(j, 0, n - 1) * n + clampi(i, 0, n - 1)]


func contains(x: float, z: float, margin: float = 0.0) -> bool:
	var s := size_m()
	return x >= origin_x + margin and z >= origin_z + margin and x <= origin_x + s - margin and z <= origin_z + s - margin


func height_at(x: float, z: float) -> float:
	var fx := clampf((x - origin_x) / spacing, 0.0, n - 1.0001)
	var fz := clampf((z - origin_z) / spacing, 0.0, n - 1.0001)
	var i := int(fx)
	var j := int(fz)
	var u := fx - i
	var v := fz - j
	var a := data[j * n + i]
	var b := data[j * n + i + 1]
	var c := data[(j + 1) * n + i]
	if u + v <= 1.0:
		return a + (b - a) * u + (c - a) * v
	var d := data[(j + 1) * n + i + 1]
	return d + (c - d) * (1.0 - u) + (b - d) * (1.0 - v)


## Pente du triangle sous (x, z) : (dh/dx, dh/dz), sans unité (1.0 = 45°).
func gradient(x: float, z: float) -> Vector2:
	var fx := clampf((x - origin_x) / spacing, 0.0, n - 1.0001)
	var fz := clampf((z - origin_z) / spacing, 0.0, n - 1.0001)
	var i := int(fx)
	var j := int(fz)
	var u := fx - i
	var v := fz - j
	var a := data[j * n + i]
	var b := data[j * n + i + 1]
	var c := data[(j + 1) * n + i]
	if u + v <= 1.0:
		return Vector2(b - a, c - a) / spacing
	var d := data[(j + 1) * n + i + 1]
	return Vector2(d - c, d - b) / spacing


## Normale lissée au point de grille (différences centrées) : pour l'éclairage.
func normal_index(i: int, j: int) -> Vector3:
	var hl := h_index(i - 1, j)
	var hr := h_index(i + 1, j)
	var hu := h_index(i, j - 1)
	var hd := h_index(i, j + 1)
	return Vector3(hl - hr, 2.0 * spacing, hu - hd).normalized()
