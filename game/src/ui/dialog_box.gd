class_name DialogBox
extends CanvasLayer
## Conversation avec un personnage : phrase d'accueil, options (acheter,
## échanger, quêtes), réponse. Échap ou « Au revoir » pour fermer.

signal closed

var npcs: Npcs
var inventory: Inventory
var discovered: Dictionary
var npc := ""
var _name: Label
var _text: Label
var _options: VBoxContainer


func _init(p_npcs: Npcs, inv: Inventory, disc: Dictionary) -> void:
	npcs = p_npcs
	inventory = inv
	discovered = disc
	layer = 19
	visible = false


func _ready() -> void:
	var panel := UiKit.panel(0.9)
	# Ancré en bas de l'écran, il grandit vers le haut selon le nombre d'options.
	panel.anchor_left = 0.5
	panel.anchor_right = 0.5
	panel.anchor_top = 1.0
	panel.anchor_bottom = 1.0
	panel.offset_left = -380
	panel.offset_right = 380
	panel.offset_bottom = -24
	panel.grow_vertical = Control.GROW_DIRECTION_BEGIN
	panel.custom_minimum_size = Vector2(760, 0)
	add_child(panel)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 8)
	panel.add_child(v)
	_name = UiKit.label(20, Color(1.0, 0.9, 0.6))
	v.add_child(_name)
	_text = UiKit.label(16)
	_text.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_text.custom_minimum_size.x = 730
	v.add_child(_text)
	_options = VBoxContainer.new()
	v.add_child(_options)


func open(npc_id: String) -> void:
	npc = npc_id
	visible = true
	_name.text = "%s · %s" % [NpcView.NAMES[npc], tr("NPC_ROLE_" + npc.to_upper())]
	_text.text = tr(npcs.greeting(npc, inventory))
	_rebuild()


func _rebuild() -> void:
	for c in _options.get_children():
		c.queue_free()
	for o in npcs.options(npc, inventory):
		var label := tr(o["key"])
		if o["arg"] != "":
			var g: String = o["arg"]
			label = label % [tr(ItemCatalog.name_key(g)), ItemCatalog.ITEMS[g].get("price", 0)]
		var action: String = o["action"]
		var b := UiKit.button(label, func() -> void: _do(action), 16)
		b.alignment = HORIZONTAL_ALIGNMENT_LEFT
		_options.add_child(b)
	var bye := UiKit.button(tr("NPC_BYE"), close, 16)
	bye.alignment = HORIZONTAL_ALIGNMENT_LEFT
	_options.add_child(bye)


func _do(action: String) -> void:
	var r: Array = npcs.apply(action, inventory, discovered)
	if r[0] and (action.begins_with("buy") or action.begins_with("give") or action == "bell_done"):
		UiSounds.play("purchase")
	elif not r[0]:
		UiSounds.play("deny")
	var msg := tr(r[1])
	if r[2] != "" and msg.contains("%s"):
		var arg: String = r[2]
		msg = msg % (tr(ItemCatalog.name_key(arg)) if ItemCatalog.ITEMS.has(arg) else arg)
	_text.text = msg
	_rebuild()


func close() -> void:
	visible = false
	closed.emit()
