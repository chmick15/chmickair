extends Node
## Horloge de simulation à pas fixe (fixed timestep), indépendante du framerate.
##
## Toute la physique et la météo de Ch'Mickair avancent par « ticks » de durée
## constante DT. L'affichage, lui, tourne à la vitesse de l'écran et interpole
## entre les deux derniers états grâce à `alpha` (0..1).
## Référence : « Fix Your Timestep! » (Glenn Fiedler).
##
## Pourquoi pas _physics_process de Godot ? On veut contrôler nous-mêmes
## pause, accéléré/ralenti, replays et synchro réseau — et ne dépendre d'aucun
## moteur physique externe (déterminisme).

## Fréquence de la simulation (Hz). 120 Hz : assez fin pour une voile de
## parapente (modes pendulaires ~1 Hz, tangage rapide ~3-5 Hz) et léger en Web.
const TICK_RATE: int = 120
const DT: float = 1.0 / TICK_RATE
## Garde-fou anti « spirale de la mort » : si une frame dure trop, on ne
## rattrape pas plus de N ticks (le jeu ralentit au lieu de geler).
const MAX_STEPS_PER_FRAME: int = 12
## Une frame plus longue que ça (onglet en arrière-plan…) est tronquée.
const MAX_FRAME_DELTA: float = 0.25

## Émis à chaque pas de simulation. Les abonnés NE DOIVENT utiliser que `dt`
## (jamais le delta de frame) pour rester déterministes.
signal ticked(tick: int, dt: float)

var tick: int = 0
var paused: bool = false
var time_scale: float = 1.0
## Facteur d'interpolation pour l'affichage (0 = état précédent, 1 = état courant).
var alpha: float = 0.0
## Nombre de ticks exécutés à la dernière frame (diagnostic HUD).
var last_steps: int = 0
## Nombre total de ticks abandonnés à cause du garde-fou (diagnostic).
var dropped_steps: int = 0

var _accumulator: float = 0.0


func _ready() -> void:
	# S'exécute avant tous les autres _process : les visuels lisent un état à jour.
	process_priority = -1000


func _process(delta: float) -> void:
	advance(delta)


## Avance l'horloge d'une durée réelle `delta` et exécute les ticks nécessaires.
## Public pour pouvoir être testé sans moteur (voir tests/test_runner.gd).
func advance(delta: float) -> int:
	last_steps = 0
	if paused:
		return 0
	_accumulator += minf(delta, MAX_FRAME_DELTA) * time_scale
	while _accumulator >= DT:
		if last_steps >= MAX_STEPS_PER_FRAME:
			dropped_steps += int(_accumulator / DT)
			_accumulator = fmod(_accumulator, DT)
			break
		ticked.emit(tick, DT)
		tick += 1
		_accumulator -= DT
		last_steps += 1
	alpha = _accumulator / DT
	return last_steps


## Temps simulé écoulé (secondes), exact car dérivé du compteur entier.
func sim_time() -> float:
	return tick * DT


func reset() -> void:
	tick = 0
	_accumulator = 0.0
	alpha = 0.0
	dropped_steps = 0
