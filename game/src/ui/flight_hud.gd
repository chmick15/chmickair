class_name FlightHud
extends CanvasLayer
## Instruments de vol, disposition inspirée des écrans de vol libre (XCTrack) :
## à droite, grand vario + altitude + vitesses + finesse ; à gauche, position
## des commandes (freins, accélérateur, sellette) ; en haut, messages.

var pg: Paraglider
var camera: FollowCamera
var weather: Weather
## Assistant de thermique : trace des 30 dernières secondes (position, vario).
var _track: Array[Vector3] = []
var _track_timer := 0.0
var _assist: Control

var _vario: Label
var _vario_bar: ColorRect
var _vario_bar_bg: ColorRect
var _info: Label
var _help: Label
var _event: Label
var _event_time := 0.0
var _controls: Control
var _vario_f := 0.0


func _init(p: Paraglider, cam: FollowCamera) -> void:
	pg = p
	camera = cam
	layer = 6


func _ready() -> void:
	var root := Control.new()
	root.set_anchors_preset(Control.PRESET_FULL_RECT)
	root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(root)

	var panel := UiKit.panel(0.5)
	panel.set_anchors_preset(Control.PRESET_CENTER_RIGHT)
	panel.position = Vector2(-250, -170)
	panel.custom_minimum_size = Vector2(230, 0)
	root.add_child(panel)
	var col := VBoxContainer.new()
	panel.add_child(col)
	_vario = UiKit.label(46)
	_vario.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	col.add_child(_vario)
	_info = UiKit.label(16)
	col.add_child(_info)

	# Barre de vario verticale (±5 m/s) à côté du panneau.
	_vario_bar_bg = ColorRect.new()
	_vario_bar_bg.color = Color(0, 0, 0, 0.35)
	_vario_bar_bg.set_anchors_preset(Control.PRESET_CENTER_RIGHT)
	_vario_bar_bg.position = Vector2(-275, -150)
	_vario_bar_bg.size = Vector2(16, 300)
	root.add_child(_vario_bar_bg)
	_vario_bar = ColorRect.new()
	_vario_bar_bg.add_child(_vario_bar)

	_controls = Control.new()
	_controls.set_anchors_preset(Control.PRESET_BOTTOM_LEFT)
	_controls.position = Vector2(24, -170)
	_controls.custom_minimum_size = Vector2(220, 150)
	_controls.draw.connect(_draw_controls)
	root.add_child(_controls)

	_event = UiKit.label(26, Color(1.0, 0.92, 0.6))
	_event.set_anchors_preset(Control.PRESET_CENTER_TOP)
	_event.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_event.position = Vector2(-450, 90)
	_event.custom_minimum_size.x = 900
	_event.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	root.add_child(_event)

	# Assistant de thermique (comme XCTrack) : vue de dessus centrée sur le
	# pilote, cap en haut ; chaque point = où l'on était, coloré par le vario.
	_assist = Control.new()
	_assist.set_anchors_preset(Control.PRESET_TOP_RIGHT)
	_assist.position = Vector2(-490, 20)
	_assist.custom_minimum_size = Vector2(220, 220)
	_assist.draw.connect(_draw_assistant)
	root.add_child(_assist)

	_help = UiKit.label(13, Color(1, 1, 1, 0.85))
	_help.set_anchors_preset(Control.PRESET_BOTTOM_LEFT)
	_help.position = Vector2(260, -46)
	_help.custom_minimum_size.x = 900
	_help.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	root.add_child(_help)


## Avec l'écran GPS, le panneau d'instruments et l'assistant font doublon : on les masque.
func set_compact(on: bool) -> void:
	for n in [_vario_bar_bg, _assist]:
		n.visible = not on
	_vario.get_parent().get_parent().visible = not on


func show_event(text: String, seconds: float = 3.5) -> void:
	_event.text = text
	_event_time = seconds


func toggle_help() -> void:
	_help.visible = not _help.visible


func _process(delta: float) -> void:
	if pg == null:
		return
	_event_time -= delta
	_event.modulate.a = clampf(_event_time, 0.0, 1.0)
	_vario_f = lerpf(_vario_f, pg.vario, clampf(delta / 0.4, 0.0, 1.0))
	var v := _vario_f
	_vario.text = "%+.1f" % v
	_vario.add_theme_color_override("font_color", Color(0.3, 1.0, 0.4) if v > 0.1 else (Color(1.0, 0.4, 0.3) if v < -2.0 else Color.WHITE))
	var h := clampf(v / 5.0, -1.0, 1.0) * 150.0
	_vario_bar.color = Color(0.3, 0.9, 0.4) if v > 0.0 else Color(0.95, 0.4, 0.3)
	_vario_bar.position = Vector2(0, 150.0 - maxf(h, 0.0))
	_vario_bar.size = Vector2(16, absf(h))
	var glide := pg.ground_speed / maxf(-pg.vario, 0.05) if pg.vario < -0.05 else INF
	_info.text = "%s  %d m\n%s  %d m\n%s  %.0f km/h\n%s  %.0f km/h\n%s  %s\n%s  %03d°\nG  %.1f\n%s" % [
		tr("FH_ALT"), roundi(pg.altitude()),
		tr("FH_AGL"), roundi(pg.height_above_ground()),
		tr("FH_AIRSPEED"), pg.airspeed * 3.6,
		tr("FH_GROUND"), pg.ground_speed * 3.6,
		tr("FH_GLIDE"), "—" if glide > 99.0 else "%.1f" % glide,
		tr("FH_HEADING"), roundi(pg.heading_deg),
		pg.g_load,
		tr(camera.mode_key()),
	]
	_help.text = tr("HELP_FLIGHT_INFLATE") if pg.state == Paraglider.State.INFLATING or pg.state == Paraglider.State.GROUND else tr("HELP_FLIGHT")
	_controls.queue_redraw()
	_track_timer += delta
	if _track_timer >= 0.25 and pg.state == Paraglider.State.FLYING:
		_track_timer = 0.0
		var p := pg.pilot_world_position()
		_track.append(Vector3(p.x, p.z, _vario_f))
		if _track.size() > 120:
			_track.pop_front()
	_assist.queue_redraw()


