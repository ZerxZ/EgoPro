shader_type canvas_item;
render_mode unshaded, blend_add;

uniform vec4 tint : source_color;
uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform bool incoming;

void fragment() {
	vec2 p = UV - 0.5;
	float r = length(p);
	float a = atan(p.y, p.x + .00001);
	float wave = 1. - (1.-progress)*(1.-progress);
	float radius = incoming ? mix(.44,.21,smoothstep(.03,1.,progress)) : mix(.21,.49,wave);
	float d = abs(r-radius);
	float line = 1.-smoothstep(.002,.012,d);
	float glow = exp(-d*25.);
	float fade = 1.-smoothstep(.46,.50,r);
	float energy;
	if (incoming) {
		float arcs = smoothstep(-.23,-.04,cos(4.*a+1.52*(1.-wave)));
		float ticks = smoothstep(.89,.99,cos(16.*a))*(1.-smoothstep(.004,.012,abs(d-.033)));
		energy = .75*line*arcs+.33*glow+.72*ticks;
		fade *= smoothstep(.0,.32,progress);
	} else {
		float rays = pow(max(0.,cos(8.*a-wave*1.3)),10.)*exp(-abs(r-radius+.09)*12.);
		energy = line+.38*glow+.87*rays;
		fade *= 1.-progress;
	}
	COLOR = vec4(mix(tint.rgb,vec3(1.),.78*line),min(1.,energy)*fade);
}
