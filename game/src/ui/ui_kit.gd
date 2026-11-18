class_name UiKit
extends RefCounted
## Petites fabriques de widgets au style commun (panneaux sombres translucides,
## texte avec ombre). Toute l'interface est créée par code.


static func label(size: int, color: Color = Color.WHITE) -> Label:
	var l := Label.new()
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", color)
	l.add_theme_color_override("font_shadow_color", Color(0, 0, 0, 0.7))
	l.add_theme_constant_override("shadow_offset_x", 1)
	l.add_theme_constant_override("shadow_offset_y", 1)
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	return l


static func panel(alpha: float = 0.55) -> PanelContainer:
	var p := PanelContainer.new()
	var sb := StyleBoxFlat.new()
	sb.bg_color = Color(0.05, 0.07, 0.1, alpha)
	sb.set_corner_radius_all(10)
	sb.set_content_margin_all(12)
	p.add_theme_stylebox_override("panel", sb)
	return p


static func button(text: String, callback: Callable, size: int = 18) -> Button:
	var b := Button.new()
	b.text = text
	b.add_theme_font_size_override("font_size", size)
	b.pressed.connect(callback)
	b.focus_mode = Control.FOCUS_ALL
	return b


## « 1 pièce », « 2 pièces » (accord en nombre, dans les trois langues).
static func coins(n: int) -> String:
	return TranslationServer.translate("COIN_ONE") % n if absi(n) == 1 else TranslationServer.translate("COIN_MANY") % n


static func km(m: float) -> String:
	return "%.1f km" % (m / 1000.0) if m >= 1000.0 else "%d m" % roundi(m)


static func duration(seconds: float) -> String:
	var s := int(seconds)
	return "%d:%02d:%02d" % [s / 3600, (s / 60) % 60, s % 60]
