class_name Atmosphere
extends RefCounted
## L'air dans lequel on vole. Jalon 2 : air calme (pas de vent, pas de
## thermique) et atmosphère standard (ISA). Le Jalon 3 remplacera wind_at()
## par la vraie aérologie (gradient, brises, thermiques, Venturi, Fœhn…).


## Masse volumique de l'air (kg/m³) selon l'altitude, atmosphère type OACI :
## ρ = 1,225 · (1 − 2,2558·10⁻⁵ · h)^4,2559. À 2 000 m : 1,007 (−18 %).
## Conséquence réelle : en altitude, on vole plus vite pour la même portance.
static func air_density(altitude_m: float) -> float:
	return 1.225 * pow(maxf(1.0 - 2.2558e-5 * altitude_m, 0.1), 4.2559)


## Vitesse de l'air (m/s, repère monde) au point donné. Air calme au Jalon 2.
func wind_at(_world_pos: Vector3, _time_s: float) -> Vector3:
	return Vector3.ZERO
