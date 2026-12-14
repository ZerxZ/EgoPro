shader_type canvas_item;
render_mode blend_mix;

// EgoGui Orbital Ring & Arc SDF Optical Material (Godot 4.7 CanvasItem)
// 100% analytical anti-aliased SDF geometry:
//   ring_mode = 0 : Solid disc with soft radial rim & starlight ripple
//   ring_mode = 1 : Hollow orbital ring with flowing specular sweep
//   ring_mode = 2 : Variable progress arc (start_angle / fill_ratio) with round endcaps & tip halo
//   ring_mode = 3 : Precision segmented tick ring (illuminated by fill_ratio)
//   ring_mode = 4 : Rotating dashed star-orbit ring

const float PI_F = 3.14159265359;
const float TAU_F = 6.28318530718;

uniform vec2 rect_size = vec2(96.0, 96.0);
uniform int ring_mode = 2;
uniform float outer_radius = 0.46;
uniform float thickness_px = 6.0;
uniform float start_angle = -1.5707963;
uniform float fill_ratio = 0.75;
uniform float segment_count = 24.0;
uniform float dash_ratio = 0.56;
uniform float rotation_angle = 0.0;

uniform vec4 fill_color : source_color = vec4(0.24, 0.84, 0.98, 1.0);
uniform vec4 track_color : source_color = vec4(0.14, 0.20, 0.32, 0.55);
uniform vec4 glow_color : source_color = vec4(0.92, 0.78, 0.48, 0.90);

uniform float sweep_speed = 0.85;
uniform float sweep_intensity = 0.42;
uniform float hover_glow = 0.0;
uniform float ripple_progress = 0.0;

float sd_arc_round(vec2 p, float radius, float half_thick, float start_a, float span_a) {
	float clamped_span = clamp(span_a, 0.0, TAU_F);
	if (clamped_span <= 0.0005) {
		return 1e5;
	}
	if (clamped_span >= TAU_F - 0.001) {
		return abs(length(p) - radius) - half_thick;
	}

	float half_span = clamped_span * 0.5;
	float mid_a = start_a + half_span;
	float cm = cos(mid_a);
	float sm = sin(mid_a);
	// Rotate p so the arc is symmetric around +X axis
	vec2 q = vec2(cm * p.x + sm * p.y, -sm * p.x + cm * p.y);
	q.y = abs(q.y);

	vec2 sc = vec2(cos(half_span), sin(half_span));
	// Exact distance to circular arc with rounded caps (sin(half_span) >= 0)
	float dist_center = (sc.y * q.x > sc.x * q.y)
		? length(q - sc * radius)
		: abs(length(q) - radius);
	return dist_center - half_thick;
}

