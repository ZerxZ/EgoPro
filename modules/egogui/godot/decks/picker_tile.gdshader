shader_type canvas_item;
render_mode unshaded;

// 只用于备战选组。浅色瓷面托住三张封面，卡盒颜色在插画背后轻染。
uniform vec2 extent = vec2(200.,180.);
uniform vec4 paper : source_color;
uniform vec4 sky : source_color;
uniform vec4 accent : source_color;
uniform float active : hint_range(0,1) = 0.0;
uniform float hover : hint_range(0,1) = 0.0;
uniform float sweep = -1.;

void fragment() {
	vec2 p = UV * extent;
	vec2 q = min(p,extent-p);
	vec2 r = vec2(12.)-q;
	float edge = 12.-length(max(r,vec2(0.)))-min(0.,max(r.x,r.y));
	edge = min(edge, (extent.x+extent.y-p.x-p.y-15.)*.7071);
	vec2 center = (UV-vec2(.5,.42))*vec2(1.2,1.4);
	float aura = 1.-smoothstep(.0,.56,length(center));
	float facet = smoothstep(.61,.618,UV.x-UV.y*.61);
	float inset = active*(.08+.12*UV.y)+hover*.035;
	vec3 face = mix(paper.rgb,sky.rgb,inset+.025*facet);
	face = mix(face,accent.rgb,aura*(.105+hover*.035));
	float flicker = 1.-smoothstep(.0,.14,abs(UV.x-UV.y*.30-sweep));
	// 扫光只穿过封面，不冲淡深色主题中的来源、卡组名和张数。
	float art = smoothstep(.16,.27,UV.y)*(1.-smoothstep(.51,.62,UV.y));
	face = mix(face,vec3(1.),active*flicker*art*.18);
	float rim = max(active,hover*.78);
	float stroke = 1.5*hover+2.7*active;
	vec3 fill = mix(mix(face,sky.rgb,rim),face,smoothstep(stroke-.5,stroke+.5,edge));
	COLOR = vec4(fill,smoothstep(-.3,.8,edge))*COLOR;
}
