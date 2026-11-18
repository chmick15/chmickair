class_name IncidentBench
extends RefCounted
## Scénarios d'incidents en air calme (tests et étalonnage).


## Décrochage : freins à `brake` tenus 6 s, puis mains hautes en 1 s.
## Renvoie {stalled, recovered, recovery_s}.
static func stall(spec: WingSpec, brake: float = 0.95) -> Dictionary:
	var pg := FlightBench.make(spec)
	var dt := 1.0 / 120.0
	for i in 10 * 120:
		pg.step(dt)
	var stalled := false
	var recovered_at := -1.0
	for i in 30 * 120:
		var t := i / 120.0
		var b := 0.0
		if t < 2.0:
			b = t / 2.0 * brake
		elif t < 8.0:
			b = brake
		elif t < 9.0:
			b = brake * (9.0 - t)
		pg.cmd_brake_left = b
		pg.cmd_brake_right = b
		pg.step(dt)
		if t > 3.0 and t < 8.0 and pg.vario < -4.0:
			stalled = true
		if t > 9.0 and recovered_at < 0.0 and pg.vario > -2.0 and pg.airspeed > 8.0:
			recovered_at = t - 9.0
	return {"stalled": stalled, "recovered": recovered_at >= 0.0, "recovery_s": recovered_at}


## Fermeture asymétrique provoquée (fraction de corde `amount`, côté gauche).
## Renvoie {turn_deg (cap max pris), reopen_s, stable_after (vol normal 12 s après)}.
static func collapse(spec: WingSpec, amount: float = 0.5) -> Dictionary:
	var pg := FlightBench.make(spec)
	var dt := 1.0 / 120.0
	for i in 10 * 120:
		pg.step(dt)
	var h0 := pg.heading_deg
	pg.provoke_collapse(-1, amount)
	var max_turn := 0.0
	var reopen := -1.0
	for i in 15 * 120:
		pg.step(dt)
		max_turn = maxf(max_turn, absf(wrapf(pg.heading_deg - h0, -180.0, 180.0)))
		if reopen < 0.0 and pg.collapsed_fraction < 0.03:
			reopen = i * dt
	var sinks := 0.0
	for i in 5 * 120:
		pg.step(dt)
		sinks += -pg.vario
	return {"turn_deg": max_turn, "reopen_s": reopen, "stable_after": sinks / 600.0 < 2.0, "sink_after": sinks / 600.0}
