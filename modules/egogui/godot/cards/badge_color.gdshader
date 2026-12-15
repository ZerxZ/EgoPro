shader_type canvas_item;
render_mode unshaded;

// 灰度图提供内部浮雕。用统一的圆形蒙版收掉原图边缘的残白，并留出图集采样间距。
uniform vec4 star_color : source_color = vec4(1.0, 0.79, 0.16, 1.0);
varying vec4 enamel;

void vertex() {
	enamel = COLOR;
}

void fragment() {
	float radius = length(UV * 2.0 - 1.0);
	float value = texture(TEXTURE, UV).r;
	vec3 iris = mix(vec3(0.018, 0.045, 0.08), enamel.rgb, smoothstep(0.02, 0.52, value));
	iris += 0.12 * enamel.rgb * smoothstep(0.42, 0.90, radius);
	if (enamel.a < 0.75) {
		vec3 gold = mix(star_color.rgb * 0.50, star_color.rgb, smoothstep(0.49, 0.99, value));
		gold = mix(gold, vec3(1.0), 0.35 * smoothstep(0.95, 1.0, value));
		iris = mix(iris, gold, smoothstep(0.44, 0.65, value));
	} else {
		iris = mix(iris, vec3(1.0), smoothstep(0.64, 1.0, value));
	}
	vec3 bevel = mix(enamel.rgb * 0.56, mix(enamel.rgb, vec3(1.0), 0.76), value);
	vec3 finish = mix(iris, bevel, smoothstep(0.83, 0.87, radius));
	finish = mix(finish, vec3(0.027, 0.067, 0.12), smoothstep(0.90, 0.94, radius));
	COLOR = vec4(finish, 1.0 - smoothstep(0.935, 0.985, radius));
}
