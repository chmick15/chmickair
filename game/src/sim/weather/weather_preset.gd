class_name WeatherPreset
extends RefCounted
## Situation météo de la journée (préréglage). Toutes les grandeurs sont
## celles d'un vrai bulletin de vol libre ; le modèle (weather.gd) les fait
## évoluer au fil de la journée.

var id := ""
var name_key := ""              ## Clé de traduction du nom
var summary_key := ""           ## Clé de traduction du résumé du bulletin
# --- Vent synoptique (au-dessus de la couche limite) ---
var wind_dir_deg: float = 0.0   ## D'où vient le vent (convention météo : 0 = nord, 90 = est)
var wind_kmh_3000: float = 10.0 ## Vent à 3 000 m
var wind_kmh_ground: float = 5.0  ## Vent « météo » à 10 m sur terrain dégagé
var veer_deg_per_km: float = 10.0 ## Rotation du vent avec l'altitude (cisaillement directionnel)
# --- Convection ---
var thermal_ms: float = 2.0     ## Force des thermiques au cœur, au meilleur de la journée (m/s)
var thermal_density: float = 1.0  ## Nombre relatif de déclencheurs actifs
var cloud_base_m: float = 2600.0  ## Base des cumulus en milieu d'après-midi (m)
var humid: bool = true          ## true = cumulus au sommet des thermiques ; false = « thermiques bleus »
var overdevelop: float = 0.0    ## 0..1 : tendance à surdévelopper en fin d'après-midi
# --- Brises et stabilité ---
var valley_breeze_ms: float = 3.0 ## Brise de vallée maximale (après-midi)
var turbulence: float = 1.0     ## Intensité de la turbulence (1 = normale)
var foehn: bool = false         ## Fœhn : vent fort, chaud et sec, rabattant sous le vent
var start_hour: float = 11.0


static func all() -> Array[WeatherPreset]:
	var out: Array[WeatherPreset] = []
	out.append(_make("blue_morning", 30.0, 12.0, 6.0, 8.0, 1.6, 0.8, 2300.0, false, 0.0, 2.5, 0.7, false, 10.0))
	out.append(_make("cross_day", 300.0, 15.0, 6.0, 10.0, 2.8, 1.0, 2900.0, true, 0.15, 3.0, 1.0, false, 11.0))
	out.append(_make("post_frontal", 320.0, 28.0, 14.0, 15.0, 3.4, 1.2, 2200.0, true, 0.3, 2.0, 1.7, false, 11.5))
	out.append(_make("valley_breeze", 90.0, 6.0, 3.0, 5.0, 1.8, 0.7, 2500.0, true, 0.0, 5.0, 0.8, false, 12.0))
	out.append(_make("foehn", 190.0, 55.0, 22.0, 5.0, 0.6, 0.3, 3800.0, false, 0.0, 1.0, 2.6, true, 11.0))
	out.append(_make("calm", 0.0, 3.0, 0.0, 0.0, 0.0, 0.0, 3000.0, false, 0.0, 0.0, 0.3, false, 9.0))
	return out


static func _make(p_id: String, dir: float, w3000: float, wground: float, veer: float, therm: float, dens: float,
		base: float, p_humid: bool, overdev: float, breeze: float, turb: float, p_foehn: bool, hour: float) -> WeatherPreset:
	var p := WeatherPreset.new()
	p.id = p_id
	p.name_key = "WX_" + p_id.to_upper()
	p.summary_key = "WX_" + p_id.to_upper() + "_SUMMARY"
	p.wind_dir_deg = dir
	p.wind_kmh_3000 = w3000
	p.wind_kmh_ground = wground
	p.veer_deg_per_km = veer
	p.thermal_ms = therm
	p.thermal_density = dens
	p.cloud_base_m = base
	p.humid = p_humid
	p.overdevelop = overdev
	p.valley_breeze_ms = breeze
	p.turbulence = turb
	p.foehn = p_foehn
	p.start_hour = hour
	return p
