extends RefCounted
## 说明区和插画共用一层底色。条件退后一级，主要效果留出固定行间距。
const Sheet := preload("card_sheet.gd")
const Excerpt := preload("card_excerpt.gd")
const Layout := preload("effect_layout.gd")
const SUBTLE := Color("cdddec")
const BODY := Color("f5f9ff")
const ACTIVE := Color("ffe198")
const PAPER_INK := Color("1b2537")
const PAPER_NOTES := Color("3c4656")
const PAPER_USED := Color("713300")

static func paint(s: Sheet, y: float, bottom: float, rd := false, paper := false) -> void:
	var secondary := PAPER_NOTES if paper else SUBTLE
	var emphasis := PAPER_USED if paper else ACTIVE
	var body := PAPER_INK if paper else BODY
	y = _notes(s,y,secondary,paper)
	# RD 使用由内容层组装的条件和效果标签，序号与实战中的发动记录仍按同一组索引。
	var effects: PackedStringArray = s.data.get("effects" if rd else "printed",PackedStringArray())
	if effects.is_empty():
		if s.data.get("description","").is_empty(): return
		effects.append(s.data.description)
	var blocks := Layout.fit(effects,s.print_face,s.emphasis,bottom-y)
	var height := Layout.measure(blocks)
	var scale := minf(1,(bottom-y)/maxf(1,height))
	y += maxf(0,(bottom-y-height*scale)*0.38)
	for i in blocks.size():
		var block: Layout = blocks[i]
		var line := block.height*scale
		var used := s.active.has(i)
		if used: _glow(s,y,line)
		var at := Vector2(68,y)
		var first := block.condition if block.condition else block.outcome
		if s.data.get("numbered",true) and (not rd or effects.size()>1 or used):
			_mark(s,i,Vector2(45,y+first.get_line_size(0).y*scale*0.5),used,paper)
		else: at.x = 37
		if block.condition:
			s.print_lines(block.condition,at,scale,emphasis if used else secondary)
			at.y += (block.condition.get_size().y+3)*scale
		s.print_lines(block.outcome,at,scale,emphasis if used else body)
		y += line + Layout.GAP*scale

static func _notes(s: Sheet, y: float, secondary: Color, paper: bool) -> float:
	var material: String = s.data.get("materials","")
	var limit: String = s.data.get("local_note",s.data.get("restriction",""))
	if material.is_empty() and limit.is_empty(): return y
	var hue := s.lower.darkened(0.64) if paper else s.lower.lightened(0.72)
	var a := s.print_face.get_string_size(material,HORIZONTAL_ALIGNMENT_LEFT,-1,16).x
	var b := s.print_face.get_string_size(limit,HORIZONTAL_ALIGNMENT_LEFT,-1,16).x
	if a+b+14 <= 428 and not limit.contains("\n"):
		s.band(material,Rect2(36,y,428,20),16,hue,HORIZONTAL_ALIGNMENT_LEFT,s.print_face)
		var align := HORIZONTAL_ALIGNMENT_LEFT if material.is_empty() else HORIZONTAL_ALIGNMENT_RIGHT
		s.band(limit,Rect2(36,y,428,20),16,secondary,align,s.print_face)
	else:
		if not material.is_empty():
			s.print_lines(Excerpt.fit(material,s.print_face,16,428,1),Vector2(36,y),1,hue)
			if not limit.is_empty(): y += 22
		if not limit.is_empty():
			s.print_lines(Excerpt.fit(limit,s.print_face,16,428,1),Vector2(36,y),1,secondary)
	s.canvas.draw_line(Vector2(36,y+27),Vector2(464,y+27),Color(secondary,0.28),1,true)
	return y+37

static func _glow(s: Sheet, y: float, height: float) -> void:
	var start := Color("f5a32450")
	var end := Color("f5a32408")
	s.gradient(Rect2(24,y-4,452,height+8),start,end,end,start)

static func _mark(s: Sheet, index: int, pos: Vector2, used: bool, paper: bool) -> void:
	if used:
		s.canvas.draw_circle(pos,11,Color("ffba41") if paper else ACTIVE,true,-1,true)
		s.canvas.draw_polyline([pos+Vector2(-6,0),pos+Vector2(-1,5),pos+Vector2(6,-5)],Sheet.NIGHT,2.6,true)
	else:
		var tint := s.lower.darkened(0.60) if paper else s.lower.lightened(0.62)
		s.canvas.draw_circle(pos,10.5,tint,false,1.3,true)
		s.band(str(index+1),Rect2(pos-Vector2(8,10),Vector2(16,20)),16,tint)
