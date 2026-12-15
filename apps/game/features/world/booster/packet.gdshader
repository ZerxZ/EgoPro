shader_type canvas_item;
render_mode unshaded;

uniform bool glint = true;
varying vec4 tint;

void vertex() {
	tint = COLOR;
}

void fragment() {
	vec2 p = UV;
	float seam = min(p.y, 1.0-p.y);
	float edge = min(p.x, 1.0-p.x);
	float rib = sin(p.x*302.0);
	float fold = smoothstep(0.65, 1.0, cos(98.0*edge+sin(11.0*p.y))) * exp(-edge*24.0);
	vec3 foil = vec3(0.065,0.16,0.33) + vec3(0.27,0.49,0.62) * (0.54+0.46*sin(14.0*p.x+0.7));
	vec3 art = texture(TEXTURE, vec2(0.5+(p.x-0.5)*0.75,clamp((p.y-0.04)/0.82,0.0,1.0))).rgb;
	vec3 ink = mix(art, vec3(0.035,0.08,0.21), smoothstep(0.54,0.8,p.y));
	ink += vec3(0.04,0.18,0.33) * smoothstep(0.83,0.96,p.y);
	ink *= 0.6 + 0.4*smoothstep(0.0,0.045,edge);
	float band = abs(p.y-0.815) - (0.082-0.03*abs(p.x-0.5));
	ink += vec3(1.0,0.77,0.37) * exp(-abs(band)*470.0) * smoothstep(0.01,0.22,edge);
	ink += (0.28 + 0.16*sin(p.y*47.0))*fold;
	ink += foil*(0.39*exp(-abs(edge-0.021)*250.0));
	if (seam < 0.058) {
		ink = foil * (0.83+0.09*rib+0.21*cos(seam*1140.0));
		ink += vec3(0.76,0.59,0.32)*smoothstep(0.051,0.056,seam);
	}
	float x = p.x*0.68+p.y*0.32;
	float shine = glint ? fract(TIME*0.17)*3.5-1.0 : -1.0;
	ink += vec3(0.55,0.86,1.0) * 0.22 * exp(-abs(x-shine)*19.0);
	COLOR = tint * vec4(ink,smoothstep(0.0,0.002,seam-0.006*abs(fract(p.x*38.0)-0.5)));
}
