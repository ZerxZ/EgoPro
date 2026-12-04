shader_type spatial;
render_mode blend_add, unshaded, cull_disabled, depth_draw_never;

uniform vec4 color_primary : source_color = vec4(0.32, 0.88, 1.0, 1.0);
uniform vec4 color_secondary : source_color = vec4(1.0, 0.86, 0.34, 1.0);
uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform int style_kind = 0; // 0=normal/special, 1=fusion vortex, 2=synchro rings, 3=xyz orbit, 4=link circuit, 5=impact burst

void fragment() {
	vec2 uv = UV * 2.0 - 1.0;
	float r = length(uv);
	float ang = atan(uv.y, uv.x);

	// Smooth envelope: quick flash in, crisp readable arcane seal, graceful decay out
	float env = smoothstep(0.0, 0.10, progress) * (1.0 - smoothstep(0.52, 1.0, progress));
	float core_flash = (1.0 - smoothstep(0.0, 0.24, progress)) * exp(-r * 5.2);

	// Primary expanding shockwave ring
	float ring_r = mix(0.24, 0.93, pow(progress, 0.62));
	float ring_w = mix(0.055, 0.020, progress);
	float shock = exp(-pow((r - ring_r) / max(0.008, ring_w), 2.0));

	// Secondary trailing ring
	float ring2_r = mix(0.16, 0.74, pow(progress, 0.80));
	float shock2 = exp(-pow((r - ring2_r) / 0.026, 2.0)) * 0.68;

	float pattern = 0.0;
	if (style_kind == 1) {
		// Fusion swirling spiral vortex
		float spiral = sin(ang * 5.0 - r * 14.0 + TIME * 7.0) * 0.5 + 0.5;
		pattern = pow(spiral, 3.0) * smoothstep(0.95, 0.18, r) * smoothstep(0.06, 0.25, r);
	} else if (style_kind == 2) {
		// Synchro crisp multi-concentric tuning circles + thin cross flare
		float c1 = exp(-pow((r - 0.36) / 0.018, 2.0));
		float c2 = exp(-pow((r - 0.58) / 0.016, 2.0));
		float c3 = exp(-pow((r - 0.78) / 0.015, 2.0));
		float flare = pow(max(0.0, abs(cos(ang * 2.0))), 18.0) * smoothstep(0.92, 0.10, r);
		pattern = (c1 + c2 + c3) * 0.85 + flare * 0.9;
	} else if (style_kind == 3) {
		// Xyz orbital galaxy swirl + twin glowing arcs
		float orbit = exp(-pow((r - 0.56) / 0.030, 2.0)) * (0.55 + 0.45 * sin(ang * 3.0 + TIME * 8.0));
		float vortex = pow(sin(ang * 6.0 + r * 10.0 - TIME * 9.0) * 0.5 + 0.5, 4.0) * smoothstep(0.86, 0.12, r);
		pattern = orbit + vortex * 0.85;
	} else if (style_kind == 4) {
		// Link hexagonal cyber circuit ring
		float hex_a = mod(ang + 3.14159265, 1.0471975) - 0.5235987;
		float hex_r = r * cos(hex_a);
		float hex_ring = exp(-pow((hex_r - mix(0.24, 0.74, progress)) / 0.022, 2.0));
		float nodes = pow(max(0.0, cos(ang * 6.0 - TIME * 4.0)), 14.0) * exp(-pow((r - 0.62) / 0.06, 2.0));
		pattern = hex_ring * 1.15 + nodes * 1.3;
	} else if (style_kind == 5) {
		// Sharp directional impact shatter rays
		float rays = pow(sin(ang * 12.0 + 0.7) * 0.5 + 0.5, 6.0) * smoothstep(0.98, 0.18, r);
		float inner = exp(-pow((r - ring2_r) / 0.045, 2.0));
		pattern = rays * 1.15 + inner * 0.85;
	} else {
		// Normal / Special arcane seal: rotating octagonal ring + 8 radial light rays
		float rot_ang = ang + TIME * 2.2;
		float rays = pow(max(0.0, cos(rot_ang * 4.0)), 10.0) * smoothstep(0.92, 0.15, r) * 0.65;
		float ticks = (sin(rot_ang * 16.0) * 0.5 + 0.5) * exp(-pow((r - ring2_r) / 0.028, 2.0)) * 0.7;
		pattern = rays + ticks;
	}

	float circle_mask = 1.0 - smoothstep(0.92, 1.0, r);
	// Keep central card-window calmer so ground circle frames the monster cleanly without white bloom blowout!
	float inner_calm = smoothstep(0.10, 0.42, r);
	vec3 col = color_primary.rgb * (shock * 1.05 + pattern * 0.92 * mix(0.45, 1.0, inner_calm))
	         + color_secondary.rgb * (shock2 * 0.90 + core_flash * 0.45)
	         + vec3(1.0) * (core_flash * 0.18 + shock * 0.12);

	float alpha = clamp((shock * 0.78 + shock2 * 0.56 + pattern * 0.62 * mix(0.42, 1.0, inner_calm) + core_flash * 0.30) * env * circle_mask, 0.0, 0.76);
	ALBEDO = col * 0.74;
	ALPHA = alpha;
}
