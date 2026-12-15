shader_type canvas_item;
render_mode unshaded, blend_add;

// All distances are in design pixels, so the light hugs the same edge as the card.
uniform vec2 card_size = vec2(130.0, 182.0);
uniform vec4 tint : source_color;
uniform float padding = 18.0;
uniform bool still = false;
uniform bool selected = false;

void fragment() {
	vec2 half_size = card_size * 0.5;
	vec2 p = (UV - 0.5) * (card_size + 2.0 * padding);
	float radius = min(half_size.x, half_size.y) * 0.095;
	vec2 q = abs(p) - half_size + radius;
	float distance_to_card = length(max(q, vec2(0.0))) + min(max(q.x, q.y), 0.0) - radius;
	float d = abs(distance_to_card - 1.15);
	float pace = still ? 0.0 : TIME * 2.65;
	float phase = 0.5 + 0.5 * cos(pace);
	float angle = atan(p.y / half_size.y, p.x / half_size.x + 0.00001);
	float sweep = still ? 0.0 : pow(max(0.0, cos(angle * 2.0 + pace)), 8.0);
	float edge = 1.0 - smoothstep(0.55, 2.0, d);
	float glow = exp2(-0.31 * d) * (0.74 + 0.32 * phase + 0.36 * sweep);
	float halo = 0.24 * (1.0 - smoothstep(0.0, padding, d));
	vec3 core = mix(tint.rgb, vec3(1.0), 0.45 + 0.5 * sweep);
	vec3 rgb = tint.rgb * (glow + halo) + core * edge * 0.88;
	if (selected) {
		rgb += core * (1.0 - smoothstep(0.0, 1.5, abs(d - 5.2)));
	}
	COLOR = vec4(rgb, 1.0);
}
