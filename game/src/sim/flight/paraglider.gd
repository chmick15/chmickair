class_name Paraglider
extends RefCounted
## Modèle de vol du parapente (simulation pure, pas fixe, déterministe).
##
## DEUX CORPS RIGIDES reliés par le suspentage :
##   - la VOILE : 8 panneaux répartis sur l'arc ; chacun calcule sa propre
##     incidence avec la vitesse locale (translation + rotation + vent),
##     donc roulis, lacet, virages, décrochage asymétrique… émergent seuls ;
##   - le PILOTE dans sa sellette : poids, traînée, déplacement latéral (sellette).
## Le SUSPENTAGE = 6 contraintes de distance « unilatérales » (une suspente
## tire mais ne pousse pas) : en fermeture frontale, les suspentes se
## détendent et le pilote tombe réellement sous la voile.
##
## Intégration XPBD (Müller et al. 2020) : à chaque sous-pas, on intègre les
## forces, on corrige les positions pour respecter les suspentes, puis on
## déduit les vitesses. Stable même avec des suspentes très raides.

const SUBSTEPS := 5
const PANELS := 8
const G := 9.81
const ORIGIN_RECENTER := 0.5    ## Recentrage de l origine flottante (m) : quasi à chaque pas
## Surface de traînée pilote + sellette + suspentes (m²). Les ~300 m de
## suspentes comptent pour près de la moitié !
const PILOT_CDA := 0.62
## Amortissement du balancement voile/pilote (N par m/s), voir _apply_forces.
const PENDULUM_DAMPING := 45.0
## Déplacement latéral maximal du centre de gravité par la sellette (m).
const WEIGHT_SHIFT_M := 0.20
const BRAKE_RATE := 2.5      ## Course de frein par seconde (main)
const SPEEDBAR_RATE := 1.0   ## Course d'accélérateur par seconde (pied)

enum State { INFLATING, GROUND, FLYING, LANDED, CRASHED, ABORTED }

signal state_changed(state: State)

var spec: WingSpec
var atmosphere: Atmosphere
var hf: Heightfield
var lake_level: float = -1000.0

# --- Commandes (0..1), posées par le contrôleur avant chaque tick ---
## Positions DEMANDÉES. Les positions réelles (brake_left…) les suivent à
## vitesse limitée : une main parcourt toute la course des freins en ~0,4 s,
## un pied pousse l'accélérateur en ~1 s.
var cmd_brake_left: float = 0.0
var cmd_brake_right: float = 0.0
var cmd_speedbar: float = 0.0
var brake_left: float = 0.0
var brake_right: float = 0.0
var speedbar: float = 0.0
var weight_shift: float = 0.0     ## −1 gauche … +1 droite
var run_input: float = 0.0        ## Course au sol (décollage), 0..1
var steer_input: float = 0.0      ## Rotation au sol pendant le gonflage
var big_ears: bool = false

# --- Réglages ---
var incidents_enabled: bool = true
## Assistance au décollage : pendant la course, le « pilote virtuel » freine
## quand la voile le dépasse et garde le cap de la course.
var launch_assist: bool = true
var pilot_mass: float = 81.0      ## Pilote + sellette + équipement (hors voile)

# --- État ---
var state: State = State.INFLATING
var canopy := SimRigidBody.new()
var pilot := SimRigidBody.new()
var origin_x: float = 0.0          ## Origine flottante (flottants 64 bits)
var origin_y: float = 0.0
var origin_z: float = 0.0
var time_s: float = 0.0
## Gonflage : angle de la voile (0 = au sol derrière, π/2 = au-dessus).
var inflation_angle: float = 0.0
var inflation_rate: float = 0.0
var inflation_heading: float = 0.0

# --- Géométrie (repère de la voile : x droite, y haut, −z avant) ---
var panel_pos: Array[Vector3] = []       ## Centre aérodynamique (¼ de corde)
var panel_normal: Array[Vector3] = []
var panel_span: Array[Vector3] = []
var panel_area: Array[float] = []
var panel_chord: Array[float] = []
var panel_eta: Array[float] = []         ## −1 (bout gauche) … +1 (bout droit)
var panel_inflation: Array[float] = []   ## 1 = gonflé, ~0 = fermé
var panel_alpha: Array[float] = []       ## Incidence locale (diagnostic, vue)
## Incidence filtrée (~0,15 s) : une fermeture demande que l'intrados se
## dégonfle, ce qui prend un instant ; un simple « coup » d'incidence ne suffit pas.
var panel_alpha_lp: Array[float] = []
var panel_force: Array[Vector3] = []     ## Force aéro (pour la vue)
var arc_radius: float = 5.0
var arc_half_angle: float = 1.1
var arc_center := Vector3.ZERO           ## Centre de l'arc, repère voile

