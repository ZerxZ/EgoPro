extends RefCounted
## RD 小卡共用一套攻守位置。带效版的完整卡文留给大卡，场上只显示即时攻守。
const Sheet := preload("card_sheet.gd")
const Full := preload("print_full.gd")
const Art := preload("art_window.gd")
const Star := preload("star_mark.gd")
const Arrows := preload("link_arrows.gd")
const Pendulum := preload("pendulum.gd")
const Legend := preload("rd_legend.gd")


static func paint(s: Sheet, framed: bool, board: bool, figure: Texture2D, border: float, caption: bool) -> void:
	var stats := caption and not board
	var width := border*Sheet.SIZE.x/s.bounds.size.x
	var edge := clampf(width,12,17) if stats else clampf(width,16,40)
	_artwork(s,framed,figure,stats)
	if stats:
		_heading(s,framed)
		_foot(s)
	if board:
		Star.badge(s,Vector2(103,598),78)
		s.speed_icon(Vector2(102,598),69)
	if stats or board:
		s.crest(Vector2(426,75),52 if stats else 56)
	Full.border(s,edge)
	Pendulum.scales(s,425 if stats or board else 509,80,54 if stats else 64)
	if s.frame!="link": return
	if board:
		s.canvas.draw_set_transform(Vector2.ZERO)
		Arrows.field(s.canvas,Rect2(Vector2.ZERO,s.canvas.size),s.data.link_markers,s.data.get("opponent",false))
	else:
		Arrows.paint(s,Rect2(19,122,462,449) if stats else Rect2(31,35,438,630),true)


static func _artwork(s: Sheet, framed: bool, figure: Texture2D, stats: bool) -> void:
	if framed:
		s.gradient(Rect2(Vector2.ZERO,Sheet.SIZE),s.accent,s.accent,s.lower,s.lower)
		var margin := 20 if stats else 34
		var window := Rect2(margin,17,500-margin*2,666)
		s.canvas.draw_rect(window,Sheet.NIGHT)
		Art.paint(s,window.grow(-5))
	elif figure:
		var aura := Color(s.data.full_art.aura)
		var night := Sheet.NIGHT.lerp(aura,0.12)
		s.gradient(Rect2(Vector2.ZERO,Sheet.SIZE),night,night,aura.darkened(0.42),night)
		var area := Rect2(14,86,472,497) if stats else Rect2(14,14,472,672)
		var src := figure.get_size()
		var extent := src*minf(area.size.x/src.x,area.size.y/src.y)
		s.canvas.draw_texture_rect(figure,Rect2(area.get_center()-extent*0.5,extent),false)
	elif stats:
		Full.Spread.paint(s,Full.ART,586)
	else:
		Art.paint(s,Rect2(5,105,490,490),true)


static func _heading(s: Sheet, framed: bool) -> void:
	if framed:
		var upper := s.accent.lightened(0.14)
		s.canvas.draw_polygon([Vector2(8,8),Vector2(492,8),Vector2(492,137),
			Vector2(396,137),Vector2(351,95),Vector2(8,95)],
			[upper,s.accent,s.accent,s.accent,upper,s.accent])
		s.canvas.draw_polyline([Vector2(20,95),Vector2(351,95),Vector2(396,137),Vector2(480,137)],Legend.INK,6,true)
	var name: String = s.data.name
	var title := name.get_slice(" · ",name.get_slice_count(" · ")-1)
	var ink := Legend.INK if framed and not s.dark else Color.WHITE
	s.band(title,Rect2(27,14,337,79),62,ink,HORIZONTAL_ALIGNMENT_LEFT,s.heading)


static func _foot(s: Sheet) -> void:
	# 读数和卡种共用画面下沿的渐暗区，保留插画直至卡边。
	var clear := Color(Sheet.NIGHT,0)
	s.gradient(Rect2(18,470,464,212),clear,clear,Sheet.NIGHT,Sheet.NIGHT)
	if s.frame in ["spell","trap"]:
		s.speed_icon(Vector2(74,633),46)
		var left := 126 if s.data.get("quick",false) else 25
		s.band(s.data.class_text,Rect2(left,582,475-left,98),70,Color.WHITE)
		return
	var link := s.frame=="link"
	var first := 22 if link else 128
	var cell := (478-first)*0.5
	var digits: Font = s.canvas.get_tree().root.get_meta("card_numbers",s.emphasis)
	for i in 2:
		var x := first+cell*i
		var hue := Legend.ATK if i==0 else Legend.DEF
		var panel := Rect2(x,581,cell,96)
		var glow := Color(hue,0.67)
		var fade := Color(hue,0)
		s.gradient(panel,glow,Color(hue,0.27),fade,fade)
		s.gradient(Rect2(x,581,cell,9),hue,Color(hue,0.66),Color(hue,0.66),hue)
		var value: int = s.data.atk if i==0 else s.data.def
		var text := "?" if value<0 else str(value)
		if link and i==1: text = s.data.level_text
		s.band(text,panel.grow(-9),79,Color.WHITE,HORIZONTAL_ALIGNMENT_CENTER,digits)
	Star.badge(s,Vector2(76,620),53)
