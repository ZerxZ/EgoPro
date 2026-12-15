shader_type canvas_item;
render_mode unshaded;

uniform vec4 tint : source_color;
uniform float t;
uniform bool broken;

void fragment() {
	vec2 p = (UV-.5)*2.;
	float cut = p.y+.93*p.x;
	float k = smoothstep(.03,.46,t);
	float burst = 1.-smoothstep(.27,.75,t);
	// A broken activation splits the ring. A disabled effect keeps the card sealed inside.
	vec2 q = p;
	if (broken) q -= sign(cut)*vec2(.068,.086)*k;
	float r = length(q);
	float d = abs(r-.646);
	float mark = broken ? min(abs(p.x+p.y),abs(p.x-p.y)) : abs(cut);
	d = min(d, max(mark*0.72,r-.622));
	float ink = smoothstep(-.94,.96,p.x-p.y+2.6*k);
	float core = 1.-smoothstep(.03,.05,d);
	float halo = exp(-d*11.);
	float flash = exp(-abs(length(p)-k)*21.)*burst;
	float rays = broken ? exp(-abs(cut)*14.) : exp(-abs(r-.84)*32.);
	float light = core+halo*.6+flash+rays*burst;
	vec3 color = tint.rgb*(.65+light*.58)+vec3(.65)*core;
	COLOR = vec4(color,ink*min(light,1.)*COLOR.a);
}
