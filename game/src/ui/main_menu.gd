class_name MainMenu
extends CanvasLayer
## Menu principal (Échap), organisé en onglets :
##   Partir   — choisir un lieu de départ (sélection de sites) ;
##   Météo    — préréglage, heure, évolution, et le BULLETIN affiché en direct ;
##   Pilotage — mode accessible, incidents, volume et test du vario ;
##   Réglages — marche, fatigue, langue, qualité, rappel des commandes.

signal site_chosen(poi_id: String)
signal resumed
signal bulletin_requested
signal vario_test_requested
signal test_coins_requested

const HOURS: Array[float] = [-1.0, 10.0, 12.0, 14.0, 16.0]
enum Tab { SITES, WEATHER, FLIGHT, SETTINGS }

var region: RegionData
var discovered: Dictionary
var can_resume := false
## Fournit la météo courante (Weather) pour le bulletin intégré.
var weather_provider: Callable

var _tabs: TabContainer
var _title: Label
var _subtitle: Label
var _resume: Button
var _sites_box: GridContainer
var _speed: OptionButton
var _fatigue: CheckButton
var _lang: OptionButton
var _quality: OptionButton
var _bag: OptionButton
var _test_coins: Button
var _accessible: CheckButton
var _incidents: CheckButton
var _vario: HSlider
var _vario_test: Button
var _wx: OptionButton
var _wx_hour: OptionButton
var _wx_dynamic: CheckButton
var _wx_new: Button
var _wx_text: RichTextLabel
var _labels := {}


func _init(p_region: RegionData, p_discovered: Dictionary) -> void:
	region = p_region
	discovered = p_discovered
	layer = 20


func _ready() -> void:
	var dim := ColorRect.new()
	dim.color = Color(0, 0, 0, 0.35)
	dim.set_anchors_preset(Control.PRESET_FULL_RECT)
	add_child(dim)
	var center := CenterContainer.new()
	center.set_anchors_preset(Control.PRESET_FULL_RECT)
	add_child(center)
	var panel := UiKit.panel(0.88)
	panel.custom_minimum_size = Vector2(860, 560)
	center.add_child(panel)
	var root := VBoxContainer.new()
	root.add_theme_constant_override("separation", 10)
	panel.add_child(root)

	# En-tête : titre, sous-titre, bouton Reprendre bien visible.
	var head := HBoxContainer.new()
	root.add_child(head)
	var titles := VBoxContainer.new()
	titles.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	head.add_child(titles)
	_title = UiKit.label(34)
	_title.text = "Ch'Mickair"
	titles.add_child(_title)
	_subtitle = UiKit.label(15, Color(1, 1, 1, 0.75))
	titles.add_child(_subtitle)
	_resume = UiKit.button("", func() -> void: resumed.emit(), 20)
	_resume.custom_minimum_size = Vector2(180, 48)
	head.add_child(_resume)

	_tabs = TabContainer.new()
	_tabs.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_tabs.add_theme_font_size_override("font_size", 17)
	root.add_child(_tabs)
	_build_sites_tab()
	_build_weather_tab()
	_build_flight_tab()
	_build_settings_tab()

	_labels["footer"] = UiKit.label(13, Color(1, 1, 1, 0.6))
	root.add_child(_labels["footer"])
	Settings.locale_changed.connect(func(_l: String) -> void: refresh())
	Settings.weather_changed.connect(func() -> void: _refresh_bulletin())
	refresh()


func _page(tab_name: String) -> VBoxContainer:
	var margin := MarginContainer.new()
	margin.name = tab_name
	for side in ["left", "top", "right", "bottom"]:
		margin.add_theme_constant_override("margin_" + side, 12)
	_tabs.add_child(margin)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 8)
	margin.add_child(v)
	return v


func _row(parent: Control, key: String, widget: Control) -> void:
	var h := HBoxContainer.new()
	parent.add_child(h)
	var l := UiKit.label(16)
	l.custom_minimum_size.x = 230
	_labels[key] = l
	h.add_child(l)
	widget.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	h.add_child(widget)


func _build_sites_tab() -> void:
	var v := _page("sites")
	_labels["sites_hint"] = UiKit.label(14, Color(1, 1, 1, 0.75))
	v.add_child(_labels["sites_hint"])
	var scroll := ScrollContainer.new()
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	v.add_child(scroll)
	_sites_box = GridContainer.new()
	_sites_box.columns = 2
	_sites_box.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_sites_box.add_theme_constant_override("h_separation", 16)
	scroll.add_child(_sites_box)


