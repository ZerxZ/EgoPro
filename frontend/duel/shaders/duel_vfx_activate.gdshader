shader_type spatial;
render_mode blend_add, unshaded, cull_disabled, depth_draw_never;

uniform vec4 color_primary : source_color = vec4(0.24, 0.90, 1.0, 1.0);
uniform vec4 color_accent : source_color = vec4(1.0, 0.86, 0.30, 1.0);
uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform int effect_mode = 0; // 0=activate burst, 1=chain resolve, 2=negated shatter, 3=persistent card chain aura, 4=pure circular well aura

void fragment() {
	vec2 uv = UV * 2.0 - 1.0;
	float r = length(uv);
	float ang = atan(uv.y, uv.x);
	float circle_mask = 1.0 - smoothstep(0.92, 1.0, r);

	vec3 col = vec3(0.0);
	float alpha = 0.0;

	if (effect_mode == 4) {
		// Pure circular rotating arcane halo for circular Graveyard & Banished wells (zero rectangular card box!)
		float pulse = 0.78 + 0.22 * sin(TIME * 6.0);
		float ring_outer = exp(-pow((r - 0.78) / 0.042, 2.0));
		float ring_mid = exp(-pow((r - 0.62) / 0.028, 2.0));
		float segs = smoothstep(0.18, 0.82, sin(ang * 8.0 + TIME * 4.0) * 0.5 + 0.5);
		float counter_segs = smoothstep(0.25, 0.85, sin(ang * 12.0 - TIME * 4.8) * 0.5 + 0.5);
		float rays = pow(max(0.0, cos((ang + TIME * 1.4) * 6.0)), 14.0) * exp(-pow((r - 0.70) / 0.14, 2.0));
		col = color_primary.rgb * (ring_outer * (0.60 + 0.65 * segs) + rays * 0.85)
		    + color_accent.rgb * (ring_mid * (0.45 + 0.75 * counter_segs) + rays * 0.55)
		    + vec3(1.0) * (ring_outer * segs * 0.25);
		alpha = clamp((ring_outer * 0.90 + ring_mid * 0.78 + rays * 0.60) * pulse * circle_mask, 0.0, 0.92);
	} else if (effect_mode == 3) {
		// Persistent rotating arcane activation halo directly around an active chaining card!
		float pulse = 0.78 + 0.22 * sin(TIME * 5.8);
		float ring_outer = exp(-pow((r - 0.76) / 0.036, 2.0));
		float ring_inner = exp(-pow((r - 0.60) / 0.022, 2.0));
		float segs = smoothstep(0.2, 0.8, sin(ang * 8.0 + TIME * 3.8) * 0.5 + 0.5);
		float counter_segs = smoothstep(0.3, 0.85, sin(ang * 12.0 - TIME * 4.6) * 0.5 + 0.5);
		float card_box = max(abs(uv.x) / 0.54, abs(uv.y) / 0.76);
		float card_rim = exp(-pow((card_box - 1.02) / 0.065, 2.0));
		float sweep = smoothstep(0.75, 1.0, sin((uv.x + uv.y) * 4.5 - TIME * 5.2)) * step(card_box, 1.04) * 0.35;

		col = color_primary.rgb * (ring_outer * (0.55 + 0.65 * segs) + card_rim * 1.35)
		    + color_accent.rgb * (ring_inner * counter_segs * 1.1 + sweep * 1.2)
		    + vec3(1.0) * (card_rim * 0.35);
		alpha = clamp((ring_outer * 0.85 + ring_inner * counter_segs * 0.75 + card_rim * 0.95 + sweep) * pulse * circle_mask, 0.0, 1.0);
	} else if (effect_mode == 2) {
		// Negated effect: crimson fracture X-slash + warning ring
		float env = smoothstep(0.0, 0.10, progress) * (1.0 - smoothstep(0.42, 1.0, progress));
		float d1 = abs(uv.x - uv.y) * 0.7071;
		float d2 = abs(uv.x + uv.y) * 0.7071;
		float slash_len = smoothstep(0.88, 0.15, r);
		float x_cross = (exp(-pow(d1 / 0.055, 2.0)) + exp(-pow(d2 / 0.055, 2.0))) * slash_len;
		float warn_ring = exp(-pow((r - mix(0.25, 0.86, progress)) / 0.042, 2.0));
		col = vec3(1.0, 0.18, 0.24) * (x_cross * 1.65 + warn_ring * 1.45)
		    + vec3(1.0, 0.76, 0.62) * (x_cross * 0.55);
		alpha = clamp((x_cross + warn_ring) * env * circle_mask, 0.0, 1.0);
	} else if (effect_mode == 1) {
		// Chain Resolve: golden-emerald convergence star + sharp radial chime wave
		float env = smoothstep(0.0, 0.10, progress) * (1.0 - smoothstep(0.40, 1.0, progress));
		float wave = exp(-pow((r - mix(0.14, 0.90, pow(progress, 0.62))) / 0.045, 2.0));
		float star4 = pow(max(0.0, abs(cos((ang + TIME * 1.8) * 2.0))), 16.0) * smoothstep(0.92, 0.05, r);
		float star_core = exp(-r * 4.5) * (1.0 - progress * 0.7);
		col = color_accent.rgb * (wave * 1.55 + star4 * 1.4)
		    + color_primary.rgb * (star_core * 1.45)
		    + vec3(1.0) * (star_core * 1.1 + wave * 0.4);
		alpha = clamp((wave + star4 * 0.85 + star_core) * env * circle_mask, 0.0, 1.0);
	} else {
		// Card Effect Activation burst: Master Duel glowing card-outline pulse + rotating 8-ray starburst + segmented chain halo!
		float env = smoothstep(0.0, 0.10, progress) * (1.0 - smoothstep(0.45, 1.0, progress));
		float expand_r = mix(0.24, 0.88, pow(progress, 0.68));
		float halo = exp(-pow((r - expand_r) / 0.042, 2.0));
		float seg_halo = exp(-pow((r - expand_r * 0.78) / 0.024, 2.0)) * (0.45 + 0.55 * sin(ang * 10.0 - TIME * 7.5));
		float rays8 = pow(max(0.0, cos((ang + TIME * 2.4) * 4.0)), 12.0) * smoothstep(0.95, 0.08, r);
		float core = exp(-r * 3.8) * (1.0 - smoothstep(0.0, 0.55, progress));

		// Expanding rectangular card-outline flash
		float box_s = mix(0.48, 0.90, pow(progress, 0.70));
		float card_box = max(abs(uv.x) / (box_s * 0.70), abs(uv.y) / box_s);
		float card_ring = exp(-pow((card_box - 1.0) / 0.055, 2.0)) * (1.0 - progress * 0.65);

		col = color_primary.rgb * (halo * 1.45 + card_ring * 1.55 + rays8 * 0.95)
		    + color_accent.rgb * (seg_halo * 1.35 + rays8 * 0.65 + core * 1.35)
		    + vec3(1.0) * (core * 0.95 + card_ring * 0.45);
		alpha = clamp((halo + seg_halo * 0.85 + rays8 * 0.75 + card_ring + core) * env * circle_mask, 0.0, 1.0);
	}

	ALBEDO = col * 1.12;
	ALPHA = clamp(alpha, 0.0, 0.92);
}
