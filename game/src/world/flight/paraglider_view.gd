class_name ParagliderView
extends Node3D
## Rendu du parapente : voile 3D déformée selon l'aérodynamique, suspentes,
## freins, pilote dans sa sellette. Lit l'état de Paraglider (simulation) et
## interpole entre deux ticks.
##
## La voile est reconstruite à chaque image (≈ 730 sommets) à partir de :
##   - la géométrie de l'arc et la corde du modèle physique ;
##   - un profil d'aile (extrados, intrados) le long de la corde ;
##   - le gonflage de chaque panneau (fermeture : le bord d'attaque se replie) ;
##   - le braquage des freins (le bord de fuite s'abaisse).

const SPAN_STATIONS := 33     ## Coupes le long de l'envergure (32 « caissons » visibles)
const PROFILE_POINTS := 11    ## Points par face le long de la corde

var pg: Paraglider
var canopy_mesh := ArrayMesh.new()
var canopy_instance := MeshInstance3D.new()
var lines_mesh := ImmediateMesh.new()
var lines_instance := MeshInstance3D.new()
var pilot_root := Node3D.new()
var seated: Node3D
var standing: Node3D

var _prev_pilot := Transform3D.IDENTITY
var _prev_canopy := Transform3D.IDENTITY
var _cur_pilot := Transform3D.IDENTITY
var _cur_canopy := Transform3D.IDENTITY
var _chord_k: float = 1.0
var _colors := PackedColorArray()


func setup(p: Paraglider) -> void:
	pg = p
	var i_mid := Paraglider.PANELS / 2
	_chord_k = pg.panel_chord[i_mid] / sqrt(1.0 - 0.82 * pg.panel_eta[i_mid] * pg.panel_eta[i_mid])
	var mat := StandardMaterial3D.new()
	mat.vertex_color_use_as_albedo = true
	mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	mat.roughness = 0.7
	canopy_instance.mesh = canopy_mesh
	canopy_instance.material_override = mat
	canopy_instance.extra_cull_margin = 16.0
	add_child(canopy_instance)
	var lmat := StandardMaterial3D.new()
	lmat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	lmat.albedo_color = Color(0.12, 0.12, 0.14)
	lines_instance.mesh = lines_mesh
	lines_instance.material_override = lmat
	lines_instance.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	lines_instance.extra_cull_margin = 16.0
	add_child(lines_instance)
	add_child(pilot_root)
	_build_pilot()
	_build_colors()
	snap()


## Couleurs de la Windastur Bio : orange, bouts blancs, bande bleue au centre.
func _build_colors() -> void:
	_colors.resize(SPAN_STATIONS)
	for s in SPAN_STATIONS:
		var eta := -1.0 + 2.0 * s / (SPAN_STATIONS - 1)
		var c := Color(0.98, 0.42, 0.08)
		if absf(eta) > 0.78:
			c = Color(0.95, 0.95, 0.93)
		elif absf(eta) < 0.12:
			c = Color(0.1, 0.25, 0.6)
		# Coutures entre caissons : légère alternance de teinte.
		if s % 2 == 1:
			c = c.darkened(0.08)
		_colors[s] = c


func snap() -> void:
	_read_state()
	_prev_pilot = _cur_pilot
	_prev_canopy = _cur_canopy


## Appelé AVANT chaque tick de simulation.
func before_tick() -> void:
	_prev_pilot = _cur_pilot
	_prev_canopy = _cur_canopy


func after_tick() -> void:
	_read_state()


func _read_state() -> void:
	_cur_pilot = Transform3D(Basis(pg.pilot.orientation), pg.pilot_world_position())
	if pg.state == Paraglider.State.INFLATING or pg.state == Paraglider.State.ABORTED:
		_cur_canopy = pg.inflation_canopy_transform()
	else:
		_cur_canopy = Transform3D(Basis(pg.canopy.orientation), pg.canopy_world_position())


func pilot_transform() -> Transform3D:
	return _prev_pilot.interpolate_with(_cur_pilot, SimClock.alpha)


func _process(_delta: float) -> void:
	if pg == null or not visible:
		return
	var a := SimClock.alpha
	var tp := _prev_pilot.interpolate_with(_cur_pilot, a)
	var tc := _prev_canopy.interpolate_with(_cur_canopy, a)
	pilot_root.global_transform = tp
	canopy_instance.global_transform = tc
	var flying := pg.state == Paraglider.State.FLYING
	seated.visible = flying
	standing.visible = not flying
	_build_canopy()
	_draw_lines(tp, tc)


# --- Voile ---------------------------------------------------------------------

