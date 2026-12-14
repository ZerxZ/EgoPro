extends RefCounted
## 全身图共用连续画面。印效果时上移画面中心，文字背后逐渐加深底色。
const Contour := preload("card_contour.gd")
const Arrows := preload("link_arrows.gd")
const Pendulum := preload("pendulum.gd")
const Sheet := preload("card_sheet.gd")
const Legend := preload("card_legend.gd")
const Band := preload("card_rules_band.gd")
const ART := Rect2(6,70,488,488)
const Spread := preload("art_spread.gd")

static func paint(s: Sheet, rules: bool) -> void:
	var boundary := Band.boundary(s)
	var art := Rect2(6,56,488,minf(474,boundary)) if rules else ART
	Spread.paint(s,art,boundary if rules else art.end.y)
	var arrows := Rect2(22,81,456,boundary-81) if rules else art.grow(-14)
	Arrows.paint(s,arrows)
	var edge := s.accent.lightened(0.69 if s.dark else 0.50)
	border(s,7)
	var area := Rect2(Vector2.ZERO,Sheet.SIZE)
	Contour.stroke(s.canvas,Contour.outline(area.grow(-7),21),edge,1.4)
	Legend.heading(s,Color.WHITE)
	if rules: Band.paint(s,boundary,edge)
	else: _caption(s,edge)

static func border(s: Sheet, width: float) -> void:
	var border := Contour.outline(Rect2(Vector2.ZERO,Sheet.SIZE).grow(-width*0.5),25)
	var colors := PackedColorArray()
	for p in border:
		colors.append(s.accent.lerp(s.lower,smoothstep(230,540,p.y)))
	s.canvas.draw_polyline_colors(border+PackedVector2Array([border[0]]),colors+PackedColorArray([colors[0]]),width,true)

static func _caption(s: Sheet, edge: Color) -> void:
	var support := s.frame in ["spell","trap"]
	var y := 604 if support else (569 if s.pendulum else 579)
	Legend.caption(s,y,edge,24)
	Pendulum.scales(s,y,52,19)
	if not support: Legend.figures(s,623,45,Color.WHITE,edge if s.frame=="link" else s.spark)
