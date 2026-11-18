// Shader de terrain « réaliste stylisé » — compatible WebGL2 (renderer Compatibility).
// Couleur choisie selon l'altitude et la pente : prairies de vallée, alpages,
// roche dans les pentes raides, neige en altitude. Lisible depuis le ciel.
shader_type spatial;
render_mode cull_back, diffuse_lambert, specular_disabled;

uniform vec3 valley_green : source_color = vec3(0.20, 0.30, 0.09);
uniform vec3 alpine_green : source_color = vec3(0.36, 0.38, 0.17);
uniform vec3 rock : source_color = vec3(0.40, 0.36, 0.31);
uniform vec3 snow : source_color = vec3(0.93, 0.95, 0.98);
uniform float snow_line = 2050.0;

varying vec3 world_pos;
varying vec3 world_normal;

// Petit bruit de valeur pour casser l'uniformité (pas de texture à charger).
float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float vnoise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), u.x),
			mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), u.x), u.y);
}

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	float h = world_pos.y;
	float slope = 1.0 - world_normal.y; // 0 = plat, 1 = vertical
	float n = vnoise(world_pos.xz * 0.02) * 0.6 + vnoise(world_pos.xz * 0.15) * 0.4;

	vec3 c = mix(valley_green, alpine_green, smoothstep(700.0, 1500.0, h + n * 150.0));
	c *= 0.85 + 0.3 * n;
	c = mix(c, rock * (0.8 + 0.4 * n), smoothstep(0.28, 0.42, slope + n * 0.08));
	float snow_amt = smoothstep(snow_line - 120.0, snow_line + 120.0, h + n * 200.0)
			* (1.0 - smoothstep(0.38, 0.55, slope));
	c = mix(c, snow, snow_amt);

	ALBEDO = c;
	ROUGHNESS = 0.95;
}
