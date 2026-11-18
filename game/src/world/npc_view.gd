class_name NpcView
extends Node3D
## Les personnages et leurs abris : Lucie devant la boutique « Mickair Shop »,
## Marcel au chalet d'alpage, Anna devant le refuge de la Brise.

const LOOKS := {
	"lucie": [{"jacket": Color(0.85, 0.2, 0.3), "pants": Color(0.2, 0.22, 0.3), "skin": Color(0.88, 0.7, 0.58),
		"hair": Color(0.35, 0.2, 0.1), "hat": "bun", "apron": Color(0.95, 0.75, 0.1)}, "NPC_ROLE_LUCIE"],
	"marcel": [{"jacket": Color(0.35, 0.45, 0.25), "pants": Color(0.35, 0.28, 0.2), "skin": Color(0.82, 0.62, 0.5),
		"hair": Color(0.75, 0.75, 0.72), "hat": "felt", "hat_color": Color(0.3, 0.22, 0.15), "beard": true}, "HUT_MARCEL"],
	"anna": [{"jacket": Color(0.55, 0.35, 0.7), "pants": Color(0.18, 0.18, 0.2), "skin": Color(0.92, 0.76, 0.64),
		"hair": Color(0.9, 0.78, 0.45), "hat": "cap", "hat_color": Color(0.15, 0.55, 0.6)}, "HUT_ANNA"],
}
const NAMES := {"lucie": "Lucie", "marcel": "Marcel", "anna": "Anna"}


func build(npcs: Npcs) -> void:
	name = "Npcs"
	for id in npcs.positions:
		var p: Vector3 = npcs.positions[id]
		var root := Node3D.new()
		root.position = p
		add_child(root)
		var look: Array = LOOKS[id]
		var who := Node3D.new()
		root.add_child(who)
		HikerView.build_person(who, look[0])
		# Abri : petit chalet derrière le personnage (façade vers lui), sur un
		# soubassement de pierre qui descend dans le sol : jamais de vide dessous.
		_box(root, Vector3(5.6, 3.0, 7.2), Vector3(0, -1.2, 6.5), Color(0.55, 0.53, 0.5))
		var hut := MeshInstance3D.new()
		hut.mesh = Landmarks._chalet(1 if id == "lucie" else 0)
		hut.scale = Vector3.ONE * 0.58
		hut.position = Vector3(0, 0, 6.5)
		hut.visibility_range_end = 3000.0
		root.add_child(hut)
		var label := Label3D.new()
		label.text = "%s\n%s" % [NAMES[id], tr(look[1])]
		label.billboard = BaseMaterial3D.BILLBOARD_ENABLED
		label.font_size = 40
		label.pixel_size = 0.01
		label.outline_size = 8
		label.position = Vector3(0, 2.5, 0)
		label.visibility_range_end = 80.0
		root.add_child(label)


func _box(parent: Node3D, size: Vector3, pos: Vector3, c: Color) -> void:
	var mi := MeshInstance3D.new()
	var b := BoxMesh.new()
	b.size = size
	mi.mesh = b
	mi.material_override = HikerView._mat(c)
	mi.position = pos
	mi.visibility_range_end = 1500.0
	parent.add_child(mi)
