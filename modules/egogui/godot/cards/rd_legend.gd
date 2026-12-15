extends RefCounted
## RD 读数层。标题右侧给属性让位，星阶和攻守直接印在画窗底边。
const Sheet := preload("card_sheet.gd")
const Star := preload("star_mark.gd")
const INK := Color("0a101e")
const ATK := Color("e63332")
const DEF := Color("0084c7")

static func heading(s: Sheet, framed: bool) -> void:
	var title := Rect2(29,10,366,48)
	var bright := not framed or s.dark
	if bright:
		s.band(s.data.name,Rect2(title.position+Vector2(1,2),title.size),33,INK,HORIZONTAL_ALIGNMENT_LEFT,s.heading)
	s.band(s.data.name,title,33,Color.WHITE if bright else INK,HORIZONTAL_ALIGNMENT_LEFT,s.heading)
	var center := Vector2(446,45)
	s.canvas.draw_circle(center,33,Color(s.accent.lightened(0.75),0.66),true,-1,true)
	s.canvas.draw_circle(center,31.5,INK,true,-1,true)
	s.crest(center,28.5)

static func figures(s: Sheet, bottom: float) -> void:
	var link := s.frame=="link"
	var y := bottom-26
	if not link and s.data.level>0:
		var center := Vector2(59,bottom-36)
		s.canvas.draw_circle(center,35,INK,true,-1,true)
		Star.badge(s,center,30)
		var label := "RANK" if s.frame=="rank" else "LEVEL"
		var area := Rect2(25,bottom-88,68,22)
		s.band(label,Rect2(area.position+Vector2(0,2),area.size),16,INK)
		s.band(label,area,16,Color.WHITE)
	_stat(s,36 if link else 101,y,"ATK",s.data.atk,ATK)
	if link:
		_stat(s,264,y,"LINK",s.data.level,DEF)
	else:
		_stat(s,288,y,"DEF",s.data.def,DEF)

static func _stat(s: Sheet, x: float, y: float, label: String, n: int, hue: Color) -> void:
	var wide := s.frame=="link"
	var w := 74.0 if wide else 64.0
	var tag := PackedVector2Array([Vector2(x+5,y-12),Vector2(x+w,y-12),Vector2(x+w-5,y+15),Vector2(x,y+15)])
	s.canvas.draw_polygon(tag,[hue.lightened(0.18),hue,hue.darkened(0.32),hue.darkened(0.14)])
	s.canvas.draw_line(tag[0],tag[1],hue.lightened(0.72),1.2,true)
	s.band(label,Rect2(x+2,y-14,w-4,29),21,Color.WHITE,HORIZONTAL_ALIGNMENT_CENTER,s.heading)
	var value := "?" if n<0 else str(n)
	var box := Rect2(x+w+5,y-21,123 if wide else 104,42)
	s.band(value,Rect2(box.position+Vector2(1,2),box.size),40,INK,HORIZONTAL_ALIGNMENT_LEFT,s.heading)
	s.band(value,box,40,Color.WHITE,HORIZONTAL_ALIGNMENT_LEFT,s.heading)

static func category(s: Sheet, y: float, paper: bool) -> void:
	var text_x := 84.0 if s.pendulum and not paper else 35.0
	var end := 414.0 if s.pendulum and not paper else 431.0
	if not paper:
		var tint := s.lower.lightened(0.57)
		var start := Color(tint,0.84)
		var finish := Color(tint,0)
		s.gradient(Rect2(text_x,y,465-text_x,1.7),start,finish,finish,start)
	if s.data.get("quick",false):
		s.speed_icon(Vector2(text_x+10,y+16),12)
		text_x += 30
	var color := INK if paper and (not s.dark or s.pendulum) else Color.WHITE
	if not paper: color = s.lower.lightened(0.72)
	s.band(s.data.class_text,Rect2(text_x,y+1,end-text_x,30),21,color,HORIZONTAL_ALIGNMENT_LEFT,s.heading)
