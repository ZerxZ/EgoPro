shader_type canvas_item;
render_mode unshaded;

// 徽章共用灰度浮雕。顶点色给珐琅底色，透明度通道标记星章，轮廓只读取原图 alpha。
uniform vec4 star_color : source_color = vec4(1.0, 0.79, 0.16, 1.0);
varying vec4 enamel;

void vertex() {
	enamel = COLOR;
}

void fragment() {
	vec4 source = texture(TEXTURE, UV);
	float value = source.r;
	float radius = length(UV * 2.0 - 1.0);
	vec3 iris = mix(vec3(0.013, 0.025, 0.065), enamel.rgb, smoothstep(0.01, 0.46, value));
	iris += 0.18 * enamel.rgb * smoothstep(0.42, 0.90, radius);
	if (enamel.a < 0.75) {
		vec3 gold = mix(star_color.rgb * 0.50, star_color.rgb, smoothstep(0.49, 0.99, value));
		gold = mix(gold, vec3(1.0), 0.35 * smoothstep(0.95, 1.0, value));
		iris = mix(iris, gold, smoothstep(0.44, 0.65, value));
	} else {
		iris = mix(iris, vec3(1.0), smoothstep(0.64, 1.0, value));
	}
	vec3 bevel = mix(0.38 * enamel.rgb, vec3(1.0), value * value);
	vec3 finish = mix(iris, bevel, smoothstep(0.815, 0.845, radius));
	COLOR = vec4(finish, source.a);
}
