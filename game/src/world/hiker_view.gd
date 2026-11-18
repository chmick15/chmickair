class_name HikerView
extends Node3D
## Visuel du randonneur : lit l'état du Walker (simulation) et l'interpole
## entre deux ticks. Personnage en primitives (cuisses, mollets, chaussures,
## bras articulés à l'épaule, visage, bonnet), gros sac de Hike & Fly avec
## la voile roulée dessus ; bâtons dans les mains dans les montées.
## `build_person` sert aussi aux personnages (Lucie, Marcel, Anna).

var walker: Walker
var _prev_pos := Vector3.ZERO
var _prev_heading := 0.0
var _phase := 0.0
var _legs: Array[Node3D] = []
var _arms: Array[Node3D] = []
var _body: Node3D
var _poles: Array[Node3D] = []
var _bus: Node3D

const HIKER_LOOK := {
	"jacket": Color(0.1, 0.45, 0.75), "pants": Color(0.22, 0.22, 0.25),
	"skin": Color(0.9, 0.72, 0.6), "hair": Color(0.3, 0.2, 0.12),
	"hat": "beanie", "hat_color": Color(0.95, 0.75, 0.1), "pack": true,
}


func setup(w: Walker) -> void:
	walker = w
	snap()
	_body = Node3D.new()
	add_child(_body)
	var parts := build_person(_body, HIKER_LOOK)
	_legs.assign(parts["legs"])
	_arms.assign(parts["arms"])
	# Bâtons : tenus en main (enfants des avant-bras), visibles dans les montées.
	for arm in _arms:
		var pole := MeshInstance3D.new()
		pole.mesh = _cyl(0.012, 0.012, 1.2)
		pole.material_override = _mat(Color(0.75, 0.75, 0.8))
		pole.position = Vector3(0, -0.98, -0.18)
		pole.rotation.x = 0.35
		arm.add_child(pole)
		_poles.append(pole)


## Après une téléportation : pas d'interpolation depuis l'ancienne position.
func snap() -> void:
	_prev_pos = walker.position
	_prev_heading = walker.heading
	position = walker.position


## Appelé AVANT chaque tick par le jeu : mémorise l'état précédent.
func before_tick() -> void:
	_prev_pos = walker.position
	_prev_heading = walker.heading


func _process(delta: float) -> void:
	if walker == null:
		return
	var a := SimClock.alpha
	position = _prev_pos.lerp(walker.position, a)
	rotation.y = -lerp_angle(_prev_heading, walker.heading, a)
	# Balancement des jambes et des bras, proportionnel à la vitesse de marche.
	var stride := minf(walker.speed / maxf(walker.speed_mult * walker.travel_mult, 1.0), 2.0)
	_phase += delta * stride * 4.2
	var swing := sin(_phase) * clampf(stride, 0.0, 1.6) * 0.5
	for p in _poles:
		p.visible = walker.using_poles
	if _legs.size() == 2:
		_legs[0].rotation.x = swing
		_legs[1].rotation.x = -swing
		var arm_swing := swing * (0.5 if walker.using_poles else 0.8)
		_arms[0].rotation.x = -arm_swing - (0.25 if walker.using_poles else 0.0)
		_arms[1].rotation.x = arm_swing - (0.25 if walker.using_poles else 0.0)
		_body.position.y = absf(cos(_phase)) * 0.04 * clampf(stride, 0.0, 1.0)


