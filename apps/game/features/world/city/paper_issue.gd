extends Control

## 纸船社的双色套印封面。内页用同一把尺绘制两位作者接力完成的图案。
const INK := Color("183356")
const PAPER := Color("fff3d6")
const GOLD := Color("ffcb69")
const CORAL := Color("ef705e")
const WATER := Color("44b8bc")
const SKY := Color("9ae0d7")
var _topic: String
var _title: String
var _caption: String
var _inside := false
var _words: Dictionary

func setup(words: Dictionary, topic: String, inside := false) -> void:
	_words = words
	configure(topic,inside,words["club.inside."+topic] if inside else words["life.tab.club"],
		words["club.colophon" if inside else "club.volume"])

func configure(topic: String, inside: bool, title: String, caption: String) -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	_topic = topic
	_inside = inside
	_title = title
	_caption = caption
	queue_redraw()

func open_spread() -> void:
	setup(_words,_topic,true)

func _draw() -> void:
	var scale_by := minf(size.x/264,size.y/336)
	if scale_by <= 0 or not _topic: return
	draw_set_transform((size-Vector2(264,336)*scale_by)/2,0,Vector2.ONE*scale_by)
	draw_rect(Rect2(10,8,252,326),Color(0,0,.12))
	draw_rect(Rect2(6,5,252,325),INK)
	draw_rect(Rect2(7,6,249,322),PAPER)
	draw_rect(Rect2(3,2,252,323),PAPER)
	draw_rect(Rect2(3,2,252,323),INK,false,1.5)
	draw_line(Vector2(17,3),Vector2(17,325),INK,1)
	for y in [57,157,257]:
		draw_line(Vector2(10,y),Vector2(10,y+13),INK,3)
	var field := Rect2(27,14,217,264)
	draw_rect(field,INK)
	for dot in [Vector2(48,72),Vector2(203,109),Vector2(172,88),Vector2(99,149),Vector2(62,173),Vector2(215,195)]:
		draw_circle(dot,1.6,PAPER)
	for star in [Vector2(81,99),Vector2(195,153),Vector2(55,128)]:
		_shape([star+Vector2.UP*8,star+Vector2(2,-2),star+Vector2.RIGHT*6,star+Vector2(2,2),star+Vector2.DOWN*8,star+Vector2(-2,2),star+Vector2.LEFT*6,star+Vector2(-2,-2)],GOLD)
	var font := get_theme_default_font()
	draw_string(font,Vector2(29,58),_title,HORIZONTAL_ALIGNMENT_CENTER,214,29,PAPER)
	draw_line(Vector2(85,71),Vector2(185,71),GOLD,1.5)
	if _inside: _spread()
	else: _cover()
	draw_circle(Vector2(43,301),11,CORAL)
	draw_line(Vector2(38,301),Vector2(48,301),PAPER,2)
	draw_string(font,Vector2(56,308),_caption,HORIZONTAL_ALIGNMENT_CENTER,185,18,INK)

func _shape(points: PackedVector2Array, tint: Color) -> void:
	draw_colored_polygon(points,tint)

func _wave(top: float, phase: float, tint: Color) -> void:
	var pts := PackedVector2Array([Vector2(27,278)])
	for x in range(27,245):
		pts.append(Vector2(x,top+sin(x*.041+phase)*7))
	pts.append(Vector2(244,278))
	_shape(pts,tint)

func _cover() -> void:
	var tint: Color = {"art":CORAL,"play":GOLD,"voice":SKY}[_topic]
	draw_circle(Vector2(139,145),49,tint,true,-1,true)
	draw_arc(Vector2(139,145),55,0,TAU,90,tint,1.5,true)
	_wave(194,.4,SKY)
	_wave(204,2.4,WATER)
	_shape([Vector2(92,197),Vector2(146,139),Vector2(181,190)],PAPER)
	_shape([Vector2(146,139),Vector2(151,194),Vector2(181,190)],GOLD)
	_shape([Vector2(48,178),Vector2(139,205),Vector2(224,175),Vector2(183,225),Vector2(89,225)],PAPER)
	_shape([Vector2(48,178),Vector2(139,205),Vector2(89,225)],GOLD)
	_shape([Vector2(224,175),Vector2(139,205),Vector2(183,225)],CORAL)
	_wave(222,0,INK)
	for y in range(236,270,8):
		var length := (272-y)*.9
		draw_line(Vector2(139-length,y),Vector2(139+length,y),tint,2.5)

func _spread() -> void:
	match _topic:
		"art":
			_wave(171,.3,SKY)
			_wave(191,2.2,WATER)
			for i in range(2):
				var x := 74+i*119
				draw_rect(Rect2(x-8,137,16,41),PAPER)
				draw_rect(Rect2(x-8,150,16,9),CORAL)
				draw_rect(Rect2(x-9,122,18,15),GOLD)
				_shape([Vector2(x-14,122),Vector2(x,109),Vector2(x+14,122)],CORAL)
			draw_dashed_line(Vector2(134,82),Vector2(134,269),PAPER,2,5)
			draw_arc(Vector2(138,191),41,0,PI,44,PAPER,2.5,true)
		"play":
			for i in range(2):
				var x := 56+i*87
				draw_rect(Rect2(x,115,70,102),PAPER)
				draw_rect(Rect2(x+5,120,60,92),WATER if i else CORAL)
				draw_circle(Vector2(x+35,166),19,INK)
				for k in range(i+1):
					draw_circle(Vector2(x+35-i*6+k*12,166),4,GOLD)
			draw_line(Vector2(92,236),Vector2(178,236),GOLD,3)
			_shape([Vector2(168,228),Vector2(183,236),Vector2(168,244)],GOLD)
		"voice":
			draw_line(Vector2(39,171),Vector2(233,171),PAPER,1)
			for i in range(32):
				if i in range(12,21): continue
				var extent := 6+absf(sin(i*.78)*cos(i*.31))*54
				draw_line(Vector2(43+i*6,171-extent),Vector2(43+i*6,171+extent),CORAL if i < 12 else SKY,3)
			draw_arc(Vector2(139,171),21,0,TAU,40,GOLD,2,true)
			for x in [135,143]: draw_line(Vector2(x,163),Vector2(x,179),GOLD,4)