## Suspentes : [point pilote (local), point voile (local), longueur de repos, est_une_A]
var lines: Array = []
var carabiner_local: Array[Vector3] = []
var feet_local := Vector3(0.0, -0.95, -0.15)

# --- Télémétrie ---
var airspeed: float = 0.0          ## m/s, au centre de la voile
var vario: float = 0.0             ## m/s, vitesse verticale du pilote
var ground_speed: float = 0.0
var g_load: float = 1.0
var bank_deg: float = 0.0
var pitch_deg: float = 0.0
var heading_deg: float = 0.0
var angle_of_attack_deg: float = 0.0
var touchdown_vz: float = 0.0
var touchdown_speed: float = 0.0   ## Vitesse sol au contact (m/s) : au-delà de ~7, on ne peut plus « courir » l'atterrissage
var feet_on_ground: bool = false
var collapsed_fraction: float = 0.0
var stalled: bool = false
var event_text: String = ""        ## Dernier événement (fermeture, décrochage…)

var _ground_timer: float = 0.0
var _flight_time: float = 0.0
var _assist_brake: float = 0.0   ## Frein ajouté par l'assistance au décollage
## Vent aux panneaux [0..PANELS-1], au centre de la voile [PANELS] et au
## pilote [PANELS+1], échantillonné une fois par tick (pas à chaque sous-pas :
## l'aérologie varie bien plus lentement que 600 Hz, et c'est 5× moins cher).
var _wind := PackedVector3Array()
var _air_timer: float = 0.0
var _line_tension: float = 0.0
var _line_pitch: float = INF


func _init(p_spec: WingSpec, p_hf: Heightfield, p_atmosphere: Atmosphere) -> void:
	spec = p_spec
	hf = p_hf
	atmosphere = p_atmosphere
	_build_geometry()


# =============================================================================
# Géométrie
# =============================================================================

func _build_geometry() -> void:
	# Arc : on cherche le demi-angle φ tel que portée projetée / portée à plat
	# = sin(φ)/φ (un arc de cercle de longueur flat_span).
	var ratio := spec.projected_span / spec.flat_span
	var phi := 1.0
	for i in 30:  # méthode de Newton
		var f := sin(phi) / phi - ratio
		var df := (phi * cos(phi) - sin(phi)) / (phi * phi)
		phi -= f / df
	arc_half_angle = phi
	arc_radius = spec.flat_span / (2.0 * phi)
	# Corde : répartition presque elliptique, normalisée sur la surface à plat.
	var raw: Array[float] = []
	var raw_sum := 0.0
	for i in PANELS:
		var eta := -1.0 + (i + 0.5) * 2.0 / PANELS
		var c := sqrt(maxf(1.0 - 0.82 * eta * eta, 0.05))
		raw.append(c)
		raw_sum += c
	var seg := spec.flat_span / PANELS
	var scale := spec.flat_area / (raw_sum * seg)
	var weighted := Vector3.ZERO
	var total_area := 0.0
	for i in PANELS:
		var eta := -1.0 + (i + 0.5) * 2.0 / PANELS
		var a := eta * arc_half_angle
		var chord := raw[i] * scale
		var area := chord * seg
		var p := Vector3(arc_radius * sin(a), arc_radius * cos(a), -chord * 0.25 + chord * 0.5 - chord * 0.5)
		panel_pos.append(p)
		panel_normal.append(Vector3(sin(a), cos(a), 0.0))
		panel_span.append(Vector3(cos(a), -sin(a), 0.0))
		panel_area.append(area)
		panel_chord.append(chord)
		panel_eta.append(eta)
		panel_inflation.append(1.0)
		panel_alpha.append(0.0)
		panel_alpha_lp.append(0.1)
		panel_force.append(Vector3.ZERO)
		weighted += p * area
		total_area += area
	# Origine du repère voile = centre de masse (≈ barycentre des surfaces).
	var cg := weighted / total_area
	arc_center = -cg
	for i in PANELS:
		panel_pos[i] -= cg
	# Masses : l'air enfermé dans les caissons bouge avec la voile (inertie)
	# mais ne pèse rien : c'est ce qui rend les abattées si caractéristiques.
	var air_volume := spec.flat_area * spec.mean_chord() * 0.13 * 0.65
	canopy.gravity_mass = spec.canopy_mass
	canopy.mass = spec.canopy_mass + 1.2 * air_volume + 2.5
	var inertia := Vector3.ZERO
	for i in PANELS:
		var m := canopy.mass * panel_area[i] / total_area
		var p := panel_pos[i]
		var c2 := panel_chord[i] * panel_chord[i] / 12.0
		inertia += m * Vector3(p.y * p.y + c2, p.x * p.x + c2, p.x * p.x + p.y * p.y)
	canopy.inertia = inertia
	pilot.mass = pilot_mass
	pilot.gravity_mass = pilot_mass
	pilot.inertia = Vector3(11.0, 9.0, 8.0)


