// Ruban de sentier posé sur le terrain.
// Deux astuces :
//  1. « depth bias » : on rapproche très légèrement chaque sommet de la caméra
//     (0,15 % de sa distance) pour que le ruban gagne toujours le test de
//     profondeur contre le sol, même loin (sinon il clignote : « z-fighting »).
//  2. au-delà de fade_end mètres, on ne dessine plus (le terrain y est moins
//     détaillé, le ruban flotterait ou s'enfoncerait).
shader_type spatial;
render_mode cull_disabled, diffuse_lambert, specular_disabled, world_vertex_coords;

uniform vec3 dirt : source_color = vec3(0.40, 0.29, 0.17);
uniform float fade_end = 2300.0;

varying float edge;

void vertex() {
	edge = UV.x;
	// world_vertex_coords : VERTEX est en coordonnées monde.
	vec3 to_cam = CAMERA_POSITION_WORLD - VERTEX;
	VERTEX += to_cam * 0.0015;
}

void fragment() {
	if (length(VERTEX) > fade_end) {
		discard;
	}
	// Bords un peu plus sombres : on lit mieux la trace.
	float border = smoothstep(0.35, 0.5, abs(edge - 0.5));
	ALBEDO = dirt * (1.0 - 0.25 * border);
	ROUGHNESS = 1.0;
}
