class_name MapScreen
extends CanvasLayer
## Carte topographique (touche M) : relief ombré cuit, sentiers balisés,
## lieux (les décollages secrets n'apparaissent qu'une fois découverts),
## position et cap du randonneur, itinéraire en cours.
## Clic sur un lieu → fiche avec distance, dénivelé, temps « panneau »,
## et deux choix : suivre le sentier, ou s'y rendre directement.

signal follow_requested(poi_id: String)
signal teleport_requested(poi_id: String)

const ICON_COLORS := {
	"village": Color(0.1, 0.1, 0.1),
	"landing": Color(0.1, 0.65, 0.2),
	"summit": Color(0.45, 0.25, 0.1),
	"takeoff": Color(0.1, 0.4, 1.0),
}

var region: RegionData
var trails: TrailNetwork
var walker: Walker
var discovered: Dictionary  ## id → true (partagé avec le jeu)
var read_only := false
## Repères supplémentaires : fonction qui renvoie [{pos, color, label}].
var markers: Callable      ## En vol : on consulte la carte, sans itinéraire ni téléportation

var _canvas: Control
var _tex: Texture2D
var _selected := ""
var _info: Label
var _btn_follow: Button
var _btn_go: Button
var _panel: PanelContainer


func _init(p_region: RegionData, p_trails: TrailNetwork, p_walker: Walker, p_discovered: Dictionary) -> void:
	region = p_region
	trails = p_trails
	walker = p_walker
	discovered = p_discovered
	layer = 10
	visible = false


func _ready() -> void:
	_tex = load(RegionData.ROOT + region.id + "/map.webp")
	var bg := ColorRect.new()
	bg.color = Color(0.02, 0.03, 0.05, 0.92)
	bg.set_anchors_preset(Control.PRESET_FULL_RECT)
	add_child(bg)
	_canvas = Control.new()
	_canvas.set_anchors_preset(Control.PRESET_FULL_RECT)
	_canvas.draw.connect(_draw_map)
	_canvas.gui_input.connect(_on_input)
	add_child(_canvas)

	_panel = UiKit.panel(0.8)
	_panel.set_anchors_preset(Control.PRESET_TOP_RIGHT)
	_panel.position = Vector2(-340, 20)
	_panel.custom_minimum_size = Vector2(320, 0)
	add_child(_panel)
	var col := VBoxContainer.new()
	_panel.add_child(col)
	_info = UiKit.label(16)
	_info.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_info.custom_minimum_size.x = 296
	col.add_child(_info)
	_btn_follow = UiKit.button("", func() -> void: follow_requested.emit(_selected))
	col.add_child(_btn_follow)
	_btn_go = UiKit.button("", func() -> void: teleport_requested.emit(_selected))
	col.add_child(_btn_go)
	var close := UiKit.button("", func() -> void: visible = false)
	close.name = "Close"
	col.add_child(close)
	Settings.locale_changed.connect(func(_l: String) -> void: _refresh_panel())
	_refresh_panel()


func open() -> void:
	visible = true
	_refresh_panel()


func _process(_delta: float) -> void:
	if visible:
		_canvas.queue_redraw()


## Rectangle (en pixels écran) où la carte est dessinée : carré centré.
func _map_rect() -> Rect2:
	var vs := _canvas.size
	var side := minf(vs.y - 40.0, vs.x - 380.0)
	return Rect2(Vector2(20.0 + (vs.x - 360.0 - side) * 0.5, (vs.y - side) * 0.5), Vector2(side, side))


func _to_screen(x: float, z: float) -> Vector2:
	var r := _map_rect()
	var s := region.hf.size_m()
	return r.position + Vector2((x - region.hf.origin_x) / s, (z - region.hf.origin_z) / s) * r.size


func _visible_poi(p: Dictionary) -> bool:
	return not p.get("secret", false) or discovered.has(p["id"])


