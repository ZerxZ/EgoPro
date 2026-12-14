shader_type spatial;
render_mode blend_mix, unshaded, cull_back;

uniform vec4 portal_color : source_color = vec4(0.18, 0.58, 1.0, 1.0);
uniform float activity : hint_range(0.0, 1.0) = 0.25;

void fragment() {
	vec2 uv = UV * 2.0 - 1.0;
	float r = length(uv);
	float ang = atan(uv.y, uv.x);
	float disc_mask = 1.0 - smoothstep(0.92, 1.0, r);

	// Smooth rotating dimensional vortex inside circular Graveyard / Banished wells
	float swirl1 = sin(ang * 3.0 - r * 9.0 + TIME * 2.6) * 0.5 + 0.5;
	float swirl2 = sin(ang * 5.0 + r * 6.5 - TIME * 1.9) * 0.5 + 0.5;
	float vortex = pow(swirl1, 2.0) * 0.62 + pow(swirl2, 2.8) * 0.38;

	// Outer concentric arcane energy ring + inner abyss depth
	float outer_ring = exp(-pow((r - 0.84) / 0.085, 2.0));
	float mid_ring = exp(-pow((r - 0.52) / 0.045, 2.0)) * (0.45 + 0.55 * sin(ang * 6.0 + TIME * 3.0));
	float depth_core = smoothstep(0.05, 0.86, r);
	float energy = mix(0.32, 1.25, activity);

	vec3 abyss = vec3(0.02, 0.03, 0.07);
	vec3 col = mix(abyss, portal_color.rgb * 0.92, vortex * depth_core * energy * 0.78);
	col += portal_color.rgb * outer_ring * (0.55 + 0.65 * energy);
	col += portal_color.rgb * mid_ring * (0.35 + 0.55 * activity);
	col += mix(portal_color.rgb, vec3(1.0), 0.45) * exp(-r * 3.4) * (0.14 + activity * 0.48);

	ALBEDO = col;
	ALPHA = disc_mask;
}
