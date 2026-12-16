shader_type canvas_item;
render_mode unshaded;
#include "stage_uv.gdshaderinc"
uniform bool moving = true;

void fragment() {
	vec2 p = UV - vec2(0.5, 0.535);
	float band = 1.0 - smoothstep(0.08, 0.45, abs(p.y));
	float halo = exp(-abs(p.y)*12.0 - p.x*p.x*5.0);
	float t = moving ? TIME : 0.0;
	float spark = exp(-abs(p.y)*530.0) * (0.44 + 0.48*pow(max(0.0,cos(p.x*17.0 - t*1.6)),9.0));
	vec3 beam = mix(vec3(0.12,0.75,1.0),vec3(0.99,0.74,0.36),smoothstep(0.0,0.39,abs(p.x)));
	vec3 sky = vec3(0.008,0.028,0.079) + beam * halo * 0.27;
	sky += beam*(spark + 0.052*exp(-abs(p.y)*110.0));
	COLOR *= vec4(sky,0.42+0.45*band);
}
