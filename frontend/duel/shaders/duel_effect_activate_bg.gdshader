shader_type canvas_item;
render_mode blend_add, unshaded;

uniform vec4 color_primary : source_color = vec4(0.24, 0.88, 1.0, 1.0);
uniform vec4 color_accent : source_color = vec4(1.0, 0.86, 0.32, 1.0);
uniform float progress : hint_range(0.0, 1.0) = 0.35;
uniform int effect_mode = 0; // 0=activate, 1=resolve, 2=negated

void fragment() {
	vec2 uv = UV * 2.0 - 1.0;
	float r = length(uv);
	float ang = atan(uv.y, uv.x);
	float mask = 1.0 - smoothstep(0.92, 1.0, r);

	// Graceful fade-in & fade-out driven by overlay timeline
	float env = smoothstep(0.0, 0.14, progress) * (1.0 - smoothstep(0.70, 1.0, progress));

	vec3 col = vec3(0.0);
	float alpha = 0.0;

	if (effect_mode == 2) {
		// Negated crimson X-fracture + unstable warning ring
		float d1 = abs(uv.x - uv.y) * 0.7071;
		float d2 = abs(uv.x + uv.y) * 0.7071;
		float slash_len = smoothstep(0.92, 0.10, r);
		float x_slash = (exp(-pow(d1 / 0.045, 2.0)) + exp(-pow(d2 / 0.045, 2.0))) * slash_len;
		float ring = exp(-pow((r - mix(0.32, 0.84, pow(progress, 0.7))) / 0.040, 2.0));
		col = vec3(1.0, 0.18, 0.26) * (x_slash * 1.55 + ring * 1.35)
		    + vec3(1.0, 0.78, 0.65) * (x_slash * 0.5);
		alpha = clamp((x_slash + ring * 0.9) * env * mask, 0.0, 1.0);
	} else if (effect_mode == 1) {
		// Chain Resolve golden-cyan convergence burst + crisp 4-point starflare
		float ring = exp(-pow((r - mix(0.28, 0.88, pow(progress, 0.62))) / 0.042, 2.0));
		float inner = exp(-pow((r - 0.56) / 0.025, 2.0)) * (0.5 + 0.5 * sin(ang * 12.0 - TIME * 6.5));
		float star4 = pow(max(0.0, abs(cos((ang + TIME * 1.6) * 2.0))), 16.0) * smoothstep(0.95, 0.05, r);
		float glow = exp(-r * 2.4) * 0.62;
		col = color_accent.rgb * (ring * 1.45 + star4 * 1.35 + glow)
		    + color_primary.rgb * (inner * 1.2 + glow * 0.6)
		    + vec3(1.0) * (star4 * 0.45 + glow * 0.35);
		alpha = clamp((ring + inner * 0.8 + star4 * 0.85 + glow) * env * mask, 0.0, 1.0);
	} else {
		// Master Duel Card Effect Activation sunburst: rotating segmented arcane circle + radial light rays + expanding halo!
		float pulse_r = mix(0.34, 0.86, pow(progress, 0.65));
		float shock = exp(-pow((r - pulse_r) / 0.038, 2.0));
		float steady_ring = exp(-pow((r - 0.62) / 0.024, 2.0));
		float segs = 0.42 + 0.58 * sin(ang * 10.0 + TIME * 5.2);
		float counter_ring = exp(-pow((r - 0.50) / 0.018, 2.0)) * (0.45 + 0.55 * sin(ang * 14.0 - TIME * 6.0));
		float rays12 = pow(max(0.0, cos((ang + TIME * 1.5) * 6.0)), 10.0) * smoothstep(0.96, 0.14, r);
		float aura = exp(-r * 2.15) * 0.58;

		col = color_primary.rgb * (shock * 1.35 + steady_ring * segs * 1.25 + rays12 * 0.90 + aura)
		    + color_accent.rgb * (counter_ring * 1.25 + rays12 * 0.55 + aura * 0.45)
		    + vec3(1.0) * (shock * 0.32 + aura * 0.28);
		alpha = clamp((shock * 0.95 + steady_ring * segs * 0.85 + counter_ring * 0.72 + rays12 * 0.65 + aura) * env * mask, 0.0, 1.0);
	}

	COLOR = vec4(col, alpha);
}