func _build_weather_tab() -> void:
	var page := _page("weather")
	var h := HBoxContainer.new()
	h.size_flags_vertical = Control.SIZE_EXPAND_FILL
	h.add_theme_constant_override("separation", 20)
	page.add_child(h)
	var left := VBoxContainer.new()
	left.custom_minimum_size.x = 300
	left.add_theme_constant_override("separation", 8)
	h.add_child(left)
	_labels["weather"] = UiKit.label(16, Color(1.0, 0.9, 0.6))
	left.add_child(_labels["weather"])
	_wx = OptionButton.new()
	_wx.item_selected.connect(func(_i: int) -> void: _apply_weather(false))
	left.add_child(_wx)
	_labels["wx_hour"] = UiKit.label(15)
	left.add_child(_labels["wx_hour"])
	_wx_hour = OptionButton.new()
	_wx_hour.item_selected.connect(func(_i: int) -> void: _apply_weather(false))
	left.add_child(_wx_hour)
	_wx_dynamic = CheckButton.new()
	_wx_dynamic.button_pressed = Settings.weather_dynamic
	_wx_dynamic.toggled.connect(func(_on: bool) -> void: _apply_weather(false))
	left.add_child(_wx_dynamic)
	_wx_new = UiKit.button("", func() -> void: _apply_weather(true), 15)
	left.add_child(_wx_new)
	# Le bulletin, affiché en direct à droite.
	var scroll := ScrollContainer.new()
	scroll.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	h.add_child(scroll)
	_wx_text = RichTextLabel.new()
	_wx_text.bbcode_enabled = true
	_wx_text.fit_content = true
	_wx_text.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_wx_text.add_theme_font_size_override("normal_font_size", 15)
	_wx_text.add_theme_font_size_override("bold_font_size", 16)
	scroll.add_child(_wx_text)


func _build_flight_tab() -> void:
	var v := _page("flight")
	_accessible = CheckButton.new()
	_accessible.button_pressed = Settings.accessible_flight
	_accessible.toggled.connect(func(on: bool) -> void: Settings.set_accessible_flight(on))
	v.add_child(_accessible)
	_incidents = CheckButton.new()
	_incidents.button_pressed = Settings.incidents_enabled
	_incidents.toggled.connect(func(on: bool) -> void: Settings.set_incidents(on))
	v.add_child(_incidents)
	var hv := HBoxContainer.new()
	v.add_child(hv)
	_labels["vario"] = UiKit.label(16)
	_labels["vario"].custom_minimum_size.x = 230
	hv.add_child(_labels["vario"])
	_vario = HSlider.new()
	_vario.min_value = 0.0
	_vario.max_value = 1.0
	_vario.step = 0.05
	_vario.value = Settings.vario_volume
	_vario.custom_minimum_size.x = 220
	_vario.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	_vario.value_changed.connect(func(x: float) -> void: Settings.set_vario_volume(x))
	hv.add_child(_vario)
	_vario_test = UiKit.button("", func() -> void: vario_test_requested.emit(), 15)
	hv.add_child(_vario_test)
	_labels["controls_flight"] = UiKit.label(14, Color(1, 1, 1, 0.8))
	_labels["controls_flight"].autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	v.add_child(_labels["controls_flight"])


func _build_settings_tab() -> void:
	var v := _page("settings")
	_speed = OptionButton.new()
	_speed.item_selected.connect(func(i: int) -> void: Settings.set_walk_speed_index(i))
	_row(v, "speed", _speed)
	_fatigue = CheckButton.new()
	_fatigue.button_pressed = Settings.fatigue_enabled
	_fatigue.toggled.connect(func(on: bool) -> void: Settings.set_fatigue(on))
	v.add_child(_fatigue)
	_lang = OptionButton.new()
	for l in ["Français", "English", "Español"]:
		_lang.add_item(l)
	_lang.item_selected.connect(func(i: int) -> void: Settings.set_locale(Settings.LOCALES[i]))
	_row(v, "lang", _lang)
	_quality = OptionButton.new()
	_quality.item_selected.connect(func(i: int) -> void:
		while Quality.mode != i:
			Quality.cycle_mode())
	_row(v, "quality", _quality)
	_bag = OptionButton.new()
	_bag.item_selected.connect(func(i: int) -> void: Settings.set_inventory_mode(i))
	_row(v, "bag", _bag)
	_labels["controls"] = UiKit.label(14, Color(1, 1, 1, 0.8))
	_labels["controls"].autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	v.add_child(_labels["controls"])
	# Mode test : pour essayer boutique, téléphérique, crampons sans tout ramasser.
	_test_coins = UiKit.button("", func() -> void: test_coins_requested.emit(), 15)
	v.add_child(_test_coins)


func open(p_can_resume: bool, tab: Tab = Tab.SITES) -> void:
	can_resume = p_can_resume
	visible = true
	refresh()
	_tabs.current_tab = tab


