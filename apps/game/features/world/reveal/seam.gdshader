shader_type canvas_item;
render_mode unshaded, blend_add;

uniform float sweep : hint_range(0.0, 1.0);
uniform float power : hint_range(0.0, 1.0);

void fragment() {
	vec2 p = (UV - 0.5) * vec2(1.6, 0.387);
	vec2 d = abs(vec2(p.x + 0.5 - sweep, p.y));
	float tail = smoothstep(-0.56, -0.47, p.x) * (1.0 - smoothstep(sweep - 0.5, sweep - 0.46, p.x));
	float cut = exp(-d.y * 215.0) * tail;
	float spark = exp(-length(d) * 22.0) + exp(-d.y * 180.0 - d.x * 8.0) + exp(-d.x * 270.0 - d.y * 34.0);
	vec3 glow = vec3(0.21, 0.74, 1.0) * (0.6 * tail * exp(-d.y * 29.0) + spark);
	COLOR = vec4(glow + vec3(1.0, 0.97, 0.78) * (cut + spark * 0.85), power);
}
