class_name InventoryScreen
extends CanvasLayer
## Sac et progression (touche I) : utilitaires (avec « Utiliser »), poids du
## sac, pièces, matériel possédé, et carnet de collection (11 souvenirs + l'insigne des sommets).

var inventory: Inventory
var walker: Walker
var _root: VBoxContainer
var _bag: VBoxContainer
var _gear: VBoxContainer
var _collection: GridContainer
var _header: Label


func _init(inv: Inventory, w: Walker) -> void:
	inventory = inv
	walker = w
	layer = 18
	visible = false


func _ready() -> void:
	var dim := ColorRect.new()
	dim.color = Color(0, 0, 0, 0.4)
	dim.set_anchors_preset(Control.PRESET_FULL_RECT)
	add_child(dim)
	var center := CenterContainer.new()
	center.set_anchors_preset(Control.PRESET_FULL_RECT)
	add_child(center)
	var panel := UiKit.panel(0.9)
	panel.custom_minimum_size = Vector2(820, 480)
	center.add_child(panel)
	_root = VBoxContainer.new()
	_root.add_theme_constant_override("separation", 10)
	panel.add_child(_root)
	_header = UiKit.label(22, Color(1.0, 0.9, 0.6))
	_root.add_child(_header)
	var cols := HBoxContainer.new()
	cols.add_theme_constant_override("separation", 24)
	_root.add_child(cols)
	_bag = VBoxContainer.new()
	_bag.custom_minimum_size.x = 260
	cols.add_child(_bag)
	_gear = VBoxContainer.new()
	_gear.custom_minimum_size.x = 220
	cols.add_child(_gear)
	var colbox := VBoxContainer.new()
	cols.add_child(colbox)
	_collection = GridContainer.new()
	_collection.columns = 2
	colbox.add_child(_collection)
	var close := UiKit.button("", func() -> void: visible = false)
	close.name = "Close"
	_root.add_child(close)
	inventory.changed.connect(refresh)
	Settings.locale_changed.connect(func(_l: String) -> void: refresh())
	refresh()


func open() -> void:
	visible = true
	refresh()


func refresh() -> void:
	if _root == null:
		return
	(_root.find_child("Close", true, false) as Button).text = tr("INV_CLOSE")
	var weight := ""
	if inventory.mode == Inventory.Mode.BACKPACK:
		weight = "   ·   " + tr("INV_WEIGHT") % [inventory.pack_kg(), Inventory.MAX_PACK_KG]
	_header.text = tr("INV_TITLE") + "   ·   " + UiKit.coins(inventory.coins) + weight
	for box in [_bag, _gear, _collection]:
		for c in box.get_children():
			c.queue_free()
	_title(_bag, "INV_BAG")
	var any := false
	for id in ItemCatalog.ids_of(ItemCatalog.Kind.UTILITY):
		var n := inventory.count(id)
		if n == 0:
			continue
		any = true
		var row := HBoxContainer.new()
		_bag.add_child(row)
		var l := UiKit.label(15, ItemCatalog.color(id).lightened(0.3))
		l.text = "%s ×%d" % [tr(ItemCatalog.name_key(id)), n]
		l.custom_minimum_size.x = 160
		l.tooltip_text = tr(ItemCatalog.desc_key(id))
		l.mouse_filter = Control.MOUSE_FILTER_PASS
		row.add_child(l)
		if ItemCatalog.ITEMS[id].has("energy"):
			var item_id: String = id
			row.add_child(UiKit.button(tr("INV_USE"), func() -> void: inventory.use(item_id, walker), 14))
	if not any:
		var e := UiKit.label(14, Color(1, 1, 1, 0.5))
		e.text = tr("INV_EMPTY")
		_bag.add_child(e)
	_title(_gear, "INV_GEAR")
	for id in ItemCatalog.ids_of(ItemCatalog.Kind.GEAR):
		var l := UiKit.label(15, Color.WHITE if inventory.has_gear(id) else Color(1, 1, 1, 0.35))
		l.text = ("[x] " if inventory.has_gear(id) else "[  ] ") + tr(ItemCatalog.name_key(id))
		l.tooltip_text = tr(ItemCatalog.desc_key(id))
		l.mouse_filter = Control.MOUSE_FILTER_PASS
		_gear.add_child(l)
	var head := UiKit.label(16, Color(1.0, 0.9, 0.6))
	head.text = tr("INV_COLLECTION") % [inventory.collection_count(), ItemCatalog.ids_of(ItemCatalog.Kind.COLLECTION).size()]
	_collection.add_child(head)
	_collection.add_child(Control.new())
	for id in ItemCatalog.ids_of(ItemCatalog.Kind.COLLECTION):
		var found := inventory.count(id) > 0
		var l := UiKit.label(14, ItemCatalog.color(id).lightened(0.2) if found else Color(1, 1, 1, 0.3))
		l.text = tr(ItemCatalog.name_key(id)) if found else "? ? ?"
		l.custom_minimum_size.x = 150
		_collection.add_child(l)


func _title(box: VBoxContainer, key: String) -> void:
	var t := UiKit.label(16, Color(0.7, 0.85, 1.0))
	t.text = tr(key)
	box.add_child(t)