## Points d'attache des suspentes et longueurs, pour une pose de repos où la
## voile est à line_length au-dessus des mousquetons, calée de trim_pitch.
func _build_lines() -> void:
	lines.clear()
	carabiner_local = [Vector3(-0.21, 0.42, 0.0), Vector3(0.21, 0.42, 0.0)]
	var groups := [[0.35, 0.12, true], [0.35, 0.78, false], [0.85, 0.15, true]]
	for side in [-1, 1]:
		var carab: Vector3 = carabiner_local[0 if side < 0 else 1]
		for grp in groups:
			var eta: float = grp[0] * side
			var a := eta * arc_half_angle
			var chord := spec.root_chord * sqrt(maxf(1.0 - 0.82 * eta * eta, 0.05))
			var thickness := chord * 0.13
			var arc_pt := arc_center + Vector3((arc_radius - thickness) * sin(a), (arc_radius - thickness) * cos(a), 0.0)
			var local := arc_pt + Vector3(0.0, 0.0, -chord * 0.5 + chord * grp[1])
			lines.append([carab, local, 0.0, grp[2]])
	_line_pitch = INF
	_update_line_lengths()


## Longueurs des suspentes pour un calage donné. L'accélérateur (qui pique
## la voile) et les freins (qui la cabrent) changent le calage de la voile : on
## calcule la longueur EXACTE de chaque suspente pour ce calage, sinon la
## géométrie serait incohérente et certaines suspentes se détendraient.
func _update_line_lengths() -> void:
	var pitch := -speedbar * spec.speedbar_pitch + (brake_left + brake_right) * 0.5 * spec.brake_pitch
	if absf(pitch - _line_pitch) < 1e-5:
		return
	_line_pitch = pitch
	var rest := _rest_canopy_transform(pitch)
	for ln in lines:
		ln[2] = (rest * (ln[1] as Vector3)).distance_to(ln[0])


## Pose de repos de la voile dans le repère du pilote.
func _rest_canopy_transform(extra_pitch: float = 0.0) -> Transform3D:
	var basis := Basis(Vector3.RIGHT, spec.trim_pitch + extra_pitch)
	var mid := Vector3(0.0, 0.42, 0.0)
	# Intrados central à line_length au-dessus des mousquetons.
	var center_lower := arc_center + Vector3(0.0, arc_radius - spec.root_chord * 0.13, 0.0)
	var pos := mid + Vector3(0.0, spec.line_length, 0.0) - basis * center_lower
	return Transform3D(basis, pos)


# =============================================================================
# Mises en situation
# =============================================================================

## Pilote debout au décollage, voile étalée derrière lui (cap en radians, 0 = nord).
func prepare_launch(world_pos: Vector3, heading: float) -> void:
	_set_origin(world_pos)
	inflation_heading = heading
	inflation_angle = 0.0
	inflation_rate = 0.0
	pilot.position = Vector3(0.0, 0.95, 0.0)
	pilot.velocity = Vector3.ZERO
	pilot.orientation = Quaternion(Vector3.UP, -heading)
	_build_lines()
	for i in PANELS:
		panel_inflation[i] = 1.0
	_set_state(State.INFLATING)


## Directement en vol (tests, menus de sites en l'air) : vitesse de trim.
func start_in_flight(world_pos: Vector3, heading: float, speed: float = 10.5) -> void:
	_set_origin(world_pos)
	_build_lines()
	var yaw := Quaternion(Vector3.UP, -heading)
	var rest := _rest_canopy_transform()
	pilot.position = Vector3.ZERO
	pilot.orientation = yaw
	canopy.orientation = yaw * rest.basis.get_rotation_quaternion()
	canopy.position = yaw * rest.origin
	var fwd := yaw * Vector3(0, 0, -1)
	# On démarre à l'équilibre AVEC la masse d'air (vent compris).
	var air := atmosphere.wind_at(world_pos, time_s)
	pilot.velocity = fwd * speed + Vector3(0, -1.2, 0) + air
	canopy.velocity = pilot.velocity
	pilot.angular_velocity = Vector3.ZERO
	canopy.angular_velocity = Vector3.ZERO
	for i in PANELS:
		panel_inflation[i] = 1.0
	_set_state(State.FLYING)
	_flight_time = 10.0


func _set_origin(world_pos: Vector3) -> void:
	origin_x = world_pos.x
	origin_y = world_pos.y
	origin_z = world_pos.z


func _set_state(s: State) -> void:
	if state != s:
		state = s
		state_changed.emit(s)


func to_world(local: Vector3) -> Vector3:
	return Vector3(origin_x + local.x, origin_y + local.y, origin_z + local.z)


func pilot_world_position() -> Vector3:
	return to_world(pilot.position)


func canopy_world_position() -> Vector3:
	return to_world(canopy.position)


func _ground_at_local(local: Vector3) -> float:
	var w := to_world(local)
	var h := hf.height_at(w.x, w.z) if hf.contains(w.x, w.z) else 0.0
	return maxf(h, lake_level) - origin_y


