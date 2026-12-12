shader_type spatial;
render_mode diffuse_lambert, specular_disabled, cull_back, depth_draw_opaque;

#include "res://frontend/duel/shaders/duel_arena_finish.gdshaderinc"

uniform bool surround = false;
varying vec2 board;

void vertex() {
	board = VERTEX.xz;
}

// 台座下方的同心石阶与分块黄铜星轨。距离桌沿越近，遮蔽越深。
vec3 gallery(vec2 point, float r, float grain, float aa) {
	vec2 p = abs(point);
	float outside = max(max(p.x - 3.68, p.y - 3.2), (p.x + p.y - 6.27) * 0.7071);
	float shade = smoothstep(0.0, 0.44, outside);
	float angle = atan(p.y, max(p.x, 0.0001)) / TAU;
	float sector = abs(fract(angle * 32.0 + 0.5) - 0.5);
	float arc = stroke(r - 4.57, 0.21, aa);
	float step_line = abs(fract((r - 3.80) * 1.88) - 0.5);
	float seam = stroke(step_line - 0.5, 0.021, aa * 1.88);
	vec3 stone = vec3(0.041, 0.067, 0.086) * (0.86 + 1.45 * grain + step_line * 0.47);
	stone *= 1.0 - 0.58 * max(seam, stroke(sector, 0.011, aa));
	stone += vec3(0.022, 0.034, 0.039) * stroke(step_line - 0.455, 0.014, aa);
	vec3 brass = vec3(0.20, 0.136, 0.069) * (0.85 + grain);
	float tick = abs(fract(angle * 144.0 + 0.5) - 0.5);
	stone = mix(stone, brass * 0.49, arc * (1.0 - smoothstep(0.44, 0.48, sector)));
	stone += brass * stroke(abs(r - 4.57) - 0.226, 0.013, aa);
	stone += brass * (1.0 - smoothstep(0.045, 0.13, tick)) * stroke(r - 4.44, 0.056, aa);
	stone += brass * stroke(abs(r - 4.605) + sector * 0.86 - 0.10, 0.014, aa);
	float falloff = 1.0 - smoothstep(4.0, 6.55, r) * 0.76;
	return stone * falloff * (0.20 + 0.80 * shade);
}

// 中间刻度、琢面星针与深色珐琅盘。
vec3 astrolabe(vec2 p, float r, float aa) {
	vec3 gold = vec3(0.63, 0.42, 0.19);
	vec3 sky = vec3(0.18, 0.54, 0.82);
	float angle = atan(p.y, max(p.x, 0.0001));
	float tick = abs(fract(angle * (32.0 / TAU) + 0.5) - 0.5);
	float marks = (1.0 - smoothstep(0.09, 0.19, tick)) * stroke(r - 0.331, 0.022, aa);
	float rim = stroke(r - 0.385, 0.009, aa) + stroke(r - 0.276, 0.005, aa);
	float shard = max(0.0, 1.0 - max(p.x, p.y) * 4.2 - min(p.x, p.y) * 15.0);
	float compass = stroke(p.x + p.y - 0.146, 0.008, aa) + smoothstep(0.0, 0.16, shard);
	vec3 face = vec3(0.011, 0.042, 0.078) + sky * stroke(r - 0.18, 0.075, 0.096) * 0.08;
	face += gold * (0.68 * rim + 0.92 * marks) + sky * compass * 0.85;
	return face + vec3(0.34, 0.44, 0.55) * stroke(r, 0.029, aa);
}

vec3 tabletop(vec2 point, float radius, float grain, float aa) {
	vec2 p = abs(point);
	vec3 stone = stone_at(point, grain);
	vec3 bronze = vec3(0.39, 0.26, 0.12) * (0.86 + grain);
	float border = max(max(p.x - 3.30, p.y - 2.82), (p.x + p.y - 5.73) * 0.7071);
	stone *= 1.0 - 0.46 * smoothstep(-0.15, 0.0, border);
	stone += bronze * (stroke(border + 0.09, 0.008, aa) + stroke(border + 0.13, 0.004, aa) * 0.40);
	// 深浅两侧模拟镌刻，让横向分界与灯条嵌入同一块桌面。
	float band = 1.0 - smoothstep(0.04, 0.30, p.y);
	stone *= 1.0 - 0.58 * stroke(p.y, 0.054, aa);
	stone += bronze * stroke(p.y - 0.065, 0.007, aa) * 0.63;
	stone += vec3(0.03, 0.10, 0.13) * band * 0.52;
	// 两侧场地区各占半行，嵌线沿整个外轮廓绕行。
	float side_x = point.x * sign(point.y);
	float rows = max(p.x - 2.17, abs(p.y - 1.36) - 0.858);
	float field = max(abs(side_x + 2.50) - 0.438, abs(p.y - 0.94) - 0.438);
	float rail = min(rows, field);
	stone *= 1.0 - 0.32 * stroke(rail, 0.012, aa);
	stone += bronze * stroke(rail - 0.019, 0.006, aa) * 0.42;
	// 井座压入石面，保留独立的行动光圈。
	vec2 flank = vec2(side_x, p.y);
	float well = min(length(flank - vec2(2.74, 0.72)) - 0.303, length(flank - vec2(2.58, 1.40)) - 0.338);
	stone *= 0.24 + 0.76 * smoothstep(0.0, 0.073, well);
	stone += bronze * stroke(well, 0.010, aa) * 0.84;
	// 四角牌堆下方的嵌槽按牌堆角度排列。
	vec2 q = p - vec2(2.74, 2.22);
	vec2 tray = abs(mat2(vec2(0.95106, 0.30902), vec2(-0.30902, 0.95106)) * q);
	float lip = max(tray.x - 0.36, tray.y - 0.48);
	stone *= 0.53 + 0.47 * smoothstep(-0.02, 0.095, lip);
	stone += bronze * stroke(lip, 0.012, aa) * 0.85;
	if (radius < 0.455) {
		stone = mix(astrolabe(p, radius, aa), stone, smoothstep(0.398, 0.448, radius));
	}
	return stone;
}

void fragment() {
	float aa = max(fwidth(board.x), fwidth(board.y)) * 0.58;
	float radius = length(board);
	float grain = grain_at(board);
	vec3 stone;
	if (surround) {
		stone = gallery(board, radius, grain, aa);
	} else {
		stone = tabletop(board, radius, grain, aa);
	}
	stone = surface_color(stone, OUTPUT_IS_SRGB);
	ALBEDO = stone * 0.64;
	EMISSION = stone * 0.29;
}
