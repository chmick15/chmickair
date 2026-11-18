class_name GpsDevice
extends CanvasLayer
## GPS-vario « moderne », dans l'esprit des écrans de vol libre (XCTrack,
## FlySkyHy) : une carte orientée cap en haut qui GUIDE le joueur (sentiers,
## lieux, itinéraire, trace), et des champs de données lisibles d'un coup d'œil.
##  - À pied : altitude, vitesse, destination, distance, dénivelé et temps restants.
##  - En vol : vario (grand), altitude, hauteur sol, vitesse sol, finesse, vent ;
##    la trace est colorée par le vario (repérer le thermique).
## Touches : + / − zoom ; N : afficher / masquer.

const W := 340.0
const MAP_H := 230.0
const ZOOMS: Array[float] = [4.0, 8.0, 16.0, 32.0, 64.0]  ## mètres par pixel

var region: RegionData
var trails: TrailNetwork
var walker: Walker
var paraglider: Paraglider
var weather: Weather
var discovered: Dictionary
var flying := false
var dest_name := ""
var markers: Callable

var _tex: Texture2D
var _zoom := 1
var _frame: PanelContainer
var _map: Control
var _status: Label
var _fields: GridContainer
var _field_labels: Array[Label] = []
var _field_values: Array[Label] = []
var _track: Array[Vector3] = []   ## (x, z, vario)
var _track_timer := 0.0


func _init(p_region: RegionData, p_trails: TrailNetwork, w: Walker, pg: Paraglider, wx: Weather, disc: Dictionary) -> void:
	region = p_region
	trails = p_trails
	walker = w
	paraglider = pg
	weather = wx
	discovered = disc
	layer = 7


func _ready() -> void:
	_tex = load(RegionData.ROOT + region.id + "/map.webp")
	_frame = PanelContainer.new()
	var sb := StyleBoxFlat.new()
	sb.bg_color = Color(0.07, 0.08, 0.1, 0.92)
	sb.set_corner_radius_all(18)
	sb.border_color = Color(0.25, 0.27, 0.3)
	sb.set_border_width_all(3)
	sb.set_content_margin_all(10)
	sb.shadow_color = Color(0, 0, 0, 0.4)
	sb.shadow_size = 8
	_frame.add_theme_stylebox_override("panel", sb)
	_frame.anchor_left = 1.0
	_frame.anchor_right = 1.0
	_frame.anchor_top = 1.0
	_frame.anchor_bottom = 1.0
	_frame.custom_minimum_size.x = W
	_frame.offset_left = -W - 18.0
	_frame.offset_right = -18.0
	_frame.offset_bottom = -18.0
	_frame.grow_vertical = Control.GROW_DIRECTION_BEGIN
	_frame.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(_frame)
	var col := VBoxContainer.new()
	col.add_theme_constant_override("separation", 6)
	col.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_frame.add_child(col)
	_status = UiKit.label(12, Color(0.75, 0.85, 0.95))
	_status.clip_text = true
	_status.custom_minimum_size.x = W - 20.0
	col.add_child(_status)
	_map = Control.new()
	_map.custom_minimum_size = Vector2(W - 20.0, MAP_H)
	_map.clip_contents = true
	_map.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_map.draw.connect(_draw_map)
	col.add_child(_map)
	_fields = GridContainer.new()
	_fields.columns = 3
	_fields.add_theme_constant_override("h_separation", 6)
	_fields.add_theme_constant_override("v_separation", 4)
	col.add_child(_fields)
	for i in 6:
		var cell := VBoxContainer.new()
		cell.custom_minimum_size = Vector2((W - 32.0) / 3.0, 0)
		cell.add_theme_constant_override("separation", -2)
		_fields.add_child(cell)
		var l := UiKit.label(11, Color(0.6, 0.7, 0.8))
		var v := UiKit.label(22, Color.WHITE)
		# Largeur fixe : un nom de lieu trop long est coupé, l'écran ne s'élargit pas.
		for lab: Label in [l, v]:
			lab.clip_text = true
			lab.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
			lab.custom_minimum_size.x = (W - 32.0) / 3.0
			lab.size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
		cell.add_child(l)
		cell.add_child(v)
		_field_labels.append(l)
		_field_values.append(v)


## N : grand → compact (plus petit, 3 champs) → masqué → grand.
enum Size { FULL, COMPACT, HIDDEN }
var size_mode: Size = Size.FULL


func cycle_size() -> void:
	size_mode = ((size_mode + 1) % 3) as Size
	_frame.visible = size_mode != Size.HIDDEN
	var compact := size_mode == Size.COMPACT
	_frame.pivot_offset = Vector2(W, _frame.size.y)
	_frame.scale = Vector2.ONE * (0.72 if compact else 1.0)
	for i in range(3, 6):
		_fields.get_child(i).visible = not compact


func zoom(step: int) -> void:
	_zoom = clampi(_zoom + step, 0, ZOOMS.size() - 1)