# =============================================================================
# Pas de simulation
# =============================================================================

func step(dt: float) -> void:
	time_s += dt
	event_text = ""
	if state != State.GROUND:
		_assist_brake = 0.0
	brake_left = move_toward(brake_left, clampf(maxf(cmd_brake_left, _assist_brake), 0.0, 1.0), dt * BRAKE_RATE)
	brake_right = move_toward(brake_right, clampf(maxf(cmd_brake_right, _assist_brake), 0.0, 1.0), dt * BRAKE_RATE)
	speedbar = move_toward(speedbar, clampf(cmd_speedbar, 0.0, 1.0), dt * SPEEDBAR_RATE)
	match state:
		State.INFLATING:
			_step_inflation(dt)
		State.GROUND, State.FLYING:
			_sample_wind()
			if state == State.GROUND:
				inflation_heading += steer_input * dt * 0.8
				if launch_assist:
					_assist_ground_handling()
			_update_line_lengths()
			var h := dt / SUBSTEPS
			for s in SUBSTEPS:
				_substep(h)
			_update_inflation_states(dt)
			_update_state(dt)
			_recenter()
		_:
			pass
	_update_telemetry(dt)


func _sample_wind() -> void:
	_wind.resize(PANELS + 2)
	for i in PANELS:
		_wind[i] = atmosphere.wind_at(to_world(canopy.to_world(panel_pos[i])), time_s)
	_wind[PANELS] = atmosphere.wind_at(to_world(canopy.position), time_s)
	_wind[PANELS + 1] = atmosphere.wind_at(to_world(pilot.position), time_s)


func _substep(h: float) -> void:
	_apply_forces()
	canopy.integrate(h)
	pilot.integrate(h)
	_solve_lines(h)
	_solve_ground(h)
	canopy.update_velocities(h)
	pilot.update_velocities(h)


