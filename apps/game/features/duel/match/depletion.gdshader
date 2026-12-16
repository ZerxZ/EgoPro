shader_type canvas_item;
render_mode unshaded;
#include "stage_uv.gdshaderinc"

// 只在确实降至 0 LP 的那次伤害播出。屏幕空间波面始终避开两边的操作区。
uniform vec2 extent;
uniform vec2 impact;
uniform vec2 field;
uniform vec2 gauge;
uniform float t;

float noise1(float n) {
	return fract(sin(n*31.726+9.1)*17518.27);
}

float ray(vec2 polar, float spread, float age) {
	float index = floor(polar.x*spread);
	float rand = noise1(index);
	float skew = (rand-.5)*polar.y*.42;
	float width = abs(fract(polar.x*spread)-.5+skew);
	float start = .02+.40*noise1(index+3.1);
	float end = start+.16+.52*rand;
	float peak = smoothstep(start,end,polar.y)*smoothstep(.0,.08,end-polar.y);
	float taper = .015+.29*peak;
	return (1.-smoothstep(.0,taper,width))*peak*smoothstep(start-.12,start+.2,age);
}

void fragment() {
	vec2 pixel = UV*extent;
	float unit = max(1.,min(field.y,field.x));
	vec2 p = (pixel-impact)/unit;
	float r = length(p);
	float angle = (atan(p.y,p.x+.00001)+3.141593)/6.283186;
	float age = smoothstep(.02,.84,t);
	float front = .032+.85*pow(age,.62);
	float gap = r-front;
	// 琥珀色内焰与细亮外缘沿相同波面向外展开。
	float crest = exp(-abs(gap)*155.)+.40*exp(-abs(gap)*32.);
	crest += .44*exp(-abs(gap+.12*age)*135.)*smoothstep(.1,.8,cos(14.*angle*6.283186+age*2.7));
	float wake = exp(-abs(gap)*7.)*(1.-smoothstep(-.02,.04,gap));
	float pulse = smoothstep(.035,.18,t)*(1.-smoothstep(.32,.68,t));
	float flash = exp(-r*9.5)*pulse;
	vec2 polar = vec2(angle,r-.26*age);
	float streaks = ray(polar,98.,age)+.85*ray(vec2(angle,polar.y+.19),45.,age);
	float shards = streaks*smoothstep(.04,.21,r)*(1.-smoothstep(.06,.17,gap));
	float beam = exp(-abs(p.y+p.x*.15)*84.)*exp(-abs(p.x)*4.);
	float heat = flash*1.35+crest+wake*.46+shards*1.21+beam*pulse*1.15;
	vec3 ink = mix(vec3(.86,.06,.105),vec3(1.,.51,.10),smoothstep(.24,.86,heat));
	ink = mix(ink,vec3(1.,.965,.74),smoothstep(.75,1.31,heat));
	float fade = smoothstep(.0,.10,t)*(1.-smoothstep(.59,.99,t));
	float sides = 1.-smoothstep(.39,.55,abs(pixel.x-extent.x*.5)/field.x);
	float safe = smoothstep(.15,.55,length((pixel-gauge)/vec2(260.,150.)));
	safe *= smoothstep(.035,.1,min(UV.y,1.-UV.y));
	float shade = .33*smoothstep(.11,.40,r);
	vec3 rgb = mix(vec3(.012,.036,.10),ink,smoothstep(.0,.55,heat));
	COLOR = vec4(rgb,min(.94,heat+shade)*fade*sides*safe);
}
