shader_type canvas_item;
render_mode unshaded;

// 共用大卡的 mipmap，在舞台后方延续插画的光色，右侧留出阅读区。
uniform bool portrait = false;
uniform vec4 art_window = vec4(0.0, 0.0, 1.0, 1.0);
uniform float motion : hint_range(0.0, 1.0) = 0.0;
uniform vec4 sea : source_color = vec4(0.028, 0.094, 0.169, 1.0);
uniform vec4 sky : source_color = vec4(0.063, 0.184, 0.278, 1.0);

void fragment() {
	float screen_aspect = SCREEN_PIXEL_SIZE.y / SCREEN_PIXEL_SIZE.x;
	float ratio = screen_aspect * TEXTURE_PIXEL_SIZE.x * art_window.w / (TEXTURE_PIXEL_SIZE.y * art_window.z);
	vec2 cover = min(vec2(ratio, 1.0 / ratio), vec2(1.0));
	float swell = motion * sin(TIME * 0.27);
	vec2 crop = (SCREEN_UV - 0.5) * cover * (0.95 + 0.012 * swell) + 0.5;
	crop = art_window.xy + crop * art_window.zw;
	float lod = max(0.0, log2(art_window.w / TEXTURE_PIXEL_SIZE.y) - 6.4);
	vec4 art = textureLod(TEXTURE, crop, lod);
	float axis = portrait ? SCREEN_UV.y : SCREEN_UV.x;
	float paper = smoothstep(0.23, 0.53, axis);
	float horizon = 1.0 - smoothstep(0.0, 0.98, SCREEN_UV.y);
	float light = 0.21 + 0.58 * horizon + 0.05 * swell;
	vec3 ink = mix(sea.rgb, sky.rgb, light);
	float opacity = mix(0.54, 0.11, paper) * (0.58 + 0.42 * horizon);
	vec3 wash = mix(ink, art.rgb, opacity * art.a);
	vec2 corner = (SCREEN_UV - vec2(0.40, 0.33)) * vec2(1.1, 0.84);
	wash *= 1.0 - 0.66 * smoothstep(0.18, 0.90, length(corner));
	COLOR = vec4(wash, 1.0);
}
