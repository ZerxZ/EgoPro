shader_type canvas_item;
render_mode unshaded;

// 只在短句横幅的局部区域采样人物。角色原图和发言人文字分别绘制。
uniform sampler2D portrait : source_color, filter_linear_mipmap, repeat_disable;
uniform bool has_portrait = false;
uniform bool stacked = false;
uniform bool still = false;
uniform vec2 focus = vec2(0.5, 0.19);
uniform vec2 window_size = vec2(0.5, 0.4);
uniform vec4 accent : source_color;
uniform float time_in_shot : hint_range(0.0,1.0) = 0.0;

void fragment() {
	vec2 p = UV;
	float t = still ? 0.0 : time_in_shot;
	float edge = p.x + 0.054 * p.y;
	float border = min(min(edge - 0.055, 1.0 - edge)*(stacked ? 1.18 : 4.5), min(p.y, 1.0-p.y));
	float aa = max(fwidth(border),0.002);
	float opacity = smoothstep(0.0,aa,border);
	vec3 tint = accent.rgb;
	vec3 ink = mix(vec3(0.017,0.043,0.093),vec3(0.037,0.106,0.17),p.x);
	ink += tint * (0.055 + 0.105 * (1.0-p.y));
	float speedline = fract((p.x+0.12*p.y)*38.0 - 1.1*t);
	ink += smoothstep(0.92,1.0,speedline)*tint*0.09*smoothstep(0.32,0.76,p.x);
	float divider = p.x + p.y*0.085;
	if (has_portrait && (stacked || divider > 0.59)) {
		vec2 local = stacked ? (p-vec2(0.5,0.305))/vec2(1.0,0.61) : (p - vec2(0.803,0.46)) / vec2(0.374,1.0);
		vec2 sample_at = focus + local * window_size * (still ? 1.0 : 1.035 - 0.062*t);
		vec4 art;
		if (stacked || still) {
			// 大幅场景图没有 mipmap，小窗内分四点采样，保留眼镜和发丝细节。
			vec2 d = fwidth(sample_at)*0.25;
			vec2 cross_d = vec2(d.x,-d.y);
			art = (texture(portrait,sample_at+d) + texture(portrait,sample_at-d)
				+ texture(portrait,sample_at+cross_d) + texture(portrait,sample_at-cross_d))*0.25;
		} else {
			art = texture(portrait,sample_at);
		}
		float inside = step(0.0,min(sample_at.x,sample_at.y))*step(max(sample_at.x,sample_at.y),1.0);
		vec3 light = mix(ink,tint*0.91,0.38 + 0.30*p.y);
		vec3 image = mix(light, art.rgb, art.a * inside);
		float window = stacked ? 1.0-smoothstep(0.38,0.64,p.y+0.07*p.x) : smoothstep(0.595,0.712,divider);
		ink = mix(ink,image,window);
	}
	float hairline = 1.0-smoothstep(0.004,0.013,border);
	float scan = still ? 0.0 : 1.0-smoothstep(0.0,0.062,abs(edge - mix(-0.2,1.3,smoothstep(0.02,0.34,t))));
	ink += (0.68*tint+vec3(0.28))*hairline + tint*(0.39*exp(-border*22.0)+0.4*scan);
	ink += vec3(1.0,0.89,0.54)*step(0.061,edge)*step(edge,0.069);
	ink += 0.5*tint*step(0.075,edge)*step(edge,0.078);
	COLOR = vec4(ink,opacity)*COLOR;
}
