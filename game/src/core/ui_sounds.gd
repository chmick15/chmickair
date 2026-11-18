extends Node
## Petits sons d'interface générés par code (autoload « UiSounds ») :
##  - purchase : « ka-tching » (deux notes claires + petit grelot) ;
##  - coin : tintement court ;
##  - pickup : « blip » montant ;
##  - deny : note grave (pas assez de pièces).
## Joués en mode « stream » (fiable dans le navigateur, voir flight_audio.gd).

const RATE := 22050

var _players := {}


func _ready() -> void:
	_add("purchase", [[1320.0, 0.07], [1760.0, 0.09], [2640.0, 0.18]], 0.9)
	_add("coin", [[1975.0, 0.05], [2637.0, 0.12]], 0.7)
	_add("pickup", [[660.0, 0.06], [880.0, 0.06], [1320.0, 0.1]], 0.6)
	_add("deny", [[220.0, 0.12], [196.0, 0.18]], 0.7)


func play(id: String) -> void:
	var p: AudioStreamPlayer = _players.get(id)
	if p:
		p.volume_db = linear_to_db(maxf(Settings.vario_volume, 0.05)) - 6.0
		p.play()


## Suite de notes [fréquence Hz, durée s], enveloppe percussive (attaque rapide,
## décroissance exponentielle) : un son de « clochette » propre.
func _add(id: String, notes: Array, gain: float) -> void:
	var data := PackedByteArray()
	for n in notes:
		var hz: float = n[0]
		var dur: float = n[1]
		var count := int(dur * RATE)
		var start := data.size()
		data.resize(start + count * 2)
		for i in count:
			var t := float(i) / RATE
			var env := minf(t / 0.004, 1.0) * exp(-t / (dur * 0.45))
			var s := (sin(TAU * hz * t) + 0.3 * sin(TAU * hz * 2.0 * t)) * env * gain
			data.encode_s16(start + i * 2, int(clampf(s, -1.0, 1.0) * 20000.0))
	var w := AudioStreamWAV.new()
	w.format = AudioStreamWAV.FORMAT_16_BITS
	w.mix_rate = RATE
	w.data = data
	var p := AudioStreamPlayer.new()
	p.stream = w
	p.playback_type = AudioServer.PLAYBACK_TYPE_STREAM
	add_child(p)
	_players[id] = p
