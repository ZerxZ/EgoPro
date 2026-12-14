#version 330 core
// EgoGui Unified SDF Uber-Shader (OpenGL / Vulkan / Dear ImGui ImDrawCallback)
// Pixel-identical math to shaders/egogui_sdf_rect.gdshader.

in vec2 v_uv;
in vec4 v_color;

uniform vec2 u_rect_size;
uniform vec4 u_fill_color;
uniform vec4 u_grad_end_color;
uniform float u_grad_angle_rad;

uniform vec4 u_border_color;
uniform float u_border_width;

uniform vec4 u_corner_radius;  // (tl, tr, br, bl)
uniform vec4 u_corner_chamfer; // (tl, tr, br, bl)

uniform vec2 u_shadow_offset;
uniform float u_shadow_blur;
uniform vec4 u_shadow_color;
uniform float u_pad_px;

out vec4 frag_color;

float sd_rounded_chamfer_box(vec2 p, vec2 b, vec4 r, vec4 ch) {
    float rad = (p.x > 0.0) ? ((p.y > 0.0) ? r.z : r.y) : ((p.y > 0.0) ? r.w : r.x);
    float cam = (p.x > 0.0) ? ((p.y > 0.0) ? ch.z : ch.y) : ((p.y > 0.0) ? ch.w : ch.x);
    float max_c = min(b.x, b.y);
    rad = clamp(rad, 0.0, max_c);
    cam = clamp(cam, 0.0, max_c);

    vec2 q = abs(p) - b + vec2(rad);
    float d_round = min(max(q.x, q.y), 0.0) + length(max(q, 0.0)) - rad;
    if (cam > 0.001) {
        vec2 qa = abs(p) - b;
        float d_chamfer = (qa.x + qa.y + cam) * 0.70710678;
        return max(d_round, d_chamfer);
    }
    return d_round;
}

void main() {
    vec2 total_size = u_rect_size + vec2(u_pad_px * 2.0);
    vec2 local_pos = v_uv * total_size - total_size * 0.5;
    vec2 half_size = u_rect_size * 0.5;

    float d = sd_rounded_chamfer_box(local_pos, half_size, u_corner_radius, u_corner_chamfer);
    float aa = max(fwidth(d), 0.75);

    vec4 body_col = u_fill_color;
    if (u_grad_end_color.a > 0.001) {
        vec2 dir = vec2(cos(u_grad_angle_rad), sin(u_grad_angle_rad));
        float t = clamp(dot(local_pos / max(u_rect_size, vec2(1.0)), dir) + 0.5, 0.0, 1.0);
        body_col = mix(u_fill_color, u_grad_end_color, t);
    }

    float outer_alpha = 1.0 - smoothstep(-aa, aa, d);
    vec4 shape_col = body_col;
    if (u_border_width > 0.001 && u_border_color.a > 0.001) {
        float inner_mask = 1.0 - smoothstep(-aa, aa, d + u_border_width);
        shape_col = mix(u_border_color, body_col, inner_mask);
    }
    shape_col.a *= outer_alpha;

    vec4 out_col = shape_col;
    if (u_shadow_color.a > 0.001 && u_shadow_blur > 0.001) {
        float d_sh = sd_rounded_chamfer_box(local_pos - u_shadow_offset, half_size, u_corner_radius, u_corner_chamfer);
        float sh_alpha = (1.0 - smoothstep(-u_shadow_blur * 0.25, u_shadow_blur, d_sh)) * u_shadow_color.a;
        vec4 sh = vec4(u_shadow_color.rgb, sh_alpha);
        float a_out = shape_col.a + sh.a * (1.0 - shape_col.a);
        vec3 rgb_out = a_out > 0.0001
            ? (shape_col.rgb * shape_col.a + sh.rgb * sh.a * (1.0 - shape_col.a)) / a_out
            : vec3(0.0);
        out_col = vec4(rgb_out, a_out);
    }

    frag_color = out_col * v_color;
}
