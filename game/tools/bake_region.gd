extends SceneTree
## Outil de cuisson d'une région (lancé par tools/bake_region.sh, sans fenêtre).
##
## Produit dans res://data/regions/<id>/ :
##   heights.f32  — altitudes (Heightfield)
##   region.json  — métadonnées + points d'intérêt + sentiers balisés
##   map.webp     — carte topographique ombrée (fond de la carte en jeu)
##
## Pourquoi « cuire » ? Calculer 923 521 altitudes et tracer les sentiers prend
## quelques secondes sur Mac mais beaucoup plus dans un navigateur. On le fait
## une fois ici ; le jeu ne fait que lire le résultat. Les futurs sites réels
## (MNT Copernicus) produiront exactement les mêmes fichiers.

const OUT_ROOT := "res://data/regions/"
## Grille de recherche des sentiers : 1 nœud tous les 50 m.
const PATH_STEP := 2
## Pente maximale franchissable par un sentier (1.0 = 45°).
const TRAIL_MAX_SLOPE := 0.85

var gen := RegionGenerator.new()
var hf: Heightfield


func _initialize() -> void:
	var t0 := Time.get_ticks_msec()
	var dir := OUT_ROOT + RegionGenerator.ID
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(dir))

	_bake_heights()
	print("Altitudes : %d × %d points (%d ms)" % [hf.n, hf.n, Time.get_ticks_msec() - t0])

	var pois := _place_pois()
	var trails := _trace_trails(pois)
	_write_json(dir, pois, trails)
	_write_heights(dir)
	_write_map(dir)
	_write_far(dir)
	_write_forest(dir, pois, trails)
	print("Cuisson terminée en %.1f s → %s" % [(Time.get_ticks_msec() - t0) / 1000.0, dir])
	quit(0)


func _bake_heights() -> void:
	var n := int(RegionGenerator.SIZE_M / RegionGenerator.SPACING_M) + 1
	var half := RegionGenerator.SIZE_M * 0.5
	var data := PackedFloat32Array()
	data.resize(n * n)
	for j in n:
		for i in n:
			data[j * n + i] = gen.height_at(i * RegionGenerator.SPACING_M - half, j * RegionGenerator.SPACING_M - half)
	hf = Heightfield.from_arrays(-half, -half, RegionGenerator.SPACING_M, n, data)


# --- Points d'intérêt ---------------------------------------------------------

func _place_pois() -> Array[Dictionary]:
	var out: Array[Dictionary] = []
	for seed_poi in gen.poi_seeds():
		var p := seed_poi.duplicate()
		match p["type"]:
			"summit":
				_snap_to_summit(p)
			"takeoff":
				_snap_to_takeoff(p)
		if p.get("shore", false):
			_snap_to_shore(p)
		p["y"] = snappedf(hf.height_at(p["x"], p["z"]), 0.1)
		if p["y"] < RegionGenerator.LAKE_LEVEL + 2.0:
			push_error("POI sous l'eau : " + str(p["id"]))
		p["x"] = snappedf(p["x"], 0.1)
		p["z"] = snappedf(p["z"], 0.1)
		print("  %-28s %-8s alt %4d m" % [p["name"], p["type"], int(p["y"])])
		out.append(p)
	return out


## Monte vers le point le plus haut dans un rayon donné.
func _snap_to_summit(p: Dictionary) -> void:
	var best := Vector2(p["x"], p["z"])
	var best_h := -INF
	var r: float = p.get("radius", 1500.0)
	var step := 50.0
	var x := -r
	while x <= r:
		var z := -r
		while z <= r:
			var q := Vector2(p["x"] + x, p["z"] + z)
			if Vector2(x, z).length() <= r and hf.contains(q.x, q.y, 500.0):
				var h := hf.height_at(q.x, q.y)
				if h > best_h:
					best_h = h
					best = q
			z += step
		x += step
	p["x"] = best.x
	p["z"] = best.y


