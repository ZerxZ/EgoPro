shader_type canvas_item;
render_mode unshaded;

// The compass, tide and enamel are all sampled from the original sleeve illustration.
uniform vec2 extent = vec2(310.0, 76.0);
uniform bool enemy;
uniform bool emblem;
uniform float life : hint_range(0.0, 1.0);
uniform float trail : hint_range(0.0, 1.0);
varying vec4 tint;

void vertex() {
	tint = COLOR;
}

void fragment() {
	vec2 uv = vec2(enemy ? 1.0 - UV.x : UV.x, UV.y);
	vec2 p = uv * extent;
	vec2 edge = extent - p;
	float cut = min(p.x + p.y - 11.0, edge.x + edge.y - 14.0);
	float inset = min(min(min(p.x, p.y), min(edge.x, edge.y)), cut * 0.7071);
	vec3 accent = enemy ? vec3(1.0, 0.25, 0.41) : vec3(0.15, 0.85, 1.0);
	vec3 ink = vec3(0.018, 0.055, 0.105);
	vec3 body = ink + accent * (0.20 - 0.13 * uv.y);
	vec3 tide = texture(TEXTURE, vec2(uv.x * 0.64, uv.y * 0.26 + 0.048)).rgb;
	body += tide * (0.12 - 0.08 * uv.x);
	body += 0.04 * (1.0 - smoothstep(0.0, 0.06, uv.y));
	vec3 rim = mix(accent, vec3(1.0), 0.34) * (0.65 + 0.35 * uv.y);
	body = mix(rim, body, smoothstep(0.5, 1.7, inset));
	if (emblem) {
		vec2 local = (p - vec2(0.49 * extent.y, 0.46 * extent.y)) / (extent.y * 0.39);
		float hex = max(abs(local.y), dot(abs(local), vec2(0.866, 0.5)));
		vec3 gem = texture(TEXTURE, vec2(0.5, 0.474) + vec2(0.36, 0.24) * local).rgb;
		if (enemy) {
			float aqua = smoothstep(0.04, 0.35, gem.g - gem.r);
			gem = mix(gem, gem.grb * vec3(1.1, 0.55, 0.58), aqua);
		}
		vec3 bezel = mix(rim, vec3(0.98, 0.87, 0.61), smoothstep(0.93, 1.0, hex));
		body = mix(body, mix(gem, bezel, smoothstep(0.91, 0.96, hex)), 1.0 - smoothstep(0.99, 1.04, hex));
	}
	float meter = (p.x - 12.0 + 0.35 * (edge.y - 7.0)) / (extent.x - 32.0);
	float strip = 1.0 - smoothstep(2.4, 3.2, abs(edge.y - 7.0));
	vec3 track = ink * 0.65;
	if (meter < trail) { track = vec3(1.0, 0.75, 0.42); }
	if (meter < life) {
		track = mix(accent * 0.82, accent + 0.47, meter / max(life, 0.001));
		track += 0.27 * smoothstep(7.7, 9.5, edge.y);
	}
	float pip = abs(fract(meter * 8.0 + 0.5) - 0.5) * (extent.x - 32.0) / 8.0;
	if (meter >= 0.0 && meter <= 1.0) { body = mix(body, track, strip * smoothstep(0.12, 0.97, pip)); }
	COLOR = tint * vec4(body, 0.97 * smoothstep(-0.3, 0.9, inset));
}