func _draw_map() -> void:
	var r := _map_rect()
	_canvas.draw_texture_rect(_tex, r, false)
	var font := ThemeDB.fallback_font
	for t in region.trails:
		var pts := PackedVector2Array()
		for p in t["points"]:
			pts.append(_to_screen(p.x, p.y))
		_canvas.draw_polyline(pts, Color(0.75, 0.1, 0.1), 2.0, true)
	if walker.is_following():
		var route := PackedVector2Array()
		for p in walker.route.slice(walker.route_index):
			route.append(_to_screen(p.x, p.z))
		if route.size() > 1:
			_canvas.draw_polyline(route, Color(1.0, 0.85, 0.1), 4.0, true)
	for p in region.pois:
		if not _visible_poi(p):
			continue
		var s := _to_screen(p["x"], p["z"])
		var c: Color = ICON_COLORS[p["type"]]
		var rad := 7.0 if p["id"] != _selected else 11.0
		match p["type"]:
			"summit":
				_canvas.draw_colored_polygon(PackedVector2Array([s + Vector2(0, -rad), s + Vector2(rad, rad * 0.7), s + Vector2(-rad, rad * 0.7)]), c)
			"takeoff":
				_canvas.draw_circle(s, rad, c)
				_canvas.draw_circle(s, rad * 0.45, Color.WHITE)
			_:
				_canvas.draw_circle(s, rad, c)
		_canvas.draw_string_outline(font, s + Vector2(10, 5), p["name"], HORIZONTAL_ALIGNMENT_LEFT, -1, 14, 4, Color(1, 1, 1, 0.85))
		_canvas.draw_string(font, s + Vector2(10, 5), p["name"], HORIZONTAL_ALIGNMENT_LEFT, -1, 14, Color(0.05, 0.05, 0.05))
	if markers.is_valid():
		for m in markers.call():
			var ms := _to_screen((m["pos"] as Vector3).x, (m["pos"] as Vector3).z)
			_canvas.draw_rect(Rect2(ms - Vector2(4, 4), Vector2(8, 8)), m["color"])
			if m["label"] != "":
				_canvas.draw_string_outline(font, ms + Vector2(7, 4), m["label"], HORIZONTAL_ALIGNMENT_LEFT, -1, 12, 3, Color(1, 1, 1, 0.8))
				_canvas.draw_string(font, ms + Vector2(7, 4), m["label"], HORIZONTAL_ALIGNMENT_LEFT, -1, 12, Color(0.1, 0.1, 0.1))
	# Randonneur : flèche orientée selon le cap.
	var me := _to_screen(walker.position.x, walker.position.z)
	var fwd := Vector2(sin(walker.heading), -cos(walker.heading))
	var side := Vector2(-fwd.y, fwd.x)
	var arrow := PackedVector2Array([me + fwd * 13.0, me - fwd * 8.0 + side * 8.0, me - fwd * 4.0, me - fwd * 8.0 - side * 8.0])
	_canvas.draw_colored_polygon(arrow, Color(1.0, 0.2, 0.6))
	_canvas.draw_polyline(arrow + PackedVector2Array([arrow[0]]), Color.WHITE, 1.5)
	# Échelle : barre de 2 km.
	var two_km := 2000.0 / region.hf.size_m() * r.size.x
	var o := r.position + Vector2(16, r.size.y - 20)
	_canvas.draw_line(o, o + Vector2(two_km, 0), Color.BLACK, 4.0)
	_canvas.draw_string(font, o + Vector2(0, -8), "2 km", HORIZONTAL_ALIGNMENT_LEFT, -1, 14, Color.BLACK)
	_canvas.draw_string(font, r.position + Vector2(r.size.x - 30, 24), "N", HORIZONTAL_ALIGNMENT_LEFT, -1, 18, Color.BLACK)


func _on_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
		var best := ""
		var best_d := 22.0
		for p in region.pois:
			if not _visible_poi(p):
				continue
			var d := _to_screen(p["x"], p["z"]).distance_to(event.position)
			if d < best_d:
				best_d = d
				best = p["id"]
		_selected = best
		_refresh_panel()


func select(poi_id: String) -> void:
	_selected = poi_id
	_refresh_panel()


func _refresh_panel() -> void:
	if _panel == null:
		return
	(_panel.find_child("Close", true, false) as Button).text = tr("MAP_CLOSE")
	if _selected == "":
		_info.text = tr("MAP_HINT")
		_btn_follow.visible = false
		_btn_go.visible = false
		return
	var p := region.poi(_selected)
	var txt := "%s\n%s · %d m" % [p["name"], tr("POI_" + str(p["type"]).to_upper()), roundi(p["y"])]
	if p["type"] == "takeoff":
		txt += "\n%s %03d° · %s %.0f°" % [tr("MAP_ORIENTATION"), roundi(p["heading_deg"]), tr("MAP_SLOPE"), p["slope_deg"]]
	var has_route := trails.has_route(_selected)
	if has_route:
		var path := trails.route_to_poi(walker.position, _selected)
		path.insert(0, walker.position)
		var st := TrailNetwork.path_stats(path)
		var hours := TrailNetwork.hiking_time_hours(st.x, st.y, st.z)
		txt += "\n\n%s : %s\nD+ %d m   D− %d m\n%s : %s" % [tr("MAP_BY_TRAIL"), UiKit.km(st.x), roundi(st.y), roundi(st.z), tr("MAP_SIGN_TIME"), TrailNetwork.format_duration(hours)]
	else:
		txt += "\n\n" + tr("MAP_NO_TRAIL")
	_info.text = txt
	if read_only:
		_btn_follow.visible = false
		_btn_go.visible = false
		return
	_btn_follow.visible = has_route
	_btn_follow.text = tr("MAP_FOLLOW")
	_btn_go.visible = true
	_btn_go.text = tr("MAP_TELEPORT")
