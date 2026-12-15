shader_type spatial;
render_mode unshaded, cull_disabled, fog_disabled;

uniform sampler2D tide : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform bool banished = false;
uniform bool still = false;

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float r = length(p);
	float t = still ? 0.0 : TIME * (banished ? -0.42 : 0.35);
	vec3 gem = banished ? vec3(0.76, 0.22, 1.0) : vec3(0.05, 0.68, 1.0);
	vec3 flare = banished ? vec3(1.0, 0.67, 1.0) : vec3(0.62, 0.98, 1.0);
	// 外框固定，内部两道涡流以不同的速度旋进。中央留暗，数字由覆盖层绘制。
	float spin = t + (0.78 - r) * 1.6;
	float c = cos(spin);
	float s = sin(spin);
	vec2 q = vec2(c*p.x - s*p.y, s*p.x + c*p.y);
	vec3 cut = texture(tide, UV).rgb;
	vec3 inner = texture(tide, q * 0.5 + 0.5).rgb;
	float arc = texture(tide, q * 0.64 + 0.5).b * (1.0 - smoothstep(0.55, 0.65, r));
	float glow = exp(-10.0 * abs(r - 0.684));
	vec3 water = vec3(0.007, 0.015, 0.058) + gem * (inner.b * 0.82 + arc * 0.34 + glow * 0.32);
	water += flare * (inner.r * 0.81 + 0.13 * glow);
	float shine = pow(0.5 + 0.5 * sin(p.x * 6.0 + p.y * 4.0), 3.0);
	vec3 alloy = mix(vec3(0.17, 0.19, 0.27), vec3(0.91, 0.97, 1.0), UV2.x);
	vec3 metal = cut * alloy * (0.76 + 0.58 * shine) + 0.19 * gem * UV2.x;
	float trim = min(abs(r - 0.911), abs(r - 0.819));
	metal = mix(metal, vec3(1.0, 0.76, 0.39) * (0.55 + 0.55 * shine), 1.0 - smoothstep(0.004, 0.022, trim));
	ALBEDO = mix(water, metal, smoothstep(0.768, 0.804, r));
}
