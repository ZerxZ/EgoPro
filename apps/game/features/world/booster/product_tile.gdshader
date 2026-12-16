shader_type canvas_item;
render_mode unshaded;

uniform sampler2D left_art : source_color, filter_linear_mipmap, repeat_disable;
uniform sampler2D hero_art : source_color, filter_linear_mipmap, repeat_disable;
uniform sampler2D right_art : source_color, filter_linear_mipmap, repeat_disable;
uniform vec2 extent = vec2(348.0,248.0);
uniform vec4 night : source_color;
uniform vec4 glow : source_color;
uniform vec4 gold : source_color;
uniform vec4 accent : source_color;
uniform float hot : hint_range(0.0,1.0);
uniform bool focused;

// 三张原画各自等比裁切，竖幅保留靠近上三分线的面部与头饰。
vec2 crop(vec2 uv, vec2 panel, vec2 art) {
	vec2 ratio = panel / art;
	vec2 span = ratio / max(ratio.x,ratio.y);
	span *= 1.0 - hot * 0.045;
	return uv * span + (1.0 - span) * vec2(0.5,0.25);
}

void fragment() {
	vec2 p = UV * extent;
	vec2 q = min(p,extent-p);
	float cut = min(p.x+p.y,extent.x+extent.y-p.x-p.y) - 14.0;
	float edge = min(min(q.x,q.y),cut * 0.7071);
	float band = (p.y-43.0) / (extent.y-115.0);
	vec3 beam = focused ? gold.rgb : glow.rgb;
	vec3 col = night.rgb + accent.rgb * (0.055 + 0.09 * UV.y * UV.x);
	if (band >= 0.0 && band <= 1.0) {
		float divider = 0.24 + 0.125 * band;
		float side = min(UV.x,1.0-UV.x);
		vec2 panel = vec2(extent.x*0.365,extent.y-115.0);
		if (UV.x < divider) {
			vec2 uv = vec2(UV.x/0.365,band);
			col = texture(left_art,crop(uv,panel,vec2(textureSize(left_art,0)))).rgb;
		} else if (1.0-UV.x < divider) {
			vec2 uv = vec2((UV.x-0.635)/0.365,band);
			col = texture(right_art,crop(uv,panel,vec2(textureSize(right_art,0)))).rgb;
		} else {
			panel.x = extent.x*0.52;
			vec2 uv = vec2((UV.x-0.24)/0.52,band);
			col = texture(hero_art,crop(uv,panel,vec2(textureSize(hero_art,0)))).rgb;
		}
		float split = abs(side-divider)*extent.x;
		col *= (side < divider ? 0.85 : 1.0) * (1.0-0.32*smoothstep(0.76,1.0,band));
		col = mix(night.rgb,col,smoothstep(0.6,2.4,split));
		col += mix(accent.rgb,beam,hot)*0.82*exp(-abs(split-1.6)*2.1);
	} else {
		float line = exp(-abs(q.y-24.0)*1.5) * smoothstep(0.20,0.37,abs(UV.x-0.5));
		if (band > 1.0) col += accent.rgb * line * 0.52;
		col += glow.rgb * 0.27 * exp(-abs(p.y-43.0)*0.65);
	}
	col += beam * hot * 0.47 * exp(-max(0.0,edge-2.0)*0.14);
	vec3 rim = mix(mix(night.rgb,glow.rgb,0.47),beam,hot);
	col = mix(rim,col,smoothstep(0.8+1.5*hot,1.9+1.5*hot,edge));
	COLOR = vec4(col,smoothstep(-0.3,0.65,edge)) * COLOR;
}
