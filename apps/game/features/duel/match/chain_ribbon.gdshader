shader_type canvas_item;
render_mode unshaded;

// Resolution track, in design coordinates. All motion follows the local playback clock.
uniform vec2 extent;
uniform float span;
uniform float t;
uniform float focus;
uniform float origin;
uniform float half_chain;
uniform vec4 tint : source_color;

float link_shape(vec2 v, float scale) {
	vec2 q = vec2(max(0.,abs(v.x)-9.),v.y/scale);
	return length(q)-9.;
}

// Alternating broadside and edge-on links, with the crossing on the inside of the loop.
vec4 steel(vec2 p) {
	float x = mod(p.x+25.,50.)-25.;
	float d = link_shape(vec2(x,p.y),1.);
	float b = link_shape(vec2(25.-abs(x),p.y),.46);
	bool front = abs(b)<3.15 && (x*p.y>0. || abs(d)>2.7);
	float sdf = front ? b : d;
	float bevel = clamp(sdf/3.,-1.,1.);
	float crown = sqrt(max(0.,1.-bevel*bevel));
	float shine = pow(max(0.,crown*.87-bevel*.49*sign(p.y)),7.);
	vec3 col = mix(vec3(.045,.085,.15),vec3(.28,.50,.66),crown);
	col += vec3(.57,.74,.96)*shine;
	float pulse = exp(-abs(p.x-mix(half_chain,-half_chain,t))*0.009);
	col += tint.rgb*pulse*.63;
	return vec4(col,1.-smoothstep(2.7,3.8,abs(sdf)));
}

void fragment() {
	vec2 p = (UV-.5)*extent / span;
	float y = abs(p.y);
	float edge = abs(y-232.);
	float band = 1.-smoothstep(195.,238.,y);
	float plane = 1.-smoothstep(0.,270.,y);
	float center = exp(-abs(p.x-focus)*.006);
	float flare = 1.-smoothstep(0.,.75,t);
	float sweep = p.x-.35*p.y - mix(origin,focus,smoothstep(.04,.40,t));
	float glow = exp(-abs(sweep)*.015);
	vec3 base = mix(vec3(.003,.019,.05),vec3(.018,.083,.15),plane);
	base += tint.rgb*band*(.08*center + glow*flare*.21);
	float line = exp(-edge*.13)*.25+1.-smoothstep(.2,1.9,edge);
	float etching = smoothstep(.91,.97,cos(p.x*.109))*(1.-smoothstep(0.,1.4,abs(edge-6.)));
	base += tint.rgb*(line+etching*.53)*(.18+.65*center+.22*glow);
	float alpha = .50+.44*band+.20*line;
	vec2 path = p-vec2(0.,78.);
	if (abs(path.y)<18. && half_chain>0.) {
		vec4 chain = steel(path);
		float side = 1.-smoothstep(half_chain+6.,half_chain+16.,abs(path.x));
		base = mix(base,chain.rgb,side*chain.a);
	}
	COLOR = vec4(base,clamp(alpha,0.,1.)*COLOR.a);
}