func _process(delta: float) -> void:
	if not visible:
		return
	var pos := paraglider.pilot_world_position() if flying else walker.position
	var vario := paraglider.vario if flying else 0.0
	_track_timer += delta
	if _track_timer > 0.5:
		_track_timer = 0.0
		_track.append(Vector3(pos.x, pos.z, vario))
		if _track.size() > 240:
			_track.pop_front()
	var hr := weather.hour()
	_status.text = "GPS ●  %02d:%02d   ·   %s   ·   %s 1:%d" % [int(hr), int(fmod(hr, 1.0) * 60.0), region.name, tr("GPS_ZOOM"), int(ZOOMS[_zoom] * 100.0)]
	if flying:
		_field(0, tr("GPS_VARIO"), "%+.1f" % paraglider.vario, Color(0.35, 1.0, 0.45) if paraglider.vario > 0.1 else (Color(1.0, 0.45, 0.35) if paraglider.vario < -2.0 else Color.WHITE))
		_field(1, tr("GPS_ALT"), "%d m" % roundi(paraglider.altitude()))
		_field(2, tr("GPS_AGL"), "%d m" % roundi(paraglider.height_above_ground()))
		_field(3, tr("GPS_SPEED"), "%d km/h" % roundi(paraglider.ground_speed * 3.6))
		var glide := paraglider.ground_speed / maxf(-paraglider.vario, 0.05) if paraglider.vario < -0.05 else 99.0
		_field(4, tr("GPS_GLIDE"), "—" if glide > 30.0 else "%.1f" % glide)
		var wv := weather.wind_at(pos)
		_field(5, tr("GPS_WIND"), "%d km/h" % roundi(Vector2(wv.x, wv.z).length() * 3.6))
	else:
		_field(0, tr("GPS_ALT"), "%d m" % roundi(walker.position.y))
		_field(1, tr("GPS_SPEED"), "%.1f km/h" % (walker.speed * 3.6))
		if walker.is_following():
			var rest := PackedVector3Array([walker.position])
			rest.append_array(walker.route.slice(walker.route_index))
			var st := TrailNetwork.path_stats(rest)
			_field(2, tr("GPS_DEST"), dest_name if dest_name != "" else "—", Color(1.0, 0.9, 0.5), 15)
			_field(3, tr("GPS_DIST"), UiKit.km(st.x))
			_field(4, tr("GPS_UP"), "+%d m" % roundi(st.y))
			_field(5, tr("GPS_TIME"), TrailNetwork.format_duration(TrailNetwork.hiking_time_hours(st.x, st.y, st.z) / maxf(walker.speed_mult, 1.0)))
		else:
			var near := _nearest_poi(pos)
			_field(2, tr("GPS_NEAREST"), near[0], Color(1.0, 0.9, 0.5), 15)
			_field(3, tr("GPS_DIST"), UiKit.km(near[1]))
			_field(4, tr("GPS_UP"), "%+d m" % roundi(near[2]))
			_field(5, tr("GPS_HINT"), tr("GPS_HINT_MAP"), Color(0.7, 0.8, 0.9), 12)
	_map.queue_redraw()


func _field(i: int, label: String, value: String, color: Color = Color.WHITE, size: int = 22) -> void:
	_field_labels[i].text = label
	_field_values[i].text = value
	_field_values[i].add_theme_color_override("font_color", color)
	_field_values[i].add_theme_font_size_override("font_size", size)


func _nearest_poi(pos: Vector3) -> Array:
	var best := ["—", INF, 0.0]
	for p in region.pois:
		if p.get("secret", false) and not discovered.has(p["id"]):
			continue
		var d := Vector2(p["x"] - pos.x, p["z"] - pos.z).length()
		if d < best[1] and d > 30.0:
			best = [p["name"], d, float(p["y"]) - pos.y]
	return best


