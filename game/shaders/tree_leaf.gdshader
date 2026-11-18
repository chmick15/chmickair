// Feuillage des conifères : couleur par arbre (MultiMesh) + balancement au vent.
// Le haut de l'arbre bouge plus que le bas ; chaque arbre a sa propre phase.
shader_type spatial;
render_mode diffuse_lambert, specular_disabled;

uniform vec3 base_color : source_color = vec3(0.13, 0.24, 0.12);
uniform vec2 wind = vec2(0.0);      // vent au sol (m/s), mis à jour par le jeu
uniform float gust = 0.0;           // 0..1, intensité des rafales

void vertex() {
	vec3 origin = MODEL_MATRIX[3].xyz;
	float phase = fract(sin(dot(origin.xz, vec2(12.9898, 78.233))) * 43758.5453) * 6.28;
	float k = clamp(VERTEX.y / 16.0, 0.0, 1.0);
	float sway = (0.03 * length(wind) + 0.02 * gust) * (1.0 + 0.5 * sin(TIME * 1.7 + phase));
	vec2 dir = length(wind) > 0.01 ? normalize(wind) : vec2(1.0, 0.0);
	VERTEX.xz += dir * sway * k * k * 4.0;
}

void fragment() {
	ALBEDO = base_color * COLOR.rgb;
	ROUGHNESS = 1.0;
}
