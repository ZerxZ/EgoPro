shader_type canvas_item;
render_mode blend_mix;

// EgoGui Frosted Obsidian Rounded Panel & Pill SDF Shader (Godot 4.7 CanvasItem)
// Analytical large-radius rounded box & pill SDF, deep obsidian translucency (#0B0F19 ~ #131B2E),
// subtle screen frost + fine Frost Grain micro-texture, 1px anti-aliased glowing border,
// hover diagonal sweep, and press concentric starlight ripple.

uniform sampler2D screen_tex : hint_screen_texture, filter_linear_mipmap;

uniform vec2 rect_size = vec2(260.0, 56.0);
uniform vec4 corner_radius = vec4(20.0, 20.0, 20.0, 20.0);
uniform vec4 fill_color : source_color = vec4(0.043, 0.059, 0.098, 0.86);
uniform vec4 grad_end_color : source_color = vec4(0.075, 0.106, 0.180, 0.88);
uniform float grad_angle_rad = 1.5707963;

uniform vec4 border_color : source_color = vec4(0.24, 0.78, 0.95, 0.42);
uniform float border_width = 1.0;
uniform vec4 glow_color : source_color = vec4(0.32, 0.88, 1.0, 0.88);

uniform float frost_strength = 0.22;
uniform float grain_amount = 0.022;
uniform float hover_progress = 0.0;
uniform float press_progress = 0.0;
uniform float ripple_progress = 0.0;
uniform vec2 ripple_origin = vec2(0.5, 0.5);

float sd_rounded_box(vec2 p, vec2 b, vec4 r) {
	float rad = (p.x > 0.0) ? ((p.y > 0.0) ? r.z : r.y) : ((p.y > 0.0) ? r.w : r.x);
	rad = clamp(rad, 0.0, min(b.x, b.y));
	vec2 q = abs(p) - b + vec2(rad);
	return min(max(q.x, q.y), 0.0) + length(max(q, 0.0)) - rad;
}

float frost_hash(vec2 px) {
	vec3 p3 = fract(vec3(px.xyx) * 0.1031);
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.x + p3.y) * p3.z);
}

void fragment() {
	vec2 px_size = max(rect_size, vec2(2.0));
	vec2 local_pos = (UV - vec2(0.5)) * px_size;
	vec2 half_size = px_size * 0.5;

	float d = sd_rounded_box(local_pos, half_size, corner_radius);
	float aa = max(fwidth(d), 0.75);
	float outer_mask = 1.0 - smoothstep(-aa, aa, d);
	if (outer_mask <= 0.0005) {
		discard;
	}

	// Base obsidian vertical/angled gradient
	vec4 body = fill_color;
	if (grad_end_color.a > 0.001) {
		vec2 dir = vec2(cos(grad_angle_rad), sin(grad_angle_rad));
		float t = clamp(dot(local_pos / px_size, dir) + 0.5, 0.0, 1.0);
		body = mix(fill_color, grad_end_color, t);
	}

	// Subtle frosted screen backdrop sampling when enabled
	vec3 surface_rgb = body.rgb;
	float frost = clamp(frost_strength, 0.0, 0.65);
	if (frost > 0.002) {
		vec2 blur_off = vec2(1.5, 1.5) * SCREEN_PIXEL_SIZE;
		vec3 bg = textureLod(screen_tex, SCREEN_UV, 2.0).rgb * 0.48
			+ textureLod(screen_tex, SCREEN_UV + vec2(blur_off.x, 0.0), 2.0).rgb * 0.13
			+ textureLod(screen_tex, SCREEN_UV - vec2(blur_off.x, 0.0), 2.0).rgb * 0.13
			+ textureLod(screen_tex, SCREEN_UV + vec2(0.0, blur_off.y), 2.0).rgb * 0.13
			+ textureLod(screen_tex, SCREEN_UV - vec2(0.0, blur_off.y), 2.0).rgb * 0.13;
		surface_rgb = mix(surface_rgb, bg * 0.42 + surface_rgb * 0.72, frost);
	}

	// Subtle Frost Grain optical texture (pure pixel hash, 0 texture lookup)
	float grain = (frost_hash(floor(UV * px_size)) - 0.5) * grain_amount;
	surface_rgb = clamp(surface_rgb + vec3(grain), vec3(0.0), vec3(1.0));

	// Delicate top inner glass rim sheen
	float top_sheen = smoothstep(0.32, 0.0, UV.y) * (0.045 + 0.045 * hover_progress);
	surface_rgb += glow_color.rgb * top_sheen;

	// Diagonal luminous hover sweep across the pill/panel
	float hov = clamp(hover_progress, 0.0, 1.0);
	if (hov > 0.002) {
		float diag = UV.x * 0.78 + UV.y * 0.22;
		float sweep_center = fract(TIME * 0.42) * 1.6 - 0.3;
		float sweep_band = exp(-pow((diag - sweep_center) * 5.2, 2.0)) * hov * 0.22;
		surface_rgb = mix(surface_rgb, glow_color.rgb, clamp(hov * 0.09 + sweep_band, 0.0, 0.35));
	}

	// Subtle press dim/tactile depth
	float prs = clamp(press_progress, 0.0, 1.0);
	surface_rgb *= (1.0 - prs * 0.08);

	// Concentric starlight press ripple clipped cleanly inside rounded panel SDF
	if (ripple_progress > 0.001 && ripple_progress < 0.999) {
		vec2 orig_px = (ripple_origin - vec2(0.5)) * px_size;
		float dist_rip = length(local_pos - orig_px);
		float max_r = length(px_size) * 0.62;
		float cur_r = ripple_progress * max_r;
		float ring_w = mix(10.0, 2.5, ripple_progress);
		float ring_wave = exp(-abs(dist_rip - cur_r) / max(1.0, ring_w));
		float soft_fill = (1.0 - smoothstep(cur_r - 12.0, cur_r + 2.0, dist_rip)) * 0.16;
		float fade = pow(1.0 - ripple_progress, 1.45);
		surface_rgb += glow_color.rgb * (ring_wave * 0.44 + soft_fill) * fade;
	}

	// Crisp 1px anti-aliased luminous border
	vec4 out_col = vec4(surface_rgb, body.a);
	float bw = max(0.0, border_width);
	if (bw > 0.01 && border_color.a > 0.001) {
		float inner_mask = 1.0 - smoothstep(-aa, aa, d + bw);
		float border_mix = 1.0 - inner_mask;
		vec3 active_border_rgb = mix(border_color.rgb, glow_color.rgb, hov * 0.65);
		float active_border_a = clamp(border_color.a + hov * 0.38, 0.0, 1.0);
		out_col.rgb = mix(out_col.rgb, active_border_rgb, border_mix * active_border_a);
		out_col.a = max(out_col.a, active_border_a * border_mix);
	}

	out_col.a *= outer_mask;
	COLOR = out_col * COLOR;
}
