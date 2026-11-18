class_name DemoThermalPilot
extends RefCounted
## Entité de simulation de démonstration (Jalon 0) : un pilote « fantôme » qui
## enroule un thermique en spirale montante. Ce N'EST PAS le modèle de vol
## (Jalon 2) ; il sert à montrer la séparation simulation / affichage :
##   - cette classe ne connaît pas Godot (pas de Node, pas de rendu) ;
##   - elle n'avance que par step(dt) à pas fixe ;
##   - même état initial + même nombre de pas = même résultat (déterminisme).

var center := Vector3.ZERO      ## Centre du thermique (m)
var radius: float = 60.0        ## Rayon de virage (m)
var airspeed: float = 10.0      ## Vitesse air (m/s) ≈ 36 km/h, vitesse bras hauts
var climb_rate: float = 1.8     ## Vario net (m/s)
var floor_alt: float = 1500.0   ## Altitude de départ (m)
var ceiling_alt: float = 2600.0 ## Plafond : retour au plancher (m)

var position := Vector3.ZERO
var heading: float = 0.0        ## Angle autour du centre (rad)


func _init(p_center: Vector3 = Vector3.ZERO) -> void:
	center = p_center
	position = Vector3(center.x + radius, floor_alt, center.z)


func step(dt: float) -> void:
	heading = fposmod(heading + (airspeed / radius) * dt, TAU)
	var alt := position.y + climb_rate * dt
	if alt > ceiling_alt:
		alt = floor_alt
	position = Vector3(center.x + cos(heading) * radius, alt, center.z + sin(heading) * radius)


## Inclinaison d'équilibre en virage stabilisé (rad) : tan(φ) = V² / (g·R).
## La portance inclinée fournit la force centripète. Avec V = 10 m/s et
## R = 60 m on obtient ≈ 10° : un virage à plat typique pour enrouler un thermique.
func bank_angle() -> float:
	return atan(airspeed * airspeed / (9.81 * radius))


## Vecteur « haut » de la voile inclinée vers le centre du virage.
static func banked_up(pos: Vector3, turn_center: Vector3, bank: float) -> Vector3:
	var inward := Vector3(turn_center.x - pos.x, 0.0, turn_center.z - pos.z).normalized()
	return (Vector3.UP * cos(bank) + inward * sin(bank)).normalized()


## Direction de vol (tangente au cercle), utile pour orienter le visuel.
func forward() -> Vector3:
	return Vector3(-sin(heading), 0.0, cos(heading))


## Empreinte de l'état, pour vérifier le déterminisme dans les tests.
func state_hash() -> int:
	return hash([position.x, position.y, position.z, heading])
