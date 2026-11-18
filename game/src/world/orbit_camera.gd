extends Camera3D
## Caméra de démonstration : orbite autour d'une cible (souris : glisser pour
## tourner, molette pour zoomer). Mode « suivi » : suit le pilote fantôme.
## Le système complet de vues (1re/3e personne, chase, spectateur) arrive au Jalon 2.

var target := Vector3.ZERO
var follow: Node3D = null
var distance: float = 6500.0
var yaw: float = 0.6
var pitch: float = -0.32
var auto_rotate: bool = true

var _dragging := false


func _unhandled_input(event: InputEvent) -> void:
	if event is InputEventMouseButton:
		if event.button_index == MOUSE_BUTTON_LEFT:
			_dragging = event.pressed
			auto_rotate = false
		elif event.button_index == MOUSE_BUTTON_WHEEL_UP and event.pressed:
			distance = maxf(distance * 0.9, 25.0)
		elif event.button_index == MOUSE_BUTTON_WHEEL_DOWN and event.pressed:
			distance = minf(distance * 1.1, 12000.0)
	elif event is InputEventMouseMotion and _dragging:
		yaw -= event.relative.x * 0.005
		pitch = clampf(pitch - event.relative.y * 0.005, -1.45, 0.3)


func set_follow(node: Node3D) -> void:
	follow = node
	distance = 45.0 if node else 6500.0
	pitch = -0.25 if node else -0.32


func _process(delta: float) -> void:
	if auto_rotate:
		yaw += delta * (0.25 if follow else 0.04)
	var center := follow.global_position + Vector3(0, 4, 0) if follow else target
	var offset := Vector3(sin(yaw) * cos(pitch), -sin(pitch), cos(yaw) * cos(pitch)) * distance
	global_position = center + offset
	look_at(center, Vector3.UP)
