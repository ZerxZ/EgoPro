shader_type canvas_item;
render_mode blend_add;

uniform vec4 dark_color = vec4(0.0, 0.0, 0.0, 0.0);

void fragment() {
    vec4 tex = texture(TEXTURE, UV);
    float out_a = tex.a * COLOR.a;
    vec3 rgb;
    if (dark_color.a > 0.5) {
        rgb = tex.rgb * COLOR.rgb + (vec3(1.0) - tex.rgb) * dark_color.rgb;
    } else {
        rgb = tex.rgb * COLOR.rgb;
    }
    COLOR = vec4(rgb, out_a);
}
