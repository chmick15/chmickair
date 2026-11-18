extends SceneTree
## Tests automatiques sans fenêtre :
##   tools/run_tests.sh   (ou godot --headless --path game --script res://tests/test_runner.gd)
## Code de sortie 0 = tout passe, 1 = au moins un échec.

const SimClockScript := preload("res://src/core/sim_clock.gd")

var _failures := 0
var _count := 0


func _initialize() -> void:
	test_fixed_step_independent_of_framerate()
	test_spiral_of_death_guard()
	test_pilot_determinism()
	test_terrain_determinism()
	test_bank_into_turn()
	print("— Jalon 1 : région et randonnée —")
	preload("res://tests/test_region.gd").new().run(check)
	print("— Jalon 2 : physique du parapente —")
	preload("res://tests/test_flight.gd").new().run(check)
	print("— Jalon 3 : aérologie et météo —")
	preload("res://tests/test_weather.gd").new().run(check)
	print("— Jalon 4 : Hike & Fly complet —")
	preload("res://tests/test_hikefly.gd").new().run(check)
	print("\n%d test(s), %d échec(s)" % [_count, _failures])
	quit(1 if _failures > 0 else 0)


func check(cond: bool, name: String) -> void:
	_count += 1
	if cond:
		print("  OK   ", name)
	else:
		_failures += 1
		printerr("  FAIL ", name)


## 10 s de jeu à 30, 60 ou 144 FPS → exactement le même nombre de ticks
## et exactement le même état de simulation.
func test_fixed_step_independent_of_framerate() -> void:
	var results := []
	for fps in [30.0, 60.0, 144.0, 47.3]:
		var clock = SimClockScript.new()
		var pilot := DemoThermalPilot.new(Vector3(100, 0, 50))
		clock.ticked.connect(func(_t: int, dt: float) -> void: pilot.step(dt))
		var frames := int(round(10.0 * fps))
		for i in frames:
			clock.advance(1.0 / fps)
		results.append([clock.tick, pilot.state_hash()])
		clock.free()
	var ticks_ok := true
	for r in results:
		# Tolérance d'un tick : l'accumulateur flottant peut garder 0,999 tick.
		ticks_ok = ticks_ok and absi(r[0] - 1200) <= 1
	check(ticks_ok, "10 s simulées = 1200 ticks quel que soit le FPS %s" % [results.map(func(r): return r[0])])
	# Mêmes nombres de ticks → mêmes états bit-à-bit.
	var by_tick := {}
	var same := true
	for r in results:
		if by_tick.has(r[0]):
			same = same and by_tick[r[0]] == r[1]
		by_tick[r[0]] = r[1]
	check(same, "même nombre de ticks → état identique bit-à-bit")


func test_spiral_of_death_guard() -> void:
	var clock = SimClockScript.new()
	var steps: int = clock.advance(5.0)  # frame énorme (onglet en arrière-plan)
	check(steps == SimClockScript.MAX_STEPS_PER_FRAME, "garde-fou : max %d ticks par frame (obtenu %d)" % [SimClockScript.MAX_STEPS_PER_FRAME, steps])
	clock.free()


func test_pilot_determinism() -> void:
	var a := DemoThermalPilot.new(Vector3(1, 0, 2))
	var b := DemoThermalPilot.new(Vector3(1, 0, 2))
	for i in 50000:
		a.step(1.0 / 120.0)
		b.step(1.0 / 120.0)
	check(a.state_hash() == b.state_hash(), "pilote : 50 000 pas → états identiques")


func test_terrain_determinism() -> void:
	var t1 := TerrainGenerator.new()
	var t2 := TerrainGenerator.new()
	var same := true
	for p in [Vector2(0, 0), Vector2(1234.5, -987.0), Vector2(-3900, 3900)]:
		same = same and t1.height_at(p.x, p.y) == t2.height_at(p.x, p.y)
	check(same, "terrain : même graine → mêmes altitudes")
	var peak := t1.height_at(0, 0)
	check(peak > 1500.0 and peak < 3500.0, "terrain : sommet central crédible (%d m)" % peak)


## Régression (retour client J0) : la voile doit pencher VERS le centre du
## virage, et avec l'inclinaison physique tan(φ) = V²/(g·R).
func test_bank_into_turn() -> void:
	var pilot := DemoThermalPilot.new(Vector3(500, 0, -300))
	var ok := true
	for i in 2000:
		pilot.step(1.0 / 120.0)
		var up := DemoThermalPilot.banked_up(pilot.position, pilot.center, pilot.bank_angle())
		var inward := Vector3(pilot.center.x - pilot.position.x, 0, pilot.center.z - pilot.position.z).normalized()
		ok = ok and up.dot(inward) > 0.0
	check(ok, "voile inclinée vers l'intérieur du virage sur tout le cercle")
	var deg := rad_to_deg(pilot.bank_angle())
	check(deg > 8.0 and deg < 12.0, "inclinaison physique V=10 m/s, R=60 m ≈ 10° (obtenu %.1f°)" % deg)
