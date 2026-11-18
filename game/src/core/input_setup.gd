extends Node
## Déclare les actions de jeu par code (clavier + manette), au démarrage.
## Plus lisible et plus facile à documenter que des dizaines de lignes
## « Object(InputEventKey, …) » dans project.godot.

const KEYS := {
	# Touches PHYSIQUES (position sur le clavier) : W A S D en QWERTY
	# correspond automatiquement à Z Q S D sur un clavier AZERTY.
	"move_forward": [KEY_W, KEY_UP],
	"move_back": [KEY_S, KEY_DOWN],
	"move_left": [KEY_A, KEY_LEFT],
	"move_right": [KEY_D, KEY_RIGHT],
	"run": [KEY_SHIFT],
	"map_toggle": [KEY_M, KEY_TAB],
	"menu_toggle": [KEY_ESCAPE],
	"follow_trail": [KEY_F],
	"view_toggle": [KEY_V],
	"quality_cycle": [KEY_G],
	"bulletin": [KEY_T],
	"inventory_toggle": [KEY_I],
	"gps_toggle": [KEY_N],
	"gps_zoom_in": [KEY_EQUAL, KEY_KP_ADD],
	"gps_zoom_out": [KEY_MINUS, KEY_KP_SUBTRACT],
	# --- Vol ---
	"prepare_launch": [KEY_E],
	"brake_left": [KEY_LEFT, KEY_A],
	"brake_right": [KEY_RIGHT, KEY_D],
	"brakes_both": [KEY_DOWN, KEY_S],
	"speedbar": [KEY_UP, KEY_W],
	"shift_left": [KEY_Q],
	"shift_right": [KEY_E],
	"big_ears": [KEY_B],
	"collapse_left": [KEY_X],
	"collapse_right": [KEY_C],
	# --- Caméra spectateur (avancer/reculer : molette) ---
	"travel_fast": [KEY_R],
	"travel_skip": [KEY_ENTER, KEY_KP_ENTER],
	"spect_up": [KEY_PAGEUP],
	"spect_down": [KEY_PAGEDOWN],
}
## Actions sur la position PHYSIQUE uniquement (déplacements, commandes de vol
## à la main gauche) : même geste en QWERTY et en AZERTY.
const PHYSICAL_ONLY := ["move_forward", "move_back", "move_left", "move_right",
	"brake_left", "brake_right", "brakes_both", "speedbar", "shift_left", "shift_right"]
const PAD_BUTTONS := {
	"prepare_launch": [JOY_BUTTON_X],
	"travel_fast": [JOY_BUTTON_DPAD_UP],
	"travel_skip": [JOY_BUTTON_DPAD_DOWN],
	"speedbar": [JOY_BUTTON_RIGHT_SHOULDER],
	"big_ears": [JOY_BUTTON_LEFT_SHOULDER],
	"run": [JOY_BUTTON_A],
	"map_toggle": [JOY_BUTTON_BACK],
	"menu_toggle": [JOY_BUTTON_START],
	"follow_trail": [JOY_BUTTON_Y],
	"view_toggle": [JOY_BUTTON_RIGHT_STICK],
}
## [action, axe, sens]
const PAD_AXES := [
	["move_left", JOY_AXIS_LEFT_X, -1.0], ["move_right", JOY_AXIS_LEFT_X, 1.0],
	["move_forward", JOY_AXIS_LEFT_Y, -1.0], ["move_back", JOY_AXIS_LEFT_Y, 1.0],
	["cam_left", JOY_AXIS_RIGHT_X, -1.0], ["cam_right", JOY_AXIS_RIGHT_X, 1.0],
	["cam_up", JOY_AXIS_RIGHT_Y, -1.0], ["cam_down", JOY_AXIS_RIGHT_Y, 1.0],
	["brake_left_axis", JOY_AXIS_TRIGGER_LEFT, 1.0], ["brake_right_axis", JOY_AXIS_TRIGGER_RIGHT, 1.0],
	["shift_left", JOY_AXIS_LEFT_X, -1.0], ["shift_right", JOY_AXIS_LEFT_X, 1.0],
]


func _ready() -> void:
	for action in KEYS:
		_ensure(action)
		for k in KEYS[action]:
			# Déplacements : touche PHYSIQUE (même position en QWERTY et AZERTY).
			# Autres actions : la lettre imprimée (M = carte sur tous les claviers)
			# ET la position physique, car certains navigateurs ou outils
			# n'envoient que l'une des deux informations.
			var ev := InputEventKey.new()
			ev.physical_keycode = k
			InputMap.action_add_event(action, ev)
			if not action in PHYSICAL_ONLY:
				var logical := InputEventKey.new()
				logical.keycode = k
				InputMap.action_add_event(action, logical)
	for action in PAD_BUTTONS:
		_ensure(action)
		for b in PAD_BUTTONS[action]:
			var ev := InputEventJoypadButton.new()
			ev.button_index = b
			InputMap.action_add_event(action, ev)
	for spec in PAD_AXES:
		_ensure(spec[0])
		var ev := InputEventJoypadMotion.new()
		ev.axis = spec[1]
		ev.axis_value = spec[2]
		InputMap.action_add_event(spec[0], ev)


func _ensure(action: String) -> void:
	if not InputMap.has_action(action):
		InputMap.add_action(action, 0.2)
