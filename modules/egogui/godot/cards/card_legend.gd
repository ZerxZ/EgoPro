extends RefCounted
## 三种卡面共享卡名和图注。星阶与属性分居标题两侧。
const Sheet := preload("card_sheet.gd")
const Star := preload("star_mark.gd")

const HEADER_Y := 42.0
const TITLE := Rect2(84,17,332,50)

static func heading(s: Sheet, ink: Color) -> void:
	# 无星阶的魔法、陷阱和连接卡也保留左侧空间，让卡名始终在整张牌的中线上。
	Star.badge(s,Vector2(48,HEADER_Y),21)
	s.crest(Vector2(452,HEADER_Y),23)
	var width := s.heading.get_string_size(s.data.name,HORIZONTAL_ALIGNMENT_LEFT,-1,33).x
	var size := clampi(floori(33*TITLE.size.x/maxf(1,width)),29,33)
	s.band(s.data.name,TITLE,size,ink,HORIZONTAL_ALIGNMENT_CENTER,s.heading)

static func caption(s: Sheet, y: float, edge: Color, pixels: int) -> void:
	var quick: bool = s.data.get("quick",false)
	var icon := 32.0 if quick else 0.0
	var width := minf(342.0,s.print_face.get_string_size(s.data.class_text,HORIZONTAL_ALIGNMENT_CENTER,-1,pixels).x+icon)
	var start := (500-width)*0.5
	for side in [-1,1]:
		var inner := Vector2(250+side*(width*0.5+16),y)
		s.canvas.draw_line(Vector2(250+side*(170 if s.pendulum and y>560 else 202),y),inner,edge,1.3,true)
		s.canvas.draw_circle(inner,2.7,edge,true,-1,true)
	if quick: s.speed_icon(Vector2(start+12,y),12)
	s.band(s.data.class_text,Rect2(start+icon,y-16,width-icon,32),pixels,Color.WHITE,HORIZONTAL_ALIGNMENT_CENTER,s.print_face)

static func figures(s: Sheet, center_y: float, height: int, ink: Color, accent: Color) -> void:
	# 保留窄卡上的字距，避免四位数字被横向压缩。
	height = roundi(height*0.86)
	var link := s.frame == "link"
	for i in 2:
		var x := 42 + i * 236
		if link and i==1:
			s.band("LINK-",Rect2(x,center_y-20,100,40),roundi(height*0.68),accent,HORIZONTAL_ALIGNMENT_RIGHT)
			s.band(str(s.data.level),Rect2(x+105,center_y-26,65,52),height,ink,HORIZONTAL_ALIGNMENT_LEFT)
			continue
		var title := "ATK" if i==0 else "DEF"
		var n: int = s.data.atk if i==0 else s.data.def
		s.band(title,Rect2(x,center_y-18,62,36),roundi(height*0.62),accent)
		s.band("?" if n < 0 else str(n),Rect2(x+65,center_y-26,116,52),height,ink)
	var mid := Vector2(250,center_y)
	s.canvas.draw_circle(mid,4,accent,true,-1,true)
