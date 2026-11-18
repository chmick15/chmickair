class_name HikeHud
extends CanvasLayer
## HUD de randonnée : instruments (altitude, vitesse, dénivelés, énergie),
## guidage vers la destination, messages et aide des touches.

var walker: Walker
var region: RegionData

var _help: Label
var _stats: Label
var _energy_bar: ProgressBar
var _energy_row: Control
var _guide: Label
var _toast: Label
var _toast_time := 0.0
var _tech: Label
var _prompt: Label
var _coins: Label
var _dest_name := ""


func _init(p_walker: Walker, p_region: RegionData) -> void:
	walker = p_walker
	region = p_region
	layer = 5


func _ready() -> void:
	var root := Control.new()
	root.set_anchors_preset(Control.PRESET_FULL_RECT)
	root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(root)

	var top := VBoxContainer.new()
	top.position = Vector2(18, 14)
	top.mouse_filter = Control.MOUSE_FILTER_IGNORE
	root.add_child(top)
	var title := UiKit.label(24)
	title.text = "Ch'Mickair — " + region.name
	top.add_child(title)
	_help = UiKit.label(14, Color(1, 1, 1, 0.85))
	top.add_child(_help)

	_tech = UiKit.label(12, Color(0.8, 1, 0.8, 0.8))
	_tech.set_anchors_preset(Control.PRESET_TOP_RIGHT)
	_tech.position = Vector2(-360, 14)
	_tech.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	_tech.custom_minimum_size.x = 340
	root.add_child(_tech)

	var box := UiKit.panel()
	box.set_anchors_preset(Control.PRESET_BOTTOM_LEFT)
	box.position = Vector2(18, -190)
	box.grow_vertical = Control.GROW_DIRECTION_BEGIN
	root.add_child(box)
	var col := VBoxContainer.new()
	box.add_child(col)
	_stats = UiKit.label(16)
	col.add_child(_stats)
	_energy_row = HBoxContainer.new()
	col.add_child(_energy_row)
	var el := UiKit.label(15)
	el.text = tr("HUD_ENERGY")
	el.name = "EnergyLabel"
	_energy_row.add_child(el)
	_energy_bar = ProgressBar.new()
	_energy_bar.custom_minimum_size = Vector2(170, 16)
	_energy_bar.max_value = 100.0
	_energy_bar.show_percentage = false
	_energy_row.add_child(_energy_bar)

	_guide = UiKit.label(18, Color(1.0, 0.95, 0.7))
	_guide.set_anchors_preset(Control.PRESET_CENTER_TOP)
	_guide.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_guide.position = Vector2(-400, 64)
	_guide.custom_minimum_size.x = 800
	root.add_child(_guide)

	_toast = UiKit.label(22, Color(1, 1, 1))
	_toast.set_anchors_preset(Control.PRESET_CENTER_BOTTOM)
	_toast.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_toast.position = Vector2(-450, -120)
	_toast.custom_minimum_size.x = 900
	_toast.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	root.add_child(_toast)

	_prompt = UiKit.label(20, Color(1.0, 1.0, 0.75))
	_prompt.set_anchors_preset(Control.PRESET_CENTER_BOTTOM)
	_prompt.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_prompt.position = Vector2(-400, -170)
	_prompt.custom_minimum_size.x = 800
	root.add_child(_prompt)
	_coins = UiKit.label(18, Color(1.0, 0.85, 0.3))
	_coins.set_anchors_preset(Control.PRESET_TOP_RIGHT)
	_coins.position = Vector2(-360, 64)
	_coins.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	_coins.custom_minimum_size.x = 340
	root.add_child(_coins)
	Settings.locale_changed.connect(func(_l: String) -> void: _refresh_static())
	_refresh_static()


func _refresh_static() -> void:
	var keys := "%s%s%s%s" % [_key_label(KEY_W), _key_label(KEY_A), _key_label(KEY_S), _key_label(KEY_D)]
	_help.text = tr("HELP_HIKE") % keys
	(_energy_row.get_node("EnergyLabel") as Label).text = tr("HUD_ENERGY") + "  "


## Lettre affichée sur le clavier du joueur pour une touche physique
## (W en QWERTY devient Z en AZERTY).
static func _key_label(physical: Key) -> String:
	# (non disponible sans fenêtre ni dans le navigateur : on affiche la lettre QWERTY)
	if DisplayServer.get_name() == "headless" or OS.has_feature("web"):
		return OS.get_keycode_string(physical)
	var k := DisplayServer.keyboard_get_label_from_physical(physical)
	return OS.get_keycode_string(k if k != KEY_NONE else physical)


func toggle_help() -> void:
	_help.visible = not _help.visible
	_tech.visible = _help.visible


func toast(text: String, seconds: float = 4.0) -> void:
	_toast.text = text
	_toast_time = seconds


## Invite d'action contextuelle (« E : parler à Lucie »…), vide = rien.
func set_prompt(text: String) -> void:
	_prompt.text = text


func set_status(coins: int, bag: String) -> void:
	_coins.text = "%s   %s" % [UiKit.coins(coins), bag]


func set_destination(poi_name: String) -> void:
	_dest_name = poi_name


func _process(delta: float) -> void:
	_toast_time -= delta
	_toast.modulate.a = clampf(_toast_time, 0.0, 1.0)
	var trail_txt := tr("HUD_ON_TRAIL") if walker.on_trail else tr("HUD_OFF_TRAIL")
	_stats.text = "%s : %d m      %s : %.1f km/h\n%s : %s      %s : +%d / −%d m\n%s : %s      %s" % [
		tr("HUD_ALT"), roundi(walker.position.y), tr("HUD_SPEED"), walker.speed * 3.6,
		tr("HUD_DIST"), UiKit.km(walker.distance_m), tr("HUD_ELEV"), roundi(walker.ascent_m), roundi(walker.descent_m),
		tr("HUD_TIME"), UiKit.duration(walker.moving_time_s), trail_txt,
	]
	_energy_row.visible = walker.fatigue_enabled
	_energy_bar.value = walker.energy * 100.0
	var fill := Color(0.3, 0.85, 0.35) if walker.energy > 0.3 else Color(0.95, 0.45, 0.2)
	var sb := StyleBoxFlat.new()
	sb.bg_color = fill
	_energy_bar.add_theme_stylebox_override("fill", sb)
	_update_guide()
	_tech.text = "%s %d · %s %s · 3D %d %%" % [tr("STAT_FPS"), Engine.get_frames_per_second(), tr("STAT_QUALITY"), tr(Quality.mode_key()), roundi(Quality.render_scale() * 100.0)]


func _update_guide() -> void:
	if not walker.is_following():
		_guide.text = ""
		return
	var end := walker.route[walker.route.size() - 1]
	var remaining := PackedVector3Array([walker.position])
	remaining.append_array(walker.route.slice(walker.route_index))
	var st := TrailNetwork.path_stats(remaining)
	var to := Vector2(end.x - walker.position.x, end.z - walker.position.z)
	var bearing := fposmod(rad_to_deg(atan2(to.x, -to.y)), 360.0)
	_guide.text = "» %s   ·   %s   ·   %s %03d°   ·   D+ %d m  D− %d m   (%s)" % [
		_dest_name, UiKit.km(st.x), tr("HUD_BEARING"), roundi(bearing), roundi(st.y), roundi(st.z), tr("HUD_STOP_FOLLOW")]
