shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back;

instance uniform vec4 zone_tint : source_color = vec4(0.62, 0.60, 0.54, 1.0);
instance uniform int highlight_mode = 0; // 0=idle, 1=action(cyan), 2=select(gold), 3=attack(red)
instance uniform int emblem_kind = 0;    // 0=monster, 1=spell_self_barrier, 2=pendulum, 3=emz, 4=field_spell

void fragment() {
	vec2 uv = UV;
	vec2 p = abs(uv - vec2(0.5)) * 2.0; // 0..1
	float sq_edge = max(p.x, p.y);
	// 八角形古石台座距离场（对齐截图中的八角雕刻石板格位！）
	float oct_dist = max(sq_edge, (p.x + p.y) * 0.725);

	// 1. 雕刻石板主体与外围缝隙槽
	float slab_mask = 1.0 - smoothstep(0.91, 0.95, oct_dist);
	vec3 seam_col = vec3(0.16, 0.17, 0.15);
	vec3 stone_base = mix(vec3(0.54, 0.53, 0.46), zone_tint.rgb, 0.24);
	// 石面细微明暗层次
	float bevel = smoothstep(0.80, 0.90, oct_dist) * slab_mask;
	vec3 col = mix(seam_col, stone_base - vec3(bevel * 0.12), slab_mask);

	// 2. 八角内环刻槽 + 中央方形卡位印记（完美复刻石雕双层几何感）
	float oct_groove = smoothstep(0.68, 0.71, oct_dist) * (1.0 - smoothstep(0.74, 0.77, oct_dist));
	float inner_rect = max(p.x * 1.18, p.y * 0.98);
	float rect_groove = smoothstep(0.42, 0.45, inner_rect) * (1.0 - smoothstep(0.48, 0.51, inner_rect));
	float groove_mask = clamp(oct_groove + rect_groove, 0.0, 1.0) * slab_mask;
	col = mix(col, stone_base * 0.64, groove_mask * 0.85);

	// 3. 灵摆左右菱形徽记 / 我方魔陷区湛蓝能量流光护盾纹
	vec3 emit = vec3(0.0);
	if (emblem_kind == 2) {
		float d = p.x + p.y;
		float pend = smoothstep(0.24, 0.27, d) * (1.0 - smoothstep(0.30, 0.33, d));
		vec3 p_col = vec3(0.25, 0.82, 0.95);
		col = mix(col, p_col, pend * 0.55);
		emit += p_col * pend * 0.35;
	} else if (emblem_kind == 1) {
		// 我方后场蓝色能量栅栏辉光
		float wave = 0.55 + 0.45 * sin(uv.x * 24.0 + TIME * 2.6);
		float glow_band = smoothstep(0.25, 0.95, uv.y) * slab_mask;
		vec3 shield_col = vec3(0.22, 0.68, 1.0);
		col = mix(col, shield_col, glow_band * 0.26 * wave);
		emit += shield_col * glow_band * 0.28 * wave;
	} else if (emblem_kind == 3) {
		float cross_line = (1.0 - smoothstep(0.025, 0.055, min(p.x, p.y))) * step(sq_edge, 0.62);
		col = mix(col, stone_base * 0.72, cross_line * 0.6);
	} else if (emblem_kind == 4) {
		// 场地魔法格专属翠绿罗盘菱环与魔力微光
		float d = p.x + p.y;
		float outer_dia = smoothstep(0.50, 0.54, d) * (1.0 - smoothstep(0.58, 0.62, d));
		float inner_ring = smoothstep(0.22, 0.25, length(p)) * (1.0 - smoothstep(0.28, 0.31, length(p)));
		float compass = (1.0 - smoothstep(0.018, 0.042, min(p.x, p.y))) * step(d, 0.54);
		float f_mask = clamp(outer_dia + inner_ring + compass * 0.75, 0.0, 1.0) * slab_mask;
		vec3 field_col = vec3(0.24, 0.90, 0.62);
		float rim_glow = smoothstep(0.76, 0.92, oct_dist) * slab_mask;
		col = mix(col, field_col, f_mask * 0.62 + rim_glow * 0.22);
		emit += field_col * (f_mask * 0.55 + rim_glow * 0.25);
	}

	// 4. 可行动 / 选中 / 攻击 脉冲高亮光环
	if (highlight_mode > 0) {
		float pulse = 0.68 + 0.32 * sin(TIME * 5.0);
		vec3 hl_col = vec3(0.18, 0.88, 1.0); // action cyan
		if (highlight_mode == 2) {
			hl_col = vec3(0.76, 0.98, 0.18); // select lime-gold
		} else if (highlight_mode == 3) {
			hl_col = vec3(1.0, 0.28, 0.30); // attack crimson
		}
		float rim = smoothstep(0.68, 0.92, oct_dist) * slab_mask;
		col = mix(col, hl_col, rim * 0.65 + 0.14 * slab_mask);
		emit += hl_col * (rim * 1.85 * pulse + groove_mask * 0.65);
	}

	ALBEDO = col;
	EMISSION = emit;
	ROUGHNESS = 0.68;
	METALLIC = 0.08;
}
