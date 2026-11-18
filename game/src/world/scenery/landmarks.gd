class_name Landmarks
extends Node3D
## Repères visibles dans le monde : villages (maisons + église), manches à air
## des décollages et atterrissages, croix des sommets, et noms flottants.
## Tout en primitives (aucun asset externe).

var _wood := _mat(Color(0.42, 0.30, 0.18))
var _white := _mat(Color(0.92, 0.92, 0.9))
var _red := _mat(Color(0.85, 0.12, 0.08))
var _sock := _mat(Color(1.0, 0.45, 0.05))
## Manches à air : [racine (orientée selon le vent), segments de la manche]
var windsocks: Array = []
## Cheminées des villages (positions), pour les fumées.
var chimneys: Array[Vector3] = []
static var _chalets := {}


## Maillages de chalets partagés (construits une seule fois).
static func _chalet(v: int) -> ArrayMesh:
	if not _chalets.has(v):
		_chalets[v] = chalet_mesh(v)
	return _chalets[v]


func build(region: RegionData, trails: TrailNetwork) -> void:
	name = "Landmarks"
	for p in region.pois:
		var pos := Vector3(p["x"], region.hf.height_at(p["x"], p["z"]), p["z"])
		match p["type"]:
			"village":
				_build_village(region, trails, p, pos)
				_add_name(p["name"], pos + Vector3(0, 90, 0), 9000.0, 1.0)
			"takeoff":
				# La manche à air pend vers l'aval (pas encore de vent : Jalon 3).
				_add_windsock(pos + _downslope(p) * 15.0, region, p.get("heading_deg", 0.0))
				_add_name(p["name"], pos + Vector3(0, 25, 0), 2500.0, 0.6)
			"landing":
				_add_windsock(pos, region, 90.0)
				_add_name(p["name"], pos + Vector3(0, 25, 0), 2500.0, 0.6)
			"summit":
				_add_cross(pos)
				_add_name("%s  %d m" % [p["name"], roundi(pos.y)], pos + Vector3(0, 40, 0), 6000.0, 0.8)


static func _mat(c: Color) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_color = c
	return m


func _downslope(p: Dictionary) -> Vector3:
	var h := deg_to_rad(p.get("heading_deg", 0.0))
	return Vector3(sin(h), 0.0, -cos(h))


func _add_name(text: String, pos: Vector3, range_end: float, scale_k: float) -> void:
	var l := Label3D.new()
	l.text = text
	l.billboard = BaseMaterial3D.BILLBOARD_ENABLED
	l.fixed_size = true  # taille constante à l'écran, lisible de loin
	l.pixel_size = 0.0009 * scale_k
	l.font_size = 48
	l.outline_size = 10
	l.modulate = Color(1, 1, 1)
	l.outline_modulate = Color(0, 0, 0, 0.7)
	l.no_depth_test = false
	l.position = pos
	l.visibility_range_end = range_end
	add_child(l)


func _add_windsock(pos: Vector3, region: RegionData, heading_deg: float) -> void:
	var root := Node3D.new()
	root.position = Vector3(pos.x, region.hf.height_at(pos.x, pos.z), pos.z)
	root.rotation.y = -deg_to_rad(heading_deg)
	add_child(root)
	var pole := MeshInstance3D.new()
	var cyl := CylinderMesh.new()
	cyl.top_radius = 0.05
	cyl.bottom_radius = 0.07
	cyl.height = 6.0
	pole.mesh = cyl
	pole.material_override = _white
	pole.position.y = 3.0
	root.add_child(pole)
	# Manche : cône orange tronqué, à moitié tombant (vent faible).
	for k in 3:
		var seg := MeshInstance3D.new()
		var c := CylinderMesh.new()
		c.top_radius = 0.35 - k * 0.07
		c.bottom_radius = 0.42 - k * 0.07
		c.height = 0.7
		c.radial_segments = 10
		seg.mesh = c
		seg.material_override = _sock if k % 2 == 0 else _white
		seg.position = Vector3(0.0, 5.7 - k * 0.32, -0.35 - k * 0.6)
		seg.rotation.x = deg_to_rad(-60.0)
		root.add_child(seg)
	var segs: Array[Node3D] = []
	for c in root.get_children():
		(c as GeometryInstance3D).visibility_range_end = 1500.0
		if c != pole:
			segs.append(c)
	windsocks.append([root, segs])


func _add_cross(pos: Vector3) -> void:
	var root := Node3D.new()
	root.position = pos
	add_child(root)
	for spec in [[Vector3(0.25, 4.0, 0.25), Vector3(0, 2.0, 0)], [Vector3(2.0, 0.25, 0.25), Vector3(0, 3.0, 0)]]:
		var mi := MeshInstance3D.new()
		var b := BoxMesh.new()
		b.size = spec[0]
		mi.mesh = b
		mi.material_override = _wood
		mi.position = spec[1]
		mi.visibility_range_end = 2000.0
		root.add_child(mi)


