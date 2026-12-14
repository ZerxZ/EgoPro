// 桌面与各个独立卡位使用相同的局部坐标，保证石纹连续。
uniform sampler2D grain_map : repeat_enable, filter_linear_mipmap, hint_default_white;

float stroke(float d, float half_width, float aa) {
	return 1.0 - smoothstep(half_width - aa, half_width + aa, abs(d));
}

float grain_at(vec2 point) {
	vec2 uv = vec2(point.x + point.y * 0.70, point.y * 1.8 - point.x * 0.33);
	float cloud = texture(grain_map, uv * 0.18).r;
	float detail = texture(grain_map, uv.yx * 0.81).r;
	return (cloud - 0.5) * 0.68 + (detail - 0.5) * 0.32;
}

vec3 stone_at(vec2 point, float grain) {
	float near_half = smoothstep(-0.88, 0.88, point.y);
	vec3 stone = mix(vec3(0.097, 0.099, 0.149), vec3(0.039, 0.119, 0.154), near_half);
	float pool = 1.0 - smoothstep(0.65, 3.75, length((point + vec2(0.35, 0.35)) * vec2(0.93, 1.13)));
	float vein = 1.0 - smoothstep(0.0, 0.033, abs(grain + 0.105));
	return stone * (0.54 + 0.48 * pool + grain * 0.95 + vein * 0.10);
}

// 兼容渲染器直接输出 sRGB，移动设备保持相同的暗部层次。
vec3 surface_color(vec3 linear_color, bool srgb) {
	return srgb ? sqrt(max(linear_color, vec3(0.0))) : linear_color;
}
