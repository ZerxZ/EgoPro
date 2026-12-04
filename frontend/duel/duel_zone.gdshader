shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back;

instance uniform vec4 zone_tint : source_color = vec4(0.36, 0.35, 0.28, 1.0);
instance uniform int highlight_mode = 0; // 0=idle, 1=action(cyan), 2=select(electric cyan), 3=attack(crimson)
instance uniform int emblem_kind = 0;    // 0=monster, 1=spell, 2=pendulum, 3=emz, 4=field_spell

void fragment() {
	vec2 uv = UV;
	vec2 p = abs(uv - vec2(0.5)) * 2.0; // 0..1
	float sq_edge = max(p.x, p.y);

	// Master Duel tactile recessed dark-stone square plate with crisp metallic bevel border
	float outer_border = 1.0 - smoothstep(0.92, 0.96, sq_edge);
	float inner_bevel = smoothstep(0.82, 0.91, sq_edge) * outer_border;
	float inner_well = 1.0 - smoothstep(0.80, 0.84, sq_edge);

	vec3 frame_dark = vec3(0.08, 0.09, 0.08);
	vec3 rim_metal = mix(vec3(0.32, 0.30, 0.24), zone_tint.rgb * 0.92, 0.32);
	vec3 plate_fill = mix(vec3(0.21, 0.20, 0.16), zone_tint.rgb * 0.68, 0.36);

	// Subtle procedural stone grain
	float grain = fract(sin(dot(floor(uv * 96.0), vec2(12.9898, 78.233))) * 43758.5453);
	plate_fill += (grain - 0.5) * 0.028;

	vec3 col = mix(frame_dark, plate_fill, outer_border);
	col = mix(col, rim_metal, inner_bevel * 0.72);

	// Inner thin recessed border line
	float inner_line = smoothstep(0.75, 0.78, sq_edge) * (1.0 - smoothstep(0.79, 0.82, sq_edge));
	col = mix(col, frame_dark * 0.85, inner_line * 0.75);

	// Subtle central 3-slot architectural relief (like Master Duel carved stone pads)
	float slot_y = step(p.y, 0.24);
	float slot_c = (1.0 - smoothstep(0.032, 0.050, p.x)) * slot_y;
	float slot_s = (1.0 - smoothstep(0.030, 0.048, abs(p.x - 0.20))) * slot_y;
	float relief_mask = clamp(slot_c + slot_s, 0.0, 1.0) * inner_well;

	vec3 emit = vec3(0.0);
	if (emblem_kind == 0 || emblem_kind == 1) {
		col = mix(col, frame_dark * 0.82, relief_mask * 0.55);
	} else if (emblem_kind == 2) {
		col = mix(col, frame_dark * 0.82, relief_mask * 0.45);
		float d = p.x + p.y;
		float pend = smoothstep(0.34, 0.37, d) * (1.0 - smoothstep(0.40, 0.43, d));
		vec3 p_col = vec3(0.24, 0.82, 0.96);
		col = mix(col, p_col, pend * 0.55);
		emit += p_col * pend * 0.28;
	} else if (emblem_kind == 3) {
		// EMZ subtle twin-chevron & crosshair engraving
		float cross_line = (1.0 - smoothstep(0.022, 0.045, min(p.x, p.y))) * step(sq_edge, 0.56);
		col = mix(col, rim_metal * 0.62, cross_line * 0.65);
		col = mix(col, frame_dark * 0.85, relief_mask * 0.35);
	} else if (emblem_kind == 4) {
		// Field Spell zone subtle emerald compass sigil
		float d = p.x + p.y;
		float outer_dia = smoothstep(0.46, 0.50, d) * (1.0 - smoothstep(0.54, 0.58, d));
		float inner_ring = smoothstep(0.20, 0.23, length(p)) * (1.0 - smoothstep(0.26, 0.29, length(p)));
		float f_mask = clamp(outer_dia + inner_ring, 0.0, 1.0) * inner_well;
		vec3 field_col = vec3(0.26, 0.86, 0.60);
		col = mix(col, field_col, f_mask * 0.55);
		emit += field_col * f_mask * 0.38;
	}

	// Crisp Master Duel interactive highlight glow (action cyan / select_place electric blue / attack crimson)
	if (highlight_mode > 0) {
		float pulse = 0.74 + 0.26 * sin(TIME * 5.2);
		vec3 hl_col = vec3(0.14, 0.84, 1.0);
		if (highlight_mode == 2) {
			hl_col = vec3(0.08, 0.76, 1.0);
		} else if (highlight_mode == 3) {
			hl_col = vec3(1.0, 0.24, 0.30);
		}
		float rim = smoothstep(0.56, 0.92, sq_edge) * outer_border;
		vec3 inner_tint = mix(col * 0.72, hl_col * 0.52, 0.42);
		col = mix(inner_tint, hl_col, rim * 0.90);
		emit += hl_col * (rim * 1.50 * pulse + inner_well * 0.32 * pulse);
	}

	ALBEDO = col;
	EMISSION = emit;
	ROUGHNESS = 0.74;
	METALLIC = 0.14;
}