func _apply_forces() -> void:
	var rho := Atmosphere.air_density(origin_y + canopy.position.y)
	canopy.force += Vector3(0.0, -G * canopy.gravity_mass, 0.0)
	pilot.force += Vector3(0.0, -G * pilot.gravity_mass, 0.0)
	# --- Voile : panneau par panneau ---
	var lift_sum := 0.0
	stalled = false
	var stalled_count := 0
	for i in PANELS:
		var p_world := canopy.to_world(panel_pos[i])
		var n := canopy.dir_to_world(panel_normal[i])
		var s := canopy.dir_to_world(panel_span[i])
		var f := canopy.dir_to_world(Vector3(0, 0, -1))
		var w := _wind[i] - canopy.point_velocity(p_world)
		var wp := w - s * w.dot(s)
		var v := wp.length()
		if v < 0.05:
			panel_force[i] = Vector3.ZERO
			continue
		var w_hat := wp / v
		var alpha := atan2(wp.dot(n), -wp.dot(f))
		panel_alpha[i] = alpha
		var brake := _panel_brake(i)
		# Un frein tiré seul déforme surtout le bout d'aile (il recule et se
		# vrille) : il ajoute de la traînée, mais peu de portance. La cambrure
		# « utile » vient surtout du freinage symétrique.
		var sym := minf(brake_left, brake_right) * _panel_brake_weight(i)
		var asym := brake - sym
		var camber := sym + asym * spec.brake_asym_lift
		var coef := _coefficients(alpha, camber, brake, sym, asym)
		var infl := panel_inflation[i]
		var tip := 1.0 - spec.tip_loss * panel_eta[i] * panel_eta[i]
		var cl: float = coef.x * pow(infl, 1.5) * tip
		var cd: float = coef.y * (0.4 + 0.6 * infl) + (1.0 - infl) * 0.35
		if coef.z > 0.5:
			stalled_count += 1
		var lift_dir := (n - w_hat * n.dot(w_hat)).normalized()
		var q := 0.5 * rho * v * v
		var force := (lift_dir * cl + w_hat * cd) * q * panel_area[i]
		panel_force[i] = force
		canopy.add_force_at(force, p_world)
		lift_sum += force.dot(Vector3.UP)
	stalled = stalled_count >= PANELS / 2
	# Sortie de décrochage : au-delà de l'incidence de décrochage, le centre de
	# poussée recule et la voile « veut » repartir vers l'avant (abattée) dès
	# que les freins sont relâchés. Mains basses (> 70 %), le décrochage est tenu.
	var a_c := (panel_alpha[PANELS / 2 - 1] + panel_alpha[PANELS / 2]) * 0.5
	if a_c > spec.alpha_stall and state == State.FLYING:
		var hands := clampf(1.0 - (brake_left + brake_right) * 0.5 / 0.7, 0.0, 1.0)
		var vc := (_wind[PANELS] - canopy.velocity).length()
		var qc := 0.5 * rho * vc * vc
		var m := -spec.stall_recovery * (a_c - spec.alpha_stall) * hands * qc * spec.flat_area * spec.root_chord
		canopy.torque += canopy.dir_to_world(Vector3.RIGHT) * m
	# Moment de tangage aérodynamique et amortissement (profil réflexe léger).
	var w_local := canopy.orientation.inverse() * canopy.angular_velocity
	var damp := Vector3(-spec.pitch_damping * w_local.x, -spec.yaw_damping * w_local.y, -spec.roll_damping * w_local.z)
	canopy.torque += canopy.orientation * damp
	# --- Amortissement pendulaire ---
	# Quand la voile se balance par rapport au pilote (abattée, ressource,
	# roulis), les suspentes et le pilote « brassent » l'air et le tissu se
	# déforme : ce balancement s'amortit en 2-3 oscillations sur une vraie
	# voile. Ces effets ne sont pas modélisés un à un : on les regroupe en un
	# amortisseur entre voile et pilote, perpendiculaire aux suspentes.
	var link := canopy.position - pilot.position
	var axis := link.normalized()
	var vrel := canopy.velocity - pilot.velocity
	var vperp := vrel - axis * vrel.dot(axis)
	# Au sol, le pilote « tient » sa voile (freins, bras) : balancement très amorti.
	var damper := -vperp * PENDULUM_DAMPING * (5.0 if state == State.GROUND else 1.0)
	canopy.force += damper
	pilot.force -= damper
	# --- Pilote : traînée (pilote + sellette + suspentes) ---
	var pw := _wind[PANELS + 1] - pilot.velocity
	var pv := pw.length()
	var rho_p := Atmosphere.air_density(origin_y + pilot.position.y)
	pilot.force += pw * (0.5 * rho_p * pv * PILOT_CDA)
	# Course au sol : le pilote pousse sur ses jambes vers l'avant.
	if feet_on_ground and run_input > 0.0:
		var fwd := pilot.dir_to_world(Vector3(0, 0, -1))
		fwd.y = 0.0
		fwd = fwd.normalized()
		var vf := pilot.velocity.dot(fwd)
		# Plus la voile porte, plus le pilote est léger : ses foulées
		# s'allongent et il accélère dans la pente jusqu'à l'envol.
		var weight := (pilot.gravity_mass + canopy.gravity_mass) * G
		var unloading := clampf(_line_tension / weight, 0.0, 1.0)
		var target := (4.6 + 4.0 * unloading) * run_input
		pilot.force += fwd * clampf((target - vf) * pilot.mass * 2.5, 0.0, 450.0)
	if feet_on_ground:
		# Le pilote se tient debout : couple de redressement, et il garde le cap
		# de sa course (en tournant les épaules avec steer_input).
		var up := pilot.dir_to_world(Vector3.UP)
		pilot.torque += up.cross(Vector3.UP) * 900.0 - pilot.angular_velocity * 120.0
		var fwd_now := pilot.dir_to_world(Vector3(0, 0, -1))
		var want := Vector3(sin(inflation_heading), 0.0, -cos(inflation_heading))
		var yaw_err := atan2(fwd_now.cross(want).y, fwd_now.dot(want))
		pilot.torque += Vector3.UP * (yaw_err * 400.0)


func _panel_brake_weight(i: int) -> float:
	return pow(clampf((absf(panel_eta[i]) - 0.1) / 0.85, 0.0, 1.0), 0.7)


func _panel_brake(i: int) -> float:
	return (brake_left if panel_eta[i] < 0.0 else brake_right) * _panel_brake_weight(i)


## Coefficients (Cl, Cd, indicateur de décrochage) d'un panneau.
## camber = part du frein qui cambre le profil ; brake = braquage local total.
func _coefficients(alpha: float, camber: float, brake: float, sym: float, asym: float) -> Vector3:
	var a0 := spec.alpha_zero - spec.brake_camber * camber
	var a_stall := spec.alpha_stall - spec.brake_stall_shift * brake
	var cl_lin := spec.cl_slope * (alpha - a0)
	var cl_max := spec.cl_slope * (a_stall - a0)
	var cl: float
	var stall := 0.0
	if alpha <= a_stall:
		cl = cl_lin
	else:
		# Au-delà du décrochage, l'écoulement décolle : la portance s'effondre
		# en partie et la traînée explose.
		var k := 1.0 - exp(-(alpha - a_stall) / 0.07)
		cl = cl_max * (1.0 - spec.stall_lift_drop * k)
		stall = k
	var cd := spec.cd0 + spec.cd_induced * cl * cl + spec.brake_drag * sym + spec.brake_drag_asym * asym + spec.cd_stall * stall
	# Grandes incidences (voile en arrière, vrille) : comportement de plaque plane.
	var big := smoothstep(0.7, 1.1, absf(alpha))
	if big > 0.0:
		cl = lerpf(cl, 1.1 * sin(2.0 * alpha) * 0.5, big)
		cd = lerpf(cd, 1.25 * sin(alpha) * sin(alpha) + spec.cd0, big)
		stall = maxf(stall, big)
	return Vector3(cl, cd, stall)