void fragment() {
	vec2 px_size = max(rect_size, vec2(2.0));
	float min_dim = min(px_size.x, px_size.y);
	vec2 p = (UV - vec2(0.5)) * px_size;
	float r = length(p);
	float angle = atan(p.y, p.x);

	float r_outer = clamp(outer_radius, 0.05, 0.495) * min_dim;
	float thick = clamp(thickness_px, 1.0, r_outer * 0.95);
	float half_t = thick * 0.5;
	float r_mid = max(1.0, r_outer - half_t);
	float aa = max(fwidth(r), 0.75);

	vec4 out_col = vec4(0.0);

	// Flowing orbital specular highlight wave
	float orbit_phase = fract((angle - rotation_angle - TIME * sweep_speed) / TAU_F);
	float glint = pow(max(0.0, cos((orbit_phase - 0.5) * TAU_F)), 8.0) * sweep_intensity;
	float hover_boost = clamp(hover_glow, 0.0, 1.0);

	if (ring_mode == 0) {
		// Solid anti-aliased disc + subtle rim highlight
		float d_disc = r - r_outer;
		float mask = 1.0 - smoothstep(-aa, aa, d_disc);
		float radial_t = clamp(r / max(1.0, r_outer), 0.0, 1.0);
		float rim = smoothstep(0.68, 0.98, radial_t) * (0.22 + 0.35 * hover_boost);
		vec3 rgb = mix(fill_color.rgb, glow_color.rgb, rim + glint * 0.35);
		out_col = vec4(rgb, fill_color.a * mask);
	} else if (ring_mode == 1) {
		// Hollow orbital ring + soft outer halo
		float d_ring = abs(r - r_mid) - half_t;
		float mask = 1.0 - smoothstep(-aa, aa, d_ring);
		float halo = exp(-max(0.0, d_ring) * (0.38 - 0.14 * hover_boost)) * (0.16 + 0.32 * hover_boost);
		vec3 rgb = mix(fill_color.rgb, glow_color.rgb, clamp(glint + hover_boost * 0.30, 0.0, 1.0));
		float alpha = max(fill_color.a * mask, glow_color.a * halo * 0.65);
		vec3 final_rgb = mix(glow_color.rgb, rgb, mask);
		out_col = vec4(final_rgb, alpha);
	} else if (ring_mode == 2) {
		// Progress arc with background track, round caps, flowing sweep & leading tip halo
		float d_track = abs(r - r_mid) - half_t * 0.86;
		float track_mask = 1.0 - smoothstep(-aa, aa, d_track);
		vec4 base_col = vec4(track_color.rgb, track_color.a * track_mask);

		float clamped_fill = clamp(fill_ratio, 0.0, 1.0);
		float span_a = clamped_fill * TAU_F;
		float eff_start = start_angle + rotation_angle;
		float d_arc = sd_arc_round(p, r_mid, half_t, eff_start, span_a);
		float arc_mask = 1.0 - smoothstep(-aa, aa, d_arc);

		// Leading tip glow halo (capped spread so thick arcs never hit quad corners)
		float tip_a = eff_start + span_a;
		vec2 tip_pos = vec2(cos(tip_a), sin(tip_a)) * r_mid;
		float tip_dist = length(p - tip_pos);
		float tip_spread = clamp(thick * 0.75, 2.0, 12.0);
		float tip_glow = (clamped_fill > 0.01 && clamped_fill < 0.995)
			? exp(-tip_dist / tip_spread) * (0.42 + 0.32 * hover_boost)
			: 0.0;

		// Soft outer aura around active arc (strictly bounded radius to prevent square quad glow bleed)
		float aura_spread = clamp(thick * 0.35, 1.8, 9.0);
		float arc_aura = (clamped_fill > 0.005)
			? exp(-max(0.0, d_arc) / aura_spread) * (0.12 + 0.22 * hover_boost)
			: 0.0;

		vec3 arc_rgb = mix(fill_color.rgb, glow_color.rgb, clamp(glint + tip_glow * 0.65 + hover_boost * 0.22, 0.0, 1.0));
		vec4 arc_layer = vec4(arc_rgb, fill_color.a * arc_mask);
		vec4 aura_layer = vec4(glow_color.rgb, glow_color.a * clamp(arc_aura + tip_glow * 0.72, 0.0, 0.85));

		// Alpha composite: aura over track, then crisp arc over both
		float a1 = aura_layer.a + base_col.a * (1.0 - aura_layer.a);
		vec3 rgb1 = a1 > 0.0001
			? (aura_layer.rgb * aura_layer.a + base_col.rgb * base_col.a * (1.0 - aura_layer.a)) / a1
			: vec3(0.0);
		float a2 = arc_layer.a + a1 * (1.0 - arc_layer.a);
		vec3 rgb2 = a2 > 0.0001
			? (arc_layer.rgb * arc_layer.a + rgb1 * a1 * (1.0 - arc_layer.a)) / a2
			: vec3(0.0);
		out_col = vec4(rgb2, a2);
	} else if (ring_mode == 3) {
		// Precision segmented tick ring (clockwise from start_angle, lit up to fill_ratio)
		float segs = max(4.0, segment_count);
		float d_rad = abs(r - r_mid) - half_t;
		float rad_mask = 1.0 - smoothstep(-aa, aa, d_rad);

		float rel = fract((angle - start_angle - rotation_angle) / TAU_F);
		float cell = fract(rel * segs);
		float duty = clamp(dash_ratio, 0.15, 0.90);
		float ang_aa = max(0.02, (aa / max(4.0, r_mid)) * segs / TAU_F);
		float seg_mask = smoothstep(0.0, ang_aa, cell) * (1.0 - smoothstep(duty - ang_aa, duty, cell));

		float active = step(rel, clamp(fill_ratio, 0.0, 1.0));
		vec4 seg_col = mix(track_color, vec4(mix(fill_color.rgb, glow_color.rgb, glint + hover_boost * 0.25), fill_color.a), active);
		out_col = vec4(seg_col.rgb, seg_col.a * rad_mask * seg_mask);
	} else {
		// Mode 4: Rotating orbital dashed star-ring
		float segs = max(3.0, segment_count);
		float d_rad = abs(r - r_mid) - half_t;
		float rad_mask = 1.0 - smoothstep(-aa, aa, d_rad);

		float rot_angle = angle - rotation_angle - TIME * sweep_speed * 0.35;
		float rel = fract(rot_angle / TAU_F);
		float cell = fract(rel * segs);
		float duty = clamp(dash_ratio, 0.12, 0.88);
		float ang_aa = max(0.02, (aa / max(4.0, r_mid)) * segs / TAU_F);
		float dash_mask = smoothstep(0.0, ang_aa, cell) * (1.0 - smoothstep(duty - ang_aa, duty, cell));
		float halo = exp(-max(0.0, d_rad) * 0.45) * dash_mask * (0.18 + 0.30 * hover_boost);

		vec3 rgb = mix(fill_color.rgb, glow_color.rgb, clamp(glint + hover_boost * 0.35, 0.0, 1.0));
		float alpha = max(fill_color.a * rad_mask * dash_mask, glow_color.a * halo);
		out_col = vec4(rgb, alpha);
	}

	// Concentric starlight ripple wave on press (0 -> 1)
	if (ripple_progress > 0.001 && ripple_progress < 0.999) {
		float rip_r = ripple_progress * (min_dim * 0.49);
		float rip_thick = mix(3.2, 0.9, ripple_progress);
		float d_rip = abs(r - rip_r) - rip_thick;
		float rip_mask = 1.0 - smoothstep(-aa * 1.4, aa * 1.8, d_rip);
		float rip_fade = pow(1.0 - ripple_progress, 1.55);
		float rip_a = rip_mask * rip_fade * 0.85;
		float a_out = rip_a + out_col.a * (1.0 - rip_a);
		vec3 rgb_out = a_out > 0.0001
			? (glow_color.rgb * rip_a + out_col.rgb * out_col.a * (1.0 - rip_a)) / a_out
			: vec3(0.0);
		out_col = vec4(rgb_out, a_out);
	}

	// Hard circular envelope clip so wide halos never bleed into the quad's rectangular corners
	float quad_clip = 1.0 - smoothstep(min_dim * 0.472, min_dim * 0.498, r);
	out_col.a *= quad_clip;
	if (out_col.a <= 0.001) {
		discard;
	}

	COLOR = out_col * COLOR;
}
