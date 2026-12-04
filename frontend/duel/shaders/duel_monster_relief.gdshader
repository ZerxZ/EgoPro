shader_type spatial;
render_mode blend_mix, unshaded, cull_disabled, depth_draw_never;

// Authentic MDPro3 CloseUp shader port (MDPro3_CloseUp.shader + Ani_Closeup Loop.anim):
// - Pure true-color monster artwork (zero fake white emboss blowout!)
// - 8-tap dilated alpha silhouette outline colored by Attribute with 5-second breathing curve (0 -> 0.0055 -> 0)
// - Soft 10% quad border feathering so edges never clip abruptly
// - Universal Mode B fallback for standard YGOPro card scans without transparent cutouts

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap;
uniform vec4 attribute_color : source_color = vec4(1.0, 0.86, 0.28, 1.0);
uniform vec4 uv_crop = vec4(0.115, 0.186, 0.770, 0.528); // (offset_x, offset_y, size_x, size_y)
uniform int is_cutout = 0; // 1 = transparent PNG cutout (Picture/Closeup/*.png), 0 = YGOPro cropped artwork plaque
uniform float reveal : hint_range(0.0, 1.0) = 1.0;
uniform float relief_strength : hint_range(0.0, 2.0) = 0.85;
uniform float phase_seed = 0.0;

// Signed distance for a chamfered octagonal relief badge (Mode B fallback)
float sd_chamfer_box(vec2 p, vec2 b, float chamfer) {
	vec2 q = abs(p) - b;
	float box_d = max(q.x, q.y);
	float diag_d = (abs(p.x) + abs(p.y) - (b.x + b.y - chamfer)) * 0.70710678;
	return max(box_d, diag_d);
}

void fragment() {
	// Exact 5.0-second MDPro3 Ani_Closeup Loop.anim breathing rhythm (0 at t=0 -> 1 at t=2.5s -> 0 at t=5.0s)
	float breath = 0.5 - 0.5 * cos(TIME * 1.256637 + phase_seed);

	if (is_cutout == 1) {
		// === Mode A: Authentic MDPro3 Transparent Cutout (Picture/Closeup/*.png) ===
		vec4 center_s = texture(albedo_tex, UV);

		// MDPro3 outlineOffset breathes 0.0012 -> 0.0055 over the 5-second loop
		float off = mix(0.0012, 0.0055, breath);

		// Exact 8-tap alpha dilation matching MDPro3_CloseUp.shader
		float sum_a = 0.0;
		sum_a += texture(albedo_tex, UV + vec2( off,  off)).a;
		sum_a += texture(albedo_tex, UV + vec2( off, -off)).a;
		sum_a += texture(albedo_tex, UV + vec2(-off,  off)).a;
		sum_a += texture(albedo_tex, UV + vec2(-off, -off)).a;
		sum_a += texture(albedo_tex, UV + vec2( off,  0.0)).a;
		sum_a += texture(albedo_tex, UV + vec2(-off,  0.0)).a;
		sum_a += texture(albedo_tex, UV + vec2( 0.0,  off)).a;
		sum_a += texture(albedo_tex, UV + vec2( 0.0, -off)).a;

		float dilated = clamp(sum_a, 0.0, 1.0);
		float outline = clamp(dilated - center_s.a, 0.0, 1.0);

		// Exact MDPro3 10% quad border soft edge mask: min(UV*10, (1-UV)*10)
		float edge_x = clamp(min(UV.x * 10.0, (1.0 - UV.x) * 10.0), 0.0, 1.0);
		float edge_y = clamp(min(UV.y * 10.0, (1.0 - UV.y) * 10.0), 0.0, 1.0);
		float border_fade = edge_x * edge_y;

		// Pure clean original artwork colors (zero HDR blowout / zero white glare!) + breathing attribute silhouette rim
		vec3 base_col = center_s.rgb * 0.88;
		vec3 rim_col = attribute_color.rgb * (0.62 + 0.16 * breath);
		float rim_alpha = outline * (0.14 + 0.78 * breath);

		vec3 col = mix(base_col, rim_col, clamp(outline, 0.0, 1.0));
		float final_a = clamp((center_s.a + rim_alpha) * border_fade * reveal, 0.0, 1.0);
		if (final_a < 0.04) {
			discard;
		}
		ALBEDO = min(col, vec3(0.86));
		ALPHA = final_a;
	} else {
		// === Mode B: Clean True-Color Cropped Monster Relief Badge (for standard YGOPro pics/*.jpg) ===
		vec2 p = UV * 2.0 - 1.0;

		float d = sd_chamfer_box(p, vec2(0.84, 0.84), 0.26);
		float inside = 1.0 - smoothstep(-0.015, 0.012, d);
		float bevel_ring = exp(-pow((d + 0.014) / 0.022, 2.0));
		float outer_aura = exp(-pow(max(0.0, d) / 0.064, 2.0)) * (1.0 - inside) * (0.18 + 0.24 * breath);

		// Crop cleanly into the pure monster illustration window (excluding card text/border)
		vec2 art_uv = clamp(uv_crop.xy + UV * uv_crop.zw, uv_crop.xy, uv_crop.xy + uv_crop.zw);
		vec3 base_rgb = texture(albedo_tex, art_uv).rgb * 0.86;

		// Refined metallic bevel rim strictly under bloom threshold
		float bevel_light = clamp(0.62 + (-p.x * 0.20 - p.y * 0.24), 0.34, 0.86);
		vec3 rim_col = mix(attribute_color.rgb, vec3(0.86, 0.82, 0.72), 0.20) * bevel_light * (0.62 + 0.14 * breath);

		vec3 col = mix(base_rgb, rim_col, clamp(bevel_ring * 0.88, 0.0, 1.0));
		col = mix(attribute_color.rgb * (0.56 + 0.14 * breath), col, inside);

		float final_a = clamp((inside * 0.96 + bevel_ring * 0.90 + outer_aura * 0.50) * reveal, 0.0, 1.0);
		if (final_a < 0.04) {
			discard;
		}
		ALBEDO = min(col, vec3(0.86));
		ALPHA = final_a;
	}
}