## Suspentes : contraintes de distance unilatérales (XPBD, rigidité quasi infinie).
func _solve_lines(h: float) -> void:
	var shift := Vector3(-weight_shift * WEIGHT_SHIFT_M, 0.0, 0.0)
	var tension := 0.0
	for k in lines.size():
		var ln: Array = lines[k]
		var p_local: Vector3 = ln[0] + shift
		var length: float = ln[2]
		var pa := pilot.to_world(p_local)
		var pb := canopy.to_world(ln[1])
		var d := pb - pa
		var dist := d.length()
		var c := dist - length
		if c <= 0.0:
			continue  # suspente détendue : elle ne pousse pas
		var n := d / dist
		var ra := pa - pilot.position
		var rb := pb - canopy.position
		var w := pilot.generalized_inv_mass(ra, n) + canopy.generalized_inv_mass(rb, n)
		var compliance := 2e-7 / (h * h)  # ~0,2 mm d'allongement par 1 000 N
		var dl := -c / (w + compliance)
		var p := n * dl
		pilot.apply_correction(p, ra, -1.0)
		canopy.apply_correction(p, rb, 1.0)
		tension += -dl / (h * h)
	_line_tension = tension


## Contact des pieds avec le sol (et l'eau : on « atterrit » dedans).
func _solve_ground(h: float) -> void:
	var feet := pilot.to_world(feet_local)
	var ground := _ground_at_local(feet)
	feet_on_ground = feet.y <= ground + 0.02
	if feet.y >= ground:
		return
	var n := Vector3.UP
	var r := feet - pilot.position
	var c := feet.y - ground
	var w := pilot.generalized_inv_mass(r, n)
	pilot.apply_correction(n * (-c / w), r, 1.0)
	# Frottement : les pieds ne glissent pas (sauf si le pilote court).
	var moved := (pilot.position - pilot.prev_position)
	moved.y = 0.0
	if run_input <= 0.05:
		var keep := 0.35 if state == State.FLYING else 0.6
		pilot.position -= moved * keep
	if state == State.FLYING:
		# Vitesse verticale d'impact : la plus forte pendant le contact.
		touchdown_vz = maxf(touchdown_vz, -pilot.velocity.y)
		touchdown_speed = maxf(touchdown_speed, Vector2(pilot.velocity.x, pilot.velocity.z).length())


# =============================================================================
# Fermetures, réouvertures, incidents
# =============================================================================

func _update_inflation_states(dt: float) -> void:
	var closed := 0.0
	var k_lp := clampf(dt / 0.15, 0.0, 1.0)
	for i in PANELS:
		panel_alpha_lp[i] = lerpf(panel_alpha_lp[i], panel_alpha[i], k_lp)
		var a_lp := panel_alpha_lp[i]
		# Les bouts d'aile, peu chargés et très cintrés, tolèrent un peu plus.
		var a_close := spec.collapse_alpha - 0.03 * absf(panel_eta[i])
		var infl := panel_inflation[i]
		var forced := 1.0
		if big_ears and absf(panel_eta[i]) > 0.7:
			forced = 0.25  # oreilles : bouts de voile repliés volontairement
		if incidents_enabled and state == State.FLYING:
			var v := airspeed
			if a_lp < a_close and v > 4.0:
				infl -= dt * 7.0  # l'intrados n'est plus sous pression : ça ferme vite
			elif a_lp > spec.reinflate_alpha:
				infl += dt * spec.reinflate_rate * clampf(v / 10.0, 0.2, 1.5) * (1.0 + 1.5 * _panel_brake(i))
		elif state != State.FLYING:
			infl += dt * 2.0  # au sol, le pilote garde sa voile gonflée
		else:
			infl = 1.0
		infl = clampf(infl, 0.08, forced)
		if forced < 1.0 and infl > forced:
			infl = forced
		elif forced < 1.0:
			infl = forced
		panel_inflation[i] = infl
		closed += 1.0 - infl
	# Une fermeture se propage aux caissons voisins (le tissu est continu).
	for i in PANELS:
		var lo := panel_inflation[i]
		if i > 0:
			lo = minf(lo, panel_inflation[i - 1] + 0.45)
		if i < PANELS - 1:
			lo = minf(lo, panel_inflation[i + 1] + 0.45)
		panel_inflation[i] = lo
	var was := collapsed_fraction
	collapsed_fraction = closed / PANELS
	if not big_ears and collapsed_fraction > 0.15 and was <= 0.15:
		event_text = "EVENT_COLLAPSE"


