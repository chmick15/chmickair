class_name RegionGenerator
extends RefCounted
## Générateur procédural de la région fictive « Vallée du Mickair » (24 × 24 km).
##
## Une vallée glaciaire orientée est-ouest qui serpente, un lac à l'ouest,
## des versants alpins sur les deux rives, un massif dominant (le Pic du
## Cumulus) et une couronne de crêtes qui ferme la région.
##
## Ce script sert à deux choses :
##   1. l'outil de cuisson (tools/bake_region.gd) qui produit les fichiers
##      de données lus par le jeu (même format que les futurs sites réels) ;
##   2. le décor lointain hors région (même fonction, résolution grossière).
##
## Repère : x vers l'est, z vers le SUD (convention Godot : -z = nord), y = altitude.

const ID := "vallee_mickair"
const NAME := "Vallée du Mickair"
const SIZE_M := 24000.0
const SPACING_M := 25.0
const LAKE_LEVEL := 452.0
const SEED := 4242

var _ridges := FastNoiseLite.new()
var _detail := FastNoiseLite.new()
var _warp := FastNoiseLite.new()


func _init() -> void:
	_ridges.seed = SEED
	_ridges.noise_type = FastNoiseLite.TYPE_SIMPLEX_SMOOTH
	_ridges.frequency = 0.00022
	_ridges.fractal_type = FastNoiseLite.FRACTAL_RIDGED
	_ridges.fractal_octaves = 5
	_detail.seed = SEED + 1
	_detail.frequency = 0.0016
	_detail.fractal_octaves = 4
	_warp.seed = SEED + 2
	_warp.frequency = 0.00012


## Ligne médiane du fond de vallée (z en fonction de x) : la vallée serpente.
func valley_center_z(x: float) -> float:
	return 1400.0 * sin(x / 4200.0) + 500.0 * sin(x / 1900.0 + 1.0)


func height_at(x: float, z: float) -> float:
	var zc := valley_center_z(x)
	var d := absf(z - zc) + 300.0 * _warp.get_noise_2d(x, z)
	# Fond de vallée : remonte doucement vers l'est (470 → 680 m).
	var floor_h := lerpf(470.0, 680.0, smoothstep(-12000.0, 12000.0, x))
	# Cuvette du lac à l'ouest.
	# Rive est irrégulière : on déforme x avec un bruit lent.
	var xl := x + 1100.0 * _warp.get_noise_2d(z * 0.8 + 5000.0, x * 0.8)
	var lake := smoothstep(-1500.0, -4500.0, xl) * (1.0 - smoothstep(700.0, 1800.0, d))
	floor_h -= 60.0 * lake
	# Versants : 0 au fond, 1 sur les crêtes.
	var side := smoothstep(650.0, 7000.0, d)
	var ridge := (_ridges.get_noise_2d(x, z) + 1.0) * 0.5
	var mount := side * (1050.0 + 800.0 * ridge)
	# Couronne de crêtes en bordure : la région est fermée par des sommets.
	var edge := maxf(absf(x), absf(z)) / (SIZE_M * 0.5)
	mount += 400.0 * smoothstep(0.72, 1.0, edge) * (0.6 + 0.4 * ridge)
	# Massif du Pic du Cumulus (nord-est).
	var dc := Vector2(x - 3500.0, z + 6500.0).length()
	mount += 700.0 * exp(-dc * dc / (2.0 * 2100.0 * 2100.0)) * side
	var detail := _detail.get_noise_2d(x, z) * (5.0 + 95.0 * side)
	return floor_h + mount + detail


