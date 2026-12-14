shader_type canvas_item;
render_mode blend_mix;

// EgoGui Procedural Card Foil & Rarity Optical Shader (Godot 4.7.2 CanvasItem)
// 100% procedural analytical foil masks — ZERO external normal maps or copyrighted textures!
//   rarity_mode = 0 : Normal (pass-through)
//   rarity_mode = 1 : R  (Shine)      — Metallic frame sheen + -30° diagonal specular sweep + subtle art holo
//   rarity_mode = 2 : UR (Royal)      — Multi-scale Voronoi diamond crystal shatter + spectral rainbow prismatic glint
//   rarity_mode = 3 : GR (Gold)       — Hammered gold frame emboss + warm champagne-gold micro-facet shimmer
//   rarity_mode = 4 : MR (Millennium) — Geometric star-lattice etching + card-type-tinted iridescent rainbow foil

uniform int rarity_mode = 0;
uniform vec2 rect_size = vec2(260.0, 380.0);
uniform vec2 tilt_uv = vec2(0.0, 0.0);
uniform vec4 frame_tint : source_color = vec4(0.90, 0.62, 0.34, 1.0);
uniform float is_square_art = 0.0;
uniform float foil_intensity = 1.0;

vec2 hash22(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * vec3(0.1031, 0.1030, 0.0973));
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.xx + p3.yz) * p3.zy);
}

// Analytical Voronoi crystal cell returning (edge_dist, cell_id_hash)
vec2 crystal_voronoi(vec2 x) {
	vec2 n = floor(x);
	vec2 f = fract(x);
	float md = 8.0;
	float md2 = 8.0;
	float cid = 0.0;
	for (int j = -1; j <= 1; j++) {
		for (int i = -1; i <= 1; i++) {
			vec2 g = vec2(float(i), float(j));
			vec2 o = hash22(n + g);
			vec2 r = g + o - f;
			float d = dot(r, r);
			if (d < md) {
				md2 = md;
				md = d;
				cid = fract(o.x * 13.7 + o.y * 7.3);
			} else if (d < md2) {
				md2 = d;
			}
		}
	}
	float edge = sqrt(md2) - sqrt(md);
	return vec2(edge, cid);
}

// Smooth spectral rainbow palette (IQ cosine palette)
vec3 spectrum_rgb(float t) {
	return 0.52 + 0.48 * cos(6.28318 * (t + vec3(0.00, 0.33, 0.67)));
}

