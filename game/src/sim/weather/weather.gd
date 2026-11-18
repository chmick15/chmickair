class_name Weather
extends Atmosphere
## L'aérologie de la région : le vent et les mouvements verticaux de l'air en
## tout point, à tout instant. Remplace l'air calme du Jalon 2.
##
## Le vent en un point est la somme de :
##   1. le vent météo, avec son GRADIENT près du sol (loi logarithmique) et
##      sa rotation avec l'altitude (cisaillement) ;
##   2. la BRISE DE VALLÉE (l'après-midi, l'air remonte les vallées) ;
##   3. la BRISE DE PENTE (l'air chauffé remonte les versants ensoleillés) ;
##   4. l'effet de relief : le vent qui bute sur une pente monte (PORTANCE
##      DYNAMIQUE), il descend et tourbillonne derrière (SOUS LE VENT) ;
##   5. l'effet VENTURI : le vent accélère dans les cols et les resserrements ;
##   6. les THERMIQUES (thermal_field.gd) et la descendance générale autour ;
##   7. le FŒHN (préréglage) : rabattant violent sous le vent des crêtes ;
##   8. la TURBULENCE et les RAFALES : un bruit 3D figé, emporté par le vent
##      (hypothèse de Taylor), plus fort près du sol, sous le vent, au bord des
##      thermiques.
## Tout est déterministe : même (préréglage, graine, temps) → même air.

const Z0 := 0.3                 ## Rugosité du sol (m) : prairies, buissons
const BREEZE_GRID := 400.0

var region: RegionData
var preset: WeatherPreset
var thermals: ThermalField
var seed: int = 1
var time_s: float = 0.0          ## Temps écoulé depuis le début de la journée simulée
var day_speed: float = 1.0       ## Accélération de l'horloge de la journée (×1 réaliste)
var dynamic: bool = true         ## La journée évolue (sinon : heure figée)
var turbulence_scale: float = 1.0  ## Mode accessible : turbulence réduite

var _noise_u := FastNoiseLite.new()
var _noise_v := FastNoiseLite.new()
var _noise_w := FastNoiseLite.new()
var _gust := FastNoiseLite.new()
var _breeze_h := PackedFloat32Array()   ## Relief lissé (échelle des vallées)
var _breeze_n: int = 0
var _last_update := -INF


func _init(p_region: RegionData, p_preset: WeatherPreset, p_seed: int = 1) -> void:
	region = p_region
	preset = p_preset
	seed = p_seed
	for nz in [_noise_u, _noise_v, _noise_w]:
		(nz as FastNoiseLite).noise_type = FastNoiseLite.TYPE_SIMPLEX_SMOOTH
		(nz as FastNoiseLite).frequency = 1.0 / 35.0
		(nz as FastNoiseLite).fractal_octaves = 2
	_noise_u.seed = seed + 101
	_noise_v.seed = seed + 202
	_noise_w.seed = seed + 303
	_gust.seed = seed + 404
	_gust.frequency = 1.0 / 400.0
	_build_breeze_terrain()
	thermals = ThermalField.new(region, seed)
	update(0.0)


# --- Horloge de la journée ----------------------------------------------------------

func hour() -> float:
	var h := preset.start_hour + (time_s * day_speed / 3600.0 if dynamic else 0.0)
	return clampf(h, 5.0, 21.0)


## Direction du soleil (vecteur unitaire vers le soleil) selon l'heure :
## lever à l'est, plein sud à 13 h (heure d'été), coucher à l'ouest.
func sun_direction() -> Vector3:
	var hr := hour()
	var az := deg_to_rad(90.0 + (hr - 6.0) / 14.0 * 180.0)  # 90° = est … 270° = ouest
	var elev := deg_to_rad(maxf(62.0 * sin(PI * clampf((hr - 6.0) / 14.0, 0.0, 1.0)), 1.0))
	# Repère : x = est, −z = nord.
	return Vector3(sin(az) * cos(elev), sin(elev), -cos(az) * cos(elev)).normalized()