## Points d'intérêt approximatifs. La cuisson les « accroche » au relief :
## sommets → point le plus haut proche ; décollages → pente de 17-32° tournée
## vers la vallée, au plus près de l'altitude visée.
## secret = true : décollage non affiché sur la carte tant qu'il n'est pas découvert.
func poi_seeds() -> Array[Dictionary]:
	var out: Array[Dictionary] = []
	out.append({"id": "saint_aile", "name": "Saint-Aile", "type": "village", "x": 6500.0, "z": valley_center_z(6500.0)})
	out.append({"id": "port_thermique", "name": "Port-Thermique", "type": "village", "x": -4800.0, "z": valley_center_z(-4800.0) - 400.0, "shore": true})
	out.append({"id": "atterro_saint_aile", "name": "Atterrissage de Saint-Aile", "type": "landing", "x": 5600.0, "z": valley_center_z(5600.0)})
	out.append({"id": "atterro_port", "name": "Atterrissage du Lac", "type": "landing", "x": -3600.0, "z": valley_center_z(-3600.0) + 300.0, "shore": true})
	out.append({"id": "pic_cumulus", "name": "Pic du Cumulus", "type": "summit", "x": 3500.0, "z": -6500.0, "radius": 2000.0})
	out.append({"id": "dent_brise", "name": "Dent de la Brise", "type": "summit", "x": -4500.0, "z": 6500.0, "radius": 2500.0})
	out.append({"id": "mont_venturi", "name": "Mont Venturi", "type": "summit", "x": 9500.0, "z": 6000.0, "radius": 2500.0})
	out.append({"id": "deco_alpages", "name": "Décollage des Alpages", "type": "takeoff", "x": 7600.0, "z": valley_center_z(7600.0) - 2600.0, "alt": 1250.0, "secret": false})
	out.append({"id": "deco_cumulus", "name": "Décollage du Cumulus", "type": "takeoff", "x": 3200.0, "z": -4600.0, "alt": 2050.0, "secret": false})
	out.append({"id": "deco_brise", "name": "Décollage de la Brise", "type": "takeoff", "x": -3600.0, "z": valley_center_z(-3600.0) + 2900.0, "alt": 1500.0, "secret": false})
	out.append({"id": "deco_mont_venturi", "name": "Décollage du Venturi", "type": "takeoff", "x": 9000.0, "z": valley_center_z(9000.0) + 3200.0, "alt": 1700.0, "secret": false})
	out.append({"id": "secret_corniche", "name": "La Corniche", "type": "takeoff", "x": 10500.0, "z": valley_center_z(10500.0) - 4200.0, "alt": 1950.0, "secret": true})
	out.append({"id": "secret_balcon", "name": "Le Balcon caché", "type": "takeoff", "x": -7200.0, "z": valley_center_z(-7200.0) + 2400.0, "alt": 1300.0, "secret": true})
	return out


## Sentiers balisés à tracer (paires d'identifiants de POI).
func trail_links() -> Array[Dictionary]:
	return [
		{"id": "fond_vallee", "name": "Sentier du fond de vallée", "from": "port_thermique", "to": "saint_aile"},
		{"id": "alpages", "name": "Montée des Alpages", "from": "saint_aile", "to": "deco_alpages"},
		{"id": "traversee_cumulus", "name": "Traversée du Cumulus", "from": "deco_alpages", "to": "deco_cumulus"},
		{"id": "pic_cumulus", "name": "Arête du Pic", "from": "deco_cumulus", "to": "pic_cumulus"},
		{"id": "brise", "name": "Sentier de la Brise", "from": "port_thermique", "to": "deco_brise"},
		{"id": "dent_brise", "name": "Couloir de la Dent", "from": "deco_brise", "to": "dent_brise"},
		{"id": "venturi", "name": "Chemin du Venturi", "from": "saint_aile", "to": "deco_mont_venturi"},
		{"id": "venturi_sommet", "name": "Crête du Venturi", "from": "deco_mont_venturi", "to": "mont_venturi"},
		{"id": "atterro_sa", "name": "Accès atterrissage", "from": "saint_aile", "to": "atterro_saint_aile"},
		{"id": "atterro_lac", "name": "Accès atterrissage du lac", "from": "port_thermique", "to": "atterro_port"},
	]
