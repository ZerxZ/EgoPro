shader_type canvas_item;
render_mode unshaded;

// 固定画窗中的折光。立绘和印字由上层绘制，材质不用屏幕副本或独立视口。
uniform float window_height = 396.;
uniform bool full_body = false;
uniform vec4 aura : source_color = vec4(.50,.75,1.,1.);
uniform float phase : hint_range(0.,1.) = 0.;
uniform int motif : hint_enum("Fusion", "Synchro", "Ritual") = 0;

float hash(vec2 p) {
    vec3 n=fract(p.xyx*vec3(.1031,.11369,.13787));
    n+=dot(n,n.yzx+19.19);
    return fract((n.x+n.y)*n.z);
}

float pen(float dist,float width) {
    return 1.-smoothstep(width-.70,width+.70,abs(dist));
}

float spark(vec2 d,float w) {
    vec2 p=abs(d)/w;
    return exp(-16.*min(p.x,p.y))*max(0.,1.-max(p.x,p.y)) + exp(-5.*length(p));
}

// 重叠的弧形鳞片。仅改变高光角度，静止时保留底纹。
float scale_light(vec2 p,float t) {
    vec2 uv=p/vec2(44.,24.);
    uv.x+=.5*mod(floor(uv.y),2.);
    vec2 q=fract(uv)-vec2(.5,.0);
    float arc=length(q*vec2(44.,24.)+vec2(0.,10.))-28.;
    return pen(arc,.58)*(.55+.45*cos(t*2.+p.y*.025+p.x*.008));
}

float rings(vec2 p,float t) {
    float a=atan(p.y,p.x+.001);
    float r=length(p);
    float glint=pen(r-167.,.85)+pen(r-171.,.4);
    if (motif==0) {
        // 两条椭圆轨道交错。
        for (int i=0;i<2;i++) {
            float angle=(float(i)*2.-1.)*(.65+.24*sin(t));
            vec2 q=mat2(vec2(cos(angle),sin(angle)),vec2(-sin(angle),cos(angle)))*p;
            float orbit=length(q*vec2(.78,1.25));
            glint+=pen(orbit-159.,1.1)+.5*pen(orbit-164.,.6);
            glint+=.68*exp(-abs(orbit-159.)*.15);
        }
    } else if (motif==1) {
        // 三道等速外扩的同调波，首尾在透明区接合。
        for (int i=0;i<3;i++) {
            float wave=fract(t/TAU+float(i)/3.);
            float v=r-118.-102.*wave;
            glint+=(pen(v,1.1)+.43*exp(-abs(v)*.23))*sin(PI*wave);
        }
        glint+=pen(r-193.,7.)*pen(sin(72.*a-t)*7.,.7);
    } else {
        // 六角仪式阵，旋转一个对称周期。
        float angle=mod(a-t/6.+PI/6.,PI/3.)-PI/6.;
        float side=r*cos(angle);
        glint+=pen(side-161.,1.1)+.66*pen(side-166.,.62);
        glint+=pen(r-202.,.74)+pen(r-196.,.50);
        glint+=pen(r-184.,11.)*pen(sin(6.*a-t)*18.,1.2);
    }
    return glint*(.38+.25*cos(a*3.+t*2.));
}

vec3 shards(vec2 p, float t) {
    // 格内晶片缓慢上浮，在画窗上下缘淡出。
    vec2 uv=p/vec2(62.,78.);
    uv.y+=t/TAU*3.+hash(vec2(floor(uv.x),.4));
    float seed=hash(vec2(floor(uv.x),mod(floor(uv.y),3.)));
    vec2 q=(fract(uv)-.5)*vec2(62.,78.);
    q.x+=sin(t+seed*42.)*11.;
    float twinkle=.5+.5*sin(seed*77.+2.*t);
    vec2 d=vec2(q.x+.34*q.y,q.y)/(.64+seed);
    float diamond=1.-smoothstep(3.,4.,abs(d.x)*1.6+abs(d.y)*.65);
    return vec3(.52+.48*step(0.,d.x),.87,1.)*twinkle*(diamond+spark(q,10.+6.*seed));
}

void fragment() {
    vec2 pixel=vec2(7.,36.) + UV*vec2(486.,window_height);
    vec2 q=pixel-vec2(250.,36.+window_height*.54);
    if (full_body) q *= max(1.,405./window_height);
    float t=TAU*phase;
    float r=length(q);
    float a=atan(q.y,q.x+.001);
    vec3 blue=aura.rgb;
    vec3 ice=mix(blue,vec3(1.),.52);
    vec3 base=vec3(6.,17.,37.)/255.;
    float rays=.5+.5*cos(a*26.+2.*sin(t+a*7.));
    float curtain=.5+.5*cos(.036*q.x+.017*q.y+2.*sin(.022*q.y+t));
    vec3 c=base+blue*(.07+.13*curtain+.15*scale_light(pixel,t));
    c+=blue*(1.-smoothstep(65.,256.,r))*(.56+.21*rays);
    c+=ice*exp(-.029*abs(r-161.))*.31;
    c+=ice*rings(q,t);
    c+=shards(pixel,t)*.95;
    // 窄侧的冰晶折面，在银白的卡沿内向两侧展开。
    vec2 facet=vec2(abs(q.x),q.y);
    float edge=facet.x+.44*facet.y;
    float shine=.25+.75*pow(.5+.5*cos(t*2.-.022*facet.y),4.);
    float prism=smoothstep(208.,242.,edge)*(1.-smoothstep(228.,246.,facet.x-.35*facet.y));
    c+=blue*(.35*prism+.7*pen(edge-223.,.65)+.35*pen(edge-233.,.55))*shine;
    for(int i=0;i<4;i++) {
        float rad=t+float(i)*PI*.5;
        c+=ice*1.6*spark(q-168.*vec2(cos(rad),sin(rad)),18.);
    }
    float mask=smoothstep(.02,.23,UV.y)*(1.-smoothstep(.72,1.,UV.y));
    if (full_body) {
        vec2 floor_pos=vec2(pixel.x-250.,(UV.y-.933)*window_height*6.);
        float d=length(floor_pos);
        float halo=pen(d-124.,1.5)+.4*pen(d-114.,1.)+.4*exp(-abs(d-124.)*.10);
        c+=ice*halo*(.64+.23*cos(t*2.+floor_pos.x*.027));
        mask=smoothstep(.015,.23,UV.y)*(1.-smoothstep(.88,1.,UV.y));
    }
    COLOR=vec4(mix(base,c,mask),1.);
}
