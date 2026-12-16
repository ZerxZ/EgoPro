shader_type canvas_item;
render_mode unshaded;
#include "stage_uv.gdshaderinc"

uniform vec2 extent;
uniform vec2 origin;
uniform vec2 destination;
uniform float unit;
uniform float t;
uniform bool to_ally;

float line_glow(float d) {
	return exp(-abs(d)*13.)*.52 + exp(-abs(d)*86.)*1.35;
}

// Two opposing arcs tighten around the incoming field square.
float gate(vec2 p,float turn,float width) {
	float r = length(p);
	float a = atan(p.y,p.x+.00001)+turn;
	float rim = line_glow(r-width)*smoothstep(-.76,-.55,cos(2.*a));
	rim += line_glow(r-width-.067)*.55*smoothstep(-.2,.1,cos(4.*a));
	float tick = smoothstep(.91,.97,cos(24.*a))*(1.-smoothstep(.0,.08,abs(r-width-.16)));
	return rim+tick;
}

void fragment() {
	vec2 p = (UV*extent-origin)/unit;
	vec2 path = (destination-origin)/unit;
	float length_path = max(length(path),.001);
	vec2 direct = path/length_path;
	vec2 q = vec2(dot(p,direct),dot(p,vec2(-direct.y,direct.x)));
	float along = clamp(q.x/length_path,0.,1.);
	float arrival = smoothstep(.68,.91,t);
	float flight = smoothstep(.16,.88,t);
	float fade = smoothstep(.0,.13,t)*(1.-smoothstep(.80,1.,t));
	vec3 ally = vec3(.12,.85,1.);
	vec3 enemy = vec3(1.,.28,.45);
	vec3 tint = mix(to_ally ? enemy : ally,to_ally ? ally : enemy,smoothstep(.22,.78,along));
	float rails = line_glow(abs(q.y)-.23)*.60;
	float arrow = abs(fract(2.4*(q.x+.76*abs(q.y))-3.2*t)-.5);
	float flow = (1.-smoothstep(.08,.19,arrow))*(1.-smoothstep(.08,.21,abs(q.y)));
	float strip = smoothstep(.22,.59,q.x)*smoothstep(.23,.59,length_path-q.x);
	float beam = (rails+flow*.87)*strip;
	// Paired chevrons outside the lifted card still point to the landing square while paused.
	vec2 v = vec2(q.x-.50*length_path,abs(q.y)-1.04);
	float peak = abs(fract(3.2*(v.x+.92*abs(v.y))-t*3.)-.5);
	float tips = (1.-smoothstep(.07,.14,peak))*(1.-smoothstep(.13,.21,abs(v.y)));
	beam += tips*(1.-smoothstep(.32,.68,abs(v.x)))*1.32*smoothstep(.15,.43,length_path);
	float start_ring = gate(p,3.*t,.6-.18*flight)*(1.-.6*flight);
	float end_ring = gate(p-path,-3.*t,.58+.17*(1.-arrival));
	float bloom = exp(-2.2*length(p-flight*path));
	float energy = start_ring+end_ring+beam+1.6*bloom;
	float base = .44+.19*smoothstep(1.,3.,length(p-flight*path));
	vec3 glow = mix(tint,vec3(1.),smoothstep(.72,1.92,energy));
	COLOR = vec4(mix(vec3(.008,.025,.060),glow,smoothstep(.0,.87,energy)),fade*min(1.,base+energy));
}
