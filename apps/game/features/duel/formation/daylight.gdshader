shader_type canvas_item;
render_mode unshaded;

// 保留海岸的冷暖层次，在操作区衔接主题纸色。
uniform vec4 paper : source_color;
uniform vec4 accent : source_color;
uniform float motion = 1.0;
uniform float dusk = 0.0;

void fragment() {
	vec2 step_uv = TEXTURE_PIXEL_SIZE * 1.48;
	vec3 scene = texture(TEXTURE, UV).rgb * 0.32;
	scene += texture(TEXTURE, UV + step_uv * vec2(0.35, 1.0)).rgb * 0.17;
	scene += texture(TEXTURE, UV - step_uv * vec2(0.35, 1.0)).rgb * 0.17;
	scene += texture(TEXTURE, UV + step_uv * vec2(-1.0, 0.35)).rgb * 0.17;
	scene += texture(TEXTURE, UV - step_uv * vec2(-1.0, 0.35)).rgb * 0.17;
	vec2 p = SCREEN_UV;
	float header = 1.0 - smoothstep(0.055, 0.23, p.y);
	float footer = smoothstep(0.77, 0.949, p.y);
	float offset = p.x + 0.28 * p.y;
	float beam = smoothstep(0.44, 0.99, sin(offset * 11.0 + 0.28 * motion * sin(TIME * 0.43)));
	float veil = mix(0.26, 0.54, dusk) + 0.12 * beam;
	vec3 color = mix(scene, paper.rgb, veil);
	color = mix(color, paper.rgb, max(header, footer) * 0.89);
	float angle = p.x + p.y * 0.27;
	float stripe = (1.0 - smoothstep(0.0, 0.003, abs(angle - 0.32))) * 0.18;
	stripe += step(1.05, angle) * 0.12 + step(1.16, angle) * 0.12;
	color = mix(color, accent.rgb, stripe * max(header,footer));
	COLOR = vec4(color, 1.0);
}