## Cherche une vraie pente de décollage : 17-32°, face à la vallée,
## altitude la plus proche de la cible, dans un rayon de 1,5 km.
func _snap_to_takeoff(p: Dictionary) -> void:
	var target: float = p["alt"]
	var best := Vector2(p["x"], p["z"])
	var best_score := INF
	var step := 25.0
	var r := 1500.0
	var x := -r
	while x <= r:
		var z := -r
		while z <= r:
			var q := Vector2(p["x"] + x, p["z"] + z)
			if hf.contains(q.x, q.y, 500.0):
				var g := _smooth_gradient(q)
				var slope := g.length()
				if slope > 0.31 and slope < 0.62:  # 17° à 32°
					# La pente descend vers -g : elle doit pointer vers l'axe de la vallée.
					var to_valley := signf(gen.valley_center_z(q.x) - q.y)
					var facing := (-g.normalized()).y * to_valley
					if facing > 0.5:
						var score := absf(hf.height_at(q.x, q.y) - target) + Vector2(x, z).length() * 0.05
						if score < best_score:
							best_score = score
							best = q
			z += step
		x += step
	if best_score == INF:
		push_warning("Aucune pente de décollage trouvée pour " + str(p["id"]))
	p["x"] = best.x
	p["z"] = best.y
	# Orientation de la pente (cap de la ligne de plus grande pente, en degrés, 0 = nord).
	var g2 := _smooth_gradient(best)
	var down := -g2.normalized()
	p["heading_deg"] = snappedf(fposmod(rad_to_deg(atan2(down.x, -down.y)), 360.0), 1.0)
	p["slope_deg"] = snappedf(rad_to_deg(atan(g2.length())), 0.1)


## Au bord du lac : point le plus proche, 3 à 12 m au-dessus de l'eau, presque plat.
func _snap_to_shore(p: Dictionary) -> void:
	var best := Vector2(p["x"], p["z"])
	var best_d := INF
	var r := 2500.0
	var x := -r
	while x <= r:
		var z := -r
		while z <= r:
			var q := Vector2(p["x"] + x, p["z"] + z)
			var dh := hf.height_at(q.x, q.y) - RegionGenerator.LAKE_LEVEL
			if dh > 3.0 and dh < 12.0 and _smooth_gradient(q).length() < 0.08:
				var dd := Vector2(x, z).length()
				if dd < best_d:
					best_d = dd
					best = q
			z += 25.0
		x += 25.0
	p["x"] = best.x
	p["z"] = best.y
	p.erase("shore")


## Pente moyennée sur ±50 m : ignore les petites bosses.
func _smooth_gradient(q: Vector2) -> Vector2:
	var e := 50.0
	return Vector2(
		hf.height_at(q.x + e, q.y) - hf.height_at(q.x - e, q.y),
		hf.height_at(q.x, q.y + e) - hf.height_at(q.x, q.y - e)) / (2.0 * e)


# --- Sentiers -----------------------------------------------------------------

func _trace_trails(pois: Array[Dictionary]) -> Array[Dictionary]:
	var by_id := {}
	for p in pois:
		by_id[p["id"]] = p
	var gn := (hf.n - 1) / PATH_STEP + 1
	var astar := AStarGrid2D.new()
	astar.region = Rect2i(0, 0, gn, gn)
	astar.diagonal_mode = AStarGrid2D.DIAGONAL_MODE_ALWAYS
	astar.default_compute_heuristic = AStarGrid2D.HEURISTIC_OCTILE
	astar.default_estimate_heuristic = AStarGrid2D.HEURISTIC_OCTILE
	astar.update()
	for gj in gn:
		for gi in gn:
			var i := gi * PATH_STEP
			var j := gj * PATH_STEP
			var h := hf.h_index(i, j)
			var s := Vector2(hf.h_index(i + 1, j) - hf.h_index(i - 1, j), hf.h_index(i, j + 1) - hf.h_index(i, j - 1)).length() / (2.0 * hf.spacing)
			var cell := Vector2i(gi, gj)
			if h < RegionGenerator.LAKE_LEVEL + 1.0 or s > TRAIL_MAX_SLOPE or gi < 4 or gj < 4 or gi > gn - 5 or gj > gn - 5:
				astar.set_point_solid(cell, true)
			else:
				# Les pentes coûtent cher : le sentier contourne et zigzague.
				astar.set_point_weight_scale(cell, 1.0 + 40.0 * s * s)

	var out: Array[Dictionary] = []
	for link in gen.trail_links():
		var a: Dictionary = by_id[link["from"]]
		var b: Dictionary = by_id[link["to"]]
		var ca := _to_cell(a, gn)
		var cb := _to_cell(b, gn)
		# Les derniers mètres vers un sommet sont raides : on autorise
		# le passage (coût élevé) dans un rayon de 300 m autour des extrémités.
		for c in [ca, cb]:
			for dj in range(-6, 7):
				for di in range(-6, 7):
					var cc: Vector2i = c + Vector2i(di, dj)
					if astar.is_in_boundsv(cc) and Vector2(di, dj).length() <= 6.0 and astar.is_point_solid(cc):
						if hf.h_index(cc.x * PATH_STEP, cc.y * PATH_STEP) >= RegionGenerator.LAKE_LEVEL + 1.0:
							astar.set_point_solid(cc, false)
							astar.set_point_weight_scale(cc, 60.0)
		var cells := astar.get_id_path(ca, cb)
		if cells.is_empty():
			push_error("Sentier impossible : " + str(link["id"]))
			continue
		var pts := PackedVector2Array()
		pts.append(Vector2(a["x"], a["z"]))
		for c in cells.slice(1, cells.size() - 1):
			pts.append(Vector2(hf.origin_x + c.x * PATH_STEP * hf.spacing, hf.origin_z + c.y * PATH_STEP * hf.spacing))
		pts.append(Vector2(b["x"], b["z"]))
		pts = _resample(_chaikin(_chaikin(pts)), 20.0)
		var stats := _trail_stats(pts)
		var flat := []
		for p in pts:
			flat.append(snappedf(p.x, 0.1))
			flat.append(snappedf(p.y, 0.1))
		var t := link.duplicate()
		t["points"] = flat
		t["length_m"] = roundi(stats.x)
		t["ascent_m"] = roundi(stats.y)
		t["descent_m"] = roundi(stats.z)
		print("  sentier %-28s %5.1f km  D+ %4d m  D- %4d m" % [t["name"], stats.x / 1000.0, stats.y, stats.z])
		out.append(t)
	return out


