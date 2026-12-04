shader_type canvas_item;
render_mode unshaded;

// 100% original procedural GPU backdrop inspired by MDPro3 CutinViewer (SummonMonster_Bg*_S2 + SummonMonster_Thunder_power).
// Renders attribute-themed dimensional rays, swirling energy, speedlines, and foreground lightning cracks with clean SDR contrast.

uniform vec4 color_primary : source_color = vec4(1.0, 0.84, 0.28, 1.0);
uniform vec4 color_secondary : source_color = vec4(0.32, 0.78, 1.0, 1.0);
uniform float progress : hint_range(0.0, 1.0) = 0.4;
uniform float direction = 1.0; // +1.0 self (near), -1.0 opponent (far)
uniform int attr_kind = 0;     // 0=Light, 1=Dark, 2=Water, 3=Fire, 4=Earth, 5=Wind, 6=Divine
uniform float is_heavy = 1.0;

float hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

void fragment() {
	vec2 uv = UV;
	vec2 p = uv * 2.0 - 1.0;
	p.x *= 1.7777; // 16:9 radial symmetry
	float r = length(p);
	float ang = atan(p.y, p.x);

	// Authentic MDPro3 CutinViewer envelope: snappy impact flash-in (0..0.09), dramatic hold, crisp fade-out (0.89..1.00 = 1.43s/1.60s)
	float env_in = smoothstep(0.0, 0.08, progress);
	float env_out = 1.0 - smoothstep(0.88, 1.0, progress);
	float env = env_in * env_out;

	// Deep atmospheric base veil so the duel board cleanly dims behind the monster Cut-In
	vec3 deep_bg = mix(vec3(0.015, 0.022, 0.045), color_primary.rgb * 0.14, exp(-r * 1.15));

	// Attribute-driven radial rays & swirling dimensional backdrop
	float t = TIME * (is_heavy > 0.5 ? 2.4 : 1.8) * direction;
	float ray_count = (attr_kind == 0 || attr_kind == 6) ? 14.0 : ((attr_kind == 1) ? 9.0 : 12.0);
	float twist = (attr_kind == 1 || attr_kind == 5) ? (r * 2.6) : ((attr_kind == 2) ? sin(r * 5.0 - t) * 0.4 : 0.0);
	float rays = pow(sin(ang * ray_count + twist - t) * 0.5 + 0.5, 4.0);
	float fine_rays = pow(sin(ang * (ray_count * 2.0) - twist * 1.4 + t * 1.35) * 0.5 + 0.5, 7.0);
	float radial_burst = (rays * 0.52 + fine_rays * 0.36) * smoothstep(2.1, 0.15, r) * smoothstep(0.04, 0.28, r);

	// Expanding shock ring behind the summoned monster during entrance slam
	float ring_r = mix(0.18, 1.65, pow(progress, 0.55));
	float shock_ring = exp(-pow((r - ring_r) / 0.065, 2.0)) * (1.0 - smoothstep(0.10, 0.72, progress));

	// Dynamic horizontal anime speedlines streaking behind the center hero
	float sy = floor(uv.y * 95.0);
	float line_rnd = hash21(vec2(sy, 7.13));
	float streak_x = fract(uv.x * (1.4 + line_rnd * 1.8) - TIME * (1.6 + line_rnd * 2.2) * direction + line_rnd * 5.0);
	float speedlines = smoothstep(0.74, 0.98, streak_x) * step(0.68, line_rnd) * smoothstep(0.20, 0.95, abs(uv.x - 0.5) * 2.0) * 0.24;

	// Diagonal electric thunder crackles on heavy/Extra Deck summons (SummonMonster_Thunder_power feel)
	float bolt_wave = sin(uv.x * 24.0 + sin(uv.y * 16.0 + TIME * 12.0) * 1.5 - TIME * 8.0 * direction);
	float bolt_mask = exp(-pow(abs(uv.y - (0.34 + 0.22 * sin(uv.x * 5.0 + TIME * 6.0))) / 0.016, 2.0));
	float thunder = pow(max(0.0, bolt_wave), 6.0) * bolt_mask * is_heavy * (1.0 - smoothstep(0.08, 0.52, progress)) * 0.85;

	// Brief crisp center entrance flash (kept below eye-searing white blowout)
	float intro_flash = exp(-r * 2.2) * (1.0 - smoothstep(0.0, 0.20, progress)) * 0.42;

	// Dramatic diagonal dark framing wings (keeps center hero & bottom nameplate super crisp)
	float vignette = smoothstep(0.35, 1.95, r);
	vec3 col = deep_bg
	         + color_primary.rgb * (radial_burst * 0.42 + shock_ring * 0.45 + speedlines * 0.55)
	         + color_secondary.rgb * (fine_rays * 0.26 * smoothstep(1.9, 0.25, r) + thunder * 0.85)
	         + mix(color_primary.rgb, vec3(1.0), 0.45) * intro_flash;

	// Gently darken outer corners and bottom strip so the Nameplate pops cleanly
	col *= mix(1.0, 0.48, vignette * 0.72);
	col *= mix(1.0, 0.62, smoothstep(0.64, 0.92, uv.y));

	float base_alpha = is_heavy > 0.5 ? 0.88 : 0.78;
	float alpha = clamp((base_alpha + shock_ring * 0.12) * env, 0.0, 0.92);
	COLOR = vec4(min(col, vec3(0.92)), alpha);
}
