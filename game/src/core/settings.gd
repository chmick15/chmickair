extends Node
## Réglages joueur. Sauvegarde localStorage/fichier : Jalon 8.

const LOCALES: PackedStringArray = ["fr", "en", "es"]
## Vitesses de marche proposées : multiplicateur appliqué à la vitesse de Tobler.
const WALK_SPEEDS: Array[float] = [1.0, 3.0, 8.0]

signal locale_changed(locale: String)
signal changed

## Index dans WALK_SPEEDS (0 = réaliste).
var walk_speed_index: int = 0
var fatigue_enabled: bool = true
## Pilotage : réaliste (tout est possible) ou accessible (freins bridés avant
## le décrochage, pas d'incidents).
var accessible_flight: bool = false
var incidents_enabled: bool = true
var vario_volume: float = 0.8
## Météo : préréglage (index dans WeatherPreset.all()), heure de départ,
## journée qui évolue, graine (= « tirage » de la journée, partagé en multi).
var weather_index: int = 1
var weather_hour: float = -1.0   ## −1 : heure du préréglage
var weather_dynamic: bool = true
var weather_seed: int = 1

signal weather_changed
## Sac : 0 = illimité (simple), 1 = limité à 16 kg (le poids fatigue).
var inventory_mode: int = 0


func _ready() -> void:
	var os_lang := OS.get_locale_language()
	set_locale(os_lang if os_lang in LOCALES else "en")


func set_locale(locale: String) -> void:
	TranslationServer.set_locale(locale)
	locale_changed.emit(locale)


func cycle_locale() -> void:
	var current := TranslationServer.get_locale().substr(0, 2)
	var i := LOCALES.find(current)
	set_locale(LOCALES[(i + 1) % LOCALES.size()])


func walk_speed_mult() -> float:
	return WALK_SPEEDS[walk_speed_index]


func set_walk_speed_index(i: int) -> void:
	walk_speed_index = clampi(i, 0, WALK_SPEEDS.size() - 1)
	changed.emit()


func set_fatigue(on: bool) -> void:
	fatigue_enabled = on
	changed.emit()


func set_accessible_flight(on: bool) -> void:
	accessible_flight = on
	changed.emit()


func set_incidents(on: bool) -> void:
	incidents_enabled = on
	changed.emit()


func set_vario_volume(v: float) -> void:
	vario_volume = clampf(v, 0.0, 1.0)
	changed.emit()


func set_weather(index: int, hour: float, dynamic: bool, seed_: int) -> void:
	weather_index = index
	weather_hour = hour
	weather_dynamic = dynamic
	weather_seed = seed_
	weather_changed.emit()


func set_inventory_mode(m: int) -> void:
	inventory_mode = m
	changed.emit()
