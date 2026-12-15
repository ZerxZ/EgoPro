shader_type canvas_item;
render_mode unshaded, blend_add;

uniform vec4 tint : source_color;
uniform float progress : hint_range(0.0, 1.0) = 0.0;

void fragment() {
	vec2 p = UV - 0.5;
	float r = length(p);
	float wave = 1.0 - (1.0 - progress) * (1.0 - progress);
	float d = abs(r - mix(0.15, 0.49, wave));
	float line = 1.0 - smoothstep(0.0, 0.02, d);
	float corona = 1.0 - smoothstep(0.0, 0.14, d);
	float spokes = max(0.0, cos(atan(p.y, p.x + 0.00001) * 12.0 - wave * 2.0));
	float rays = pow(spokes, 8.0) * (1.0 - smoothstep(0.22, 0.5, r));
	float fade = (1.0 - progress) * (1.0 - smoothstep(0.46, 0.50, r));
	COLOR = vec4(mix(tint.rgb, vec3(1.0), line * 0.8), (0.78 * line + 0.48 * corona + rays) * fade);
}
