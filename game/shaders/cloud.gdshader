// Cumulus en « bouffées » (sphères basse définition regroupées).
// Éclairage maison : sommet blanc éclatant côté soleil, base plate et grise
// (la base d'un cumulus est à l'ombre de son propre volume), bords adoucis.
// INSTANCE_CUSTOM.x = altitude de la base du nuage (on aplatit en dessous).
shader_type spatial;
render_mode unshaded, cull_back, depth_draw_opaque, world_vertex_coords;

uniform vec3 sun_dir = vec3(0.3, 0.8, 0.2);
uniform vec3 lit_color : source_color = vec3(1.0, 1.0, 0.98);
uniform vec3 shade_color : source_color = vec3(0.58, 0.63, 0.72);

varying float base_h;
varying vec3 wpos;
varying vec3 wnormal;
varying float puff_alpha;

void vertex() {
	base_h = INSTANCE_CUSTOM.x;
	puff_alpha = INSTANCE_CUSTOM.y;
	// Base plate : tout ce qui descend sous la base est ramené à la base.
	VERTEX.y = max(VERTEX.y, base_h);
	wpos = VERTEX;
	wnormal = normalize(NORMAL);
}

void fragment() {
	float up = clamp((wpos.y - base_h) / 400.0, 0.0, 1.0);
	float sun = clamp(dot(wnormal, normalize(sun_dir)) * 0.5 + 0.5, 0.0, 1.0);
	vec3 c = mix(shade_color, lit_color, clamp(0.25 + 0.55 * sun + 0.45 * up, 0.0, 1.0));
	ALBEDO = c;
	// Bords translucides (vus de profil), nuage naissant ou mourant plus léger.
	float rim = abs(dot(normalize(VIEW), normalize((VIEW_MATRIX * vec4(wnormal, 0.0)).xyz)));
	ALPHA = clamp(puff_alpha * smoothstep(0.0, 0.45, rim), 0.0, 1.0);
	ALPHA_SCISSOR_THRESHOLD = 0.35;
}
