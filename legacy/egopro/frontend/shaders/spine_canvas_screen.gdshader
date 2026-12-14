shader_type canvas_item;
render_mode blend_premul_alpha;

uniform sampler2D screen_tex : hint_screen_texture, filter_linear;
uniform vec4 dark_color = vec4(0.0, 0.0, 0.0, 0.0);
uniform float is_pma = 1.0;

void fragment() {
    vec4 tex = texture(TEXTURE, UV);
    float out_a = tex.a * COLOR.a;
    vec3 premul_rgb;
    if (is_pma > 0.5) {
        if (dark_color.a > 0.5) {
            premul_rgb = tex.rgb * COLOR.rgb + max(vec3(0.0), vec3(tex.a) - tex.rgb) * dark_color.rgb * COLOR.a;
        } else {
            premul_rgb = tex.rgb * COLOR.rgb;
        }
    } else {
        vec3 straight = dark_color.a > 0.5
            ? (tex.rgb * COLOR.rgb + (vec3(1.0) - tex.rgb) * dark_color.rgb)
            : (tex.rgb * COLOR.rgb);
        premul_rgb = straight * out_a;
    }
    vec3 dst = texture(screen_tex, SCREEN_UV).rgb;
    // Screen blend: premul_rgb * (1 - dst) + dst * 1 (via blend_premul_alpha with alpha = 0).
    COLOR = vec4(premul_rgb * (vec3(1.0) - dst), 0.0);
}
