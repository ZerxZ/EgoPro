shader_type canvas_item;
render_mode unshaded;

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
	float rise = smoothstep(0.0, 0.27, t);
	float fade = smoothstep(0.0, 0.125, t) * (1.0 - smoothstep(0.64, 0.98, t));
	float unit = max(1.0, min(extent.y * 0.409, extent.x * 0.42));
	vec2 p = (UV * extent - focus) / unit;
	float aa = 1.4 / unit;
	float r = length(p);
	float a = atan(p.y, p.x + 0.00001);
	float sweep = a + t * 0.84;
	float orbit = 0.68 + rise * 0.25 + 0.055 * t;
	float glow = exp(-4.2 * abs(r - orbit * 0.8));
	float spokes = pow(max(0.0, cos(sweep * 9.0 + sin(a * 14.0 - t * 2.8))), 9.0);
	float haze = exp(-1.3 * r * r) * (0.45 + spokes * 0.45);
	float rays = pow(max(0.0, cos(31.0 * a - 5.0 * t)), 16.0) * exp(-2.2 * r);
	float halo = band(r, orbit, 0.002, aa) + band(r, orbit + 0.032, 0.0007, aa);
	float arcs = band(r, orbit - 0.058, 0.006, aa) * smoothstep(-0.45, -0.35, cos(sweep * 6.0));
	float ticks = band(r, orbit + 0.064, 0.014, aa) * smoothstep(0.83, 0.96, cos((a - t * 0.25) * 112.0));
	float spark = abs(sin(4.0 * sweep)) * 0.25;
	float d = abs(r - orbit);
	float stars = exp(-190.0 * min(d, spark) - 13.0 * max(d, spark));
	vec3 gold = vec3(1.0, 0.78, 0.41);
	vec3 sky = vec3(0.012, 0.043, 0.085);
	vec3 light = tint.rgb * (glow * 0.38 + haze + rays + arcs * 0.75);
	if (synchro_level > 0.0) {
		light = tint.rgb * (glow * 0.32 + haze + rays) + constellation(p, r, a, t, aa, gold);
	} else {
		light += gold * (ticks * 0.88 + halo * 0.65) + vec3(1.0, 0.95, 0.78) * stars * 2.8;
	}
	COLOR = vec4(sky + light, fade * clamp(0.66 + length(light) * 0.54, 0.0, 1.0));
}
