shader_type canvas_item;

// EgoGui Unified SDF Uber-Shader (Godot 4.7 CanvasItem)
// Single-pass analytical rendering: per-corner radius, per-corner HD-2D chamfer,
// linear gradient, crisp SDF border, and soft analytical drop shadow.

uniform vec2 rect_size = vec2(200.0, 60.0);
uniform vec4 fill_color : source_color = vec4(0.12, 0.16, 0.25, 1.0);
uniform vec4 grad_end_color : source_color = vec4(0.0, 0.0, 0.0, 0.0);
uniform float grad_angle_rad = 0.0;

uniform vec4 border_color : source_color = vec4(0.25, 0.35, 0.52, 1.0);
uniform float border_width = 0.0;

// (top-left, top-right, bottom-right, bottom-left)
uniform vec4 corner_radius = vec4(8.0, 8.0, 8.0, 8.0);
uniform vec4 corner_chamfer = vec4(0.0, 0.0, 0.0, 0.0);

uniform vec2 shadow_offset = vec2(0.0, 0.0);
uniform float shadow_blur = 0.0;
uniform vec4 shadow_color : source_color = vec4(0.0, 0.0, 0.0, 0.0);
uniform float pad_px = 0.0;

float sd_rounded_chamfer_box(vec2 p, vec2 b, vec4 r, vec4 ch) {
    // Select corner based on quadrant: (tl, tr, br, bl)
    float rad = (p.x > 0.0) ? ((p.y > 0.0) ? r.z : r.y) : ((p.y > 0.0) ? r.w : r.x);
    float cam = (p.x > 0.0) ? ((p.y > 0.0) ? ch.z : ch.y) : ((p.y > 0.0) ? ch.w : ch.x);

    float max_c = min(b.x, b.y);
    rad = clamp(rad, 0.0, max_c);
    cam = clamp(cam, 0.0, max_c);

    vec2 q = abs(p) - b + vec2(rad);
    float d_round = min(max(q.x, q.y), 0.0) + length(max(q, 0.0)) - rad;

    if (cam > 0.001) {
        // 45-degree chamfer bevel plane: (|px| - bx) + (|py| - by) + cam <= 0
        vec2 qa = abs(p) - b;
        float d_chamfer = (qa.x + qa.y + cam) * 0.70710678;
        return max(d_round, d_chamfer);
    }
    return d_round;
}

void fragment() {
    vec2 total_size = rect_size + vec2(pad_px * 2.0);
    vec2 local_pos = UV * total_size - total_size * 0.5;
    vec2 half_size = rect_size * 0.5;

    float d = sd_rounded_chamfer_box(local_pos, half_size, corner_radius, corner_chamfer);
    float aa = max(fwidth(d), 0.75);

    // Optional linear gradient
    vec4 body_col = fill_color;
    if (grad_end_color.a > 0.001) {
        vec2 dir = vec2(cos(grad_angle_rad), sin(grad_angle_rad));
        float t = clamp(dot((local_pos / max(rect_size, vec2(1.0))), dir) + 0.5, 0.0, 1.0);
        body_col = mix(fill_color, grad_end_color, t);
    }

    // Fill + border coverage
    float outer_alpha = 1.0 - smoothstep(-aa, aa, d);
    vec4 shape_col = body_col;
    if (border_width > 0.001 && border_color.a > 0.001) {
        float inner_mask = 1.0 - smoothstep(-aa, aa, d + border_width);
        shape_col = mix(border_color, body_col, inner_mask);
    }
    shape_col.a *= outer_alpha;

    // Analytical soft drop shadow (outside shape)
    vec4 out_col = shape_col;
    if (shadow_color.a > 0.001 && shadow_blur > 0.001) {
        float d_sh = sd_rounded_chamfer_box(local_pos - shadow_offset, half_size, corner_radius, corner_chamfer);
        float sh_alpha = (1.0 - smoothstep(-shadow_blur * 0.25, shadow_blur, d_sh)) * shadow_color.a;
        vec4 sh = vec4(shadow_color.rgb, sh_alpha);
        // Premultiplied-style over composite: shape over shadow
        float a_out = shape_col.a + sh.a * (1.0 - shape_col.a);
        vec3 rgb_out = a_out > 0.0001
            ? (shape_col.rgb * shape_col.a + sh.rgb * sh.a * (1.0 - shape_col.a)) / a_out
            : vec3(0.0);
        out_col = vec4(rgb_out, a_out);
    }

    COLOR = out_col * COLOR;
}