func refresh() -> void:
	if _title == null:
		return
	_subtitle.text = tr("MENU_SUBTITLE") % region.name
	_resume.text = tr("MENU_RESUME")
	_resume.visible = can_resume
	for i in 4:
		_tabs.set_tab_title(i, tr(["MENU_TAB_SITES", "MENU_TAB_WEATHER", "MENU_TAB_FLIGHT", "MENU_TAB_SETTINGS"][i]))
	_labels["sites_hint"].text = tr("MENU_SITES_HINT")
	_labels["footer"].text = tr("MENU_FOOTER")
	# Réglages
	_labels["speed"].text = tr("MENU_WALK_SPEED")
	_speed.clear()
	for k in ["SPEED_REAL", "SPEED_FAST", "SPEED_EXPRESS"]:
		_speed.add_item(tr(k))
	_speed.select(Settings.walk_speed_index)
	_fatigue.text = tr("MENU_FATIGUE")
	_labels["lang"].text = tr("MENU_LANGUAGE")
	_lang.select(maxi(Settings.LOCALES.find(TranslationServer.get_locale().substr(0, 2)), 0))
	_labels["quality"].text = tr("STAT_QUALITY")
	_quality.clear()
	for k in ["QUALITY_AUTO", "QUALITY_HIGH", "QUALITY_MEDIUM", "QUALITY_LOW"]:
		_quality.add_item(tr(k).capitalize())
	_quality.select(Quality.mode)
	_labels["controls"].text = tr("MENU_CONTROLS")
	_labels["bag"].text = tr("MENU_BAG")
	_test_coins.text = tr("MENU_TEST_COINS")
	_bag.clear()
	_bag.add_item(tr("MENU_BAG_SIMPLE"))
	_bag.add_item(tr("MENU_BAG_LIMITED"))
	_bag.select(Settings.inventory_mode)
	# Pilotage
	_accessible.text = tr("MENU_ACCESSIBLE")
	_incidents.text = tr("MENU_INCIDENTS")
	_labels["vario"].text = tr("MENU_VARIO")
	_vario_test.text = tr("MENU_VARIO_TEST")
	_labels["controls_flight"].text = tr("MENU_CONTROLS_FLIGHT")
	# Météo
	_labels["weather"].text = tr("MENU_WEATHER")
	_labels["wx_hour"].text = tr("MENU_WX_HOUR")
	_wx.clear()
	for p in WeatherPreset.all():
		_wx.add_item(tr(p.name_key))
	_wx.select(Settings.weather_index)
	_wx_hour.clear()
	for hr in HOURS:
		_wx_hour.add_item(tr("MENU_HOUR_PRESET") if hr < 0.0 else "%d:00" % int(hr))
	_wx_hour.select(maxi(HOURS.find(Settings.weather_hour), 0))
	_wx_dynamic.text = tr("MENU_WX_DYNAMIC")
	_wx_new.text = tr("MENU_WX_NEW_DAY")
	_refresh_bulletin()
	_refresh_sites()


func _refresh_bulletin() -> void:
	if _wx_text == null or not weather_provider.is_valid():
		return
	_wx_text.text = WeatherBulletin.compose(weather_provider.call(), region)


func _refresh_sites() -> void:
	for c in _sites_box.get_children():
		c.queue_free()
	for group in [["village", "MENU_GROUP_VILLAGES"], ["takeoff", "MENU_GROUP_TAKEOFFS"], ["summit", "MENU_GROUP_SUMMITS"], ["landing", "MENU_GROUP_LANDINGS"]]:
		var col := VBoxContainer.new()
		col.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		_sites_box.add_child(col)
		var head := UiKit.label(16, Color(0.7, 0.85, 1.0))
		head.text = tr(group[1])
		col.add_child(head)
		for p in region.pois_of_type(group[0]):
			var secret: bool = p.get("secret", false)
			if secret and not discovered.has(p["id"]):
				var hidden := UiKit.label(15, Color(1, 1, 1, 0.4))
				hidden.text = "   ? ? ?  (" + tr("MENU_SECRET") + ")"
				col.add_child(hidden)
				continue
			var id: String = p["id"]
			var b := UiKit.button("%s — %d m" % [p["name"], roundi(p["y"])], func() -> void: site_chosen.emit(id), 16)
			b.alignment = HORIZONTAL_ALIGNMENT_LEFT
			col.add_child(b)


func _apply_weather(new_seed: bool) -> void:
	var seed_ := Settings.weather_seed + (1 if new_seed else 0)
	Settings.set_weather(_wx.selected, HOURS[maxi(_wx_hour.selected, 0)], _wx_dynamic.button_pressed, seed_)
