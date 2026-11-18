class_name FollowCamera
extends Camera3D
## Caméra de jeu, toutes vues commutables :
##  - 3e personne : orbite autour de la cible (souris : glisser ; manette :
##    stick droit ; molette : distance) ;
##  - poursuite (vol) : derrière la trajectoire, lissée ;
##  - 1re personne : à hauteur des yeux (en vol : regard dans l'axe de la sellette) ;
##  - spectateur libre (vol) : caméra détachée ; souris pour regarder, molette
##    pour avancer/reculer, Page↑/Page↓ pour monter/descendre ;
##  - survol (menu) : tourne lentement au-dessus de la vallée.
## Ne passe jamais sous le terrain.

enum Mode { THIRD, FIRST, OVERVIEW, CHASE, SPECTATOR }

const FLIGHT_CYCLE: Array[Mode] = [Mode.THIRD, Mode.CHASE, Mode.FIRST, Mode.SPECTATOR]

var mode: Mode = Mode.THIRD
var target: Node3D
var hf: Heightfield
var far_hf: Heightfield  ## Relief lointain (hors région)
var yaw: float = 0.0      ## Rotation horizontale (rad), 0 = regarde vers le nord
var pitch: float = -0.25
var distance: float = 7.0
var overview_center := Vector3.ZERO
## En vol : la vue 1re personne suit le cap du pilote (yaw devient un décalage).
var flight := false

var _dragging := false
var _chase_dir := Vector3.FORWARD
var _last_target := Vector3.ZERO


func _unhandled_input(event: InputEvent) -> void:
	if event is InputEventMouseButton:
		if event.button_index == MOUSE_BUTTON_LEFT or event.button_index == MOUSE_BUTTON_RIGHT:
			_dragging = event.pressed
		elif mode == Mode.SPECTATOR and event.pressed and (event.button_index == MOUSE_BUTTON_WHEEL_UP or event.button_index == MOUSE_BUTTON_WHEEL_DOWN):
			var step := 8.0 if event.button_index == MOUSE_BUTTON_WHEEL_UP else -8.0
			global_position += -global_transform.basis.z * step
		elif event.button_index == MOUSE_BUTTON_WHEEL_UP and event.pressed:
			distance = maxf(distance * 0.88, 2.5)
		elif event.button_index == MOUSE_BUTTON_WHEEL_DOWN and event.pressed:
			distance = minf(distance * 1.14, 400.0)
	elif event is InputEventMouseMotion and _dragging:
		yaw -= event.relative.x * 0.005
		pitch = clampf(pitch - event.relative.y * 0.004, -1.4, 1.2)


func toggle_view() -> void:
	if flight:
		var i := FLIGHT_CYCLE.find(mode)
		set_mode(FLIGHT_CYCLE[(i + 1) % FLIGHT_CYCLE.size()])
	else:
		set_mode(Mode.FIRST if mode == Mode.THIRD else Mode.THIRD)


func set_mode(m: Mode) -> void:
	mode = m
	if mode == Mode.FIRST:
		yaw = 0.0 if flight else yaw
		pitch = 0.15 if flight else pitch
	if target:
		target.visible = mode != Mode.FIRST or flight


func mode_key() -> String:
	return ["VIEW_THIRD", "VIEW_FIRST", "VIEW_OVERVIEW", "VIEW_CHASE", "VIEW_SPECTATOR"][mode]


func _process(delta: float) -> void:
	var stick := Input.get_vector("cam_left", "cam_right", "cam_up", "cam_down")
	yaw -= stick.x * delta * 2.2
	pitch = clampf(pitch - stick.y * delta * 1.6, -1.4, 1.2)
	if target == null:
		return
	var tpos := target.global_position
	var vel := (tpos - _last_target) / maxf(delta, 1e-4)
	_last_target = tpos
	if vel.length() > 1.0:
		_chase_dir = _chase_dir.slerp(vel.normalized(), clampf(delta * 1.5, 0.0, 1.0)).normalized()
	match mode:
		Mode.OVERVIEW:
			yaw += delta * 0.03
			var off := Vector3(sin(yaw), 0.0, cos(yaw)) * 16000.0
			global_position = overview_center + off + Vector3(0, 7000, 0)
			look_at(overview_center + Vector3(0, 800, 0), Vector3.UP)
		Mode.FIRST:
			if flight:
				var tb := target.global_transform.basis
				var fwd := -tb.z
				var heading := atan2(-fwd.x, -fwd.z)
				global_position = target.global_transform * Vector3(0, 0.78, 0.05)
				rotation = Vector3(clampf(pitch, -1.3, 1.4), heading + yaw, 0.0)
			else:
				global_position = tpos + Vector3(0, 1.75, 0)
				rotation = Vector3(clampf(pitch, -1.3, 1.3), yaw, 0.0)
		Mode.THIRD:
			var head := tpos + Vector3(0, 1.6 if not flight else 2.5, 0)
			var dir := Vector3(sin(yaw) * cos(pitch), -sin(pitch), cos(yaw) * cos(pitch))
			_place(head + dir * distance, head)
		Mode.CHASE:
			var back := -_chase_dir
			back.y = maxf(back.y, -0.2)
			var pos := tpos + back.normalized() * maxf(distance, 10.0) + Vector3(0, 3.0, 0)
			_place(global_position.lerp(pos, clampf(delta * 4.0, 0.0, 1.0)), tpos + Vector3(0, 3.0, 0))
		Mode.SPECTATOR:
			var up := Input.get_action_strength("spect_up") - Input.get_action_strength("spect_down")
			rotation = Vector3(clampf(pitch, -1.4, 1.4), yaw, 0.0)
			var p := global_position + Vector3(0, up * 25.0 * delta, 0)
			var g := _ground(p.x, p.z) + 1.0
			p.y = maxf(p.y, g)
			global_position = p


func _place(pos: Vector3, look: Vector3) -> void:
	var ground := _ground(pos.x, pos.z) + 0.6
	if pos.y < ground:
		pos.y = ground
	global_position = pos
	if pos.distance_to(look) > 0.01:
		look_at(look, Vector3.UP)


## Direction « avant » de la caméra projetée au sol (pour marcher vers où l'on regarde).
func forward_flat() -> Vector2:
	return Vector2(-sin(yaw), -cos(yaw))


func _ground(x: float, z: float) -> float:
	if hf and hf.contains(x, z):
		return hf.height_at(x, z)
	if far_hf and far_hf.contains(x, z):
		return far_hf.height_at(x, z)
	return 0.0
