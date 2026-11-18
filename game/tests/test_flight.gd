extends RefCounted
## Tests du Jalon 2 : le modèle de vol doit atteindre les performances de la
## fiche de la Windastur Bio et réagir comme une vraie EN-B.

var check: Callable
var spec := WingSpec.windastur_bio_m()


func run(p_check: Callable) -> void:
	check = p_check
	test_density()
	test_polar()
	test_turns()
	test_stall_and_recovery()
	test_collapses()
	test_launch()
	test_landing()
	test_determinism()


func test_density() -> void:
	var r := Atmosphere.air_density(2000.0)
	check.call(absf(r - 1.007) < 0.005, "air : densité à 2 000 m = %.3f kg/m³ (OACI 1,007)" % r)


func test_polar() -> void:
	var trim := FlightBench.steady(spec, 0, 0, 0)
	var top := FlightBench.steady(spec, 0, 0, 1)
	var slow := FlightBench.steady(spec, 0.35, 0.35, 0)
	check.call(absf(trim["kmh"] - spec.target_trim_kmh) < 2.5, "polaire : vitesse bras hauts %.1f km/h (fiche %.0f)" % [trim["kmh"], spec.target_trim_kmh])
	check.call(absf(trim["glide"] - spec.target_glide) < 0.8, "polaire : finesse %.1f (fiche %.1f)" % [trim["glide"], spec.target_glide])
	check.call(absf(top["kmh"] - spec.target_top_kmh) < 3.0, "polaire : accéléré à fond %.1f km/h (fiche %.0f)" % [top["kmh"], spec.target_top_kmh])
	check.call(slow["sink"] < trim["sink"] and absf(slow["sink"] - spec.target_min_sink) < 0.2, "polaire : chute mini %.2f m/s freiné à 35 %% (fiche %.2f)" % [slow["sink"], spec.target_min_sink])
	check.call(top["sink"] > 1.8 and top["sink"] < 2.6, "polaire : chute accéléré %.2f m/s" % top["sink"])


func test_turns() -> void:
	var t30 := FlightBench.turn(spec, 0.3)
	var t50 := FlightBench.turn(spec, 0.5)
	check.call(t30["period"] > 10.0 and t30["period"] < 22.0, "virage frein 30 %% : 360° en %.1f s" % t30["period"])
	check.call(t50["period"] > 6.0 and t50["period"] < 13.0 and t50["sink"] < 5.0, "virage frein 50 %% : 360° en %.1f s, chute %.1f m/s" % [t50["period"], t50["sink"]])
	var ws := FlightBench.turn(spec, 0.0, 1.0)
	check.call(ws["period"] < 90.0, "sellette seule : 360° en %.0f s" % ws["period"])


func test_stall_and_recovery() -> void:
	var s := IncidentBench.stall(spec)
	check.call(s["stalled"], "décrochage : freins à 95 % → la voile décroche")
	check.call(s["recovered"] and s["recovery_s"] < 6.0, "décrochage : sortie spontanée mains hautes en %.1f s" % s["recovery_s"])


func test_collapses() -> void:
	for amt in [0.3, 0.5, 0.7]:
		var c := IncidentBench.collapse(spec, amt)
		check.call(c["stable_after"] and c["turn_deg"] < 360.0, "fermeture %d %% : rotation %.0f°, retour en vol normal (chute %.1f m/s)" % [amt * 100, c["turn_deg"], c["sink_after"]])
	var pg := FlightBench.make(spec)
	pg.incidents_enabled = false
	for i in 600:
		pg.step(1.0 / 120.0)
	pg.provoke_collapse(-1, 0.5)
	check.call(pg.collapsed_fraction == 0.0, "incidents désactivés : aucune fermeture possible")


func test_launch() -> void:
	var region := RegionData.load_region("vallee_mickair")
	var p := region.poi("deco_alpages")
	var pg := Paraglider.new(spec, region.hf, Atmosphere.new())
	pg.prepare_launch(region.poi_position("deco_alpages"), deg_to_rad(p["heading_deg"]))
	var took_off := -1.0
	for i in 30 * 120:
		pg.run_input = 1.0 if pg.state != Paraglider.State.FLYING else 0.0
		pg.step(1.0 / 120.0)
		if pg.state == Paraglider.State.FLYING and took_off < 0.0:
			took_off = i / 120.0
	check.call(took_off > 0.0 and took_off < 15.0, "décollage : gonflage + course, envol à %.1f s" % took_off)
	check.call(pg.state == Paraglider.State.FLYING and pg.height_above_ground() > 20.0, "décollage : en vol 30 s après, %.0f m sol" % pg.height_above_ground())


func test_landing() -> void:
	var results := []
	for flare in [false, true]:
		var pg := Paraglider.new(spec, FlightBench.flat_world(), Atmosphere.new())
		pg.start_in_flight(Vector3(0, 40, 0), 0.0)
		var ev := ""
		for i in 60 * 120:
			if flare:
				var b := clampf((3.0 - pg.height_above_ground()) / 2.6, 0.0, 0.85)
				pg.cmd_brake_left = b
				pg.cmd_brake_right = b
			pg.step(1.0 / 120.0)
			if pg.event_text.begins_with("EVENT_") and pg.event_text != "EVENT_COLLAPSE":
				ev = pg.event_text
			if pg.state == Paraglider.State.LANDED:
				break
		results.append([ev, pg.touchdown_vz, pg.touchdown_speed])
	check.call(results[0][0] == "EVENT_HARD_LANDING", "atterrissage sans arrondi : dur (%.1f m/s au sol)" % results[0][2])
	check.call(results[1][0] == "EVENT_LANDED" and results[1][1] < 1.5, "atterrissage avec arrondi : doux (%.1f m/s vertical)" % results[1][1])


func test_determinism() -> void:
	var a := FlightBench.make(spec)
	var b := FlightBench.make(spec)
	for i in 3000:
		var br := 0.4 * (0.5 + 0.5 * sin(i * 0.01))
		a.cmd_brake_right = br
		b.cmd_brake_right = br
		a.step(1.0 / 120.0)
		b.step(1.0 / 120.0)
	check.call(a.state_hash() == b.state_hash(), "vol : mêmes commandes → même état (déterminisme)")