## Carte cap en haut : on dessine dans un repère tourné de −cap autour du
## joueur, centré dans la fenêtre. 1 px écran = ZOOMS[_zoom] mètres.
func _draw_map() -> void:
	var size := _map.size
	var c := size * 0.5 + Vector2(0, size.y * 0.15)
	var pos := paraglider.pilot_world_position() if flying else walker.position
	var hdg := deg_to_rad(paraglider.heading_deg) if flying else walker.heading
	var mpp: float = ZOOMS[_zoom]
	_map.draw_rect(Rect2(Vector2.ZERO, size), Color(0.12, 0.14, 0.12))
	_map.draw_set_transform(c, -hdg, Vector2.ONE)
	# Fond : la carte ombrée cuite (25 m par pixel de texture).
	var tex_scale := region.hf.spacing / mpp
	var origin := Vector2((region.hf.origin_x - pos.x) / mpp, (region.hf.origin_z - pos.z) / mpp)
	_map.draw_texture_rect(_tex, Rect2(origin, _tex.get_size() * tex_scale), false, Color(1, 1, 1, 0.95))
	var to_px := func(x: float, z: float) -> Vector2: return Vector2((x - pos.x) / mpp, (z - pos.z) / mpp)
	# Sentiers.
	for t in region.trails:
		var pts := PackedVector2Array()
		for p in t["points"]:
			pts.append(to_px.call(p.x, p.y))
		_map.draw_polyline(pts, Color(0.8, 0.12, 0.1), 2.0, true)
	# Itinéraire suivi.
	if walker.is_following() and not flying:
		var r := PackedVector2Array([to_px.call(pos.x, pos.z)])
		for p in walker.route.slice(walker.route_index):
			r.append(to_px.call(p.x, p.z))
		if r.size() > 1:
			_map.draw_polyline(r, Color(1.0, 0.85, 0.1), 4.0, true)
	# Trace (en vol : colorée par le vario, comme un assistant de thermique).
	for t in _track:
		var tp: Vector2 = to_px.call(t.x, t.y)
		var col := Color(0.3, 0.95, 0.4) if t.z > 0.2 else (Color(0.95, 0.4, 0.3) if t.z < -1.5 else Color(0.85, 0.85, 1.0, 0.7))
		_map.draw_circle(tp, 2.0 + clampf(absf(t.z), 0.0, 3.0) if flying else 1.5, col)
	# Repères (personnages, gares, carte des thermiques).
	if markers.is_valid():
		for m in markers.call():
			var mp: Vector2 = to_px.call((m["pos"] as Vector3).x, (m["pos"] as Vector3).z)
			_map.draw_rect(Rect2(mp - Vector2(4, 4), Vector2(8, 8)), m["color"])
	# Lieux.
	var font := ThemeDB.fallback_font
	for p in region.pois:
		if p.get("secret", false) and not discovered.has(p["id"]):
			continue
		var pp: Vector2 = to_px.call(p["x"], p["z"])
		if pp.length() > 400.0:
			continue
		var colr: Color = MapScreen.ICON_COLORS[p["type"]]
		_map.draw_circle(pp, 5.0, colr)
		_map.draw_circle(pp, 2.0, Color.WHITE)
		# Le texte reste droit : on l'écrit dans un repère non tourné.
		_map.draw_set_transform(c + pp.rotated(-hdg), 0.0, Vector2.ONE)
		_map.draw_string_outline(font, Vector2(7, 4), p["name"], HORIZONTAL_ALIGNMENT_LEFT, -1, 12, 3, Color(0, 0, 0, 0.7))
		_map.draw_string(font, Vector2(7, 4), p["name"], HORIZONTAL_ALIGNMENT_LEFT, -1, 12, Color.WHITE)
		_map.draw_set_transform(c, -hdg, Vector2.ONE)
	_map.draw_set_transform(Vector2.ZERO, 0.0, Vector2.ONE)
	# Nord (tourne avec la carte) et position du joueur (flèche fixe, cap en haut).
	var north := Vector2(0, -1).rotated(-hdg)
	_map.draw_circle(Vector2(size.x - 20, 20), 13, Color(0, 0, 0, 0.5))
	_map.draw_line(Vector2(size.x - 20, 20), Vector2(size.x - 20, 20) + north * 10.0, Color(1.0, 0.3, 0.3), 3.0)
	_map.draw_string(font, Vector2(size.x - 25, 24) + north * 2.0, "N", HORIZONTAL_ALIGNMENT_LEFT, -1, 11, Color.WHITE)
	_map.draw_colored_polygon(PackedVector2Array([c + Vector2(0, -11), c + Vector2(8, 8), c + Vector2(0, 3), c + Vector2(-8, 8)]), Color(1.0, 0.25, 0.6))
	# Échelle : 100 / 500 m.
	var ref := 100.0 if mpp < 10.0 else 500.0
	var px := ref / mpp
	_map.draw_line(Vector2(10, size.y - 12), Vector2(10 + px, size.y - 12), Color.WHITE, 3.0)
	_map.draw_string(font, Vector2(10, size.y - 17), "%d m" % ref, HORIZONTAL_ALIGNMENT_LEFT, -1, 11, Color.WHITE)
	# Vent (en vol) : flèche vers où il souffle.
	if flying:
		var wv := weather.wind_at(pos)
		var hv := Vector2(wv.x, wv.z)
		if hv.length() > 0.3:
			var d := hv.normalized().rotated(-hdg)
			var o := Vector2(26, 26)
			_map.draw_circle(o, 16, Color(0, 0, 0, 0.5))
			_map.draw_line(o - d * 11.0, o + d * 11.0, Color(0.55, 0.85, 1.0), 3.0)
			_map.draw_colored_polygon(PackedVector2Array([o + d * 13.0, o + d * 5.0 + d.orthogonal() * 5.0, o + d * 5.0 - d.orthogonal() * 5.0]), Color(0.55, 0.85, 1.0))
