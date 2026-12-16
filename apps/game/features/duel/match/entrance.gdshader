shader_type canvas_item;
render_mode unshaded;
#include "stage_uv.gdshaderinc"

uniform vec4 tint : source_color;
uniform float progress : hint_range(0.0, 1.0);
uniform vec2 extent;
uniform vec2 focus;
uniform float synchro_level = 0.0;

float band(float r, float radius, float width, float aa) {
	return 1.0 - smoothstep(width, width + aa, abs(r - radius));
}

// 每个星级占一个扇区。把当前像素折回最近的星芒，开销不随星级增加。
vec3 constellation(vec2 p, float r, float a, float t, float aa, vec3 gold) {
	float close = smoothstep(0.64, 0.94, t);
	float radius = 0.73 + 0.235 * smoothstep(0.04, 0.36, t) - 0.66 * close;
	float u = (a + PI * 0.5 + 0.20 - t * 0.44) * synchro_level / TAU;
	float delay = mod(floor(u + 0.5), synchro_level) / synchro_level * 0.30;
	float burn = smoothstep(0.06, 0.17, t - delay);
	float angle = (fract(u + 0.5) - 0.5) * TAU / synchro_level;
	vec2 star = abs(vec2(sin(angle) * r, cos(angle) * r - radius));
	float bloom = exp(-14.0 * length(star));
	float flare = exp(-82.0 * min(star.x, star.y) - 11.0 * max(star.x, star.y));
	float diamond = 1.0 - smoothstep(0.037, 0.037 + aa, star.x * 1.5 + star.y);
	vec3 gems = burn * (gold * (bloom * 2.6 + flare * 2.7) + diamond);
	float beam = band(r, radius, 0.002, aa) + band(r, radius + 0.027, 0.0007, aa);
	float ribbon = 0.0;
	for (int i = 0; i < 2; i++) {
		float tilt = (float(i) * 2.0 - 1.0) * (0.32 + t * 0.36);
		vec2 axis = vec2(cos(tilt), sin(tilt));
		vec2 q = vec2(dot(p, axis), dot(p, vec2(-axis.y, axis.x)));
		float edge = length(q * vec2(0.70, 1.84)) - radius;
		float sweep = 0.5 + 0.5 * cos(atan(q.y, q.x + 0.00001) * 2.0 - t * 9.0);
		ribbon += (exp(-19.0 * abs(edge)) * 0.42 + band(edge, 0.0, 0.002, aa)) * sweep;
	}
	vec3 plasma = mix(vec3(0.08, 0.95, 0.79), tint.rgb, 0.37);
	return gems + plasma * (beam * 0.81 + ribbon + 0.43 * exp(-16.0 * abs(r - radius)));
}

void fragment() {
	float t = progress;
	float rise = smoothstep(0.0, 0.29, t);
	float fade = smoothstep(0.0, 0.125, t) * (1.0 - smoothstep(0.57, 0.91, t));
	float unit = max(1.0, min(extent.y * 0.409, extent.x * 0.42));
	vec2 p = (UV * extent - focus) / unit;
	float aa = 1.4 / unit;
	float r = length(p);
	float a = atan(p.y, p.x + 0.00001);
	float sweep = a + t * 0.62;
	float orbit = 0.68 + rise * 0.25 + 0.055 * t - .28*smoothstep(.57,.89,t);
	float glow = exp(-4.2 * abs(r - orbit * 0.8));
	float haze = exp(-1.8*r*r)*.64;
	// 一层斜向天光沿卡片后方展开，亮度在阅读卡面前回落。
	float slant = abs(p.x-.41*p.y+.24-.55*rise);
	float rays = smoothstep(.20,.80,slant)*(1.-smoothstep(.76,1.02,slant));
	rays *= (.11+.20*sin(PI*rise))*exp(-.65*abs(p.y));
	rays += .12*exp(-abs(slant-.86)*49.)*exp(-abs(p.y));
	vec3 gold = vec3(1.0, 0.78, 0.41);
	vec3 sky = vec3(.022,.095,.18);
	vec3 ice = vec3(.63,.91,1.);
	vec3 light = tint.rgb * (glow*.33+haze) + ice*rays;
	if (synchro_level > 0.0) {
		light += constellation(p,r,a,t,aa,gold);
	} else {
		float halo = band(r,orbit,.002,aa)+.7*band(r,orbit+.032,.0007,aa);
		float arcs = band(r,orbit-.054,.006,aa)*smoothstep(-.45,-.35,cos(sweep*6.));
		float ticks = band(r,orbit+.057,.012,aa)*smoothstep(.83,.96,cos((a-t*.25)*48.));
		float spark = abs(sin(4.*sweep))*.25;
		float d = abs(r-orbit);
		float stars = exp(-182.*min(d,spark)-14.*max(d,spark));
		light += tint.rgb*(arcs*.78+ticks*.75) + ice*halo*.74 + vec3(1.,.98,.86)*stars*2.6;
	}
	COLOR = vec4(sky+light,fade*clamp(.53+length(light)*.58,.0,1.));
}
