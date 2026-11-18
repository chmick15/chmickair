class_name ShuttleMenu
extends CanvasLayer
## Arrêt de la navette : liste des destinations et prix. Choisir une
## destination paie le trajet et lance le minibus (signal `departed`).

signal departed(to_id: String)

var shuttle: Shuttle
var inventory: Inventory
var from_id := ""
var _title: Label
var _text: Label
var _options: VBoxContainer


func _init(p_shuttle: Shuttle, inv: Inventory) -> void:
	shuttle = p_shuttle
	inventory = inv
	layer = 19
	visible = false


func _ready() -> void:
	var panel := UiKit.panel(0.9)
	panel.anchor_left = 0.5
	panel.anchor_right = 0.5
	panel.anchor_top = 1.0
	panel.anchor_bottom = 1.0
	panel.offset_left = -330
	panel.offset_right = 330
	panel.offset_bottom = -24
	panel.grow_vertical = Control.GROW_DIRECTION_BEGIN
	panel.custom_minimum_size = Vector2(660, 0)
	add_child(panel)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 8)
	panel.add_child(v)
	_title = UiKit.label(20, Color(1.0, 0.85, 0.2))
	v.add_child(_title)
	_text = UiKit.label(16)
	_text.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_text.custom_minimum_size.x = 630
	v.add_child(_text)
	_options = VBoxContainer.new()
	v.add_child(_options)


func open(stop_id: String) -> void:
	from_id = stop_id
	visible = true
	_title.text = "%s · %s" % [tr("SHUTTLE_TITLE"), shuttle.stops[stop_id]["name"]]
	_text.text = tr("SHUTTLE_TEXT") % UiKit.coins(Shuttle.PRICE)
	for c in _options.get_children():
		c.queue_free()
	var here: Vector3 = shuttle.stops[stop_id]["pos"]
	var ids: Array = shuttle.stops.keys()
	ids.erase(stop_id)
	ids.sort_custom(func(a, b): return (shuttle.stops[a]["pos"] as Vector3).distance_to(here) < (shuttle.stops[b]["pos"] as Vector3).distance_to(here))
	for id: String in ids:
		var p: Vector3 = shuttle.stops[id]["pos"]
		var label := "%s  ·  %d m  ·  %s" % [shuttle.stops[id]["name"], roundi(p.y), UiKit.km(p.distance_to(here))]
		var b := UiKit.button(label, func() -> void: _go(id), 16)
		b.alignment = HORIZONTAL_ALIGNMENT_LEFT
		_options.add_child(b)
	var bye := UiKit.button(tr("NPC_BYE"), close, 16)
	bye.alignment = HORIZONTAL_ALIGNMENT_LEFT
	_options.add_child(bye)


func _go(to_id: String) -> void:
	if not inventory.spend(Shuttle.PRICE):
		UiSounds.play("deny")
		_text.text = tr("NPC_NO_MONEY") % str(Shuttle.PRICE)
		return
	UiSounds.play("purchase")
	visible = false
	departed.emit(to_id)


func close() -> void:
	visible = false
