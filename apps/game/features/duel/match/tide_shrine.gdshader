shader_type canvas_item;
render_mode unshaded;

uniform bool still = false;
uniform float enemy : hint_range(0.0, 1.0) = 0.0;

void fragment() {
	vec3 base = COLOR.rgb;
	vec2 edge = abs(UV * 2.0 - 1.0);
	float coast = smoothstep(0.60, 0.86, edge.x);
	// The warm metal and the pale koi remain still. Only blue water catches caustic light.
	float water = coast * smoothstep(0.13, 0.44, base.b - base.r) * smoothstep(0.28, 0.68, base.g);
	vec3 sun = mix(vec3(0.32, 0.82, 1.0), vec3(1.0, 0.44, 0.48), enemy);
	vec3 light = vec3(0.0);
	if (!still && water > 0.001) {
		vec2 p = UV * vec2(84.0, 51.0);
		float tide = sin(p.x + sin(p.y * 1.6 - TIME * 1.2) + TIME * 0.8);
		float ripple = sin(p.y * 2.8 - TIME * 1.9 + cos(p.x * 2.0 + TIME * 0.7));
		float foam = 1.0 - smoothstep(0.0, 0.38, abs(tide + ripple));
		light += water * (foam * 0.34 + 0.07 * tide) * vec3(0.68, 0.94, 1.0);
	}
	float rim = length((UV - vec2(0.5, 0.471)) * vec2(1.78, 1.0));
	light += (1.0 - smoothstep(0.0, 0.18, rim)) * sun * 0.12;
	// Keep the corner controls legible on bright foam, including cropped widescreen views.
	vec2 screen_edge = abs(SCREEN_UV * 2.0 - 1.0);
	float corners = smoothstep(0.65, 1.30, length(screen_edge * vec2(0.77, 1.1)));
	vec3 grade = mix(vec3(1.0), vec3(1.10, 0.91, 0.98), enemy);
	COLOR.rgb = (base * grade + light) * (1.0 - corners * 0.56 - 0.1 * coast);
}
