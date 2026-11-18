class_name WeatherBulletin
extends CanvasLayer
## Bulletin de prévisions « comme un briefing pilote » (touche T ou menu) :
## situation, vent par tranche d'altitude, brise, thermiques, plafond, nuages,
## turbulence, risques, et décollages conseillés pour la journée.

var weather: Weather
var region: RegionData
var _text: RichTextLabel


func _init(w: Weather, p_region: RegionData) -> void:
	weather = w
	region = p_region
	layer = 25  # au-dessus du menu (20)
	visible = false


func _ready() -> void:
	var dim := ColorRect.new()
	dim.color = Color(0, 0, 0, 0.45)
	dim.set_anchors_preset(Control.PRESET_FULL_RECT)
	add_child(dim)
	var center := CenterContainer.new()
	center.set_anchors_preset(Control.PRESET_FULL_RECT)
	add_child(center)
	var panel := UiKit.panel(0.9)
	center.add_child(panel)
	var col := VBoxContainer.new()
	panel.add_child(col)
	_text = RichTextLabel.new()
	_text.bbcode_enabled = true
	_text.fit_content = true
	_text.custom_minimum_size = Vector2(620, 0)
	_text.add_theme_font_size_override("normal_font_size", 16)
	_text.add_theme_font_size_override("bold_font_size", 18)
	col.add_child(_text)
	var close := UiKit.button(tr("BULLETIN_CLOSE"), func() -> void: visible = false)
	close.name = "Close"
	col.add_child(close)
	Settings.locale_changed.connect(func(_l: String) -> void: refresh())


func open(w: Weather) -> void:
	weather = w
	visible = true
	refresh()


func refresh() -> void:
	if _text == null or weather == null:
		return
	(find_child("Close", true, false) as Button).text = tr("BULLETIN_CLOSE")
	_text.text = compose(weather, region)


## Texte du bulletin (BBCode) : utilisé par cette fenêtre ET par l'onglet Météo du menu.
static func compose(weather: Weather, region: RegionData) -> String:
	var p := weather.preset
	var hr := weather.hour()
	var t := "[b]%s — %s[/b]\n%s %02d:%02d\n\n%s\n\n" % [_t("BULLETIN_TITLE"), region.name, _t("BULLETIN_TIME"), int(hr), int(fmod(hr, 1.0) * 60.0), _t(p.summary_key)]
	t += "[b]%s[/b]\n" % _t("BULLETIN_WIND")
	for alt in [3000.0, 2000.0, 1000.0]:
		var wv := weather.free_wind(alt)
		t += "  %d m : %s %d km/h\n" % [alt, dir_name(wv), roundi(wv.length() * 3.6)]
	t += "  %s : %s %d km/h\n" % [_t("BULLETIN_GROUND"), dir_name(weather.free_wind(600.0)), roundi(p.wind_kmh_ground)]
	if p.valley_breeze_ms > 0.5:
		t += "  %s\n" % (_t("BULLETIN_BREEZE") % roundi(p.valley_breeze_ms * 3.6))
	t += "\n[b]%s[/b]\n" % _t("BULLETIN_CONVECTION")
	if p.thermal_ms < 0.3:
		t += "  %s\n" % _t("BULLETIN_NO_THERMALS")
	else:
		t += "  %s\n" % (_t("BULLETIN_THERMALS") % [p.thermal_ms, roundi(weather.convection_top())])
		t += "  %s\n" % (_t("BULLETIN_CLOUDS") % roundi(p.cloud_base_m) if p.humid else _t("BULLETIN_BLUE"))
		t += "  %s\n" % _t("BULLETIN_BEST_HOURS")
	var turb := _t("BULLETIN_TURB_LOW") if p.turbulence < 0.9 else (_t("BULLETIN_TURB_MOD") if p.turbulence < 1.5 else _t("BULLETIN_TURB_STRONG"))
	t += "\n[b]%s[/b] %s\n" % [_t("BULLETIN_TURBULENCE"), turb]
	var risks: Array[String] = []
	if p.foehn:
		risks.append(_t("BULLETIN_RISK_FOEHN"))
	if p.overdevelop > 0.2:
		risks.append(_t("BULLETIN_RISK_OVERDEV"))
	if p.wind_kmh_3000 > 25.0:
		risks.append(_t("BULLETIN_RISK_WIND"))
	if not risks.is_empty():
		t += "\n[b][color=#ff9966]%s[/color][/b]\n  %s\n" % [_t("BULLETIN_RISKS"), "\n  ".join(risks)]
	t += "\n[b]%s[/b]\n  %s\n" % [_t("BULLETIN_TAKEOFFS"), ", ".join(recommended_takeoffs(weather, region))]
	return t


## Décollages conseillés : face au vent quand il y en a, sinon au soleil de l'après-midi.
static func recommended_takeoffs(weather: Weather, region: RegionData) -> Array[String]:
	var scored: Array = []
	var wind := weather.free_wind(1500.0)
	var strong := wind.length() > 2.5
	var sun := weather.sun_direction()
	for poi in region.pois_of_type("takeoff"):
		if poi.get("secret", false):
			continue
		var h := deg_to_rad(poi["heading_deg"])
		var face := Vector2(sin(h), -cos(h))  # direction de la pente (vers l'aval)
		var score := 0.0
		if strong:
			score = -face.dot(wind.normalized())  # vent de face = il remonte la pente
		else:
			score = face.dot(Vector2(sun.x, sun.z).normalized())
		scored.append([score, poi["name"]])
	scored.sort_custom(func(a, b): return a[0] > b[0])
	var out: Array[String] = []
	for s in scored.slice(0, 2):
		if s[0] > 0.0:
			out.append(s[1])
	if out.is_empty():
		out.append(_t("BULLETIN_NONE"))
	return out


## « Sud-ouest », etc. : d'où VIENT le vent (convention météo).
static func dir_name(toward: Vector2) -> String:
	if toward.length() < 0.3:
		return _t("BULLETIN_CALM")
	var from := -toward
	var deg := fposmod(rad_to_deg(atan2(from.x, -from.y)), 360.0)
	var names := ["N", "NE", "E", "SE", "S", "SO", "O", "NO"] if TranslationServer.get_locale().begins_with("fr") else (["N", "NE", "E", "SE", "S", "SO", "O", "NO"] if TranslationServer.get_locale().begins_with("es") else ["N", "NE", "E", "SE", "S", "SW", "W", "NW"])
	return names[roundi(deg / 45.0) % 8]


static func _t(key: String) -> String:
	return String(TranslationServer.translate(key))
