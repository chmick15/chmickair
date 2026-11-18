// Shader du terrain des régions (Jalon 1) — compatible WebGL2.
// Lisible depuis le ciel : champs en damier dans le fond de vallée, prairies,
// sous-bois sombres à l'étage forestier, alpages, éboulis, roche, neige.
// Aucune texture : tout est calculé (léger à télécharger).
shader_type spatial;
render_mode cull_back, diffuse_lambert, specular_disabled;

uniform vec3 field_a : source_color = vec3(0.30, 0.42, 0.14);
uniform vec3 field_b : source_color = vec3(0.55, 0.50, 0.22);
uniform vec3 field_c : source_color = vec3(0.24, 0.36, 0.12);
uniform vec3 meadow : source_color = vec3(0.24, 0.36, 0.11);
uniform vec3 forest_floor : source_color = vec3(0.14, 0.22, 0.09);
uniform vec3 alpine : source_color = vec3(0.38, 0.42, 0.20);
uniform vec3 scree : source_color = vec3(0.52, 0.49, 0.44);
uniform vec3 rock : source_color = vec3(0.36, 0.33, 0.30);
uniform vec3 snow : source_color = vec3(0.92, 0.94, 0.97);
uniform float lake_level = 452.0;
uniform float tree_line = 1750.0;
uniform float snow_line = 2850.0;
// Densité de forêt cuite (forest.u8) : la même que celle qui place les arbres.
uniform sampler2D forest_mask : filter_linear, repeat_enable;
uniform vec3 region_rect = vec3(-12000.0, -12000.0, 24000.0); // origine x, z, taille
// Ombres des nuages (vue de dessus, mise à jour par cloud_layer.gd).
uniform sampler2D cloud_shadow : filter_linear, repeat_disable;
uniform vec3 shadow_rect = vec3(-12000.0, -12000.0, 24000.0);

varying vec3 world_pos;
varying vec3 world_normal;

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
	vec3 n = normalize(world_normal);
	float slope = 1.0 - n.y;
	float big = vnoise(world_pos.xz * 0.004);
	float mid = vnoise(world_pos.xz * 0.03);
	float fine = vnoise(world_pos.xz * 0.35);
	float var = big * 0.5 + mid * 0.35 + fine * 0.15;

	// Fond de vallée : parcelles agricoles (cellules de ~120 × 80 m).
	vec2 cell = floor(world_pos.xz / vec2(120.0, 80.0) + vec2(vnoise(world_pos.xz * 0.002) * 3.0));
	float pick = hash(cell);
	vec3 fields = pick < 0.33 ? field_a : (pick < 0.66 ? field_b : field_c);
	fields *= 0.9 + 0.2 * fine;
	float valley = (1.0 - smoothstep(lake_level + 120.0, lake_level + 260.0, h)) * (1.0 - smoothstep(0.04, 0.1, slope));

	vec3 c = meadow * (0.85 + 0.3 * var);
	c = mix(c, fields, valley);
	// Étage forestier : sol plus sombre (les arbres sont dessinés à part).
	float density = texture(forest_mask, (world_pos.xz - region_rect.xy) / region_rect.z).r;
	float band = smoothstep(lake_level + 3.0, lake_level + 40.0, h) * (1.0 - smoothstep(tree_line - 150.0, tree_line + 50.0, h + var * 120.0));
	float forest = band * smoothstep(0.35, 0.6, density) * (1.0 - smoothstep(0.55, 0.75, slope));
	c = mix(c, forest_floor * (0.8 + 0.4 * var), forest);
	// Alpages au-dessus de la limite des arbres.
	c = mix(c, alpine * (0.85 + 0.3 * var), smoothstep(tree_line - 100.0, tree_line + 200.0, h + var * 150.0));
	// Éboulis puis roche dans les pentes raides.
	c = mix(c, scree * (0.85 + 0.3 * var), smoothstep(0.30, 0.42, slope + var * 0.08));
	c = mix(c, rock * (0.75 + 0.5 * var), smoothstep(0.45, 0.6, slope + mid * 0.1));
	// Neige : en altitude, et seulement là où la pente la retient.
	float snow_amt = smoothstep(snow_line - 150.0, snow_line + 150.0, h + var * 300.0)
			* (1.0 - smoothstep(0.42, 0.62, slope));
	c = mix(c, snow, snow_amt);
	// Grève au bord du lac.
	c = mix(c, scree * 1.1, 1.0 - smoothstep(lake_level + 0.5, lake_level + 3.0, h));

	// Ombre des nuages : le soleil direct est masqué, il reste la lumière du ciel.
	vec2 suv = (world_pos.xz - shadow_rect.xy) / shadow_rect.z;
	float cs = (suv.x > 0.0 && suv.y > 0.0 && suv.x < 1.0 && suv.y < 1.0) ? texture(cloud_shadow, suv).r : 0.0;
	c *= 1.0 - 0.5 * cs;

	ALBEDO = c;
	ROUGHNESS = 0.95;
}
