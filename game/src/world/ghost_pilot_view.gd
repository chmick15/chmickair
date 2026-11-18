extends Node3D
## Visuel du pilote fantôme. Lit l'état de DemoThermalPilot et l'interpole
## entre deux ticks (SimClock.alpha) : mouvement fluide à 60, 120 ou 144 Hz
## d'écran alors que la simulation tourne toujours à 120 Hz.

var pilot: DemoThermalPilot
var _prev_pos := Vector3.ZERO
var _prev_heading := 0.0


func setup(p: DemoThermalPilot) -> void:
	pilot = p
	_prev_pos = p.position
	_prev_heading = p.heading
	_build_visual()
	SimClock.ticked.connect(_on_tick)


func _on_tick(_tick: int, dt: float) -> void:
	_prev_pos = pilot.position
	_prev_heading = pilot.heading
	pilot.step(dt)


func _process(_delta: float) -> void:
	var a := SimClock.alpha
	var p := _prev_pos.lerp(pilot.position, a)
	# Saut de plafond → plancher : ne pas interpoler à travers 1000 m.
	if absf(pilot.position.y - _prev_pos.y) > 50.0:
		p = pilot.position
	var hdg := lerp_angle(_prev_heading, pilot.heading, a)
	position = p
	var fwd := Vector3(-sin(hdg), 0.0, cos(hdg))
	# Inclinaison en virage : le haut de la voile penche VERS le centre du
	# cercle. On ne choisit pas un signe « à la main » : on construit le
	# vecteur « haut » à partir de la direction du centre, donc c'est juste
	# quel que soit le sens de rotation.
	basis = Basis.looking_at(fwd, DemoThermalPilot.banked_up(p, pilot.center, pilot.bank_angle()))


## Voile stylisée : arc de caissons + suspentes + pilote. Primitives Godot,
## zéro asset externe (sera remplacé au Jalon 2 par une voile déformable).
func _build_visual() -> void:
	var wing_mat := StandardMaterial3D.new()
	wing_mat.albedo_color = Color(0.95, 0.35, 0.10)
	var line_mat := StandardMaterial3D.new()
	line_mat.albedo_color = Color(0.15, 0.15, 0.15)
	line_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	var cells := 9
	var span := 11.0
	var line_len := 7.0
	for i in cells:
		var t := (float(i) / (cells - 1)) * 2.0 - 1.0  # -1..1
		var ang := t * deg_to_rad(38.0)
		var cell := MeshInstance3D.new()
		var box := BoxMesh.new()
		box.size = Vector3(span / cells * 1.05, 0.35, 2.4 * (1.0 - 0.35 * t * t))
		cell.mesh = box
		cell.material_override = wing_mat
		cell.position = Vector3(sin(ang) * line_len * 0.95, cos(ang) * line_len, 0.0)
		cell.rotation.z = -ang
		add_child(cell)
		if i % 2 == 0:
			var line := MeshInstance3D.new()
			var cyl := CylinderMesh.new()
			cyl.top_radius = 0.02
			cyl.bottom_radius = 0.02
			cyl.height = line_len
			line.mesh = cyl
			line.material_override = line_mat
			line.position = cell.position * 0.5
			line.rotation.z = -ang
			add_child(line)
	var body := MeshInstance3D.new()
	var cap := CapsuleMesh.new()
	cap.radius = 0.35
	cap.height = 1.4
	body.mesh = cap
	var body_mat := StandardMaterial3D.new()
	body_mat.albedo_color = Color(0.1, 0.25, 0.6)
	body.material_override = body_mat
	body.rotation.x = deg_to_rad(70.0)
	add_child(body)
