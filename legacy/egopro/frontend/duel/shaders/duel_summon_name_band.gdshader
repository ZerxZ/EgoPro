shader_type canvas_item;
render_mode unshaded;

uniform vec4 color_primary : source_color = vec4(0.24, 0.88, 1.0, 1.0);
uniform vec4 color_accent : source_color = vec4(1.0, 0.84, 0.28, 1.0);
uniform float progress : hint_range(0.0, 1.0) = 0.4;
uniform float direction = 1.0; // +1.0 self (left->right), -1.0 opponent (right->left)

void fragment() {
	// Diagonal slash wipe across the lower-third cinema ribbon
	float x = direction > 0.0 ? UV.x : (1.0 - UV.x);
	float skew_x = x + (UV.y - 0.5) * 0.10;

	// Fast wipe-in (0.0..0.18), crisp hold, sleek dissolve-out (0.82..1.0)
	float wipe_in = smoothstep(0.0, 0.18, progress);
	float wipe_out = 1.0 - smoothstep(0.80, 1.0, progress);
	float edge_pos = mix(-0.12, 1.12, wipe_in);
	float wipe_mask = smoothstep(edge_pos + 0.04, edge_pos - 0.06, skew_x);

	// Leading neon spark edge following the slash wipe
	float lead_spark = exp(-pow((skew_x - edge_pos) / 0.032, 2.0)) * step(progress, 0.35);

	// Tapered dark glass ribbon body with vibrant dual-color top & bottom plasma rails
	float h_fade = smoothstep(0.0, 0.10, UV.x) * smoothstep(1.0, 0.90, UV.x);
	float top_rail = exp(-pow((UV.y - 0.045) / 0.022, 2.0));
	float bot_rail = exp(-pow((UV.y - 0.955) / 0.022, 2.0));
	float rails = max(top_rail, bot_rail);

	// Travelling diagonal metallic energy sheen across the nameplate backdrop
	float sweep_p = mix(-0.35, 1.35, pow(progress, 0.72));
	float diag_sheen = exp(-pow(((UV.x + UV.y * 0.28) - sweep_p) / 0.12, 2.0));
	float thin_sheen = exp(-pow(((UV.x + UV.y * 0.28) - (sweep_p - 0.08)) / 0.028, 2.0));

	// Subtle horizontal energy scan lines
	float speed_lines = pow(sin(UV.y * 42.0 + TIME * 4.0) * 0.5 + 0.5, 4.0) * 0.12;

	// Rich deep obsidian glass backdrop tinted subtly by summon/attribute hue so typography pops razor-sharp over bright 3D VFX!
	vec3 bg_col = mix(vec3(0.02, 0.03, 0.07), color_primary.rgb * 0.20, smoothstep(0.0, 0.55, 1.0 - abs(UV.x - 0.5) * 1.8));
	vec3 rail_col = mix(color_primary.rgb, color_accent.rgb, UV.x * 0.65);

	vec3 col = bg_col
	         + color_primary.rgb * (speed_lines + diag_sheen * 0.26)
	         + color_accent.rgb * (thin_sheen * 0.48 + lead_spark * 1.35)
	         + rail_col * (rails * 1.32)
	         + vec3(1.0) * (lead_spark * 0.50 + rails * 0.20);

	float alpha = clamp((0.92 + rails * 0.08) * h_fade * wipe_mask * wipe_out, 0.0, 0.97);
	COLOR = vec4(col, alpha);
}
