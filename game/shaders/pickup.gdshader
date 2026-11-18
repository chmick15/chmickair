// Objets à ramasser : ils tournent sur eux-mêmes et flottent doucement,
// avec une légère lueur pour qu'on les repère dans l'herbe.
shader_type spatial;
render_mode diffuse_lambert;

varying vec3 tint;

void vertex() {
	tint = COLOR.rgb;
	float phase = MODEL_MATRIX[3].x * 0.37 + MODEL_MATRIX[3].z * 0.61;
	float a = TIME * 1.6 + phase;
	VERTEX.xz = mat2(vec2(cos(a), -sin(a)), vec2(sin(a), cos(a))) * VERTEX.xz;
	VERTEX.y += 0.12 * sin(TIME * 2.0 + phase);
}

void fragment() {
	ALBEDO = tint;
	EMISSION = tint * 0.35;
	METALLIC = 0.4;
	ROUGHNESS = 0.35;
}
