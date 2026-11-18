class_name ItemsView
extends Node3D
## Rendu des objets posés dans le monde : pièces dorées, utilitaires (petits
## sacs colorés), objets de collection (étoiles). Trois MultiMesh, mis à jour
## quand un objet est ramassé ou réapparaît (toutes les 0,5 s).

const PICKUP_SHADER := preload("res://shaders/pickup.gdshader")

var world: WorldItems
var inventory: Inventory
var clock: Callable  ## renvoie le temps de jeu (s)
var _mm := {}
var _timer := 0.0


func setup(w: WorldItems, inv: Inventory, p_clock: Callable) -> void:
	world = w
	inventory = inv
	clock = p_clock
	name = "Items"
	var mat := ShaderMaterial.new()
	mat.shader = PICKUP_SHADER
	var coin := CylinderMesh.new()
	coin.top_radius = 0.22
	coin.bottom_radius = 0.22
	coin.height = 0.05
	coin.radial_segments = 16
	var bag := BoxMesh.new()
	bag.size = Vector3(0.35, 0.45, 0.25)
	var star := SphereMesh.new()
	star.radius = 0.22
	star.height = 0.5
	star.radial_segments = 4
	star.rings = 2
	for kind in [["coin", coin], ["utility", bag], ["collection", star]]:
		var m: Mesh = kind[1]
		m.surface_set_material(0, mat)
		var mm := MultiMesh.new()
		mm.transform_format = MultiMesh.TRANSFORM_3D
		mm.use_colors = true
		mm.mesh = m
		mm.instance_count = world.spawns.size()
		mm.visible_instance_count = 0
		var mmi := MultiMeshInstance3D.new()
		mmi.multimesh = mm
		mmi.custom_aabb = AABB(Vector3(-20000, 0, -20000), Vector3(40000, 5000, 40000))
		mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		add_child(mmi)
		_mm[kind[0]] = mm
	refresh()


func _process(delta: float) -> void:
	_timer += delta
	if _timer > 0.5:
		_timer = 0.0
		refresh()


func refresh() -> void:
	var counts := {"coin": 0, "utility": 0, "collection": 0}
	var t: float = clock.call()
	for s in world.spawns:
		if not world.is_available(s, t, inventory):
			continue
		var id: String = s["id"]
		var k := "coin"
		match ItemCatalog.kind(id):
			ItemCatalog.Kind.UTILITY:
				k = "utility"
			ItemCatalog.Kind.COLLECTION:
				k = "collection"
		var mm: MultiMesh = _mm[k]
		var i: int = counts[k]
		var basis := Basis(Vector3.RIGHT, PI * 0.5) if k == "coin" else Basis.IDENTITY
		mm.set_instance_transform(i, Transform3D(basis, s["pos"]))
		mm.set_instance_color(i, ItemCatalog.color(id))
		counts[k] = i + 1
	for k in counts:
		(_mm[k] as MultiMesh).visible_instance_count = counts[k]
