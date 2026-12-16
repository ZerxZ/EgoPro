shader_type canvas_item;
render_mode unshaded, blend_add;

uniform vec4 tint : source_color = vec4(0.35, 0.84, 1.0, 1.0);
uniform float flash : hint_range(0.0, 1.0) = 0.0;
uniform float burst : hint_range(0.0, 1.0) = 0.0;
uniform float motion = 0.0;

// 与卡面分层的星尘。固定格点决定位置，呼吸和拆封只改变光强。
float glint(vec2 uv, float t) {
	vec2 cell = floor(uv);
	vec2 seed = fract(sin(vec2(dot(cell, vec2(47.6, 8.19)), dot(cell, vec2(3.2, 114.1)))) * 364.67);
	vec2 d = abs(fract(uv) - seed * 0.68 - 0.16);
	float shine = 0.55 + 0.45 * sin(t * 1.8 + seed.x * 36.0);
	float crosslight = max(0.0, 1.0 - min(d.x * 9.0 + d.y * 45.0, d.y * 6.0 + d.x * 45.0));
	return step(0.76, seed.y) * shine * (crosslight + 0.16 * exp(-length(d) * 13.0));
}

void fragment() {
	vec2 p = UV - 0.5;
	float t = TIME * motion;
	float r = length(p);
	float a = atan(p.y, p.x + 0.00001);
	float mist = 1.0 - smoothstep(0.13, 0.47, r);
	float flare = pow(0.5 + 0.5 * cos(a * 31.0 - t * 0.4 + sin(a * 19.0)), 4.0);
	float rays = flare * (0.18 + flash) + 0.29 + flash;
	float halo = exp(-abs(r - 0.326) * 460.0) * (0.45 + 0.26 * cos(6.0 * a + t * 0.39));
	float beam = exp(-abs(p.y) * 260.0) * flash;
	float veil = 1.0 - smoothstep(0.4, 0.5, r);
	float dust = glint(UV * 26.0, t);
	if (burst > 0.0) {
		float pulse = sin(PI * burst);
		float wave = abs(r - (0.21 + 0.23 * burst));
		halo += pulse * (1.5 * exp(-wave * 340.0) + 0.54 * exp(-wave * 34.0));
		rays += pulse * (0.78 + 2.4 * flare);
		dust += pulse * glint((UV - 0.5) * (37.0 - burst * 6.0), t) * 2.6;
	}
	COLOR = vec4(tint.rgb * (mist * rays + halo) + dust + beam, veil);
}
