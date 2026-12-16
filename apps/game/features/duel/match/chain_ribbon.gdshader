shader_type canvas_item;
render_mode unshaded;
#include "stage_uv.gdshaderinc"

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
	col += vec3(.38,.85,1.)*exp(-abs(p.x-focus)*.009)*.57;
	return vec4(col,1.-smoothstep(2.7,3.8,abs(sdf)));
}

// 只在有明确处理环和受影响环时传递能量。两端停在徽章外沿，数字保持清晰。
vec3 relay(vec2 path) {
	float delta = focus-origin;
	float span_x = abs(delta)-68.;
	if (span_x<1.) { return vec3(0.); }
	float x = (path.x-origin)*sign(delta)-34.;
	float y = abs(path.y);
	float within = smoothstep(-3.,6.,x)*(1.-smoothstep(span_x-6.,span_x+3.,x));
	float travel = smoothstep(.03,.38,t)*span_x;
	float distance_x = travel-x;
	float heat = exp(-abs(distance_x)*.021);
	float tail = smoothstep(-8.,4.,distance_x)*(1.-smoothstep(0.,126.,distance_x));
	float ray = exp(-y*.63)+.28*exp(-y*.10);
	float tip = exp(-abs(y-.63*distance_x)*.78)*(1.-smoothstep(9.,19.,distance_x))*step(0.,distance_x);
	float fade = smoothstep(.02,.12,t)*(1.-smoothstep(.41,.70,t));
	vec3 color = mix(vec3(.39,.90,1.),tint.rgb,smoothstep(.35,1.,x/span_x));
	return within*fade*(color*ray*(.31+tail)+vec3(.76,.97,1.)*(tip+.68*heat*ray));
}

void fragment() {
	vec2 p = (UV-.5)*extent / span;
	float y = abs(p.y);
	float edge = abs(y-232.);
	float band = 1.-smoothstep(195.,238.,y);
	float plane = 1.-smoothstep(0.,270.,y);
	float center = exp(-abs(p.x-focus)*.006);
	float flare = 1.-smoothstep(0.,.75,t);
	float sweep = p.x-.24*p.y - mix(origin,focus,smoothstep(.03,.38,t));
	float glow = exp(-abs(sweep)*.015);
	vec3 sky = vec3(.37,.84,1.);
	vec3 base = mix(vec3(.008,.04,.09),vec3(.026,.12,.21),plane);
	base += sky*band*(.056*center + glow*flare*.18);
	// 两条薄的斜切光带留在画面外侧，让文字始终落在深色表面。
	float slant = abs(p.x-.52*p.y);
	float stripe = smoothstep(410.,500.,slant)*(1.-smoothstep(510.,630.,slant));
	base += sky*band*(stripe*.045 + .12*exp(-abs(slant-501.)*.56));
	float line = exp(-edge*.13)*.25+1.-smoothstep(.2,1.9,edge);
	float etching = smoothstep(.91,.97,cos(p.x*.109))*(1.-smoothstep(0.,1.4,abs(edge-6.)));
	base += mix(sky,tint.rgb,center)*(line+etching*.53)*(.26+.58*center+.22*glow);
	float alpha = .40+.55*band+.20*line;
	vec2 path = p-vec2(0.,78.);
	if (abs(path.y)<18. && half_chain>0.) {
		vec4 chain = steel(path);
		float side = 1.-smoothstep(half_chain+6.,half_chain+16.,abs(path.x));
		base = mix(base,chain.rgb,side*chain.a)+relay(path);
	}
	if (abs(path.y)<66.) {
		float phase = origin==focus ? t : max(0.,t-.29);
		float pulse = smoothstep(.01,.17,phase)*(1.-smoothstep(.18,.63,phase));
		float rim = length(path-vec2(focus,0.))-(35.+13.*smoothstep(.02,.38,phase));
		base += tint.rgb*pulse*(.84*exp(-abs(rim)*.85)+.23*exp(-abs(rim)*.14));
	}
	COLOR = vec4(base,clamp(alpha,0.,1.)*COLOR.a);
}
