shader_type canvas_item;
render_mode blend_premul_alpha;

uniform vec4 dark_color = vec4(0.0, 0.0, 0.0, 0.0);
uniform float additive_mode = 0.0;

void fragment() {
    vec4 tex = texture(TEXTURE, UV);
    float out_a = tex.a * COLOR.a;
    vec3 rgb;
    if (dark_color.a > 0.5) {
        rgb = tex.rgb * COLOR.rgb + max(vec3(0.0), vec3(tex.a) - tex.rgb) * dark_color.rgb * COLOR.a;
    } else {
        rgb = tex.rgb * COLOR.rgb;
    }
    COLOR = vec4(rgb, additive_mode > 0.5 ? 0.0 : out_a);
}
