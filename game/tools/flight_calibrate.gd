extends SceneTree
## Banc d'étalonnage du modèle de vol (sans fenêtre) :
##   tools/godot.sh --headless --path game --script res://tools/flight_calibrate.gd
## Vole en air calme à différents réglages et affiche la polaire obtenue,
## à comparer aux cibles de la fiche de la voile.


func _initialize() -> void:
	var spec := WingSpec.windastur_bio_m()
	print("Voile : %s — cibles : trim %.0f km/h, max %.0f km/h, chute mini %.2f m/s, finesse %.1f" % [spec.display_name(), spec.target_trim_kmh, spec.target_top_kmh, spec.target_min_sink, spec.target_glide])
	print("  frein  barre |  vitesse  chute  finesse   α°   roulis°  G")
	for cfg in [[0.0, 1.0], [0.0, 0.5], [0.0, 0.0], [0.15, 0.0], [0.25, 0.0], [0.35, 0.0], [0.45, 0.0], [0.55, 0.0], [0.65, 0.0], [0.8, 0.0]]:
		var r := FlightBench.steady(spec, cfg[0], cfg[0], cfg[1])
		print("  %4.2f   %4.2f  | %6.1f  %5.2f  %6.2f  %5.1f  %6.1f  %4.2f %s" % [cfg[0], cfg[1], r["kmh"], r["sink"], r["glide"], r["alpha"], r["bank"], r["g"], "DÉCROCHÉ" if r["stalled"] else ""])
	var ws := FlightBench.turn(spec, 0.0, 1.0)
	print("  virage sellette seule : 360° en %.1f s, roulis %.0f°" % [ws["period"], ws["bank"]])
	for b in [0.15, 0.3, 0.5, 0.7]:
		var t := FlightBench.turn(spec, b)
		print("  virage frein %.2f : 360° en %.1f s, roulis %.0f°, chute %.2f m/s" % [b, t["period"], t["bank"], t["sink"]])
	quit()
