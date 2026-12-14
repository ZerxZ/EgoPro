shader_type canvas_item;
render_mode unshaded, blend_add;

uniform vec4 tint : source_color;
uniform vec4 spark : source_color;
uniform vec2 focus = vec2(0.0);

// 只在卡背外侧发光。宽光晕随视角移动，少量微粒沿边缘向外消散。
float seed(float id) {
	return fract(sin(id*39.13+13.81)*821.47);
}

void fragment() {
	float t = TIME*TAU/6.4;
	float edge = UV.x*0.5*TAU;
	float d = UV.y;
	float key = 0.5+0.5*cos(edge-t+dot(focus,vec2(1.0,0.6)));
	float pulse = key*key;
	float fog = (1.0-d)*(1.0-d);
	float bloom = (0.13+0.57*pulse)*fog;
	float rim = (1.0-smoothstep(0.0,0.11,d))*(0.21+0.62*key);
	float id = floor(UV.x*21.0);
	float age = fract(t/TAU*2.0+seed(id));
	vec2 local = vec2(fract(UV.x*21.0)-0.5, d-age*0.95);
	local.x += 0.18*sin(seed(id)*TAU+age*3.0);
	float fleck = (1.0-smoothstep(0.006,0.068,length(local)))*sin(age*PI)*step(0.59,seed(id+0.1));
	COLOR = vec4(tint.rgb*bloom + mix(tint.rgb,spark.rgb,0.36)*rim + spark.rgb*fleck,1.0);
}