## Hameau : quelques chalets, une fontaine, son nom flottant.
func build_hamlet(region: RegionData, trails: TrailNetwork, id: String, name_: String, center: Vector3, houses: int) -> void:
	_build_village(region, trails, {"id": id}, center, houses, 120.0, false)
	_add_name(name_, center + Vector3(0, 45, 0), 5000.0, 0.8)
	var stone := _mat(Color(0.55, 0.53, 0.5))
	var basin := MeshInstance3D.new()
	var b := CylinderMesh.new()
	b.top_radius = 1.0
	b.bottom_radius = 1.1
	b.height = 0.7
	basin.mesh = b
	basin.material_override = stone
	basin.position = center + Vector3(0, 0.2, 0)
	basin.visibility_range_end = 800.0
	add_child(basin)


## Arrêt de navette : poteau et panneau jaune « Navette ».
func add_bus_stop(pos: Vector3, label: String) -> void:
	var root := Node3D.new()
	root.position = pos
	add_child(root)
	var pole := MeshInstance3D.new()
	var c := CylinderMesh.new()
	c.top_radius = 0.05
	c.bottom_radius = 0.05
	c.height = 2.6
	pole.mesh = c
	pole.material_override = _mat(Color(0.3, 0.3, 0.32))
	pole.position.y = 1.3
	root.add_child(pole)
	var sign := MeshInstance3D.new()
	var box := BoxMesh.new()
	box.size = Vector3(0.9, 0.6, 0.05)
	sign.mesh = box
	sign.material_override = _mat(Color(1.0, 0.82, 0.1))
	sign.position.y = 2.5
	root.add_child(sign)
	var l := Label3D.new()
	l.text = label
	l.billboard = BaseMaterial3D.BILLBOARD_ENABLED
	l.font_size = 40
	l.pixel_size = 0.008
	l.outline_size = 8
	l.position.y = 3.2
	l.visibility_range_end = 120.0
	root.add_child(l)


## Village : maisons sur terrain plat autour du centre, alignées sur la pente,
## jamais sur un sentier ni dans le lac ; une église au centre.
func _build_village(region: RegionData, trails: TrailNetwork, p: Dictionary, center: Vector3, count: int = 34, spread: float = 320.0, with_church: bool = true) -> void:
	var rng := RandomNumberGenerator.new()
	rng.seed = hash(p["id"])
	var hf := region.hf
	var placed: Array[Vector2] = []
	var xforms: Array[Transform3D] = []
	var tries := 0
	while xforms.size() < count and tries < 900:
		tries += 1
		var r := sqrt(rng.randf()) * spread + 25.0
		var a := rng.randf() * TAU
		var q := Vector2(center.x, center.z) + Vector2(cos(a), sin(a)) * r
		var g := hf.gradient(q.x, q.y)
		if g.length() > 0.18 or hf.height_at(q.x, q.y) < region.lake_level + 2.0:
			continue
		if trails.distance_to_trail(q.x, q.y) < 9.0:
			continue
		var free := true
		for o in placed:
			if o.distance_to(q) < 20.0:
				free = false
				break
		if not free:
			continue
		placed.append(q)
		# Axe long de la maison dans le sens de la pente (pignon face à la vallée).
		var yaw := atan2(g.x, g.y) if g.length() > 0.02 else rng.randf() * TAU
		var s := rng.randf_range(0.8, 1.3)
		# Pied du chalet au point le plus bas de son emprise : jamais de vide dessous.
		var lo := hf.height_at(q.x, q.y)
		for o in [Vector2(5, 7), Vector2(-5, 7), Vector2(5, -7), Vector2(-5, -7)]:
			lo = minf(lo, hf.height_at(q.x + o.x * s, q.y + o.y * s))
		xforms.append(Transform3D(Basis(Vector3.UP, yaw).scaled(Vector3(s, rng.randf_range(0.95, 1.1), s)), Vector3(q.x, lo - 0.3, q.y)))
	for k in mini(3, xforms.size()):
		chimneys.append(xforms[k] * Vector3(2.2, 10.9, 3.0))
	# Trois variantes de chalets (une MultiMesh chacune : un appel de dessin).
	for v in 3:
		var mine: Array[Transform3D] = []
		for i in xforms.size():
			if i % 3 == v:
				mine.append(xforms[i])
		if mine.is_empty():
			continue
		var mm := MultiMesh.new()
		mm.transform_format = MultiMesh.TRANSFORM_3D
		mm.mesh = _chalet(v)
		mm.instance_count = mine.size()
		for i in mine.size():
			mm.set_instance_transform(i, mine[i])
		var mmi := MultiMeshInstance3D.new()
		mmi.name = "Village_%s_%d" % [p["id"], v]
		mmi.multimesh = mm
		mmi.visibility_range_end = 15000.0
		add_child(mmi)
	if not with_church:
		return
	# Église : nef + clocher pointu, au centre.
	var church := Node3D.new()
	church.position = center + Vector3(-30, 0, -20)
	church.position.y = hf.height_at(church.position.x, church.position.z) - 0.5
	add_child(church)
	var specs := [
		[BoxMesh.new(), Vector3(9, 8, 20), Vector3(0, 4, 0), _white],
		[BoxMesh.new(), Vector3(5, 20, 5), Vector3(0, 10, -11), _white],
		[CylinderMesh.new(), Vector3(0, 9, 3.6), Vector3(0, 24.5, -11), _mat(Color(0.25, 0.27, 0.3))],
	]
	for sp in specs:
		var mi := MeshInstance3D.new()
		var m: PrimitiveMesh = sp[0]
		if m is BoxMesh:
			(m as BoxMesh).size = sp[1]
		else:
			var c := m as CylinderMesh
			c.top_radius = 0.0
			c.bottom_radius = sp[1].z
			c.height = sp[1].y
			c.radial_segments = 4
		mi.mesh = m
		mi.material_override = sp[3]
		mi.position = sp[2]
		mi.visibility_range_end = 15000.0
		church.add_child(mi)


