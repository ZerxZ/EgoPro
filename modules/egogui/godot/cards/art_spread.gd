extends RefCounted
## 全幅画面不在卡名和攻守下拼接副本。上下渐变压低明度，让字与数字落在连续的底色上。
const Sheet := preload("card_sheet.gd")
const ArtWindow := preload("art_window.gd")
const Contour := preload("card_contour.gd")

static func paint(s: Sheet, box: Rect2, caption: float) -> void:
	var base := Sheet.NIGHT.lerp(s.lower,0.13)
	var frame := Rect2(Vector2.ZERO,Sheet.SIZE).grow(-4)
	Contour.fill(s.canvas,frame,24,base)
	ArtWindow.paint(s,box,true)
	var shadow := Sheet.NIGHT.lerp(s.lower,0.09)
	var title := Color(shadow,0.78)
	var clear := Color(shadow,0)
	_edge(s,Rect2(5,5,490,57),shadow,0.92,title.a,true)
	s.gradient(Rect2(5,62,490,66),title,title,clear,clear)
	var dusk := Color(shadow,0.72)
	var ink := Color(shadow,0.87)
	s.gradient(Rect2(5,caption-66,490,60),clear,clear,dusk,dusk)
	s.gradient(Rect2(5,caption-6,490,42),dusk,dusk,ink,ink)
	_edge(s,Rect2(5,caption+36,490,659-caption),shadow,ink.a,0.98,false)

static func _edge(s: Sheet, rect: Rect2, ink: Color, start: float, end: float, top: bool) -> void:
	# 只保留外侧的两段圆弧，内侧平接下一段渐变。
	var rim := Contour.outline(rect,23)
	var half := rim.size() >> 1
	var quarter := half >> 1
	var shape := PackedVector2Array()
	if top:
		shape.append_array(rim.slice(0,quarter))
		shape.append(rect.end)
		shape.append(Vector2(rect.position.x,rect.end.y))
		shape.append_array(rim.slice(-quarter))
	else:
		shape.append(Vector2(rect.end.x,rect.position.y))
		shape.append_array(rim.slice(quarter,quarter+half))
		shape.append(rect.position)
	var tones := PackedColorArray()
	for point in shape:
		var progress := inverse_lerp(rect.position.y,rect.end.y,point.y)
		tones.append(Color(ink,lerpf(start,end,progress)))
	s.canvas.draw_polygon(shape,tones)
