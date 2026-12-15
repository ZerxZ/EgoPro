shader_type canvas_item;
render_mode unshaded;
uniform vec2 extent = vec2(200.,180.);
uniform vec4 accent : source_color = vec4(0.1,0.5,1.0,1.0);
uniform vec4 night : source_color = vec4(.05,.09,.16,1.);
uniform vec4 glow_color : source_color = vec4(.47,.84,1.,1.);
uniform vec4 selection_color : source_color = vec4(1.,.86,.42,1.);
uniform float active : hint_range(0,1) = 0.0;
uniform float hover : hint_range(0,1) = 0.0;
uniform bool create_slot = false;

void fragment() {
	vec2 p = UV * extent;
	vec2 q = min(p,extent-p);
	float corner = min(p.x+p.y,extent.x+extent.y-p.x-p.y);
	float edge = min(min(q.x,q.y),(corner-16.)*.7071);
	// Opposite corners are lightly rounded. The other pair follow the bevel of the case.
	vec2 r = max(vec2(8.)-q,vec2(0.));
	if (max(q.x,q.y)<8.) edge = min(edge,8.-length(r));
	float hot = max(active*.82,hover*.78);
	vec3 shine = mix(glow_color.rgb,selection_color.rgb,active);
	vec3 rim = mix(night.rgb,glow_color.rgb,.62-.3*UV.y);
	float radial = max(0.,1.-length((UV-vec2(.5,.46))*vec2(1.64,1.7)));
	vec3 col = night.rgb*.55;
	if (!create_slot) {
		col += accent.rgb * radial * radial * (.28+.2*hot);
		col += glow_color.rgb*.055*(1.-UV.y);
	}
	float bevel = max(0.,edge-1.);
	col += shine * hot * (.72*exp(-bevel*.18)+.11*exp(-bevel*.058));
	col = mix(mix(rim,shine,hot),col,smoothstep(.72+hot,1.65+hot,edge));
	// Keep keyboard focus distinct when the focused deck is already equipped.
	col += glow_color.rgb * active * hover * (1.-smoothstep(.7,1.8,abs(edge-5.)));
	COLOR = vec4(col,smoothstep(-.3,.65,edge)) * COLOR;
}
