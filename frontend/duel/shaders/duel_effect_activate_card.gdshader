shader_type canvas_item;
render_mode unshaded;

uniform vec4 color_primary : source_color = vec4(0.26, 0.90, 1.0, 1.0);
uniform vec4 color_accent : source_color = vec4(1.0, 0.86, 0.34, 1.0);
uniform float progress : hint_range(0.0, 1.0) = 0.35;
uniform int effect_mode = 0; // 0=activate, 1=resolve, 2=negated

void fragment() {
	vec4 base = texture(TEXTURE, UV);
	vec2 p = UV * 2.0 - 1.0;

	// Diagonal holographic sheen wave sweeping cleanly across the activating card
	float sweep_pos = mix(-1.45, 1.55, pow(progress, 0.72));
	float diag = (p.x * 0.76 + p.y * 0.52);
	float sheen_band = exp(-pow((diag - sweep_pos) / 0.22, 2.0));
	float sheen_thin = exp(-pow((diag - (sweep_pos - 0.18)) / 0.06, 2.0));

	// Luminous neon rim hugging the card perimeter
	float edge_dist = max(abs(p.x), abs(p.y));
	float rim = smoothstep(0.84, 0.985, edge_dist);
	float rim_pulse = 0.72 + 0.28 * sin(TIME * 9.0 + atan(p.y, p.x) * 4.0);

	// Initial activation ignition flash (quick white-gold pop on impact without blowing out card art)
	float ignition = (1.0 - smoothstep(0.0, 0.26, progress)) * 0.24;

	vec3 col = base.rgb;
	if (effect_mode == 2) {
		// Negated: desaturate slightly + crimson X-crack slash across card face
		float luma = dot(col, vec3(0.299, 0.587, 0.114));
		col = mix(col, vec3(luma * 0.65, luma * 0.45, luma * 0.48), 0.52);
		float d1 = abs(p.x - p.y) * 0.7071;
		float d2 = abs(p.x + p.y) * 0.7071;
		float crack = exp(-pow(d1 / 0.055, 2.0)) + exp(-pow(d2 / 0.055, 2.0));
		col += vec3(1.0, 0.18, 0.26) * (crack * 1.05 + rim * 0.95);
		col += vec3(1.0, 0.85, 0.76) * (crack * 0.28);
	} else {
		vec3 sheen_col = mix(color_primary.rgb, color_accent.rgb, effect_mode == 1 ? 0.68 : 0.35);
		col += sheen_col * (sheen_band * 0.34 + sheen_thin * 0.48);
		col += mix(color_primary.rgb, color_accent.rgb, 0.45) * rim * rim_pulse * 0.95;
		col += mix(color_accent.rgb, vec3(1.0), 0.40) * ignition;
	}

	COLOR = vec4(col, base.a);
}
