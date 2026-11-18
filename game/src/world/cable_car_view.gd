class_name CableCarView
extends Node3D
## Le téléphérique (télécabine) : deux gares avec auvent et roue motrice,
## des pylônes en treillis, deux câbles (montée / descente) et un défilé de
## cabines. La cabine du joueur est dessinée à part quand il voyage.

const GONDOLA_SPACING := 260.0
const STEEL := Color(0.58, 0.6, 0.63)
const DARK := Color(0.22, 0.23, 0.25)
const CONCRETE := Color(0.62, 0.6, 0.57)

var cable: CableCar
var cabin := Node3D.new()      ## cabine du joueur
var _gondolas: MultiMesh
var _idle_t := 0.0


func build(c: CableCar) -> void:
	cable = c
	name = "CableCar"
	_build_station(cable.bottom, cable.dir_at(0.0))
	_build_station(cable.top, -cable.dir_at(cable.length))
	for i in range(1, cable.path.size() - 1):
		var d := (cable.path[i + 1] - cable.path[i - 1])
		_build_pylon(cable.path[i], Vector3(d.x, 0, d.z).normalized())
	_build_cables()
	var mesh := gondola_mesh()
	_gondolas = MultiMesh.new()
	_gondolas.transform_format = MultiMesh.TRANSFORM_3D
	_gondolas.mesh = mesh
	_gondolas.instance_count = maxi(int(2.0 * cable.length / GONDOLA_SPACING), 2)
	var mmi := MultiMeshInstance3D.new()
	mmi.multimesh = _gondolas
	mmi.visibility_range_end = 5000.0
	add_child(mmi)
	var body := MeshInstance3D.new()
	body.mesh = mesh
	cabin.add_child(body)
	cabin.visible = false
	add_child(cabin)


## Repère local : +z vers la ligne, +y vers le haut.
static func _frame(fwd: Vector3) -> Basis:
	var z := Vector3(fwd.x, 0, fwd.z).normalized()
	return Basis(Vector3.UP.cross(z).normalized(), Vector3.UP, z)


func _build_station(st: Vector3, fwd: Vector3) -> void:
	var k := MeshKit.new()
	var wall := Color(0.9, 0.87, 0.8)
	var roof := Color(0.7, 0.16, 0.12)
	k.box(Vector3(16, 3.0, 18), Vector3(0, -1.0, 1), CONCRETE)               # quai
	k.box(Vector3(16, 7, 6), Vector3(0, 3.5, -6), wall)                       # bâtiment
	k.box(Vector3(14, 2.4, 0.1), Vector3(0, 4.6, -2.95), Color(0.25, 0.4, 0.5))  # vitrage
	k.box(Vector3(2.2, 3.0, 0.12), Vector3(-4, 1.5, -2.94), Color(0.35, 0.25, 0.18))  # porte
	k.box(Vector3(17, 0.5, 7.4), Vector3(0, 7.25, -6), DARK)
	for x: float in [-6.5, 6.5]:
		for z: float in [-2.5, 8.0]:
			k.box(Vector3(0.5, 10.5, 0.5), Vector3(x, 5.25, z), STEEL)
	k.box(Vector3(15, 0.5, 13), Vector3(0, 10.6, 2.8), roof, Basis(Vector3.RIGHT, -0.06))  # auvent
	k.box(Vector3(15.4, 0.9, 0.3), Vector3(0, 10.1, 9.3), roof)
	# Roue motrice horizontale : les deux câbles en font le tour.
	k.cyl(CableCar.LINE_GAP * 0.5 + 0.2, CableCar.LINE_GAP * 0.5 + 0.2, 0.35, Vector3(0, 8.0, 3.0), DARK, Basis.IDENTITY, 20)
	k.box(Vector3(0.6, 8.0, 0.6), Vector3(0, 4.0, 3.0), STEEL)
	var mi := k.instance()
	mi.transform = Transform3D(_frame(fwd), st)
	mi.visibility_range_end = 8000.0
	add_child(mi)
	var label := Label3D.new()
	label.text = tr("MAP_CABLE")
	label.billboard = BaseMaterial3D.BILLBOARD_ENABLED
	label.font_size = 48
	label.pixel_size = 0.02
	label.outline_size = 8
	label.position = st + Vector3(0, 13.0, 0)
	label.visibility_range_end = 600.0
	add_child(label)


