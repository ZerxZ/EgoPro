extends RefCounted
## 刻度和灵摆文本共享一条横栏，怪兽文字另排。色彩之外用方向和数字区分左右。
const Sheet := preload("card_sheet.gd")
const Excerpt := preload("card_excerpt.gd")
const Contour := preload("card_contour.gd")

static func panel(s: Sheet, y: float) -> void:
	var used := s.active.has(s.data.pendulum_index)
	var ink := Color("ffe29c") if used else Color("defff9")
	var glow := Color("ffac2d") if used else s.lower
	var clear := Color(glow,0)
	var edge := Color(glow,0.30)
	s.gradient(Rect2(23,y-24,454,48),clear,clear,edge,edge)
	s.gradient(Rect2(23,y+24,454,42),edge,edge,clear,clear)
	scales(s,y+27,49,22,true)
	for x in [77,423]:
		s.canvas.draw_line(Vector2(x,y+5),Vector2(x,y+49),Color("70a8a0"),1.5,true)
	if used:
		var dot := Vector2(94,y+26)
		s.canvas.draw_circle(dot,11,ink,true,-1,true)
		s.canvas.draw_polyline([dot+Vector2(-6,0),dot+Vector2(-1,5),dot+Vector2(6,-5)],Sheet.NIGHT,2.4,true)
	var line := TextParagraph.new()
	line.width = 305 if used else 330
	line.break_flags = TextServer.BREAK_MANDATORY | TextServer.BREAK_WORD_BOUND | TextServer.BREAK_ADAPTIVE
	var lines: PackedStringArray = s.data.pendulum_effect.split("\n",true,1)
	if lines.size() == 2: line.add_string(lines[0]+"\n",s.print_face,16)
	line.add_string(lines[-1],s.emphasis,18)
	if line.get_line_count()>2:
		line = Excerpt.fit(s.data.pendulum_effect,s.emphasis,17,line.width,2)
	var height := line.get_size().y
	var scale := minf(1,48/maxf(1,height))
	s.print_lines(line,Vector2(108 if used else 85,y+(54-height*scale)*0.5),scale,ink)

static func scales(s: Sheet, y: float, left: float, radius: float, integrated := false) -> void:
	if not s.pendulum: return
	for i in 2:
		var x := left if i==0 else Sheet.SIZE.x-left
		var center := Vector2(x,y)
		var hue := Color("087aff") if i==0 else Color("ed213b")
		var value: int = s.data["left_scale" if i==0 else "right_scale"]
		if not integrated:
			var plate := Rect2(center-Vector2(radius,radius*1.35),Vector2(radius*2,radius*2.7))
			Contour.fill(s.canvas,plate,radius*0.64,Color("041426d9"))
			Contour.stroke(s.canvas,Contour.outline(plate,radius*0.64),hue.lightened(0.35),radius*0.075)
		_gem(s.canvas,center-Vector2(0,radius*0.61),radius*0.78,hue,-1 if i==0 else 1)
		s.band(str(value),Rect2(x-radius*0.92,y-radius*0.12,radius*1.84,radius*1.4),
			roundi(radius*1.47),Color.WHITE)

static func _gem(canvas: Control, center: Vector2, radius: float, hue: Color, sign_x: int) -> void:
	var out := Vector2.RIGHT*sign_x*radius
	var up := Vector2.UP*radius*0.65
	var tip := center+out
	var back := center-out*0.74
	var top := center+up-out*0.20
	var bottom := center-up-out*0.20
	var middle := center-out*0.20
	var shade := hue.darkened(0.52)
	canvas.draw_polygon([back,top,tip,bottom],[shade,hue.lightened(0.55),hue,shade])
	canvas.draw_colored_polygon([top,tip,middle],hue.lightened(0.40))
	canvas.draw_colored_polygon([back,top,middle],hue)
	canvas.draw_polyline([back,top,tip,bottom,back],hue.lightened(0.72),maxf(1.6,radius*0.13),true)
	canvas.draw_polyline([back,top,tip,bottom,back],shade,maxf(1.0,radius*0.064),true)
