shader_type spatial;
render_mode diffuse_lambert, specular_disabled, cull_back, depth_draw_opaque;

#include "res://frontend/duel/shaders/duel_arena_finish.gdshaderinc"

instance uniform vec4 zone_tint : source_color = vec4(0.36, 0.35, 0.28, 1.0);
instance uniform int highlight_mode = 0; // 0 空闲，1 可行动，2 可选，3 攻击或已选
instance uniform int emblem_kind = 0;    // 0 怪兽，1 魔陷，2 灵摆，3 共享，4 场地

varying float near_side;
varying vec2 board;

void vertex() {
	near_side = smoothstep(-0.15, 0.15, MODEL_MATRIX[3].z);
	board = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
}

void fragment() {
	vec2 uv = UV * 2.0 - 1.0;
	vec2 p = abs(uv);
	float aa = max(fwidth(uv.x), fwidth(uv.y)) * 0.58;
	float edge = max(max(p.x, p.y), (p.x + p.y) * 0.542);
	float diag = p.x + p.y;

	// 卡位浅刻在石面上。外沿保留底纹，避免牌格之间出现黑色方缝。
	vec3 tint = mix(vec3(0.52, 0.32, 0.41), vec3(0.12, 0.47, 0.64), near_side);
	if (emblem_kind == 3) tint = vec3(0.55, 0.42, 0.20);
	if (emblem_kind == 4) tint = vec3(0.10, 0.48, 0.37);
	vec3 col = stone_at(board, grain_at(board));
	float bevel = max(max(p.x, p.y), diag * 0.613);
	float inside = 1.0 - smoothstep(0.86, 0.96, bevel);
	float facing = (uv.x * 0.45 + uv.y) * 0.68;
	col += (zone_tint.rgb * 0.045 + tint * (0.074 + 0.025 * facing)) * inside;
	col *= 1.0 - stroke(bevel - 0.937, 0.022, aa) * 0.58;
	col += tint * (0.14 - 0.13 * facing) * stroke(bevel - 0.897, 0.015, aa);
	float corners = smoothstep(0.50, 0.67, min(p.x, p.y));
	col += tint * 0.29 * corners * stroke(bevel - 0.791, 0.017, aa);

	// 中心徽记区分怪兽、普通后场、灵摆、额外和场地槽。
	float symbol;
	if (emblem_kind == 0) {
		float crest = max(p.x, p.y * 0.72 + p.x * 0.47);
		symbol = stroke(crest - 0.181, 0.016, aa) + stroke(crest, 0.055, aa);
	} else if (emblem_kind == 1) {
		symbol = stroke(diag - 0.229, 0.021, aa) + stroke(diag, 0.086, aa);
	} else if (emblem_kind == 2) {
		symbol = stroke(diag - 0.315, 0.022, aa) + stroke(diag - 0.187, 0.018, aa);
	} else if (emblem_kind == 3) {
		float split = stroke(p.y + p.x * 0.65 - 0.224, 0.021, aa);
		symbol = split * (1.0 - smoothstep(0.21, 0.25, p.x)) + stroke(diag, 0.077, aa);
	} else {
		symbol = stroke(diag - 0.443, 0.024, aa) + stroke(length(p) - 0.185, 0.018, aa);
	}
	col += tint * symbol * 0.30;

	vec3 signal_light = vec3(0.0);
	if (highlight_mode > 0) {
		float pulse = 0.81 + 0.19 * sin(TIME * 4.5);
		vec3 light = vec3(0.055, 0.78, 1.0);
		float contour = stroke(edge - 0.927, 0.041, aa);
		if (highlight_mode == 2) {
			light = vec3(1.0, 0.70, 0.095);
			contour += corners * stroke(edge - 0.79, 0.03, aa);
		} else if (highlight_mode == 3) {
			light = vec3(1.0, 0.11, 0.18);
			contour += stroke(edge - 0.80, 0.016, aa);
		}
		float bloom = smoothstep(0.45, 0.94, edge) * (1.0 - smoothstep(0.94, 1.0, edge));
		signal_light = light * pulse * (0.076 + 0.18 * bloom + contour * 0.94);
	}

	vec3 stone = surface_color(col, OUTPUT_IS_SRGB);
	ALBEDO = stone * 0.64;
	EMISSION = stone * 0.29 + surface_color(signal_light, OUTPUT_IS_SRGB);
}
