shader_type canvas_item;
render_mode blend_mul;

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
    // Under blend_mul (dst * src), transparent areas must output vec3(1.0) to avoid black silhouettes.
    COLOR = vec4(premul_rgb + vec3(1.0 - out_a), 1.0);
}