func _to_cell(p: Dictionary, gn: int) -> Vector2i:
	return Vector2i(
		clampi(roundi((p["x"] - hf.origin_x) / (hf.spacing * PATH_STEP)), 0, gn - 1),
		clampi(roundi((p["z"] - hf.origin_z) / (hf.spacing * PATH_STEP)), 0, gn - 1))


## Lissage de Chaikin : coupe les coins de la ligne brisée de la grille.
func _chaikin(pts: PackedVector2Array) -> PackedVector2Array:
	var out := PackedVector2Array([pts[0]])
	for k in pts.size() - 1:
		out.append(pts[k].lerp(pts[k + 1], 0.25))
		out.append(pts[k].lerp(pts[k + 1], 0.75))
	out.append(pts[pts.size() - 1])
	return out


## Rééchantillonne la ligne à pas constant.
func _resample(pts: PackedVector2Array, step: float) -> PackedVector2Array:
	var out := PackedVector2Array([pts[0]])
	var carry := 0.0
	for k in pts.size() - 1:
		var a := pts[k]
		var b := pts[k + 1]
		var seg := a.distance_to(b)
		var t := step - carry
		while t <= seg:
			out.append(a.lerp(b, t / seg))
			t += step
		carry = seg - (t - step)
	if out[out.size() - 1].distance_to(pts[pts.size() - 1]) > 1.0:
		out.append(pts[pts.size() - 1])
	return out


func _trail_stats(pts: PackedVector2Array) -> Vector3:
	var length := 0.0
	var up := 0.0
	var down := 0.0
	for k in pts.size() - 1:
		length += pts[k].distance_to(pts[k + 1])
		var dh := hf.height_at(pts[k + 1].x, pts[k + 1].y) - hf.height_at(pts[k].x, pts[k].y)
		if dh > 0.0:
			up += dh
		else:
			down -= dh
	return Vector3(length, up, down)


# --- Décor lointain ----------------------------------------------------------

## Relief autour de la région (±48 km, maille 400 m) : on ne marche pas
## dedans, mais on le voit à l'horizon et on pourra y voler.
const FAR_SPACING := 400.0
const FAR_HALF := 48000.0

func _write_far(dir: String) -> void:
	var n := int(2.0 * FAR_HALF / FAR_SPACING) + 1
	var data := PackedFloat32Array()
	data.resize(n * n)
	for j in n:
		for i in n:
			data[j * n + i] = gen.height_at(i * FAR_SPACING - FAR_HALF, j * FAR_SPACING - FAR_HALF)
	var f := FileAccess.open(dir + "/far.f32", FileAccess.WRITE)
	f.store_buffer(data.to_byte_array())


# --- Masque de forêt -----------------------------------------------------------