## Facteur diurne de la convection : rien le matin tôt, maximum 13 h-16 h.
func diurnal() -> float:
	var hr := hour()
	return smoothstep(9.0, 13.0, hr) * (1.0 - smoothstep(16.5, 19.5, hr))


func thermal_strength_now() -> float:
	return preset.thermal_ms * diurnal()


## Sommet de la convection : base des cumulus (ou inversion si « thermiques
## bleus »). Elle monte au fil de la journée (l'air se réchauffe).
func convection_top() -> float:
	var hr := hour()
	return preset.cloud_base_m - 600.0 * (1.0 - smoothstep(10.0, 15.0, hr))


func step(dt: float) -> void:
	time_s += dt
	if time_s - _last_update >= 0.5:
		update(time_s)


func update(t: float) -> void:
	time_s = t
	_last_update = t
	thermals.update(t, self)


# --- Le vent en un point ------------------------------------------------------------

func ground_height(x: float, z: float) -> float:
	var hf := region.hf
	var h := hf.height_at(x, z) if hf.contains(x, z) else (region.far.height_at(x, z) if region.far.contains(x, z) else 500.0)
	return maxf(h, region.lake_level)


## Vent « libre » (sans effet de relief) à l'altitude h : direction + vitesse.
func free_wind(h: float) -> Vector2:
	var u3000 := preset.wind_kmh_3000 / 3.6
	var u_bl := lerpf(preset.wind_kmh_ground / 3.6 * 1.6, u3000, clampf((h - 1200.0) / 1800.0, 0.0, 1.0))
	var dir := deg_to_rad(preset.wind_dir_deg + preset.veer_deg_per_km * (h - 1000.0) / 1000.0)
	# Le vent VIENT de dir : il souffle vers dir + 180°.
	return Vector2(-sin(dir), cos(dir)) * u_bl


## Écoulement horizontal (sans thermiques ni turbulence) : vent météo +
## gradient + brises + Venturi. Sert aussi à faire dériver les colonnes.
func horizontal_flow(p: Vector3) -> Vector2:
	var g_h := ground_height(p.x, p.z)
	var agl := maxf(p.y - g_h, 0.5)
	var free := free_wind(p.y)
	var u10 := preset.wind_kmh_ground / 3.6
	var near := u10 * log(maxf(agl, Z0 * 1.5) / Z0) / log(10.0 / Z0)
	var horiz := free * minf(near / maxf(free.length(), 0.01), 1.0) if free.length() > 0.01 else Vector2.ZERO
	horiz += _breeze_gradient(p.x, p.z) * preset.valley_breeze_ms * diurnal() * (1.0 - smoothstep(300.0, 800.0, agl)) * (1.0 - smoothstep(1400.0, 2000.0, g_h))
	return horiz * _venturi(p, horiz, g_h)