## Construit une silhouette sous `parent` ; renvoie {legs, arms} (pivots).
## look : jacket, pants, skin, hair, hat (beanie/cap/felt/bun/none),
## hat_color, pack (bool), beard (bool), apron (Color, optionnel).
static func build_person(parent: Node3D, look: Dictionary) -> Dictionary:
	var jacket := _mat(look["jacket"])
	var pants := _mat(look["pants"])
	var skin := _mat(look["skin"])
	var hair := _mat(look["hair"])
	var boot := _mat(Color(0.3, 0.2, 0.12))
	var legs: Array[Node3D] = []
	var arms: Array[Node3D] = []
	# Repère local : −z = avant.
	_add(parent, _box(Vector3(0.36, 0.2, 0.24)), pants, Vector3(0, 1.0, 0))
	var torso := _add(parent, _capsule(0.19, 0.66), jacket, Vector3(0, 1.36, 0))
	torso.scale = Vector3(1.15, 1.0, 0.8)
	_add(parent, _cyl(0.06, 0.07, 0.1), skin, Vector3(0, 1.66, 0))
	var head := _add(parent, _sphere(0.115), skin, Vector3(0, 1.79, 0))
	head.scale = Vector3(0.92, 1.05, 0.98)
	for x: float in [-0.04, 0.04]:
		_add(parent, _box(Vector3(0.025, 0.02, 0.01)), _mat(Color(0.1, 0.1, 0.1)), Vector3(x, 1.8, -0.11))
	_add(parent, _box(Vector3(0.025, 0.04, 0.03)), skin, Vector3(0, 1.77, -0.115))
	var h := _add(parent, _sphere(0.122), hair, Vector3(0, 1.815, 0.02))
	h.scale = Vector3(0.98, 0.8, 0.98)
	if look.get("beard", false):
		_add(parent, _box(Vector3(0.16, 0.08, 0.06)), hair, Vector3(0, 1.71, -0.09))
	var hc := _mat(look.get("hat_color", Color(0.3, 0.3, 0.3)))
	match look.get("hat", "none"):
		"beanie":
			_add(parent, _sphere(0.125), hc, Vector3(0, 1.85, 0.01)).scale = Vector3(1, 0.75, 1)
			_add(parent, _sphere(0.04), hc, Vector3(0, 1.95, 0.01))
		"cap":
			_add(parent, _cyl(0.118, 0.125, 0.08), hc, Vector3(0, 1.87, 0.01))
			_add(parent, _box(Vector3(0.16, 0.02, 0.12)), hc, Vector3(0, 1.84, -0.15))
		"felt":
			_add(parent, _cyl(0.24, 0.24, 0.02), hc, Vector3(0, 1.86, 0))
			_add(parent, _cyl(0.1, 0.125, 0.14), hc, Vector3(0, 1.93, 0))
		"bun":
			_add(parent, _sphere(0.065), hair, Vector3(0, 1.86, 0.12))
	if look.has("apron"):
		_add(parent, _box(Vector3(0.34, 0.6, 0.02)), _mat(look["apron"]), Vector3(0, 1.15, -0.17))
	if look.get("pack", false):
		var pack := _mat(Color(0.85, 0.25, 0.1))
		_add(parent, _box(Vector3(0.42, 0.62, 0.3)), pack, Vector3(0, 1.34, 0.29))
		_add(parent, _box(Vector3(0.34, 0.2, 0.06)), _mat(Color(0.6, 0.15, 0.05)), Vector3(0, 1.18, 0.46))
		var wing := _add(parent, _cyl(0.15, 0.15, 0.5), _mat(Color(0.95, 0.85, 0.15)), Vector3(0, 1.77, 0.27))
		wing.rotation.z = PI / 2
		for x: float in [-0.12, 0.12]:
			_add(parent, _box(Vector3(0.05, 0.5, 0.03)), _mat(Color(0.15, 0.15, 0.15)), Vector3(x, 1.38, -0.16))
	for side: float in [-1.0, 1.0]:
		var hip := Node3D.new()
		hip.position = Vector3(0.1 * side, 0.98, 0)
		parent.add_child(hip)
		_add(hip, _capsule(0.085, 0.52), pants, Vector3(0, -0.24, 0))
		_add(hip, _capsule(0.07, 0.5), pants, Vector3(0, -0.66, 0))
		_add(hip, _box(Vector3(0.13, 0.12, 0.27)), boot, Vector3(0, -0.92, -0.05))
		legs.append(hip)
		var sh := Node3D.new()
		sh.position = Vector3(0.25 * side, 1.56, 0)
		parent.add_child(sh)
		_add(sh, _capsule(0.06, 0.36), jacket, Vector3(0, -0.17, 0))
		_add(sh, _capsule(0.052, 0.34), jacket, Vector3(0, -0.46, -0.03))
		_add(sh, _sphere(0.05), skin, Vector3(0, -0.66, -0.05))
		arms.append(sh)
	return {"legs": legs, "arms": arms}


