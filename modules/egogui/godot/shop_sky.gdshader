shader_type canvas_item;
render_mode unshaded;

uniform vec2 extent = vec2(1440.0, 840.0);
uniform bool still = false;
uniform vec4 night : source_color = vec4(0.06, 0.10, 0.17, 1.0);
uniform vec4 beam : source_color = vec4(0.35, 0.81, 1.0, 1.0);
uniform vec4 violet : source_color = vec4(0.49, 0.32, 0.89, 1.0);
uniform vec4 spark : source_color = vec4(1.0, 0.87, 0.40, 1.0);

varying vec3 drift;

void vertex() {
	float t = still ? 0.0 : TIME;
	drift = sin(vec3(0.23, 0.59, 0.83) * t + vec3(0.8, 2.4, 0.0));
}

vec3 scatter(vec2 cell) {
	vec3 n = fract(cell.xyx * vec3(0.1031, 0.1137, 0.0973));
	n += dot(n, n.yzx + 33.33);
	return fract((n.xxy + n.yzz) * n.zyx);
}

float haze(float distance_from_axis, float falloff) {
	float d = distance_from_axis * falloff;
	return 1.0 / (1.0 + d * d);
}

void fragment() {
	vec2 px = UV * extent;
	float unit = min(extent.x, extent.y);
	vec2 p = (px - extent * 0.5) / unit;
	// 宽斜面在中途折向，横竖屏保持切角与边缘的实际宽度。
	float u = p.x + 0.94 * p.y;
	float cut = u - clamp(p.y + 0.27, 0.0, 0.064) - clamp(p.y - 0.04, 0.0, 0.034);
	float aa = max(fwidth(cut), 0.0005);
	float left = smoothstep(-aa, aa, cut + 0.37);
	float right = smoothstep(-aa, aa, cut - 0.23);
	float facet = smoothstep(-aa, aa, cut + 0.46) - left;
	float rim = 1.0 - smoothstep(0.0, aa, min(abs(cut + 0.37), abs(cut - 0.23)));

	vec3 light = mix(beam.rgb, violet.rgb, smoothstep(0.08, 0.91, UV.y));
	vec3 ink = night.rgb * (0.32 + 0.23 * UV.y);
	ink += light * ((left - right) * 0.084 + facet * 0.031 + rim * 0.118);
	// 侧光从右上角落下，底部雾光沿另一条斜面渐隐。
	float shaft = u - 0.28 + drift.x * 0.022;
	float top = 1.0 - smoothstep(0.0, 0.82, UV.y);
	ink += beam.rgb * top * (0.11 * haze(shaft, 3.8) + 0.049 * haze(shaft + 0.14, 21.0));
	ink += violet.rgb * smoothstep(0.24, 1.0, UV.y) * (0.10 + 0.13 * haze(p.x - 0.47 * p.y, 2.1));
	ink += light * 0.058 * haze(cut + 0.38, 17.0);
	ink *= 1.0 - 0.051 * step(2.0, mod(floor(FRAGCOORD.y), 3.0));

	// 星屑以逻辑像素采样，每格至多一颗。顶点阶段提供所有周期运动。
	vec2 field = vec2(px.x + 0.31 * px.y, px.y) / 93.0;
	vec3 n = scatter(floor(field));
	vec2 at = fract(field) - (0.18 + 0.64 * n.xy);
	at.y += 0.10 * dot(n.xy - 0.5, drift.yz);
	float brightness = smoothstep(0.49, 0.93, n.z) * (0.59 + 0.42 * dot(n.yx - 0.5, drift.yz));
	float pin = 1.0 - smoothstep(0.006, 0.024, abs(at.x) + 0.51 * abs(at.y));
	float aura = max(0.0, 1.0 - dot(at, at) * 71.0);
	vec3 tint = mix(light, spark.rgb, step(0.92, n.x));
	ink += tint * brightness * (pin + 0.11 * aura * aura);

	float dy = px.y - 92.0;
	float pixel = max(fwidth(px.y), 0.5);
	ink *= mix(0.53, 1.0, smoothstep(-pixel, pixel, dy));
	ink += beam.rgb * (0.32 + 0.52 * step(extent.x - 64.0, px.x))
		* (1.0 - smoothstep(0.12, pixel + 0.42, abs(dy)));
	float grain = fract(52.982 * fract(dot(FRAGCOORD.xy, vec2(0.06711, 0.00584))));
	COLOR *= vec4(ink + (grain - 0.5) * 0.007, 1.0);
}
