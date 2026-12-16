shader_type canvas_item;
render_mode unshaded;
#include "stage_uv.gdshaderinc"

uniform vec2 extent;
uniform vec2 origin;
uniform vec2 destination;
uniform vec2 court_y;
uniform vec2 caster;
uniform vec3 route; // xy 弧线在中点的偏移，z 与飞卡共用的行进进度
uniform bool direct;
uniform bool closing;
uniform float alarm;
uniform float drive;
uniform bool preview;
uniform bool healing;
uniform float unit = 1.;
uniform float t;
uniform int mode; // 0 target, 1 destroy, 2 travel, 3 attack, 4 LP, 5 activation, 6 afterglow, 7 strike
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

// 由同一环已公开的发动格向受影响格收束，两端卡面保持清晰。
float guide(vec2 p, vec2 link, float phase) {
	if (length(link)<.75) { return 0.; }
	float along = clamp(dot(p,link)/dot(link,link),0.,1.);
	float gap = length(p-along*link);
	float sweep = 1.-smoothstep(.03,.54,phase);
	float ends = smoothstep(.27,.53,min(length(p),length(p-link)));
	float beam = (halo(gap,92.)+.42*halo(gap,18.))*ends
		*smoothstep(sweep-.06,sweep+.02,along)*(1.-smoothstep(.55,.88,phase));
	beam += halo(length(p-link*sweep),9.)*ends*2.1;
	return beam+arc(p-link,.52)*.62*(1.-smoothstep(.38,.72,phase));
}

vec2 flight(vec2 path, vec2 bend, float u) {
	return path*u+bend*(4.*u*(1.-u));
}

// 先点亮真正的去向，卡片及流光再沿同一条抛物线落下。
float transfer(vec2 p, vec2 path) {
	if (length(path)<.01) { return 0.; }
	vec2 bend = route.xy/unit;
	float reach = route.z;
	float along = clamp(dot(p,path)/dot(path,path),0.,1.);
	float d = length(p-flight(path,bend,along));
	float head = length(p-flight(path,bend,reach));
	float guide_line = .25*smoothstep(.22,.46,t)*(1.-smoothstep(.65,.94,t));
	float tail = smoothstep(reach-.52,reach+.001,along)*(1.-smoothstep(reach,reach+.012,along));
	float glow = guide_line + tail*smoothstep(.40,.55,t);
	float trail = (halo(d,12.)*.68+halo(d,82.)*1.26)*glow + 1.2*halo(head,5.)*reach;
	// 卡片释放后留下逐渐消散的碎光，临近落点收束，飞行弧度与实体一致。
	if (mode==1 && t>.4 && d<.46) {
		vec2 side = normalize(vec2(-path.y,path.x));
		float spread = dot(p-flight(path,bend,along),side);
		float band = (along-reach)*16.;
		float seed = hash(floor(band)+9.);
		float wing = (seed-.5)*.62*sin(3.141593*along);
		float shard = abs(fract(band)-.5)*2.8+abs(spread-wing)*47.;
		trail += tail*(1.-smoothstep(.7,1.,shard))*1.68;
	}
	vec2 arrival = p-path;
	float radius = .44+.25*(1.-smoothstep(.24,.76,t));
	float angle = atan(arrival.y,arrival.x+.00001);
	float lock = arc(arrival,radius)*smoothstep(-.4,.15,cos(4.*angle+2.7*t));
	trail += lock*smoothstep(.19,.42,t)*(.72+.42*reach);
	float settle = smoothstep(.72,.91,t);
	trail += arc(arrival,.09+.48*(1.-settle))*smoothstep(.67,.83,t);
	trail += arc(arrival,.18+.66*smoothstep(.86,1.,t))*smoothstep(.83,.94,t);
	return trail;
}

