shader_type canvas_item;
render_mode unshaded;

// 只采样背景原图，按显示像素控制柔焦，不读取屏幕中的人物或文字。
void fragment() {
	vec2 x = dFdx(UV) * 1.65;
	vec2 y = dFdy(UV) * 1.65;
	vec3 scene = texture(TEXTURE, UV).rgb * 0.2;
	scene += (texture(TEXTURE, UV+x).rgb + texture(TEXTURE, UV-x).rgb
	        + texture(TEXTURE, UV+y).rgb + texture(TEXTURE, UV-y).rgb) * 0.12;
	scene += (texture(TEXTURE, UV+x+y).rgb + texture(TEXTURE, UV-x-y).rgb
	        + texture(TEXTURE, UV+x-y).rgb + texture(TEXTURE, UV-x+y).rgb) * 0.08;
	float luma = dot(scene, vec3(0.2126, 0.7152, 0.0722));
	vec2 edge = SCREEN_UV - vec2(0.5, 0.38);
	float shade = smoothstep(0.02, 0.48, dot(edge,edge));
	COLOR.rgb = mix(scene, vec3(luma), 0.18) * (0.91 - 0.29 * shade);
}