func _draw_assistant() -> void:
	var c := Vector2(110, 110)
	var radius := 100.0
	_assist.draw_circle(c, radius, Color(0, 0, 0, 0.35))
	_assist.draw_arc(c, radius, 0, TAU, 48, Color(1, 1, 1, 0.3), 1.0)
	var font := ThemeDB.fallback_font
	if pg == null or _track.is_empty():
		return
	var me := pg.pilot_world_position()
	var hdg := deg_to_rad(pg.heading_deg)
	var scale := radius / 80.0  # 80 m au bord du cercle
	for t in _track:
		var rel := Vector2(t.x - me.x, t.y - me.z)
		# Rotation : le cap du pilote vers le haut de l'écran.
		var r := rel.rotated(-hdg) * scale
		if r.length() > radius:
			continue
		var v: float = t.z
		var col := Color(0.3, 0.95, 0.4) if v > 0.2 else (Color(0.95, 0.4, 0.3) if v < -1.5 else Color(0.9, 0.9, 0.9, 0.6))
		_assist.draw_circle(c + r, clampf(2.0 + absf(v) * 1.6, 2.0, 8.0), col)
	_assist.draw_colored_polygon(PackedVector2Array([c + Vector2(0, -9), c + Vector2(6, 7), c + Vector2(-6, 7)]), Color.WHITE)
	# Vent : flèche (vers où il souffle) par rapport au cap.
	if weather:
		var w := weather.wind_at(me)
		var hv := Vector2(w.x, w.z)
		if hv.length() > 0.3:
			var d := hv.normalized().rotated(-hdg)
			var tip := c + d * (radius - 12.0)
			_assist.draw_line(c + d * (radius - 40.0), tip, Color(0.6, 0.85, 1.0), 3.0)
			_assist.draw_colored_polygon(PackedVector2Array([tip, tip - d * 10.0 + d.orthogonal() * 6.0, tip - d * 10.0 - d.orthogonal() * 6.0]), Color(0.6, 0.85, 1.0))
		_assist.draw_string(font, Vector2(4, 214), "%s %d km/h" % [tr("FH_WIND"), roundi(hv.length() * 3.6)], HORIZONTAL_ALIGNMENT_LEFT, -1, 14)
		var base := weather.convection_top()
		_assist.draw_string(font, Vector2(4, 16), "%s %d m" % [tr("FH_CEILING"), roundi(base)], HORIZONTAL_ALIGNMENT_LEFT, -1, 13, Color(1, 1, 1, 0.8))


## Jauges des commandes : freins G/D (descendent quand on tire), accélérateur,
## sellette, et état de la voile (fermeture, oreilles, décrochage).
func _draw_controls() -> void:
	var font := ThemeDB.fallback_font
	var bg := Color(0, 0, 0, 0.4)
	for k in 2:
		var x := 10.0 + k * 50.0
		var b := pg.brake_left if k == 0 else pg.brake_right
		_controls.draw_rect(Rect2(x, 0, 26, 110), bg)
		var col := Color(0.35, 0.8, 1.0) if b < 0.6 else Color(1.0, 0.45, 0.25)
		_controls.draw_rect(Rect2(x, 0, 26, 110 * b), col)
		_controls.draw_string(font, Vector2(x, 130), tr("FH_BRAKE_L") if k == 0 else tr("FH_BRAKE_R"), HORIZONTAL_ALIGNMENT_LEFT, -1, 13)
	_controls.draw_rect(Rect2(110, 0, 18, 110), bg)
	_controls.draw_rect(Rect2(110, 110 - 110 * pg.speedbar, 18, 110 * pg.speedbar), Color(0.95, 0.85, 0.2))
	_controls.draw_string(font, Vector2(104, 130), tr("FH_BAR"), HORIZONTAL_ALIGNMENT_LEFT, -1, 13)
	_controls.draw_rect(Rect2(140, 50, 70, 10), bg)
	_controls.draw_rect(Rect2(175 + 33 * pg.weight_shift - 4, 46, 8, 18), Color.WHITE)
	_controls.draw_string(font, Vector2(140, 40), tr("FH_SHIFT"), HORIZONTAL_ALIGNMENT_LEFT, -1, 13)
	var status := ""
	if pg.big_ears:
		status = tr("FH_BIG_EARS")
	elif pg.collapsed_fraction > 0.1:
		status = tr("FH_COLLAPSED") % roundi(pg.collapsed_fraction * 100.0)
	elif pg.stalled:
		status = tr("FH_STALLED")
	if status != "":
		_controls.draw_string(font, Vector2(140, 100), status, HORIZONTAL_ALIGNMENT_LEFT, -1, 15, Color(1.0, 0.5, 0.3))
