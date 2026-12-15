shader_type canvas_item;
render_mode unshaded;

uniform vec2 extent;
uniform vec2 origin;
uniform vec2 destination;
uniform float unit;
uniform float t;
uniform int mode; // 0 target, 1 destroy, 2 travel, 3 attack, 4 LP
uniform vec4 tint : source_color;

float hash(float n) {
	return fract(sin(n * 33.718) * 43758.5453);
}

float halo(float d, float k) {
	return exp(-abs(d) * k);
}

float arc(vec2 p, float radius) {
	float d = abs(length(p)-radius);
	return 0.65*halo(d,18.)+0.9*halo(d,130.);
}

void fragment() {
	vec2 pixel = UV*extent;
	vec2 p = (pixel-origin)/unit;
	float a = atan(p.y,p.x+0.00001);
	float r = length(p);
	float fade = smoothstep(0.,0.12,t)*(1.-smoothstep(0.78,1.,t));
	float dark = 0.0;
	float energy = 0.0;
	vec3 ink = tint.rgb;
	if (mode==4) {
		float e = UV.y;
		energy = 0.42*exp(-abs(e-origin.y/extent.y)*9.);
	} else if (mode==0) {
		float scale = 1.-smoothstep(0.,0.45,t);
		float radius = 0.66+0.52*scale;
		dark = 0.44*smoothstep(0.42,1.05,r);
		energy = arc(p,radius)*smoothstep(-.5,-.35,cos(4.*a+2.6*t));
		energy += arc(p,radius+.065)*.45;
		vec2 q = abs(p);
		float pin = abs(max(q.x,q.y)-radius);
		float u = min(q.x,q.y);
		energy += (1.-smoothstep(.0,.018,u))*step(pin,.18)*1.65;
		energy += halo(r-radius,8.)*0.25;
	} else {
		float k = smoothstep(0.04,0.83,t);
		if (mode==1) {
			float pulse = 1.-smoothstep(.40,.74,t);
			float burst = smoothstep(.10,.51,t)*pulse;
			energy = burst*(1.9*exp(-r*r*2.7)+halo(p.x+p.y*.35,36.)*exp(-r*.8)*3.);
			energy += arc(p,.15+1.25*k)*pulse*.9;
			// A radial sector per flying splinter, with a bright edge and a cooling tail.
			float f = (a+3.141593)*5.093;
			float h = hash(floor(f)+12.);
			float j = fract(f)-.5;
			float tip = (0.4+1.42*h)*k;
			float axial = abs((r-tip)/(.075+.31*hash(floor(f)+7.)));
			float shard = 1.-smoothstep(.78,1.,abs(j)*3.1+axial);
			energy += shard*(1.-smoothstep(.60,.94,t))*1.65;
			dark = pulse*.26;
		}
		vec2 path = (destination-origin)/unit;
		float reach = mode==3 ? smoothstep(.20,.68,t) : smoothstep(.38,.92,t);
		float pos = clamp(dot(p,path)/max(.001,dot(path,path)),0.,reach);
		float d = length(p-pos*path);
		float head = length(p-reach*path);
		float tail = smoothstep(reach-.52,reach+.001,pos);
		energy += tail*(halo(d,10.)*.7+halo(d,80.)*1.35)+1.2*halo(head,4.);
		energy += arc(p-path,smoothstep(.65,1.,t)*.92)*smoothstep(.62,.85,t);
		if (mode==3) {
			dark = .26;
			energy += arc(p,.68)*.7+arc(p-path,.73)*.75;
		}
	}
	float alpha = clamp(dark+energy,0.,1.)*fade;
	vec3 light = mix(ink,vec3(1.),smoothstep(.82,1.85,energy));
	COLOR = vec4(mix(vec3(.006,.026,.067),light,smoothstep(.0,.54,energy)),alpha);
}
