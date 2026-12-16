shader_type canvas_item;
render_mode unshaded;
#include "stage_uv.gdshaderinc"

uniform sampler2D picture : source_color, filter_linear_mipmap, repeat_disable;
uniform bool has_picture;
uniform float ratio = 1.0;
uniform vec4 tint : source_color;
uniform float progress : hint_range(0.0,1.0);
uniform vec2 extent;
uniform float span;
uniform float stage_x;

float seed(float value) {
	return fract(sin(value * 43.713 + 15.71) * 15731.37);
}

// 每一行光尘用独立的速度和起点。只读演出进度，暂停时连细小的拖尾也会停住。
float trails(vec2 p, float t, float layer) {
	float y = p.y * layer;
	float row = floor(y);
	float speed = seed(row + layer);
	float u = fract(p.x * 2.4 - t * (1.25 + 4.5 * speed) + seed(row)) - 0.5;
	float v = fract(y) - 0.5;
	float head = 1.0 - smoothstep(0.0, 0.015, length(vec2(u, v * 0.048)));
	float tail = exp(-abs(u) * 19.0 - abs(v) * 15.0) * (1.0 - step(0.0, u));
	return (head + tail) * speed * speed;
}

void fragment() {
	float t = progress;
	float h = max(1.0,span);
	vec2 pixel = UV * extent;
	float y = (pixel.y - extent.y * 0.45) / h + (UV.x - 0.5) * 0.235;
	float x = (pixel.x - stage_x) / h;
	float open = smoothstep(0.0,0.135,t);
	float close = smoothstep(0.87,1.0,t);
	float visible = smoothstep(0.0,0.068,t) * (1.0 - smoothstep(0.91,1.0,t));
	float border = abs(y) - (0.008 + 0.492 * open) * (1.0 - close);
	float aa = 1.4 / h;
	float inside = 1.0 - smoothstep(0.0, aa, border);
	float edge = exp(-abs(border) * 26.0);
	float veil = (0.23 + 0.29 * (1.0 - smoothstep(0.50,1.32,abs(y)))) * visible;
	vec3 night = vec3(0.006,0.022,0.064);
	vec3 gold = vec3(1.0,0.78,0.38);
	vec3 col = night;
	float alpha = veil;
	if (abs(y) < 0.78) {
		float slash = x + 0.42 * y;
		float room = 1.0 - smoothstep(0.22,0.74,slash) + 0.36 * smoothstep(2.57,3.54,slash);
		vec3 hue = tint.rgb;
		vec3 panel = night + hue * (0.062 + 0.10 * abs(y) + 0.04 * room);
		if (has_picture) {
			float anchor = x > 1.2 ? 3.06 : -0.57;
			vec2 uv = vec2(x - anchor + 0.11 * (t - 0.5), y * ratio);
			uv = uv / (1.95 - 0.15 * t) + vec2(0.5,0.405);
			vec4 art = texture(picture,clamp(uv,vec2(0.0),vec2(1.0)));
			vec2 mask = smoothstep(vec2(0.0),vec2(0.18),min(uv,1.0 - uv));
			float weight = art.a * mask.x * mask.y * room;
			panel = mix(panel,art.rgb * (0.64 + 0.42 * hue),weight * 0.91);
		}
		float streak = abs(fract(slash * 1.38 - 0.08*t)-0.5);
		panel += hue * room * (0.11 * step(0.35,streak) + 0.22 * step(0.492,streak));
		float fringe = smoothstep(0.30,0.50,abs(y));
		float flare = exp(-4.4 * abs(x) - 1.8 * abs(y));
		panel += hue * (0.11 * fringe + 0.56 * flare);
		vec2 dust = vec2(x,y);
		float sparks = trails(dust,t,26.0) + trails(dust*1.72,t,32.0);
		panel += mix(gold,hue,0.47) * sparks * (room + fringe * 0.75 + 0.02);
		float cut = abs(UV.x + 0.105 * y - mix(-0.2,1.32,smoothstep(0.018,0.33,t)));
		panel += hue * (0.43 * exp(-cut*14.0) + 0.9 * exp(-cut*190.0));
		float line = 1.0 - smoothstep(0.002,0.002+aa,abs(border));
		float trim = 1.0 - smoothstep(0.001,0.001+aa,abs(border - 0.019));
		float glint = exp(-10.0*abs(fract(UV.x + sign(y) * t * 1.35) - 0.5));
		float dash = smoothstep(0.58,0.65,fract(slash*7.0 - sign(y)*t*2.0));
		col = mix(night,panel,inside);
		col += hue * (edge * 0.39 + line * 0.89) + gold * trim * (0.36 + dash * 0.64);
		col += vec3(1.0,0.95,0.75) * glint * (edge * 1.6 + line);
		alpha = mix(veil,visible,clamp(inside + edge + trim,0.0,1.0));
	}
	COLOR = vec4(col,alpha);
}
