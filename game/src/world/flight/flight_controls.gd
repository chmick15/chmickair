class_name FlightControls
extends RefCounted
## Traduit clavier / manette en commandes du parapente.
##
## Clavier : les touches sont « progressives » — tenir ← enfonce le frein
## gauche peu à peu (≈ 1,2 s pour toute la course), le relâcher le fait
## remonter. Les gâchettes de manette donnent directement la position.

const PULL_RATE := 0.8      ## Course par seconde quand on tient la touche
const RELEASE_RATE := 2.2

var _kb_left := 0.0
var _kb_right := 0.0
var _kb_bar := 0.0


func apply(pg: Paraglider, delta: float, accessible: bool) -> void:
	var both := Input.is_action_pressed("brakes_both")
	_kb_left = _ramp(_kb_left, Input.is_action_pressed("brake_left") or both, delta)
	_kb_right = _ramp(_kb_right, Input.is_action_pressed("brake_right") or both, delta)
	var on_ground := pg.state == Paraglider.State.INFLATING or pg.state == Paraglider.State.GROUND
	var bar_key := Input.is_action_pressed("speedbar") and not on_ground
	_kb_bar = move_toward(_kb_bar, 1.0 if bar_key else 0.0, delta * (0.7 if bar_key else 1.5))
	var bl := maxf(_kb_left, Input.get_action_strength("brake_left_axis"))
	var br := maxf(_kb_right, Input.get_action_strength("brake_right_axis"))
	if accessible:
		# Mode accessible : les freins s'arrêtent avant le décrochage.
		bl = minf(bl, 0.55)
		br = minf(br, 0.55)
	pg.cmd_brake_left = bl
	pg.cmd_brake_right = br
	pg.cmd_speedbar = _kb_bar
	pg.weight_shift = clampf(Input.get_action_strength("shift_right") - Input.get_action_strength("shift_left"), -1.0, 1.0)
	pg.big_ears = Input.is_action_pressed("big_ears") and not on_ground
	# Au sol : courir (avancer) et tourner les épaules.
	pg.run_input = Input.get_action_strength("move_forward") if on_ground else 0.0
	pg.steer_input = (Input.get_action_strength("shift_right") - Input.get_action_strength("shift_left")) if on_ground else 0.0


func _ramp(v: float, held: bool, delta: float) -> float:
	return move_toward(v, 1.0 if held else 0.0, delta * (PULL_RATE if held else RELEASE_RATE))