## Chalet savoyard : rez en pierre, étage en bois, pignon bois, grand toit
## débordant à deux pans, balcon en façade, fenêtres à volets, cheminée.
## Repère : faîtage selon z, façade principale (balcon) vers −z.
## variant 0/1/2 : couleurs de bois, de volets et de toit différentes.
static func chalet_mesh(variant: int = 0) -> ArrayMesh:
	var k := MeshKit.new()
	var stone: Color = [Color(0.72, 0.69, 0.63), Color(0.9, 0.88, 0.82), Color(0.66, 0.64, 0.6)][variant % 3]
	var wood: Color = [Color(0.5, 0.32, 0.18), Color(0.58, 0.4, 0.24), Color(0.42, 0.27, 0.15)][variant % 3]
	var roof: Color = [Color(0.3, 0.3, 0.32), Color(0.45, 0.22, 0.16), Color(0.36, 0.28, 0.22)][variant % 3]
	var shutter: Color = [Color(0.25, 0.45, 0.25), Color(0.7, 0.15, 0.12), Color(0.85, 0.85, 0.82)][variant % 3]
	var glass := Color(0.12, 0.16, 0.2)
	var frame := Color(0.95, 0.95, 0.92)
	k.box(Vector3(9.2, 3.5, 12.2), Vector3(0, 1.25, 0), stone)
	k.box(Vector3(9.0, 3.2, 12.0), Vector3(0, 4.6, 0), wood)
	k.prism(Vector3(9.0, 3.2, 11.9), Vector3(0, 7.8, 0), wood)
	# Toit : deux pans épais qui débordent largement (neige !).
	var ang := atan2(3.3, 5.4)
	var slope := sqrt(5.4 * 5.4 + 3.3 * 3.3)
	for side: float in [-1.0, 1.0]:
		k.box(Vector3(slope + 0.4, 0.35, 13.8), Vector3(side * 2.7, 8.0, 0), roof, Basis(Vector3.BACK, -side * ang))
	k.box(Vector3(0.5, 0.45, 13.9), Vector3(0, 9.6, 0), roof)
	# Balcon en façade.
	k.box(Vector3(8.4, 0.2, 1.4), Vector3(0, 3.35, -6.7), wood)
	k.box(Vector3(8.4, 0.9, 0.1), Vector3(0, 3.9, -7.35), wood.lightened(0.25))
	for x: float in [-4.15, 4.15]:
		k.box(Vector3(0.1, 0.9, 1.4), Vector3(x, 3.9, -6.7), wood.lightened(0.25))
	# Fenêtres à volets sur les longs pans (étage et rez).
	for sx: float in [-1.0, 1.0]:
		var x := sx * 4.53
		for z: float in [-3.5, 0.0, 3.5]:
			k.box(Vector3(0.08, 1.1, 0.9), Vector3(x, 4.7, z), glass)
			for dz: float in [-0.68, 0.68]:
				k.box(Vector3(0.1, 1.1, 0.45), Vector3(x + sx * 0.02, 4.7, z + dz), shutter)
		for z: float in [-2.5, 2.5]:
			k.box(Vector3(0.1, 1.0, 0.9), Vector3(sx * 4.63, 1.8, z), frame)
			k.box(Vector3(0.12, 0.8, 0.7), Vector3(sx * 4.64, 1.8, z), glass)
	# Façade : porte, fenêtres de l'étage et du pignon.
	k.box(Vector3(1.2, 2.2, 0.1), Vector3(2.4, 1.1, -6.12), wood.darkened(0.3))
	k.box(Vector3(1.0, 0.9, 0.1), Vector3(-2.2, 1.8, -6.12), glass)
	for x: float in [-2.2, 2.2]:
		k.box(Vector3(0.9, 1.1, 0.08), Vector3(x, 4.7, -6.03), glass)
	k.box(Vector3(0.8, 0.9, 0.08), Vector3(0, 7.4, -5.98), glass)
	k.box(Vector3(0.8, 2.2, 0.8), Vector3(2.2, 9.6, 3.0), stone)
	k.box(Vector3(1.0, 0.15, 1.0), Vector3(2.2, 10.75, 3.0), roof)
	return k.commit(0.9)
