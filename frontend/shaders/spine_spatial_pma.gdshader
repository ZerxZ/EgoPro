shader_type spatial;
render_mode unshaded, cull_disabled, blend_premul_alpha, depth_draw_never;

uniform sampler2D albedo_texture : source_color, filter_linear_mipmap, repeat_disable;
uniform vec4 dark_color = vec4(0.0, 0.0, 0.0, 0.0);
uniform float additive_mode = 0.0;
uniform float is_pma = 1.0;

void fragment() {
    vec4 tex = texture(albedo_texture, UV);
    float out_a = tex.a * COLOR.a;
    vec3 rgb;
    if (is_pma > 0.5) {
        if (dark_color.a > 0.5) {
            rgb = tex.rgb * COLOR.rgb + max(vec3(0.0), vec3(tex.a) - tex.rgb) * dark_color.rgb * COLOR.a;
        } else {
            rgb = tex.rgb * COLOR.rgb;
        }
    } else {
        vec3 straight = dark_color.a > 0.5
            ? (tex.rgb * COLOR.rgb + (vec3(1.0) - tex.rgb) * dark_color.rgb)
            : (tex.rgb * COLOR.rgb);
        rgb = straight * out_a;
    }
    ALBEDO = rgb;
    ALPHA = additive_mode > 0.5 ? 0.0 : out_a;
}
