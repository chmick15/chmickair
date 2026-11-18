extends CanvasLayer
## HUD du Jalon 0 : titre, aide des commandes (traduits FR/EN/ES) et
## diagnostics techniques (FPS, renderer, ticks de simulation).

var _title: Label
var _subtitle: Label
var _help: Label
var _stats: Label
var _root: Control
var pilot: DemoThermalPilot


func _ready() -> void:
	_root = MarginContainer.new()
	_root.set_anchors_preset(Control.PRESET_FULL_RECT)
	_root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	for side in ["left", "top", "right", "bottom"]:
		_root.add_theme_constant_override("margin_" + side, 20)
	add_child(_root)

	var col := VBoxContainer.new()
	col.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_root.add_child(col)
	_title = _label(40, Color.WHITE)
	_subtitle = _label(18, Color(1, 1, 1, 0.85))
	_help = _label(14, Color(1, 1, 1, 0.8))
	_stats = _label(13, Color(0.85, 1.0, 0.85))
	for l in [_title, _subtitle, _help, _stats]:
		col.add_child(l)
	_help.custom_minimum_size.y = 8
	Settings.locale_changed.connect(func(_l: String) -> void: _refresh_text())
	_refresh_text()


func _label(font_size: int, color: Color) -> Label:
	var l := Label.new()
	l.add_theme_font_size_override("font_size", font_size)
	l.add_theme_color_override("font_color", color)
	l.add_theme_color_override("font_shadow_color", Color(0, 0, 0, 0.6))
	l.add_theme_constant_override("shadow_offset_x", 1)
	l.add_theme_constant_override("shadow_offset_y", 1)
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	return l


func _refresh_text() -> void:
	_title.text = tr("TITLE")
	_subtitle.text = tr("SUBTITLE")
	_help.text = tr("HELP")


func _process(_delta: float) -> void:
	if not _stats.visible:
		return
	var alt := pilot.position.y if pilot else 0.0
	_stats.text = "%s : %d   |   %s : %s   |   %s : %d Hz   |   tick %d (%d/frame)%s\n%s : %d m   %s : +%.1f m/s   |   %s : %s   |   %s : %s · 3D %d %%" % [
		tr("STAT_FPS"), Engine.get_frames_per_second(),
		tr("STAT_RENDERER"), RenderingServer.get_current_rendering_method(),
		tr("STAT_SIM"), SimClock.TICK_RATE, SimClock.tick, SimClock.last_steps,
		("   ⏸ " + tr("PAUSED")) if SimClock.paused else "",
		tr("STAT_ALT"), roundi(alt), tr("STAT_VARIO"), pilot.climb_rate if pilot else 0.0,
		tr("STAT_LANG"), TranslationServer.get_locale().to_upper(),
		tr("STAT_QUALITY"), tr(Quality.mode_key()), roundi(Quality.render_scale() * 100.0),
	]


func toggle() -> void:
	_help.visible = not _help.visible
	_stats.visible = not _stats.visible