## Pylône en treillis : 4 montants qui s'affinent, entretoises et croisillons,
## socles en béton, traverse en tête avec les galets des deux câbles.
func _build_pylon(top: Vector3, fwd: Vector3) -> void:
	var g := cable.region.hf.height_at(top.x, top.z)
	var h := top.y - g - 0.6
	var k := MeshKit.new()
	var bw := clampf(h * 0.11, 1.4, 3.6)
	var tw := 0.7
	var corners := [Vector2(-1, -1), Vector2(1, -1), Vector2(1, 1), Vector2(-1, 1)]
	var at := func(c: Vector2, y: float) -> Vector3:
		var w := lerpf(bw, tw, y / h)
		return Vector3(c.x * w, y, c.y * w)
	for c: Vector2 in corners:
		k.beam(at.call(c, -1.0), at.call(c, h), 0.32, STEEL)
		k.box(Vector3(1.2, 2.0, 1.2), Vector3(c.x * bw, -0.6, c.y * bw), CONCRETE)
	var levels := maxi(int(h / 4.5), 1)
	for l in levels + 1:
		var y0 := h * l / levels
		for f in 4:
			var a: Vector2 = corners[f]
			var b: Vector2 = corners[(f + 1) % 4]
			k.beam(at.call(a, y0), at.call(b, y0), 0.16, STEEL)
			if l < levels:
				var y1 := h * (l + 1) / levels
				k.beam(at.call(a if l % 2 == 0 else b, y0), at.call(b if l % 2 == 0 else a, y1), 0.12, STEEL)
	# Tête : traverse perpendiculaire à la ligne, galets sous chaque câble.
	var arm := CableCar.LINE_GAP + 2.6
	k.box(Vector3(arm, 0.5, 0.6), Vector3(0, h + 0.05, 0), STEEL)
	for s: float in [-1.0, 1.0]:
		var x := s * CableCar.LINE_GAP * 0.5
		k.box(Vector3(0.35, 0.3, 3.2), Vector3(x, h + 0.3, 0), DARK)
		for z: float in [-1.1, -0.35, 0.35, 1.1]:
			k.cyl(0.22, 0.22, 0.18, Vector3(x, h + 0.38, z), Color(0.1, 0.1, 0.1), Basis(Vector3.FORWARD, PI / 2), 8)
	k.box(Vector3(0.9, 0.9, 0.9), Vector3(0, h * 0.5, 0), Color(0.85, 0.15, 0.12))  # balise
	var mi := k.instance(0.6)
	mi.transform = Transform3D(_frame(fwd), Vector3(top.x, g, top.z))
	mi.visibility_range_end = 9000.0
	add_child(mi)


func _build_cables() -> void:
	var k := MeshKit.new()
	for up: bool in [true, false]:
		var off := CableCar.LINE_GAP * 0.5 * (1.0 if up else -1.0)
		for i in range(1, cable.path.size()):
			var a := cable.path[i - 1]
			var b := cable.path[i]
			var d := (b - a).normalized()
			var right := Vector3(-d.z, 0, d.x).normalized() * off
			k.beam(a + right, b + right, 0.08, Color(0.12, 0.12, 0.12))
	var mi := k.instance(0.4)
	mi.visibility_range_end = 6000.0
	add_child(mi)


## Cabine de télécabine : caisse rouge, large vitrage, toit bombé, suspente
## et pince sur le câble (3 m au-dessus du centre de la cabine).
static func gondola_mesh() -> ArrayMesh:
	var k := MeshKit.new()
	var red := Color(0.82, 0.12, 0.1)
	var glass := Color(0.18, 0.28, 0.36)
	var white := Color(0.92, 0.92, 0.9)
	k.box(Vector3(2.0, 0.9, 2.3), Vector3(0, -0.75, 0), red)
	k.box(Vector3(1.7, 0.15, 2.0), Vector3(0, -1.25, 0), Color(0.15, 0.15, 0.15))
	k.box(Vector3(2.04, 1.05, 2.34), Vector3(0, 0.22, 0), glass)
	for x: float in [-1.0, 1.0]:
		for z: float in [-1.15, 1.15]:
			k.box(Vector3(0.1, 1.05, 0.1), Vector3(x, 0.22, z), white)
	k.box(Vector3(0.06, 1.05, 0.08), Vector3(1.03, 0.22, 0), white)   # porte
	k.box(Vector3(2.1, 0.25, 2.4), Vector3(0, 0.85, 0), red)
	k.box(Vector3(1.5, 0.2, 1.8), Vector3(0, 1.05, 0), red)
	k.box(Vector3(0.12, 1.9, 0.12), Vector3(0, 2.05, 0), Color(0.5, 0.5, 0.52))
	k.box(Vector3(0.4, 0.35, 0.9), Vector3(0, 3.0, 0), Color(0.3, 0.3, 0.32))
	return k.commit(0.5)


func _process(delta: float) -> void:
	if cable == null:
		return
	_idle_t += delta * CableCar.SPEED
	var loop := 2.0 * cable.length
	for i in _gondolas.instance_count:
		var u := fposmod(_idle_t + i * loop / _gondolas.instance_count, loop)
		var up := u < cable.length
		var d := u if up else loop - u
		var dir := cable.dir_at(d) * (1.0 if up else -1.0)
		_gondolas.set_instance_transform(i, Transform3D(_frame(dir), cable.line_point(d, up)))
	cabin.visible = cable.riding
	if cable.riding:
		var dd := cable.s if cable.going_up else cable.length - cable.s
		var dir2 := cable.dir_at(dd) * (1.0 if cable.going_up else -1.0)
		cabin.transform = Transform3D(_frame(dir2), cable.cabin_position())
