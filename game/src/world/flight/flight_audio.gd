class_name FlightAudio
extends Node
## Sons du vol, tous fabriqués par code (aucun fichier audio à télécharger) :
##  - VARIO : bips dont la hauteur et la cadence montent avec l'ascendance,
##    comme les varios de vol libre (seuil +0,1 m/s) ; tonalité grave
##    continue sous −2,5 m/s (alarme de chute) ;
##  - VENT : souffle dont le volume et la hauteur suivent la vitesse air,
##    avec le claquement du tissu quand la voile ferme.
##
## Technique : une seule onde sinusoïdale en boucle (1 s exactement → boucle
## sans clic) jouée plus ou moins vite (pitch_scale) donne toutes les notes.
## Compatible navigateur (mode « samples » du Web de Godot).

const RATE := 22050
const BASE_HZ := 440.0

var pg: Paraglider
var enabled := true
var volume := 0.8

var _beep := AudioStreamPlayer.new()
var _sink := AudioStreamPlayer.new()
var _wind := AudioStreamPlayer.new()
var _vario_f := 0.0
var _phase := 0.0
var _test_time := 0.0   ## > 0 : démonstration du vario (bouton du menu)


func _ready() -> void:
	_beep.stream = _sine_loop()
	_sink.stream = _sine_loop()
	_wind.stream = _noise_loop()
	for p in [_beep, _sink, _wind]:
		p.volume_db = -80.0
		# Dans le navigateur, Godot joue par défaut les sons en mode « samples »
		# (WebAudio), qui ne suit pas bien nos changements continus de hauteur et
		# de volume : on force le mélangeur classique (« stream »).
		p.playback_type = AudioServer.PLAYBACK_TYPE_STREAM
		add_child(p)


func start() -> void:
	for p in [_beep, _sink, _wind]:
		if not p.playing:
			p.play()


func stop() -> void:
	for p in [_beep, _sink, _wind]:
		p.stop()


## Démonstration : 4 s de montée de −1,5 à +2,5 m/s, puis 1,5 s de forte chute (−4 m/s).
func test() -> void:
	_test_time = 5.5
	start()


func _process(delta: float) -> void:
	if pg == null or not _beep.playing:
		return
	var flying := pg.state == Paraglider.State.FLYING
	var raw := pg.vario
	if _test_time > 0.0:
		_test_time -= delta
		flying = true
		raw = (4.0 - _test_time) if _test_time > 1.5 else -4.0
		if _test_time <= 0.0 and pg.state != Paraglider.State.FLYING and pg.state != Paraglider.State.GROUND:
			stop()
			return
	# Vario : moyenne glissante ~0,4 s, comme l'électronique d'un vrai vario.
	_vario_f = lerpf(_vario_f, raw, clampf(delta / 0.4, 0.0, 1.0))
	var v := _vario_f
	var vol_db := linear_to_db(maxf(volume, 0.001))
	if enabled and flying and v > 0.1:
		var hz := 700.0 + 120.0 * v
		var period := clampf(0.6 - 0.05 * v, 0.14, 0.6)
		_phase = fposmod(_phase + delta / period, 1.0)
		_beep.pitch_scale = hz / BASE_HZ
		_beep.volume_db = (vol_db - 8.0) if _phase < 0.5 else -80.0
	else:
		_beep.volume_db = -80.0
		_phase = 0.0
	if enabled and flying and v < -2.5:
		_sink.pitch_scale = clampf((420.0 - 40.0 * (-v - 2.5)) / BASE_HZ, 0.5, 1.2)
		_sink.volume_db = vol_db - 12.0
	else:
		_sink.volume_db = -80.0
	# Vent relatif : le bruit croît avec la vitesse air (et le tissu qui claque).
	var air := pg.airspeed if pg.state in [Paraglider.State.FLYING, Paraglider.State.GROUND] else 0.0
	var loud := clampf((air - 2.0) / 14.0, 0.0, 1.0) + pg.collapsed_fraction * 0.6
	_wind.volume_db = linear_to_db(maxf(loud * volume * 0.5, 0.0005))
	_wind.pitch_scale = clampf(0.7 + air / 25.0, 0.6, 1.6)


static func _sine_loop() -> AudioStreamWAV:
	var data := PackedByteArray()
	data.resize(RATE * 2)
	for i in RATE:
		var s := sin(TAU * BASE_HZ * i / RATE)
		# Légère harmonique : le timbre « bip » des varios, moins pur qu'un sinus.
		s = 0.8 * s + 0.2 * sin(TAU * BASE_HZ * 2.0 * i / RATE)
		data.encode_s16(i * 2, int(s * 12000.0))
	return _wav(data)


static func _noise_loop() -> AudioStreamWAV:
	var rng := RandomNumberGenerator.new()
	rng.seed = 7
	var data := PackedByteArray()
	data.resize(RATE * 2)
	var low := 0.0
	var lower := 0.0
	for i in RATE:
		# Bruit blanc filtré deux fois (passe-bas) : un souffle grave de vent.
		low = lerpf(low, rng.randf_range(-1.0, 1.0), 0.18)
		lower = lerpf(lower, low, 0.3)
		data.encode_s16(i * 2, int(clampf(lower * 3.0, -1.0, 1.0) * 14000.0))
	return _wav(data)


static func _wav(data: PackedByteArray) -> AudioStreamWAV:
	var w := AudioStreamWAV.new()
	w.format = AudioStreamWAV.FORMAT_16_BITS
	w.mix_rate = RATE
	w.stereo = false
	w.data = data
	w.loop_mode = AudioStreamWAV.LOOP_FORWARD
	w.loop_begin = 0
	w.loop_end = RATE
	return w
