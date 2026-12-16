// 绘制区域延伸到屏幕四边，保持演出焦点和安全区里的场格、卡面、LP 坐标一致。
uniform vec4 stage_uv = vec4(0., 0., 1., 1.);

void vertex() {
	UV = stage_uv.xy + UV * stage_uv.zw;
}
