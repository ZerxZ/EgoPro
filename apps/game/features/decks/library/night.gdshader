shader_type canvas_item;
render_mode unshaded;

uniform bool still = false;
uniform vec2 size = vec2(1440.0,840.0);
uniform vec4 night : source_color = vec4(.05,.09,.16,1.);
uniform vec4 glow_color : source_color = vec4(.47,.84,1.,1.);
uniform vec4 spark : source_color = vec4(1.,.86,.42,1.);

float seed(vec2 id) {
	vec3 v = fract(vec3(id.xyx) * vec3(0.103,0.109,0.137));
	v += dot(v,v.yzx + 31.32);
	return fract((v.x+v.z)*v.y);
}

float strip(float x, float a, float b, float softness) {
	return smoothstep(a-softness,a,x)*(1.0-smoothstep(b,b+softness,x));
}

void fragment() {
	float t = still ? 0.0 : TIME*0.26;
	vec2 p = (UV-.5)*size/size.y;
	float u = p.x+p.y*.98;
	float y = UV.y;
	vec3 ink = night.rgb*.55;
	vec3 sky = mix(glow_color.rgb*.22,spark.rgb*.10,smoothstep(.15,.96,y));
	// Reflections follow the same two accents as the selected deck and its controls.
	float breakline = step(.06,p.y)*.041;
	float slab = strip(u+breakline,-.457,.216,.0012);
	ink += sky * (slab*(.54+.28*UV.x)+.29*strip(u,-.57,-.477,.001));
	ink += sky * .24*strip(u,.218,.36,.001);
	ink += .045*glow_color.rgb*strip(u+.032,-.26,-.1,.003);
	ink += .06*glow_color.rgb*exp(-abs(u+.352)*13.);
	ink += .10*glow_color.rgb*exp(-abs(u-.2)*8.0)*(1.0-y);
	ink += .09*spark.rgb*exp(-7.*abs(y-.89))*(.32+.68*UV.x);
	ink += .07*glow_color.rgb*exp(-30.*abs(y-.76+UV.x*.071));
	ink += .08*glow_color.rgb*strip(u,-.457,-.456,.001);
	ink += .13*glow_color.rgb*strip(u,.215,.216,.001);
	ink *= .94+.06*cos(FRAGCOORD.y*2.35);
	// A sparse field of pin lights, stable under reduced motion.
	vec2 cell = vec2(p.x*1.52+p.y*.36,p.y)*9.0;
	vec2 index = floor(cell);
	float n = seed(index);
	vec2 at = fract(cell)-vec2(.1+.8*seed(index+7.), .5+.37*sin(t*.9+n*94.));
	float blink = .42+.5*sin(n*420.+t*4.);
	float dust = smoothstep(.74,.97,n)*(.42+.64*blink);
	float pin = exp(-length(at*vec2(58.,21.))*2.0);
	float aura = exp(-length(at)*14.);
	ink += mix(glow_color.rgb,spark.rgb,n)*dust*(pin*2.4+aura*.32);
	ink += (seed(floor(FRAGCOORD.xy))-.5)*.014;
	// Header and footer are part of the same angled backing panel.
	float px = UV.y*size.y;
	float header = 92.;
	float cut = size.y-96.+clamp(max(size.x*.42,425.)-UV.x*size.x,0.,82.);
	vec3 bar = night.rgb*.50;
	ink = mix(ink,bar,.58*float(px<header));
	ink = mix(ink,bar+.04*glow_color.rgb,.76*float(px>cut));
	float h = abs(px-header);
	float f = abs(px-cut);
	ink += .62*glow_color.rgb*(1.-smoothstep(.12,1.,min(h,f)));
	ink += .78*glow_color.rgb*(1.-smoothstep(1.,2.,h))*step(size.x-66.,UV.x*size.x);
	COLOR = vec4(ink,1.)*COLOR;
}