func _station_value(arr: Array, eta: float) -> float:
	var f := clampf((eta + 1.0) * 0.5 * Paraglider.PANELS - 0.5, 0.0, Paraglider.PANELS - 1.0)
	var i := int(f)
	var j := mini(i + 1, Paraglider.PANELS - 1)
	return lerpf(arr[i], arr[j], f - i)


func _build_canopy() -> void:
	var on_ground := pg.state == Paraglider.State.INFLATING or pg.state == Paraglider.State.ABORTED or pg.state == Paraglider.State.LANDED or pg.state == Paraglider.State.CRASHED
	var ground_fold := 0.0
	if pg.state == Paraglider.State.INFLATING:
		ground_fold = 1.0 - smoothstep(0.2, 1.0, pg.inflation_angle)
	elif on_ground:
		ground_fold = 0.85
	var verts := PackedVector3Array()
	var normals := PackedVector3Array()
	var colors := PackedColorArray()
	var idx := PackedInt32Array()
	var ring := PROFILE_POINTS * 2
	for s in SPAN_STATIONS:
		var eta := -1.0 + 2.0 * s / (SPAN_STATIONS - 1)
		var ang := eta * pg.arc_half_angle * (1.0 - 0.6 * ground_fold)
		var radius := pg.arc_radius / (1.0 - 0.6 * ground_fold) if ground_fold > 0.0 else pg.arc_radius
		var chord := _chord_k * sqrt(maxf(1.0 - 0.82 * eta * eta, 0.05))
		var infl := _station_value(pg.panel_inflation, eta) if not on_ground else 1.0
		infl = minf(infl, 1.0 - 0.7 * ground_fold)
		var brake := 0.0
		var w := pow(clampf((absf(eta) - 0.1) / 0.85, 0.0, 1.0), 0.7)
		brake = (pg.brake_left if eta < 0.0 else pg.brake_right) * w
		var n := Vector3(sin(ang), cos(ang), 0.0)
		# Au sol, la voile s'aplatit (arc plus ouvert) en gardant son sommet en place.
		var center := pg.arc_center + Vector3(sin(ang) * radius, cos(ang) * radius - (radius - pg.arc_radius), 0.0)
		var thick := 0.14 * chord * (0.25 + 0.75 * infl)
		var collapse := 1.0 - infl
		for face in 2:
			for k in PROFILE_POINTS:
				var x := float(k) / (PROFILE_POINTS - 1)  # 0 = bord d'attaque, 1 = bord de fuite
				if face == 1:
					x = 1.0 - x
				var shape := 2.9 * sqrt(x) * (1.0 - x) * (1.0 - 0.3 * x)  # épaisseur du profil
				var camber := 0.06 * chord * sin(PI * x)
				var y := camber + (thick * shape * 0.5 if face == 0 else -thick * shape * 0.25)
				var z := (x - 0.5) * chord  # −z = avant
				# Freins : le bord de fuite s'abaisse.
				if x > 0.7:
					var t := (x - 0.7) / 0.3
					var d := brake * 0.55 * t * t
					y -= d * chord
					z -= d * chord * 0.2
				# Fermeture : l'avant du profil se replie sous l'aile.
				if collapse > 0.02 and x < 0.65:
					var pivot := 0.65
					var rot := collapse * 2.4 * (pivot - x) / pivot
					var dz := (x - pivot) * chord
					var nz := dz * cos(rot)
					var ny := y - dz * sin(rot) * 0.9
					z = pivot * chord - 0.5 * chord + nz
					y = ny * (1.0 - 0.5 * collapse)
				verts.append(center + n * y + Vector3(0.0, 0.0, z))
				normals.append(n if face == 0 else -n)
				colors.append(_colors[s] if face == 0 else _colors[s].darkened(0.25))
		if s > 0:
			var b0 := (s - 1) * ring
			var b1 := s * ring
			for k in ring - 1:
				idx.append_array([b0 + k, b1 + k, b0 + k + 1, b0 + k + 1, b1 + k, b1 + k + 1])
	var arrays := []
	arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX] = verts
	arrays[Mesh.ARRAY_NORMAL] = normals
	arrays[Mesh.ARRAY_COLOR] = colors
	arrays[Mesh.ARRAY_INDEX] = idx
	canopy_mesh.clear_surfaces()
	canopy_mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)


# --- Suspentes -------------------------------------------------------------------