## Densité de forêt 0..255 par cellule de 25 m (fichier brut forest.u8).
## Utilisé par le shader (sol sombre vu du ciel) ET par le placement des arbres :
## les deux sont donc toujours d'accord. Clairières autour des villages,
## décollages et atterrissages ; couloir dégagé le long des sentiers.
func _write_forest(dir: String, pois: Array[Dictionary], trails: Array[Dictionary]) -> void:
	var noise := FastNoiseLite.new()
	noise.seed = RegionGenerator.SEED + 11
	noise.frequency = 0.0007
	noise.fractal_octaves = 3
	var n := hf.n
	var mask := PackedByteArray()
	mask.resize(n * n)
	for j in n:
		for i in n:
			var x := hf.origin_x + i * hf.spacing
			var z := hf.origin_z + j * hf.spacing
			var d := clampf((noise.get_noise_2d(x, z) + 0.15) * 2.2, 0.0, 1.0)
			mask[j * n + i] = int(d * 255.0)
	# Clairières.
	for p in pois:
		var r: float = {"village": 350.0, "landing": 250.0, "takeoff": 120.0, "summit": 0.0}[p["type"]]
		_clear_disc(mask, p["x"], p["z"], r)
	# Couloirs des sentiers.
	for t in trails:
		var flat: Array = t["points"]
		for k in range(0, flat.size(), 2):
			_clear_disc(mask, flat[k], flat[k + 1], 18.0)
	var f := FileAccess.open(dir + "/forest.u8", FileAccess.WRITE)
	f.store_buffer(mask)


func _clear_disc(mask: PackedByteArray, x: float, z: float, r: float) -> void:
	var n := hf.n
	var ci := roundi((x - hf.origin_x) / hf.spacing)
	var cj := roundi((z - hf.origin_z) / hf.spacing)
	var rc := ceili(r / hf.spacing)
	for dj in range(-rc, rc + 1):
		for di in range(-rc, rc + 1):
			var i := ci + di
			var j := cj + dj
			if i < 0 or j < 0 or i >= n or j >= n:
				continue
			var dist := Vector2(hf.origin_x + i * hf.spacing - x, hf.origin_z + j * hf.spacing - z).length()
			if dist <= r:
				mask[j * n + i] = 0


# --- Écriture -----------------------------------------------------------------

func _write_json(dir: String, pois: Array[Dictionary], trails: Array[Dictionary]) -> void:
	var meta := {
		"format": 1,
		"id": RegionGenerator.ID,
		"name": RegionGenerator.NAME,
		"origin_x": hf.origin_x,
		"origin_z": hf.origin_z,
		"spacing": hf.spacing,
		"n": hf.n,
		"lake_level": RegionGenerator.LAKE_LEVEL,
		"source": "procedural seed %d" % RegionGenerator.SEED,
		"far": {"origin_x": -FAR_HALF, "origin_z": -FAR_HALF, "spacing": FAR_SPACING, "n": int(2.0 * FAR_HALF / FAR_SPACING) + 1},
		"pois": pois,
		"trails": trails,
	}
	var f := FileAccess.open(dir + "/region.json", FileAccess.WRITE)
	f.store_string(JSON.stringify(meta, "\t"))


func _write_heights(dir: String) -> void:
	var f := FileAccess.open(dir + "/heights.f32", FileAccess.WRITE)
	f.store_buffer(hf.data.to_byte_array())


## Carte : teintes hypsométriques + ombrage du relief (soleil au nord-ouest).
func _write_map(dir: String) -> void:
	var size := hf.n - 1
	var img := Image.create(size, size, false, Image.FORMAT_RGB8)
	var light := Vector3(-1.0, 1.4, -1.0).normalized()
	for j in size:
		for i in size:
			var h := hf.h_index(i, j)
			var c: Color
			if h < RegionGenerator.LAKE_LEVEL:
				c = Color(0.55, 0.72, 0.86)
			else:
				var nrm := hf.normal_index(i, j)
				var shade := clampf(nrm.dot(light), 0.0, 1.0)
				c = _hypso(h).darkened(0.55 * (1.0 - shade)).lightened(0.12 * shade)
			img.set_pixel(i, j, c)
	img.save_webp(ProjectSettings.globalize_path(dir + "/map.webp"), true, 0.9)


func _hypso(h: float) -> Color:
	var stops := [[450.0, Color(0.62, 0.74, 0.50)], [900.0, Color(0.72, 0.78, 0.52)], [1500.0, Color(0.80, 0.74, 0.55)],
		[2100.0, Color(0.70, 0.62, 0.52)], [2500.0, Color(0.85, 0.85, 0.85)], [3200.0, Color(1, 1, 1)]]
	for k in stops.size() - 1:
		if h <= stops[k + 1][0]:
			return (stops[k][1] as Color).lerp(stops[k + 1][1], inverse_lerp(stops[k][0], stops[k + 1][0], h))
	return Color.WHITE
