// Touffes d'herbe près du joueur : base sombre, pointe claire, balancement au vent.
shader_type spatial;
render_mode cull_disabled, diffuse_lambert, specular_disabled;

uniform vec2 wind = vec2(0.0);

varying vec3 tint;

void vertex() {
	tint = COLOR.rgb;
	vec3 o = MODEL_MATRIX[3].xyz;
	float ph = fract(sin(dot(o.xz, vec2(12.9898, 78.233))) * 43758.5453) * 6.28;
	float k = clamp(VERTEX.y / 0.3, 0.0, 1.0);
	vec2 d = length(wind) > 0.01 ? normalize(wind) : vec2(1.0, 0.0);
	VERTEX.xz += d * (0.03 + 0.02 * length(wind)) * k * k * (1.0 + sin(TIME * 2.3 + ph));
}

void fragment() {
	ALBEDO = tint;
	ROUGHNESS = 1.0;
}