// 拖动、悬停与攻击宣言共用方向带，不能在此提前演出碰撞。
float attack(vec2 p, vec2 path) {
	float dist = length(path);
	if (dist<.01) { return 0.; }
	vec2 axis = path/dist;
	float u = dot(p,axis);
	float v = abs(dot(p,vec2(-axis.y,axis.x)));
	vec2 aim = p-path;
	if (direct) { aim *= vec2(.64,1.); }
	float radius = direct ? .37 : .51;
	float r = length(aim);
	float reach = preview ? 1. : smoothstep(.0,.44,t);
	float a = atan(aim.y,aim.x+.00001);
	float lock = smoothstep(-.30,-.10,cos(4.*a+1.6*(1.-reach)));
	float light = arc(aim,radius+.10*(1.-reach))*(.2+.63*lock)*reach;
	light += arc(p,.50+.13*(1.-reach))*.50;
	if (v<.35 && u>.0 && u<dist) {
		float head = mix(.22,dist-min(.32*dist,radius-.07),reach);
		float back = head-u;
		float ramp = smoothstep(.14,.43,u)*smoothstep(-.01,.04,back);
		float stepper = fract((back-v*.74)/.39 + t*2.35);
		float ridge = 1.-smoothstep(.15,.31,stepper);
		float fill = ramp*(1.-smoothstep(.12,.14,v));
		float fin = halo(v-.18,82.)*ramp*(1.-smoothstep(.0,.11,abs(v-.18)));
		light += fill*(.34+.55*ridge)+.55*fin;
		float tip = 1.-smoothstep(.037,.06,abs(back-v*.80-.03));
		light += 1.85*tip*(1.-smoothstep(.18,.235,v))*smoothstep(.13,.21,u);
	}
	return light;
}

// 只有进入实际战斗计算才出现交锋。短暂停顿后碎光沿冲击方向散开。
float strike(vec2 p, vec2 path) {
	float dist = length(path);
	if (dist<.01) { return 0.; }
	vec2 axis = path/dist;
	vec2 normal = vec2(-axis.y,axis.x);
	vec2 local = vec2(dot(p-path,axis),dot(p-path,normal));
	float rush = drive;
	float pulse = step(.48,t)*(1.-smoothstep(.55,.74,t));
	float decay = 1.-smoothstep(.54,.86,t);
	float light = arc(p,.48+.24*smoothstep(.04,.40,t))*(1.-rush)*.68;
	float v = abs(local.y);
	float tail = smoothstep(.04,.46,dot(p,axis))*(1.-smoothstep(-.16,.0,local.x+dist*(1.-rush)));
	light += tail*rush*decay*(.12*halo(v,4.)+.68*halo(v-.32,45.)+.34*halo(v-.38,69.));
	if (closing && t<.48) {
		// 以卡片回撤后的中心为焦点。细光向内收束，冲刺接管后亮度迅速退去。
		vec2 core = p+.30*axis;
		float charge = min(t/.23,1.);
		float angle = atan(core.y,core.x+.00001);
		float rad = length(core);
		float spoke = (angle+3.141593)*8.912676;
		float seed = hash(floor(spoke)+87.);
		float radius = fract(seed-1.6*charge*charge)*1.68+.54;
		float spark = halo(fract(spoke)-.5,23.)*halo(rad-radius,5.+6.*seed);
		float coil = arc(core,.65+(1.-charge)*1.25);
		float crescent = smoothstep(-.4,.85,sin(angle*3.+charge*13.));
		light += (1.-rush)*(2.6*spark+1.6*coil*crescent+.9*halo(rad-.69,8.))*charge;
	}
	if (t<.48 || decay<.001) { return light; }
	float r = length(local);
	float wave = 1.-pow(1.-clamp((t-.48)/.30,0.,1.),3.);
	float a = atan(local.y,local.x+.00001);
	float ray = (a+3.141593)*3.81972;
	float h = hash(floor(ray)+23.);
	float s = .08+wave*(.51+1.01*h);
	float shard = abs(fract(ray)-.5)*6.5+abs(r-s)/(.09+.24*h);
	light += (1.-smoothstep(.63,1.,shard))*2.2*decay*wave;
	light += pulse*(3.25*halo(r,2.4)+arc(local,.23+wave*.81));
	light += decay*wave*arc(local,.43+.81*wave)*.82;
	float slash = abs(local.x+.38*local.y);
	light += pulse*halo(slash,38.)*exp(-v*1.3)*3.2;
	light += pulse*halo(local.y-.19*local.x,46.)*exp(-r*1.65)*1.75;
	float rear = smoothstep(.3,.63,-local.x)*(1.-smoothstep(.20,.39,v));
	return light*(1.-rear*.88);
}

