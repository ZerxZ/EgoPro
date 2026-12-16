shader_type canvas_item;
render_mode unshaded;

uniform vec4 tint : source_color = vec4(0.42, 0.85, 1.0, 1.0);
uniform vec4 deep : source_color = vec4(0.04, 0.10, 0.19, 1.0);
uniform vec2 extent = vec2(580.0, 370.0);
uniform bool reduced = false;

// 每个星格只有一个光点。少数亮星带衍射芒，余下的只在远景微微闪烁。
float stardust(vec2 p, float t) {
	vec2 grid = p * 12.0 + vec2(0.0, t * 0.037);
	vec2 cell = floor(grid);
	vec3 seed = fract(cell.x * vec3(0.371, 0.177, 0.219) + cell.y * vec3(0.155, 0.417, 0.367));
	seed = fract((seed + 0.53) * (seed.yzx + 2.71) * 13.41);
	vec2 d = abs(fract(grid) - 0.19 - seed.xy * 0.62) * 30.0;
	float pulse = 0.67 + 0.33 * cos(37.0 * seed.x + t * 1.48);
	float point = 1.0 / (1.0 + dot(d, d) * 1.9);
	float spike = max(0.0, 1.0 - min(d.x * 0.19 + d.y, d.y * 0.13 + d.x));
	return step(0.59, seed.z) * pulse * (point + spike * step(0.92, seed.z));
}

// 将椭圆上的径向距离换回屏幕距离，前沿和左右两端的亮边保持相近的宽度。
vec3 platform(vec2 p, vec2 axes, vec3 light, float t) {
	vec2 q = p / axes;
	float r = length(q);
	float front = smoothstep(-0.6, 0.7, q.y);
	vec3 col = light * (0.18 + 0.13 * front) * (1.0 - smoothstep(0.37, 1.18, r));
	if (r > 0.46 && r < 1.34) {
		float scale = r / max(length(q / axes), 0.0001);
		float angle = atan(q.y, q.x + 0.00001) / TAU;
		float section = abs(fract(angle * 12.0 - t * 0.071) - 0.5);
		float arc = 1.0 - smoothstep(0.39, 0.47, section);
		float head = smoothstep(0.75, 1.0, cos((angle * 3.0 - t * 0.095) * TAU));
		float edge = abs(r - 1.0) * scale;
		float ring = (0.24 + 0.68 * arc) * (1.0 - smoothstep(0.28, 1.52, edge));
		float mist = (0.31 + head * 0.49) * exp2(-edge * 0.24);
		float ticks = smoothstep(0.29, 0.42, abs(fract(angle * 56.0 + t * 0.09) - 0.5));
		float inner = (0.23 + ticks * 0.56) * (1.0 - smoothstep(0.3, 1.7, abs(r - 0.76) * scale));
		float outer = 0.22 * (1.0 - smoothstep(0.0, 1.1, abs(r - 1.15) * scale));
		col += (0.63 + 0.37 * front) * (light * (mist + outer + inner) + mix(light, vec3(1.0), head * 0.74) * ring);
	}
	return col;
}

void fragment() {
	float t = reduced ? 0.0 : TIME;
	float aspect = extent.x / max(extent.y, 1.0);
	vec2 p = (UV - vec2(0.5, 0.468)) * vec2(aspect, 1.0);
	vec3 light = mix(vec3(0.17, 0.68, 1.0), tint.rgb, 0.58);
	vec3 col = mix(vec3(0.012, 0.024, 0.075), deep.rgb, 0.37);
	float breath = 0.93 + 0.07 * sin(t * 1.25);
	vec2 cloud = p * vec2(1.0, 0.72);
	col += light * exp2(-dot(cloud, cloud) * 8.6) * (0.42 * breath);
	float ray = abs(p.x) - (0.19 + UV.y * 0.31 + 0.014 * cos(t * 0.65));
	col += light * (0.16 / (1.0 + 425.0 * ray * ray)) * (1.0 - smoothstep(0.56, 0.9, UV.y));

	// 一条倾斜的远轨从卡背后穿过，两颗伴星沿同一轨道缓动。
	vec2 orbit = vec2(p.x * 0.956 - p.y * 0.293, p.y * 0.956 + p.x * 0.293);
	float path = abs(length(orbit * vec2(1.0, 2.35)) - 0.638);
	col += light * 0.24 * (1.0 - smoothstep(0.0, 0.007, path));
	float a = 0.43 + 0.36 * sin(t * 0.35);
	vec2 moon = vec2(0.638 * cos(a), 0.272 * sin(a));
	vec2 delta = orbit - moon * sign(orbit.x);
	col += vec3(1.0, 0.88, 0.62) * (1.1 / (1.0 + 32500.0 * dot(delta, delta)));
	col += mix(light, vec3(1.0), 0.59) * stardust(p, t);

	vec2 floor_pos = vec2(p.x, UV.y - 0.865);
	if (UV.y > 0.69) {
		col += platform(floor_pos * 370.0, vec2(min(224.0, 149.0 * aspect), 33.0), light, t);
	}
	float vignette = smoothstep(0.28, 0.54, abs(UV.x - 0.5));
	COLOR = vec4(col * (1.0 - vignette * 0.54), COLOR.a);
}