## Suspentage simplifié mais lisible : par côté, 4 rangées (A, B, C, D) de
## 5 attaches qui se rejoignent en « cascades » puis sur les élévateurs.
func _draw_lines(tp: Transform3D, tc: Transform3D) -> void:
	lines_mesh.clear_surfaces()
	if pg.state == Paraglider.State.INFLATING and pg.inflation_angle < 0.15:
		return
	lines_mesh.surface_begin(Mesh.PRIMITIVE_LINES)
	var inv := global_transform.affine_inverse()
	for side: float in [-1.0, 1.0]:
		var carab := tp * Vector3(0.21 * side, 0.42, 0.0)
		var riser_top := tp * Vector3(0.21 * side, 0.95, -0.05)
		lines_mesh.surface_add_vertex(inv * carab)
		lines_mesh.surface_add_vertex(inv * riser_top)
		for row in 4:
			var xr: float = [0.08, 0.32, 0.58, 0.82][row]
			var cascade := tc * (pg.arc_center + Vector3(pg.arc_radius * 0.5 * side * 0.35, pg.arc_radius * 0.55, (xr - 0.5) * pg.spec.root_chord * 0.6))
			lines_mesh.surface_add_vertex(inv * riser_top)
			lines_mesh.surface_add_vertex(inv * cascade)
			for k in 5:
				var eta := side * (0.08 + 0.2 * k)
				var ang := eta * pg.arc_half_angle
				var chord := _chord_k * sqrt(maxf(1.0 - 0.82 * eta * eta, 0.05))
				var p := pg.arc_center + Vector3(sin(ang), cos(ang), 0.0) * (pg.arc_radius - 0.04 * chord) + Vector3(0.0, 0.0, (xr - 0.5) * chord)
				lines_mesh.surface_add_vertex(inv * cascade)
				lines_mesh.surface_add_vertex(inv * (tc * p))
		# Ligne de frein : bord de fuite extérieur → poignée.
		var hand := tp * Vector3(0.3 * side, 1.05 - 0.45 * (pg.brake_left if side < 0 else pg.brake_right), -0.15)
		var te := tc * (pg.arc_center + Vector3(sin(side * 0.7 * pg.arc_half_angle), cos(side * 0.7 * pg.arc_half_angle), 0.0) * pg.arc_radius + Vector3(0, 0, pg.spec.root_chord * 0.35))
		lines_mesh.surface_add_vertex(inv * hand)
		lines_mesh.surface_add_vertex(inv * te)
	lines_mesh.surface_end()


# --- Pilote ----------------------------------------------------------------------

func _build_pilot() -> void:
	var jacket := HikerView._mat(Color(0.1, 0.45, 0.75))
	var dark := HikerView._mat(Color(0.18, 0.18, 0.2))
	var helmet := HikerView._mat(Color(0.95, 0.85, 0.1))
	var harness := HikerView._mat(Color(0.25, 0.25, 0.28))
	# Assis dans la sellette (en vol).
	seated = Node3D.new()
	pilot_root.add_child(seated)
	_part(seated, HikerView._box(Vector3(0.5, 0.25, 0.75)), harness, Vector3(0, -0.05, 0.05), Vector3(0, 0, 0))
	_part(seated, HikerView._capsule(0.2, 0.7), jacket, Vector3(0, 0.3, 0.12), Vector3(-0.35, 0, 0))
	_part(seated, HikerView._sphere(0.15), helmet, Vector3(0, 0.75, 0.2), Vector3.ZERO)
	_part(seated, HikerView._capsule(0.08, 0.9), dark, Vector3(-0.1, -0.15, -0.5), Vector3(-1.2, 0, 0))
	_part(seated, HikerView._capsule(0.08, 0.9), dark, Vector3(0.1, -0.15, -0.5), Vector3(-1.2, 0, 0))
	for side: float in [-1.0, 1.0]:
		_part(seated, HikerView._capsule(0.06, 0.6), jacket, Vector3(0.28 * side, 0.65, 0.0), Vector3(0.15, 0, 0.25 * side))
	# Debout (gonflage, course, atterrissage).
	standing = Node3D.new()
	pilot_root.add_child(standing)
	_part(standing, HikerView._capsule(0.22, 0.75), jacket, Vector3(0, 0.35, 0), Vector3.ZERO)
	_part(standing, HikerView._sphere(0.15), helmet, Vector3(0, 0.87, 0), Vector3.ZERO)
	_part(standing, HikerView._box(Vector3(0.45, 0.55, 0.35)), harness, Vector3(0, 0.25, 0.28), Vector3.ZERO)
	_part(standing, HikerView._capsule(0.08, 0.9), dark, Vector3(-0.1, -0.5, 0), Vector3.ZERO)
	_part(standing, HikerView._capsule(0.08, 0.9), dark, Vector3(0.1, -0.5, 0), Vector3.ZERO)


func _part(parent: Node3D, mesh: Mesh, mat: Material, pos: Vector3, rot: Vector3) -> void:
	var mi := MeshInstance3D.new()
	mi.mesh = mesh
	mi.material_override = mat
	mi.position = pos
	mi.rotation = rot
	parent.add_child(mi)
