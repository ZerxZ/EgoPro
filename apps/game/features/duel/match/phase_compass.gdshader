shader_type canvas_item;
render_mode unshaded;

// Sample the brass compass bezel at the middle of the card sleeve.
uniform vec4 hue : source_color;
void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float r = length(p);
	vec3 brass = texture(TEXTURE, vec2(0.5, 0.474) + p * vec2(0.42, 0.28)).rgb;
	vec3 face = vec3(0.014, 0.035, 0.082) + hue.rgb * (0.18 + 0.15 * r - p.y * 0.095);
	face += smoothstep(0.73, 0.79, r) * hue.rgb * 0.43;
	vec3 ring = mix(face, brass, smoothstep(0.78, 0.81, r));
	ring = mix(ring, hue.rgb, smoothstep(0.93, 0.97, r));
	COLOR = vec4(ring, 1.0 - smoothstep(0.96, 1.0, r));
}
