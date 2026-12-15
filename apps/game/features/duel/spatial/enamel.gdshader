shader_type spatial;
render_mode unshaded, cull_back;

uniform sampler2D art : source_color, filter_linear_mipmap_anisotropic;
uniform vec3 tint : source_color;
uniform int style;
uniform sampler2D glyph : filter_linear_mipmap, repeat_disable;

varying vec2 world;
void vertex() {
	world = (MODEL_MATRIX * vec4(VERTEX, 1.)).xz;
}

float stroke(float d, float radius) {
	float aa = max(fwidth(d), 0.001);
	return 1.0 - smoothstep(radius-aa*.5, radius+aa*.5, abs(d));
}

void fragment() {
	vec2 p = abs(UV * 2.0 - 1.0);
	vec3 paint = texture(art, UV).rgb;
	vec3 gold = vec3(.96, .65, .27);
	float sun = max(0., 1.-length(world*vec2(.17,.21)));
	if (style == 0) {
		vec3 side = mix(vec3(1.,.24,.39),vec3(.11,.87,1.),step(.5,UV.y));
		float edge = max(p.x,p.y);
		float light = exp(-40.*abs(p.y-.983));
		paint = paint*1.38 + vec3(.016,.039,.065) + side*light*.32;
		paint += stroke(edge-.984,.004)*gold*.57 + stroke(p.y-.979,.004)*side;
		paint += stroke(p.y,.004)*gold*.48;
	} else {
		float cut = p.x+p.y;
		float edge = max(max(p.x,p.y),cut-.82);
		if (edge > 1.) { discard; }
		float value = dot(paint,vec3(.26,.55,.19));
		vec3 stone = mix(vec3(.32,.54,.67),tint,.52);
		paint = mix(paint,stone*value*1.6,.68);
		paint *= .84 + sun*.83 + .055*sin(world.x*3.+world.y);
		paint += tint * (.015+.14*pow(edge,5.));
		float border = stroke(edge-.945,.009)+stroke(edge-.825,.006);
		float filigree = stroke(cut-.805,.011)+stroke(cut-.735,.005);
		float facet = .56+.44*cos((UV.x-UV.y)*5.);
		paint += gold * (.63*border+.42*filigree)*facet;
		vec2 mark_uv = (UV-.5)*vec2(4.0,4.7)+.5;
		float mark = texture(glyph,mark_uv).a;
		paint += tint*.38*mark;
		paint += gold * stroke(edge-.981,.012)*(.24+.57*step(UV.y,UV.x));
		if (style == 2) {
			paint += tint*(.105+stroke(edge-.87,.009)*.5);
		}
	}
	ALBEDO = paint;
}
