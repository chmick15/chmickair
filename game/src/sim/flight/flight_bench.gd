class_name FlightBench
extends RefCounted
## Mesures de vol en air calme, au-dessus d'un sol plat très bas.
## Utilisé par l'outil d'étalonnage et par les tests automatiques.


static func flat_world() -> Heightfield:
	return Heightfield.from_arrays(-1.0e6, -1.0e6, 2.0e6, 2, PackedFloat32Array([0, 0, 0, 0]))


static func make(spec: WingSpec) -> Paraglider:
	var pg := Paraglider.new(spec, flat_world(), Atmosphere.new())
	pg.start_in_flight(Vector3(0, 1500, 0), 0.0)
	return pg


## Vol stabilisé : 40 s de mise en régime, moyenne sur les 15 s suivantes.
static func steady(spec: WingSpec, brake_l: float, brake_r: float, bar: float, settle_s: float = 40.0) -> Dictionary:
	var pg := make(spec)
	var dt := 1.0 / 120.0
	# Commandes appliquées progressivement (2 s), comme un vrai pilote.
	for i in int(settle_s * 120.0):
		var k := clampf(i / 240.0, 0.0, 1.0)
		pg.cmd_brake_left = brake_l * k
		pg.cmd_brake_right = brake_r * k
		pg.cmd_speedbar = bar * k
		pg.step(dt)
	var sum_v := 0.0
	var sum_sink := 0.0
	var sum_gs := 0.0
	var sum_alpha := 0.0
	var sum_bank := 0.0
	var sum_g := 0.0
	var n := int(15.0 * 120.0)
	var stalled := false
	for i in n:
		pg.step(dt)
		sum_v += pg.airspeed
		sum_sink += -pg.vario
		sum_gs += pg.ground_speed
		sum_alpha += pg.angle_of_attack_deg
		sum_bank += pg.bank_deg
		sum_g += pg.g_load
		stalled = stalled or pg.stalled
	var sink := sum_sink / n
	return {
		"kmh": sum_v / n * 3.6, "sink": sink, "glide": (sum_gs / n) / maxf(sink, 0.01),
		"alpha": sum_alpha / n, "bank": sum_bank / n, "g": sum_g / n, "stalled": stalled,
		"state": pg.state,
	}


## Virage stabilisé avec un seul frein : durée d'un tour complet.
static func turn(spec: WingSpec, brake: float, shift: float = 0.0) -> Dictionary:
	var pg := make(spec)
	var dt := 1.0 / 120.0
	for i in 20 * 120:
		pg.cmd_brake_right = brake * clampf(i / 240.0, 0.0, 1.0)
		pg.weight_shift = shift * clampf(i / 240.0, 0.0, 1.0)
		pg.step(dt)
	var start_heading := pg.heading_deg
	var turned := 0.0
	var prev := start_heading
	var t := 0.0
	var bank := 0.0
	var sink := 0.0
	var n := 0
	while turned < 360.0 and t < 120.0:
		pg.step(dt)
		t += dt
		var d := wrapf(pg.heading_deg - prev, -180.0, 180.0)
		turned += absf(d)
		prev = pg.heading_deg
		bank += absf(pg.bank_deg)
		sink += -pg.vario
		n += 1
	return {"period": t, "bank": bank / n, "sink": sink / n}
