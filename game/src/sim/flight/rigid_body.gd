class_name SimRigidBody
extends RefCounted
## Corps rigide pour la dynamique de vol (intégration XPBD, voir paraglider.gd).
##
## Positions exprimées dans un repère LOCAL proche du parapente (« origine
## flottante ») : les Vector3 de Godot sont en flottants 32 bits ; à 12 km de
## l'origine du monde leur précision tombe à ~1 mm, ce qui rendrait les
## vitesses calculées par différence de positions inutilisables. Près de
## l'origine locale, la précision est de l'ordre du micromètre.

var mass: float = 1.0            ## Masse inertielle (kg) — inclut l'air entraîné pour la voile
var gravity_mass: float = 1.0    ## Masse pesante (kg) — l'air enfermé ne « pèse » pas
var inertia := Vector3.ONE       ## Moments d'inertie principaux (kg·m²), repère du corps

var position := Vector3.ZERO     ## Centre de masse (repère local de simulation)
var orientation := Quaternion.IDENTITY
var velocity := Vector3.ZERO     ## m/s
var angular_velocity := Vector3.ZERO  ## rad/s, repère monde

var force := Vector3.ZERO        ## Accumulateurs (remis à zéro à chaque sous-pas)
var torque := Vector3.ZERO

var prev_position := Vector3.ZERO
var prev_orientation := Quaternion.IDENTITY


func basis() -> Basis:
	return Basis(orientation)


func to_world(local_point: Vector3) -> Vector3:
	return position + orientation * local_point


func dir_to_world(local_dir: Vector3) -> Vector3:
	return orientation * local_dir


func point_velocity(world_point: Vector3) -> Vector3:
	return velocity + angular_velocity.cross(world_point - position)


func add_force_at(f: Vector3, world_point: Vector3) -> void:
	force += f
	torque += (world_point - position).cross(f)


## I⁻¹ · v, avec v et le résultat en repère monde.
func inv_inertia_world(v: Vector3) -> Vector3:
	var local := orientation.inverse() * v
	local = Vector3(local.x / inertia.x, local.y / inertia.y, local.z / inertia.z)
	return orientation * local


## Étape 1 du sous-pas XPBD : intégrer les forces et prédire la position.
func integrate(h: float) -> void:
	prev_position = position
	prev_orientation = orientation
	velocity += force / mass * h
	position += velocity * h
	# Équation d'Euler des corps rigides : I·ω' = τ − ω × (I·ω)
	var w_local := orientation.inverse() * angular_velocity
	var iw := Vector3(inertia.x * w_local.x, inertia.y * w_local.y, inertia.z * w_local.z)
	var t_local := orientation.inverse() * torque - w_local.cross(iw)
	w_local += Vector3(t_local.x / inertia.x, t_local.y / inertia.y, t_local.z / inertia.z) * h
	angular_velocity = orientation * w_local
	_rotate(angular_velocity * h)
	force = Vector3.ZERO
	torque = Vector3.ZERO


## Étape 3 du sous-pas XPBD : déduire les vitesses des déplacements corrigés.
func update_velocities(h: float) -> void:
	velocity = (position - prev_position) / h
	var dq := orientation * prev_orientation.inverse()
	var w := Vector3(dq.x, dq.y, dq.z) * (2.0 / h)
	angular_velocity = w if dq.w >= 0.0 else -w


## Petite rotation d'angle-vecteur `rot` (rad) en repère monde.
func _rotate(rot: Vector3) -> void:
	var dq := Quaternion(rot.x, rot.y, rot.z, 0.0) * orientation
	orientation = Quaternion(orientation.x + 0.5 * dq.x, orientation.y + 0.5 * dq.y,
			orientation.z + 0.5 * dq.z, orientation.w + 0.5 * dq.w).normalized()


## Correction de position (impulsion de position `p`) appliquée au point `r`
## (bras de levier en repère monde, depuis le centre de masse).
func apply_correction(p: Vector3, r: Vector3, sign_: float) -> void:
	position += p * (sign_ / mass)
	_rotate(inv_inertia_world(r.cross(p)) * sign_)


## « Masse généralisée inverse » dans la direction n au point de bras r.
func generalized_inv_mass(r: Vector3, n: Vector3) -> float:
	var rn := r.cross(n)
	return 1.0 / mass + rn.dot(inv_inertia_world(rn))


func shift_origin(offset: Vector3) -> void:
	position -= offset
	prev_position -= offset