## Fermeture provoquée (entraînement SIV) : on tire les A d'un côté.
func provoke_collapse(side: int, amount: float = 0.55) -> void:
	if not incidents_enabled or state != State.FLYING:
		return
	for i in PANELS:
		var eta := panel_eta[i] * side
		if eta > 1.0 - amount * 2.0:
			panel_inflation[i] = 0.1
	event_text = "EVENT_COLLAPSE"


func _update_state(dt: float) -> void:
	# Contact de la voile avec le relief.
	for i in [0, PANELS / 2, PANELS - 1]:
		var p := canopy.to_world(panel_pos[i])
		if p.y < _ground_at_local(p) - 0.3 and state == State.FLYING and canopy.velocity.length() > 7.0:
			_set_state(State.CRASHED)
			event_text = "EVENT_CRASH"
			return
	if state == State.FLYING:
		_flight_time += dt
	if feet_on_ground:
		_air_timer = 0.0
		_ground_timer += dt
		if state == State.FLYING and _flight_time < 4.0 and touchdown_vz < 3.0:
			# Rebond juste après l'envol : le pilote reprend sa course.
			_set_state(State.GROUND)
		elif state == State.FLYING:
			if touchdown_vz > 5.5:
				_set_state(State.CRASHED)
				event_text = "EVENT_CRASH"
			elif pilot.velocity.length() < 1.5 and _ground_timer > 0.6:
				_set_state(State.LANDED)
				var hard := touchdown_vz > 3.0 or touchdown_speed > 7.5
				event_text = "EVENT_HARD_LANDING" if hard else "EVENT_LANDED"
	else:
		_ground_timer = 0.0
		_air_timer += dt
		if state == State.GROUND and _air_timer > 0.4 and height_above_ground() > 1.5 and airspeed > 7.0:
			_set_state(State.FLYING)
			_flight_time = 0.0
			touchdown_vz = 0.0
			event_text = "EVENT_TAKEOFF"
	if state == State.FLYING and not feet_on_ground and height_above_ground() > 2.0:
		touchdown_vz = 0.0
		touchdown_speed = 0.0


# =============================================================================
# Gonflage (décollage face voile... ici « dos voile », départ classique)
# =============================================================================

## Modèle simplifié du gonflage : l'angle de la voile (0 au sol → 90° au-dessus)
## monte sous l'effet du vent relatif créé par la course et de la traction sur
## les A ; la pesanteur la retient au début et la fait « dépasser » au-dessus
## (abattée au gonflage) si l'on ne freine pas. Au-delà de 80°, on passe au
## modèle physique complet : c'est lui qui fait décoller.
func _step_inflation(dt: float) -> void:
	var fwd := Vector3(sin(inflation_heading), 0.0, -cos(inflation_heading))
	inflation_heading += steer_input * dt * 0.9
	# Course : la voile au sol freine fortement le pilote.
	var vmax := lerpf(2.2, 4.6, clampf(inflation_angle / 1.2, 0.0, 1.0)) * run_input
	var v := pilot.velocity.dot(fwd)
	v = move_toward(v, vmax, dt * (3.0 if vmax > v else 4.0))
	var wind := atmosphere.wind_at(to_world(pilot.position), time_s)
	var rel := v - wind.dot(fwd)
	var q := rel * rel / 25.0
	var brake := (brake_left + brake_right) * 0.5
	var th := inflation_angle
	var acc := 1.8 * q * (1.45 - th / 1.6) - 1.25 * cos(th) - 1.6 * inflation_rate - 3.5 * brake * maxf(inflation_rate, 0.0) - 1.0 * brake
	if run_input > 0.2 and th < 1.25:
		acc += 1.4 * run_input  # on tire sur les A
	inflation_rate += acc * dt
	inflation_angle = maxf(inflation_angle + inflation_rate * dt, 0.0)
	if inflation_angle == 0.0:
		inflation_rate = maxf(inflation_rate, 0.0)
	# Déplacement du pilote sur la pente.
	var next := pilot.position + fwd * v * dt
	next.y = _ground_at_local(next) + 0.95
	pilot.velocity = (next - pilot.position) / dt
	pilot.position = next
	pilot.orientation = Quaternion(Vector3.UP, -inflation_heading)
	if inflation_angle > 2.0:
		_set_state(State.ABORTED)
		event_text = "EVENT_OVERSHOOT"
	elif inflation_angle > 1.40:  # 80° : voile au-dessus, la physique prend le relais
		_enter_ground_physics()


## Le pilote virtuel tient la voile au-dessus de lui pendant la course :
## si elle le dépasse (abattée), il freine ; sinon il la laisse voler.
func _assist_ground_handling() -> void:
	var rel := pilot.orientation.inverse() * (canopy.position - pilot.position)
	# Dans une pente, la voile vole normalement un peu devant le pilote :
	# on ne freine que si elle dépasse cette position « normale ».
	var v := pilot.velocity
	var path := atan2(v.y, Vector2(v.x, v.z).length()) if v.length() > 0.5 else 0.0
	var normal_ahead := spec.line_length * sin(clampf(-(0.16 + path - spec.trim_pitch), 0.0, 0.6))
	_assist_brake = clampf((-rel.z - normal_ahead - 0.8) / 2.0, 0.0, 0.7)