## Dans la navette : on montre le minibus à la place du randonneur.
func set_in_vehicle(on: bool) -> void:
	if _bus == null:
		_bus = Node3D.new()
		var mi := MeshInstance3D.new()
		mi.mesh = bus_mesh()
		_bus.add_child(mi)
		for side: float in [-1.0, 1.0]:
			var l := Label3D.new()
			l.text = TranslationServer.translate("SHUTTLE_SIGN")
			l.font_size = 64
			l.pixel_size = 0.006
			l.modulate = Color(0.1, 0.25, 0.45)
			l.position = Vector3(1.03 * side, 0.9, 0.4)
			l.rotation.y = PI / 2 * side
			_bus.add_child(l)
		add_child(_bus)
	_bus.visible = on
	_body.visible = not on


## Minibus des pilotes : caisse blanche, bande vitrée, pare-brise incliné,
## bandeau jaune, roues, phares, et des sacs de parapente sur la galerie.
static func bus_mesh() -> ArrayMesh:
	var k := MeshKit.new()
	var white := Color(0.95, 0.95, 0.93)
	var glass := Color(0.16, 0.24, 0.32)
	k.box(Vector3(2.0, 1.0, 5.0), Vector3(0, 0.95, 0), white)
	k.box(Vector3(2.02, 0.78, 4.2), Vector3(0, 1.84, 0.4), glass)
	for z: float in [-0.5, 0.8, 2.05]:
		k.box(Vector3(2.04, 0.78, 0.12), Vector3(0, 1.84, z), white)
	k.box(Vector3(2.0, 0.22, 4.4), Vector3(0, 2.33, 0.35), white)
	k.box(Vector3(1.9, 0.95, 0.08), Vector3(0, 1.8, -1.95), glass, Basis(Vector3.RIGHT, -0.5))
	k.box(Vector3(2.0, 0.5, 0.5), Vector3(0, 1.5, -2.05), white, Basis(Vector3.RIGHT, -0.5))
	k.box(Vector3(2.03, 0.2, 5.03), Vector3(0, 1.22, 0), Color(1.0, 0.78, 0.1))
	k.box(Vector3(1.2, 0.3, 0.05), Vector3(0, 0.8, -2.51), Color(0.15, 0.15, 0.15))
	for x: float in [-0.72, 0.72]:
		k.box(Vector3(0.3, 0.16, 0.05), Vector3(x, 1.0, -2.51), Color(1.0, 0.97, 0.8))
		k.box(Vector3(0.2, 0.14, 0.05), Vector3(x, 1.0, 2.51), Color(0.8, 0.1, 0.08))
	for x: float in [-0.92, 0.92]:
		for z: float in [-1.6, 1.6]:
			k.cyl(0.38, 0.38, 0.26, Vector3(x, 0.38, z), Color(0.08, 0.08, 0.08), Basis(Vector3.FORWARD, PI / 2), 14)
			k.cyl(0.2, 0.2, 0.28, Vector3(x, 0.38, z), Color(0.6, 0.6, 0.62), Basis(Vector3.FORWARD, PI / 2), 8)
	for x: float in [-0.75, 0.75]:
		k.box(Vector3(0.06, 0.12, 3.6), Vector3(x, 2.5, 0.5), Color(0.2, 0.2, 0.2))
	var bags := [Color(0.85, 0.2, 0.15), Color(0.15, 0.45, 0.8), Color(0.2, 0.65, 0.3)]
	for i in 3:
		k.box(Vector3(0.55, 0.4, 0.9), Vector3(-0.6 + 0.6 * i, 2.75, -0.5 + 0.9 * (i % 2)), bags[i])
	return k.commit(0.5)


static func _add(parent: Node3D, mesh: Mesh, mat: Material, pos: Vector3) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	mi.mesh = mesh
	mi.material_override = mat
	mi.position = pos
	parent.add_child(mi)
	return mi


static func _mat(c: Color) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_color = c
	m.roughness = 0.85
	return m


static func _capsule(r: float, h: float) -> CapsuleMesh:
	var c := CapsuleMesh.new()
	c.radius = r
	c.height = h
	c.radial_segments = 10
	c.rings = 3
	return c


static func _cyl(rt: float, rb: float, h: float) -> CylinderMesh:
	var c := CylinderMesh.new()
	c.top_radius = rt
	c.bottom_radius = rb
	c.height = h
	c.radial_segments = 12
	c.rings = 1
	return c


static func _sphere(r: float) -> SphereMesh:
	var s := SphereMesh.new()
	s.radius = r
	s.height = r * 2.0
	s.radial_segments = 12
	s.rings = 7
	return s


static func _box(size: Vector3) -> BoxMesh:
	var b := BoxMesh.new()
	b.size = size
	return b
