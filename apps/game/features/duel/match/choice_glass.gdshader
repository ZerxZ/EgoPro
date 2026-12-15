shader_type canvas_item;
render_mode unshaded;

// 光带停在缩略图之后，卡文与选中标记保持原色。
uniform float ready = 0.0;
void fragment() {
	vec2 p = UV - 0.5;
	float r = length(p*vec2(1.0,0.68));
	float wash = max(0.0,1.0 - 1.65*r);
	vec3 sky = mix(vec3(0.026,0.075,0.15),vec3(0.064,0.245,0.36),wash);
	float ray = exp2(-abs(p.y)*7.0) * (0.32 + wash);
	float groove = (0.5+0.5*cos(p.y*390.0))*0.009;
	vec3 tint = mix(vec3(0.15,0.64,1.0), vec3(1.0,0.68,0.24),ready);
	float horizon = 0.21*exp2(-abs(p.y)*180.0);
	float seam = exp2(-(0.5-abs(p.y))*180.0);
	float edge = smoothstep(0.1,0.5,abs(p.x));
	sky += tint*(0.15*ray + horizon + 0.42*seam) + groove;
	sky += 0.017*edge*step(0.84,fract(p.x*48.0 + p.y*7.0));
	COLOR *= vec4(sky,1.0);
}