func _enter_ground_physics() -> void:
	var yaw := Quaternion(Vector3.UP, -inflation_heading)
	var rest := _rest_canopy_transform()
	# Dans une pente, la trajectoire descend : pour voler (incidence ~9°), la
	# voile doit être inclinée vers l'avant d'autant. On la place ainsi au relais.
	var v_run := pilot.velocity
	var path := atan2(v_run.y, Vector2(v_run.x, v_run.z).length()) if v_run.length() > 0.5 else 0.0
	var tilt := clampf(0.16 + path - spec.trim_pitch, -0.6, PI * 0.5 - inflation_angle)
	var back := Basis(Vector3.RIGHT, tilt).get_rotation_quaternion()
	var v := pilot.velocity
	pilot.orientation = yaw
	# On fait pivoter la voile autour de l'axe des mousquetons : les longueurs
	# de suspentes restent exactes (sinon le solveur « rattrape » l'écart d'un
	# coup et projette la voile).
	var pivot := Vector3(0.0, 0.42, 0.0)
	canopy.orientation = yaw * back * rest.basis.get_rotation_quaternion()
	canopy.position = pilot.position + yaw * (pivot + back * (rest.origin - pivot))
	# La voile arrive en tournant autour du pilote (elle monte encore) :
	# on lui donne cette vitesse de rotation, sinon elle « décrocherait » d'un coup.
	var axis := yaw * Vector3.RIGHT
	# (vitesse plafonnée : en arrivant au-dessus, le pilote freine pour la stopper)
	var omega := axis * -clampf(inflation_rate, 0.0, 0.3)
	canopy.velocity = v + omega.cross(canopy.position - pilot.position)
	canopy.angular_velocity = omega
	pilot.angular_velocity = Vector3.ZERO
	for i in PANELS:
		panel_alpha_lp[i] = 0.15
	_air_timer = 0.0
	_set_state(State.GROUND)
	event_text = "EVENT_WING_UP"


## Positions du gonflage pour la vue (voile en arc qui se lève derrière le pilote).
func inflation_canopy_transform() -> Transform3D:
	var yaw := Basis(Vector3.UP, -inflation_heading)
	var rest := _rest_canopy_transform()
	var back := Basis(Vector3.RIGHT, PI * 0.5 - inflation_angle)
	var pivot := Vector3(0.0, 0.42, 0.0)
	var local := Transform3D(yaw * back * rest.basis, pilot.position + yaw * (pivot + back * (rest.origin - pivot)))
	return Transform3D(local.basis, to_world(local.origin))


# =============================================================================
# Divers
# =============================================================================

func _recenter() -> void:
	var p := pilot.position
	if absf(p.x) < ORIGIN_RECENTER and absf(p.y) < ORIGIN_RECENTER and absf(p.z) < ORIGIN_RECENTER:
		return
	origin_x += p.x
	origin_y += p.y
	origin_z += p.z
	pilot.shift_origin(p)
	canopy.shift_origin(p)


func _update_telemetry(dt: float) -> void:
	var wind := _wind[PANELS] if _wind.size() > PANELS else Vector3.ZERO
	var rel := canopy.velocity - wind
	airspeed = rel.length() if state in [State.FLYING, State.GROUND] else pilot.velocity.length()
	vario = pilot.velocity.y
	ground_speed = Vector2(pilot.velocity.x, pilot.velocity.z).length()
	var b := pilot.basis()
	var fwd := -b.z
	heading_deg = fposmod(rad_to_deg(atan2(fwd.x, -fwd.z)), 360.0)
	var cb := canopy.basis()
	bank_deg = rad_to_deg(asin(clampf(-cb.x.y, -1.0, 1.0)))
	pitch_deg = rad_to_deg(asin(clampf(-cb.z.y, -1.0, 1.0)))
	angle_of_attack_deg = rad_to_deg((panel_alpha[PANELS / 2 - 1] + panel_alpha[PANELS / 2]) * 0.5)
	var weight := (pilot.gravity_mass + canopy.gravity_mass) * G
	var target_g := _line_tension / weight if state == State.FLYING else 1.0
	g_load = lerpf(g_load, target_g, clampf(dt * 8.0, 0.0, 1.0))


func altitude() -> float:
	return origin_y + pilot.position.y


func height_above_ground() -> float:
	var w := pilot_world_position()
	return w.y - (hf.height_at(w.x, w.z) if hf.contains(w.x, w.z) else 0.0)


func state_hash() -> int:
	return hash([origin_x, origin_y, origin_z, pilot.position, canopy.position, pilot.velocity, canopy.orientation])
