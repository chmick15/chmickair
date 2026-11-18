extends Node
## Qualité graphique adaptative (autoload « Quality »).
##
## Problème : sur un écran Retina, le navigateur rend 4× plus de pixels qu'un
## écran classique. Le GPU est alors limité par le *fill-rate* (nombre de
## pixels à colorier), et une image qui prend 17 ms au lieu de 16,6 ms tombe
## directement à 30 IPS (le navigateur attend la synchro écran suivante).
##
## Solution : rendre la 3D dans une résolution réduite (le HUD reste net),
## et ajuster ce niveau automatiquement chaque seconde selon les IPS mesurés.

const TARGET_FPS := 60.0

## Échelle de niveaux, du plus beau au plus léger.
## scale = fraction de la résolution d'affichage utilisée pour la 3D.
const LEVELS: Array[Dictionary] = [
	{"scale": 1.0, "msaa": Viewport.MSAA_2X},
	{"scale": 1.0, "msaa": Viewport.MSAA_DISABLED},
	{"scale": 0.85, "msaa": Viewport.MSAA_DISABLED},
	{"scale": 0.75, "msaa": Viewport.MSAA_DISABLED},
	{"scale": 0.67, "msaa": Viewport.MSAA_DISABLED},
	{"scale": 0.58, "msaa": Viewport.MSAA_DISABLED},
	{"scale": 0.5, "msaa": Viewport.MSAA_DISABLED},
]

## Modes accessibles avec la touche G.
enum Mode { AUTO, HIGH, MEDIUM, LOW }
const MODE_LEVEL := {Mode.HIGH: 0, Mode.MEDIUM: 3, Mode.LOW: 6}

signal changed

var mode: Mode = Mode.AUTO
var level: int = 0
var measured_fps: float = 0.0

## Niveau le plus beau qu'on s'autorise : si monter d'un cran fait chuter
## les IPS, on bloque ce plafond pour ne pas osciller.
var _best_allowed: int = 0
var _last_was_raise := false
var _good_seconds := 0
var _timer := 0.0
var _frames := 0
var _warmup := 2.0  ## Le chargement initial fausse les premières mesures.


func _ready() -> void:
	# Écran haute densité (Retina) : on démarre directement à un niveau réaliste.
	var dpr := DisplayServer.screen_get_scale()
	_apply(3 if dpr >= 1.5 else 1)


func _process(delta: float) -> void:
	if _warmup > 0.0:
		_warmup -= delta
		return
	_frames += 1
	_timer += delta
	if _timer < 1.0:
		return
	measured_fps = _frames / _timer
	_frames = 0
	_timer = 0.0
	if mode == Mode.AUTO:
		_adapt()
	# Diagnostic lisible depuis le navigateur : attribut data-chmickair du <body>.
	if OS.has_feature("web"):
		JavaScriptBridge.eval("document.body.dataset.chmickair='fps=%.1f level=%d scale=%.2f mode=%d'" % [measured_fps, level, render_scale(), mode], true)


func _adapt() -> void:
	if measured_fps < TARGET_FPS * 0.9:
		if _last_was_raise:
			_best_allowed = level + 1  # le cran du dessus était trop lourd
		var drop := 2 if measured_fps < TARGET_FPS * 0.6 else 1
		_last_was_raise = false
		_good_seconds = 0
		_apply(mini(level + drop, LEVELS.size() - 1))
	elif measured_fps >= TARGET_FPS * 0.97:
		_good_seconds += 1
		_last_was_raise = false
		if _good_seconds >= 4 and level > _best_allowed:
			_good_seconds = 0
			_last_was_raise = true
			_apply(level - 1)


func cycle_mode() -> void:
	mode = ((mode + 1) % Mode.size()) as Mode
	_best_allowed = 0
	_good_seconds = 0
	if mode != Mode.AUTO:
		_apply(MODE_LEVEL[mode])
	else:
		changed.emit()


func _apply(new_level: int) -> void:
	level = new_level
	var vp := get_viewport()
	vp.scaling_3d_mode = Viewport.SCALING_3D_MODE_BILINEAR
	vp.scaling_3d_scale = LEVELS[level]["scale"]
	vp.msaa_3d = LEVELS[level]["msaa"]
	changed.emit()


func render_scale() -> float:
	return LEVELS[level]["scale"]


func mode_key() -> String:
	return ["QUALITY_AUTO", "QUALITY_HIGH", "QUALITY_MEDIUM", "QUALITY_LOW"][mode]
