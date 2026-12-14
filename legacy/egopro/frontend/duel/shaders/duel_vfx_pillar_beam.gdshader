shader_type spatial;
render_mode blend_add, unshaded, cull_disabled, depth_draw_never;

uniform vec4 color_primary : source_color = vec4(0.30, 0.88, 1.0, 1.0);
uniform vec4 color_secondary : source_color = vec4(1.0, 0.90, 0.52, 1.0);
uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform float scroll_speed = 3.8;

void fragment() {
	// UV.x wraps around cylinder circumference (0..1), UV.y runs along beam height (0..1)
	// Fast initial impact flash, then hollow glowing perimeter light-cage so the monster inside stays 100% unobstructed!
	float env = smoothstep(0.0, 0.12, progress) * (1.0 - smoothstep(0.28, 0.88, progress));

	// Soft vertical fade at both ends so the pillar never has hard geometric caps
	float v_fade = smoothstep(0.0, 0.16, UV.y) * smoothstep(1.0, 0.08, UV.y);

	// Hollow-core Fresnel rim: transparent through the center window, crisp glowing plasma walls along the outer silhouette!
	float ndv = abs(dot(normalize(NORMAL), normalize(VIEW)));
	float outer_rim = pow(clamp(1.0 - ndv, 0.0, 1.0), 1.85) * smoothstep(0.0, 0.18, ndv);
	float brief_core = pow(ndv, 2.4) * (1.0 - smoothstep(0.06, 0.30, progress)) * 0.28;

	// Layered rising plasma energy ribbons circling the summoned monster
	float s1 = sin(UV.x * 37.699 + UV.y * 5.0 - TIME * scroll_speed * 2.4) * 0.5 + 0.5;
	float s2 = sin(UV.x * 62.831 - UV.y * 9.0 - TIME * scroll_speed * 3.2) * 0.5 + 0.5;
	float streaks = pow(s1, 3.5) * 0.62 + pow(s2, 4.5) * 0.48;

	vec3 col = mix(color_primary.rgb, color_secondary.rgb, clamp(streaks * 0.58 + outer_rim * 0.45, 0.0, 1.0))
	         + vec3(1.0) * (brief_core * 0.25);

	float energy = outer_rim * (0.58 + streaks * 0.95) + streaks * 0.12 + brief_core;
	float alpha = clamp(energy * v_fade * env, 0.0, 0.62);
	ALBEDO = col * 0.92;
	ALPHA = alpha;
}