void fragment() {
	vec4 base_tex = texture(TEXTURE, UV);
	vec4 col = base_tex * COLOR;

	if (rarity_mode <= 0 || col.a <= 0.004) {
		COLOR = col;
	} else {
		float aspect = rect_size.x / max(1.0, rect_size.y);
		vec2 p_uv = UV;
		vec2 ortho = vec2(p_uv.x * aspect, p_uv.y);

		// Analytical region weights for standard 59:86 full card vs 1:1 square artwork:
		// keeps effect text box readable while emphasizing artwork, frame border & nameplate!
		float art_mask = 1.0;
		float frame_mask = 0.35;
		float text_protect = 0.0;

		if (is_square_art < 0.5) {
			float in_art_x = smoothstep(0.08, 0.12, p_uv.x) * (1.0 - smoothstep(0.88, 0.92, p_uv.x));
			float in_art_y = smoothstep(0.17, 0.21, p_uv.y) * (1.0 - smoothstep(0.64, 0.68, p_uv.y));
			art_mask = in_art_x * in_art_y;

			float in_text_x = smoothstep(0.07, 0.10, p_uv.x) * (1.0 - smoothstep(0.90, 0.93, p_uv.x));
			float in_text_y = smoothstep(0.70, 0.73, p_uv.y) * (1.0 - smoothstep(0.92, 0.95, p_uv.y));
			text_protect = in_text_x * in_text_y;

			float edge_x = 1.0 - smoothstep(0.04, 0.11, p_uv.x) * (1.0 - smoothstep(0.89, 0.96, p_uv.x));
			float edge_y = 1.0 - smoothstep(0.03, 0.09, p_uv.y) * (1.0 - smoothstep(0.92, 0.97, p_uv.y));
			frame_mask = clamp(max(edge_x, edge_y) + (1.0 - art_mask) * (1.0 - text_protect) * 0.55, 0.0, 1.0);
		} else {
			float edge_x = 1.0 - smoothstep(0.03, 0.10, p_uv.x) * (1.0 - smoothstep(0.90, 0.97, p_uv.x));
			float edge_y = 1.0 - smoothstep(0.03, 0.10, p_uv.y) * (1.0 - smoothstep(0.90, 0.97, p_uv.y));
			frame_mask = max(edge_x, edge_y);
		}

		// -30 degree diagonal light sweep driven by TIME + live pointer tilt
		vec2 rot_dir = vec2(0.866, 0.50);
		float diag = dot(p_uv - vec2(0.5), rot_dir) + dot(tilt_uv, vec2(0.28, 0.22));
		float sweep_phase = fract(TIME * 0.26) * 2.4 - 1.2;
		float sweep_band = exp(-pow((diag - sweep_phase) * 5.8, 2.0));
		float secondary_band = exp(-pow((diag - sweep_phase + 0.24) * 11.0, 2.0)) * 0.55;

		float luma = dot(col.rgb, vec3(0.299, 0.587, 0.114));
		vec3 foil_add = vec3(0.0);
		float readability = 1.0 - text_protect * 0.72;

		if (rarity_mode == 1) {
			// R (Shine — 面闪): clean silvery-cyan diagonal glossy reflection + soft rainbow art sheen
			vec3 holo = mix(vec3(0.74, 0.92, 1.0), spectrum_rgb(diag * 1.4 + TIME * 0.12), 0.36);
			float sheen = (sweep_band * 0.52 + secondary_band * 0.35) * (0.55 + art_mask * 0.45);
			float border_glint = frame_mask * (0.14 + sweep_band * 0.42);
			foil_add = holo * (sheen + border_glint) * readability * 0.72;
		} else if (rarity_mode == 2) {
			// UR (Royal — 钻碎): multi-scale Voronoi diamond facets + vivid rainbow prismatic glints
			vec2 v1 = crystal_voronoi(ortho * 9.5 + tilt_uv * 0.4);
			vec2 v2 = crystal_voronoi(ortho * 20.0 - tilt_uv * 0.55);
			float facet_spark = smoothstep(0.08, 0.0, v1.x) * 0.65 + smoothstep(0.09, 0.0, v2.x) * 0.38;
			float facet_flash = pow(max(0.0, sin(v1.y * 18.0 + diag * 9.0 + TIME * 2.2)), 6.0) * 0.72
				+ pow(max(0.0, cos(v2.y * 24.0 - diag * 11.0 + TIME * 2.8)), 8.0) * 0.55;
			vec3 rainbow = spectrum_rgb(v1.y * 1.15 + diag * 1.85 + TIME * 0.18);
			float area = mix(0.65, 1.0, max(art_mask, frame_mask));
			foil_add = rainbow * (facet_spark * 0.42 + facet_flash * 0.56 + sweep_band * 0.48) * area * readability;
			foil_add += vec3(1.0, 0.98, 1.0) * facet_flash * sweep_band * 0.42 * readability;
		} else if (rarity_mode == 3) {
			// GR (Gold — 黄金浮雕): rich champagne/antique gold metallic rim + micro-grain gold sparkle
			vec2 vg = crystal_voronoi(ortho * 16.0 + tilt_uv * 0.3);
			float micro_gold = pow(max(0.0, sin(vg.y * 22.0 + diag * 10.0 + TIME * 1.9)), 7.0);
			vec3 gold_core = vec3(1.0, 0.84, 0.36);
			vec3 gold_hot = vec3(1.0, 0.96, 0.72);
			// Embossed golden outer border + nameplate rim
			float gold_rim = frame_mask * (0.34 + sweep_band * 0.58 + secondary_band * 0.32);
			float art_gold = art_mask * (sweep_band * 0.34 + micro_gold * 0.42);
			foil_add = (gold_core * gold_rim + mix(gold_core, gold_hot, micro_gold) * art_gold) * readability;
			// Rich warm metallic contrast lift on card frame
			col.rgb = mix(col.rgb, col.rgb * vec3(1.08, 1.02, 0.84) + gold_core * 0.12, frame_mask * 0.45);
		} else {
			// MR (Millennium — 千年虹彩): geometric diamond-lattice hieroglyph etching + card-type prismatic glow
			vec2 grid = abs(fract(ortho * 14.0 + vec2(0.0, tilt_uv.y * 0.25)) - 0.5);
			float diamond = abs(grid.x + grid.y - 0.38);
			float lattice = 1.0 - smoothstep(0.0, 0.048, diamond);
			float inner_dot = 1.0 - smoothstep(0.0, 0.08, length(grid));
			float etch = clamp(lattice * 0.8 + inner_dot * 0.5, 0.0, 1.0);

			vec3 prism = mix(frame_tint.rgb, spectrum_rgb(diag * 2.1 + TIME * 0.24 + (p_uv.x - p_uv.y) * 0.8), 0.58);
			float pulse = 0.45 + 0.55 * sweep_band + 0.30 * secondary_band;
			foil_add = prism * (etch * (0.30 + 0.58 * sweep_band) + frame_mask * 0.28 * pulse + art_mask * 0.26 * sweep_band) * readability;
			foil_add += vec3(1.0, 0.94, 1.0) * etch * sweep_band * 0.36 * readability;
		}

		// Preserve dark shadow richness while lifting highlights cleanly (prevents washed-out cards)
		float highlight_weight = mix(0.75, 1.15, clamp(luma, 0.0, 1.0));
		col.rgb = clamp(col.rgb + foil_add * foil_intensity * highlight_weight, vec3(0.0), vec3(1.0));
		COLOR = col;
	}
}