func wind_at(p: Vector3, _t: float = 0.0) -> Vector3:
	var g_h := ground_height(p.x, p.z)
	var agl := maxf(p.y - g_h, 0.5)
	# 1. Vent météo + gradient près du sol.
	var free := free_wind(p.y)
	var u10 := preset.wind_kmh_ground / 3.6
	var near := u10 * log(maxf(agl, Z0 * 1.5) / Z0) / log(10.0 / Z0)
	var horiz := free * minf(near / maxf(free.length(), 0.01), 1.0) if free.length() > 0.01 else Vector2.ZERO
	# 2. Brise de vallée : l'air remonte la pente générale du relief, sous les crêtes.
	var breeze_dir := _breeze_gradient(p.x, p.z)
	var day := diurnal()
	var valley := breeze_dir * preset.valley_breeze_ms * day * (1.0 - smoothstep(300.0, 800.0, agl)) * (1.0 - smoothstep(1400.0, 2000.0, g_h))
	horiz += valley
	# 3. Brise de pente : versants ensoleillés, quelques dizaines de mètres.
	var grad := _local_gradient(p.x, p.z)
	var sun := sun_direction()
	var normal := Vector3(-grad.x, 1.0, -grad.y).normalized()
	var heat := maxf(normal.dot(sun), 0.0) * day
	var slope_flow := grad.normalized() * 1.2 * heat * exp(-agl / 60.0) if grad.length() > 0.05 else Vector2.ZERO
	horiz += slope_flow
	# 5. Venturi : resserrement perpendiculaire au vent.
	horiz *= _venturi(p, horiz, g_h)
	# 4. Relief : portance dynamique au vent, rabattant sous le vent.
	var into_slope := horiz.dot(grad)  # > 0 : le vent remonte la pente
	var ridge_decay := exp(-agl / 180.0)
	var w := 0.7 * into_slope * ridge_decay
	var lee := 0.0
	if into_slope < 0.0:
		lee = clampf(-into_slope / 3.0, 0.0, 1.0) * exp(-agl / 300.0)
		if preset.foehn:
			w *= 2.2  # le fœhn plonge dans les vallées
	w += slope_flow.length() * grad.length() * 0.8  # l'air qui remonte la pente monte aussi
	# 6. Thermiques (chaque colonne dérive avec l'air qu'elle traverse)
	#    + descendance compensatoire entre eux.
	var th := thermals.vertical_at(p, preset.humid)
	w += th.x
	if agl > 30.0 and p.y < convection_top():
		w -= 0.12 * thermal_strength_now()
	# 8. Turbulence et rafales (bruit figé emporté par le vent).
	var speed := horiz.length()
	var sigma := preset.turbulence * turbulence_scale * (0.10 + 0.08 * speed * exp(-agl / 300.0) + 1.2 * lee + 0.4 * th.y)
	if preset.foehn:
		sigma *= 1.6
	var drift_t := Vector3(horiz.x, 0.0, horiz.y) * time_s
	var q := p - drift_t
	var turb := Vector3(_noise_u.get_noise_3d(q.x, q.y, q.z), 0.6 * _noise_w.get_noise_3d(q.x, q.y, q.z), _noise_v.get_noise_3d(q.x, q.y, q.z)) * sigma * 1.8
	var gust := 1.0 + 0.15 * preset.turbulence * turbulence_scale * _gust.get_noise_2d(q.x, q.z)
	return Vector3(horiz.x * gust, w, horiz.y * gust) + turb


func _local_gradient(x: float, z: float) -> Vector2:
	var e := 40.0
	var hf := region.hf
	if not hf.contains(x, z, e):
		return Vector2.ZERO
	return Vector2(hf.height_at(x + e, z) - hf.height_at(x - e, z), hf.height_at(x, z + e) - hf.height_at(x, z - e)) / (2.0 * e)


func _venturi(p: Vector3, horiz: Vector2, g_h: float) -> float:
	if horiz.length() < 1.0:
		return 1.0
	var side := Vector2(-horiz.y, horiz.x).normalized() * 700.0
	var hl := ground_height(p.x + side.x, p.z + side.y)
	var hr := ground_height(p.x - side.x, p.z - side.y)
	var walls := minf(hl, hr) - g_h
	if walls <= 50.0 or p.y > minf(hl, hr) + 100.0:
		return 1.0
	return 1.0 + 0.6 * clampf(walls / 500.0, 0.0, 1.0)


# --- Relief lissé pour la brise de vallée -----------------------------------------------

