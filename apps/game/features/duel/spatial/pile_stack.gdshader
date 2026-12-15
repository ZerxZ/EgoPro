shader_type spatial;
render_mode unshaded, cull_disabled, fog_disabled;

uniform sampler2D sleeve : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform bool holder = false;
varying float depth;

void vertex() {
	depth = length(MODEL_MATRIX[1].xyz);
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float edge = max(abs(p.x), abs(p.y));
	float glint = pow(0.5 + 0.5 * cos(p.x * 5.2 + p.y * 3.7), 3.0);
	vec3 brass = mix(vec3(0.62, 0.34, 0.13), vec3(1.0, 0.9, 0.58), 0.4 + glint * 0.6);
	vec3 color;
	if (holder) {
		color = mix(vec3(0.022, 0.055, 0.103), brass, UV2.x);
		color += vec3(0.07, 0.14, 0.20) * (1.0 - edge);
		color += brass * 0.5 * (1.0 - smoothstep(0.006, 0.025, abs(edge - 0.81)));
	} else if (UV2.y > 0.999) {
		vec3 cover = texture(sleeve, UV).rgb;
		color = mix(cover, brass, smoothstep(0.964, 0.992, edge));
		color += glint * vec3(0.015, 0.028, 0.045);
	} else {
		// 视距较远时按像素宽度合并切边，避免纸张层纹跳闪。
		float y = UV2.y;
		float lines = clamp(floor(depth * 53.0), 1.0, 10.0);
		float pixel = fwidth(y);
		float bands = cos(y * lines * TAU) * (1.0 - smoothstep(0.28, 0.86, pixel * lines));
		vec3 paper = mix(vec3(0.30, 0.35, 0.42), vec3(0.98, 0.9, 0.73), 0.36 + 0.40 * bands + 0.21 * y);
		float foil = smoothstep(0.88, 0.95, y) + 1.0 - smoothstep(0.045, 0.13, y);
		color = mix(paper, brass, foil) * (0.68 + y * 0.25 + 0.12 * glint);
	}
	ALBEDO = color;
}