// 以真实 LP 数字为中心，0.20 的数值更新点发出一圈波纹，亮度不覆盖数字。
float life_wave(vec2 p) {
	vec2 plate = p*vec2(.55,1.);
	float r = length(plate);
	float guard = smoothstep(.30,.415,r);
	float trail = guide(p,(caster-origin)/unit,t*2.35);
	if (r>1.47) { return trail; }
	float change = smoothstep(.17,.28,t);
	float pulse = change*(1.-smoothstep(.39,.91,t));
	float radius = .43+.59*smoothstep(.19,.78,t);
	float energy = arc(plate,radius)*pulse*.63;
	energy += (.38+.49*pulse)*halo(r-.43,8.);
	float flank = abs(plate.x)-.425;
	float y = abs(plate.y);
	float flare = halo(y,60.)*exp(-abs(flank)*3.9);
	energy += flare*(.22+1.42*pulse);
	if (healing) {
		vec2 star = abs(vec2(flank-.10,plate.y+.57*smoothstep(.21,.89,t)-.14));
		energy += pulse*exp(-min(star.x,star.y)*75.-max(star.x,star.y)*8.)*2.;
	} else {
		float cut = abs(flank+.31*plate.y-.14*(1.-pulse));
		energy += pulse*halo(cut,74.)*(1.-smoothstep(.15,.43,y));
	}
	return guard*(energy+trail);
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
	if (mode==6) {
		vec2 local = (UV-.5)*1.35;
		float radius = length(local);
		float angle = atan(local.y,local.x+.00001);
		float decay = 1.-smoothstep(0.,4.,t);
		fade = .59*decay;
		energy = arc(local,.42)*smoothstep(-.32,.08,cos(4.*angle));
		energy += (.28*halo(radius-.4,7.)+.6*halo(radius-.27,54.))*decay;
	} else if (mode==4) {
		energy = life_wave(p);
	} else if (mode==5) {
		float rise = smoothstep(.06,.68,t);
		float pulse = sin(3.141593*rise);
		dark = .56*smoothstep(.35,1.32,r);
		energy = arc(p,.50+.32*rise)*(.18+.64*pulse);
		energy += halo(r-.47,5.)*pulse*.82;
		energy += halo(p.y+.12,40.)*exp(-abs(p.x)*.83)*pulse*1.35;
		energy += smoothstep(.87,1.,cos(a*8.+t*3.))*exp(-r*1.9)*pulse;
	} else if (mode==0) {
		float scale = 1.-smoothstep(0.,0.45,t);
		float radius = 0.58+0.52*scale;
		dark = 0.44*smoothstep(0.42,1.05,r);
		energy = arc(p,radius)*smoothstep(-.5,-.35,cos(4.*a+2.6*t));
		energy += arc(p,radius+.065)*.45;
		vec2 q = abs(p);
		float pin = abs(max(q.x,q.y)-radius);
		float u = min(q.x,q.y);
		energy += (1.-smoothstep(.0,.018,u))*step(pin,.18)*1.65;
		energy += halo(r-radius,8.)*0.25;
		energy += guide(p,(destination-origin)/unit,t);
	} else {
		float k = smoothstep(0.04,0.83,t);
		vec2 path = (destination-origin)/unit;
		if (mode==1) {
			float pulse = 1.-smoothstep(.40,.74,t);
			float burst = smoothstep(.29,.415,t)*pulse;
			// 先在原格绽开裂隙。卡片按确认的去向离场后，碎片才飞散。
			float sector = (a+3.141593)*1.27324;
			float crack = abs(fract(sector+.16*sin(24.*r+floor(sector)))-.5)*r;
			float growth = .68*smoothstep(.0,.32,t);
			energy = halo(crack,180.)*(1.-smoothstep(growth-.09,growth,r))*1.56*pulse;
			energy += burst*(1.3*exp(-r*r*4.2)+halo(p.x+p.y*.35,42.)*exp(-r*1.6)*2.1);
			k = smoothstep(.32,.85,t);
			energy += arc(p,.15+1.19*k)*burst*.9;
			float f = (a+3.141593)*5.093;
			float h = hash(floor(f)+12.);
			float j = fract(f)-.5;
			float tip = (0.4+1.42*h)*k;
			float axial = (r-tip)/(.06+.21*hash(floor(f)+7.));
			float edge = abs(j+axial*(h-.5)*.54)*4.4+abs(axial);
			float shard = 1.-smoothstep(.76,1.,edge);
			energy += shard*mix(.85,1.79,h)*smoothstep(.34,.49,t)*(1.-smoothstep(.60,.94,t));
			dark = pulse*.26;
		}
		if (mode==1 || mode==2) {
			// 离场只表达移动，只有明确的破坏事件才触发上面的碎裂。
			float lead = 1.-smoothstep(.37,.72,t);
			// 飞卡离开时光束抵达，单步暂停时仍能看到来路。
			energy += guide(p,(caster-origin)/unit,t*1.35);
			energy += arc(p,.49+.22*(1.-smoothstep(.0,.32,t)))*lead*.80;
			energy += transfer(p,path);
			dark = max(dark,.23*smoothstep(.46,1.05,r)*lead);
		} else if (mode==3) {
			dark = preview ? 0. : .27*smoothstep(.37,.95,min(r,length(p-path)));
			energy = attack(p,path);
			if (direct) {
				vec2 bar = (pixel-caster)/vec2(337.,48.);
				bar.x += bar.y*.04;
				float mask = 1.-smoothstep(.22,1.,abs(bar.x));
				dark = max(dark,.73*mask*(1.-smoothstep(.50,1.,abs(bar.y))));
				energy += mask*halo(abs(bar.y)-.78,30.)*(.44+halo(bar.x-t*3.+1.5,5.));
				energy += .43*halo(bar.y,6.)*halo(bar.x-1.6*t+.8,6.);
			}
		} else if (mode==7) {
			float pulse = smoothstep(.04,.25,t)*(1.-smoothstep(.56,.79,t));
			float focus = mix(length(p),length(p-path),drive);
			dark = (closing ? .65 : .35)*pulse*smoothstep(.40,1.6,focus);
			if (closing) {
				fade = smoothstep(0.,.04,t)*(1.-smoothstep(.78,1.,t));
				ink = mix(vec3(1.,.70,.08),vec3(1.,.16,.025),alarm);
				// 同步蓄力警报，只点亮两侧斜纹。中间保留卡面与攻击路径。
				float edge_x = min(SCREEN_UV.x,1.-SCREEN_UV.x)*extent.x*stage_uv.z/unit;
				float scan = fract((pixel.y/unit+edge_x*.7-t*4.)*2.7);
				float stripe = smoothstep(.01,.08,scan)*(1.-smoothstep(.48,.55,scan));
				energy += (.38+alarm*.62)*exp(-edge_x*1.38)*(.48+.48*stripe);
			}
			energy = strike(p,path);
			// 边缘收光，直攻时避免扫过回合标题和手牌。
			float edge = min(pixel.y-court_y.x,court_y.y-pixel.y);
			energy *= smoothstep(-.05,.20,edge/unit);
			ink = mix(ink,vec3(1.,.69,.2),smoothstep(.43,.58,t));
		}
	}
	float alpha = clamp(dark+energy,0.,1.)*fade;
	vec3 light = mix(ink,vec3(1.),smoothstep(.82,1.85,energy));
	COLOR = vec4(mix(vec3(.006,.026,.067),light,smoothstep(.0,.54,energy)),alpha);
}