func _build_breeze_terrain() -> void:
	var hf := region.hf
	_breeze_n = int(hf.size_m() / BREEZE_GRID) + 1
	var raw := PackedFloat32Array()
	raw.resize(_breeze_n * _breeze_n)
	for j in _breeze_n:
		for i in _breeze_n:
			raw[j * _breeze_n + i] = hf.height_at(hf.origin_x + i * BREEZE_GRID, hf.origin_z + j * BREEZE_GRID)
	# Moyenne glissante sur ~2 km : on ne garde que la forme des vallées.
	_breeze_h.resize(raw.size())
	var r := 2
	for j in _breeze_n:
		for i in _breeze_n:
			var s := 0.0
			var c := 0
			for dj in range(-r, r + 1):
				for di in range(-r, r + 1):
					var ii := clampi(i + di, 0, _breeze_n - 1)
					var jj := clampi(j + dj, 0, _breeze_n - 1)
					s += raw[jj * _breeze_n + ii]
					c += 1
			_breeze_h[j * _breeze_n + i] = s / c


func _breeze_height(x: float, z: float) -> float:
	var fx := clampf((x - region.hf.origin_x) / BREEZE_GRID, 0.0, _breeze_n - 1.001)
	var fz := clampf((z - region.hf.origin_z) / BREEZE_GRID, 0.0, _breeze_n - 1.001)
	var i := int(fx)
	var j := int(fz)
	var u := fx - i
	var v := fz - j
	var n := _breeze_n
	return lerpf(lerpf(_breeze_h[j * n + i], _breeze_h[j * n + i + 1], u), lerpf(_breeze_h[(j + 1) * n + i], _breeze_h[(j + 1) * n + i + 1], u), v)


## Direction de remontée du relief à l'échelle des vallées (unitaire).
func _breeze_gradient(x: float, z: float) -> Vector2:
	var e := BREEZE_GRID
	var g := Vector2(_breeze_height(x + e, z) - _breeze_height(x - e, z), _breeze_height(x, z + e) - _breeze_height(x, z - e))
	return g.normalized() if g.length() > 1.0 else Vector2.ZERO


# --- Nuages ---------------------------------------------------------------------------

## Cumulus visibles : {x, z, base, radius, thickness, alpha}. Liés aux
## thermiques qui ont atteint la base ; ils grossissent puis se dissipent
## quelques minutes après la coupure du thermique.
func clouds() -> Array[Dictionary]:
	var out: Array[Dictionary] = []
	if not preset.humid:
		return out
	var base := convection_top()
	var late := smoothstep(15.0, 18.0, hour()) * preset.overdevelop
	for th in thermals.active:
		var age: float = th["cloud_age"]
		if age < 0.0:
			continue
		var end_age: float = th["end_age"]
		var grow := clampf(age / 240.0, 0.0, 1.0)
		var fade := 1.0 - clampf(end_age / 360.0, 0.0, 1.0) if end_age > 0.0 else 1.0
		if fade <= 0.0:
			continue
		var c := ThermalField.center_at(th, base)
		if end_age > 0.0:
			c += free_wind(base) * end_age  # nuage orphelin : il part avec le vent
		var radius := (220.0 + 110.0 * float(th["strength"])) * (0.4 + 0.6 * grow) * (0.6 + 0.4 * fade)
		out.append({"x": c.x, "z": c.y, "base": base, "radius": radius,
			"thickness": radius * (0.8 + 1.5 * late) * grow, "alpha": grow * fade, "id": th["id"]})
	return out


## Nuages lenticulaires (fœhn) : lentilles immobiles au-dessus du relief, sous le vent.
func lenticulars() -> Array[Dictionary]:
	var out: Array[Dictionary] = []
	if not preset.foehn:
		return out
	var rng := RandomNumberGenerator.new()
	rng.seed = seed + 9
	var dir := deg_to_rad(preset.wind_dir_deg)
	var down := Vector2(-sin(dir), cos(dir))
	for k in 5:
		var c := Vector2(rng.randf_range(-8000.0, 8000.0), rng.randf_range(-8000.0, 8000.0)) + down * 3000.0
		out.append({"x": c.x, "z": c.y, "base": rng.randf_range(4200.0, 5200.0), "radius": rng.randf_range(1500.0, 3000.0), "yaw": dir})
	return out
