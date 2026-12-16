shader_type canvas_item;
render_mode unshaded;

uniform sampler2D body : source_color, filter_linear, repeat_disable;
varying vec4 tint;

void vertex() {
	tint = COLOR;
}

void fragment() {
	vec4 portrait = texture(body, UV);
	vec4 face = texture(TEXTURE, UV);
	COLOR = vec4(mix(portrait.rgb, face.rgb, face.a), portrait.a) * tint;
}
