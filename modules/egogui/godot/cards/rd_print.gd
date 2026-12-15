extends RefCounted
## RD 卡框从同一张底纸开出画窗和卡文区。全身图沿用同一读数位置，取消纸面。
const Sheet := preload("card_sheet.gd")
const Art := preload("art_window.gd")
const Arrows := preload("link_arrows.gd")
const Stock := preload("card_stock.gd")
const Contour := preload("card_contour.gd")
const Full := preload("print_full.gd")
const Legend := preload("rd_legend.gd")
const Rules := preload("printed_effects.gd")
const Pendulum := preload("pendulum.gd")
const INK := Legend.INK

static func boundary(card: Dictionary, layout: String) -> float:
	if layout=="full": return 609.0
	var count: int = card.get("effects",[]).size()
	if card.get("pendulum",false): return 340.0 if count>1 else 385.0
	if count>=3: return 379.0
	if count==2: return 409.0
	if card.get("frame","") in ["spell","trap"]: return 499.0
	return 466.0

static func paint(s: Sheet, layout: String, portrait := false) -> void:
	var framed := layout=="framed"
	var rules := layout!="full"
	var y := boundary(s.data,layout)
	if framed:
		_stock(s,y)
	else:
		if not portrait:
			var extent := Rect2(6,56,488,minf(494,y-21))
			Full.Spread.paint(s,extent,y-19)
		_foil(s)
	if s.frame not in ["spell","trap"]:
		if framed:
			# 只压低插画下沿亮度，避免横条切开插画。全幅图已有渐变。
			var clear := Color(INK,0)
			var dusk := Color(INK,0.44)
			s.gradient(Rect2(17,y-106,466,62),clear,clear,dusk,dusk)
			s.gradient(Rect2(17,y-44,466,44),dusk,dusk,INK,INK)
		Legend.figures(s,y)
	if s.frame=="link":
		# 上沿避开右上角属性徽章，下沿留给攻守栏。
		Arrows.paint(s,Rect2(19,94,462,y-146))
	Legend.heading(s,framed)
	if s.pendulum:
		if rules:
			if framed: s.canvas.draw_rect(Rect2(17,y,466,62),INK)
			Pendulum.panel(s,y+4)
			y += 62
		else:
			Pendulum.scales(s,y+15,49,21)
	if framed: _paper(s,y)
	Legend.category(s,y,framed)
	if rules: Rules.paint(s,y+38,643,true,framed)

static func _stock(s: Sheet, y: float) -> void:
	var area := Rect2(Vector2.ZERO,Sheet.SIZE)
	var outer := Contour.outline(area.grow(-1),27)
	s.canvas.draw_colored_polygon(outer,INK)
	Contour.stroke(s.canvas,outer,s.accent.lightened(0.27),1.6)
	var page := Contour.outline(area.grow(-8),21)
	_pulp(s,page)
	# 画窗从题栏下穿过。把整段上沿连同右上斜肩一次印完，纸纹坐标保持连续。
	var window := Rect2(17,54,466,y-54)
	s.canvas.draw_rect(window,INK)
	Art.paint(s,window)
	var neck := PackedVector2Array([Vector2(17,60),Vector2(395,60),Vector2(418,85),Vector2(483,85)])
	var header := page.slice(-9)+page.slice(0,9)+PackedVector2Array([Vector2(492,85)])
	for i in range(neck.size()-1,-1,-1): header.append(neck[i])
	header.append(Vector2(8,60))
	_pulp(s,header)
	s.canvas.draw_polyline(neck,INK,2.4,true)
	var light := s.accent.lightened(0.59)
	s.canvas.draw_polyline([Vector2(17,58),Vector2(396,58),Vector2(419,83),Vector2(483,83)],light,1.3,true)
	Contour.stroke(s.canvas,page,light,1.3)
	for x in [17,483]:
		s.canvas.draw_line(Vector2(x,60 if x==17 else 85),Vector2(x,686),INK,1.8,true)

static func _pulp(s: Sheet, path: PackedVector2Array) -> void:
	var tones := PackedColorArray()
	var uv := PackedVector2Array()
	for point in path:
		var ratio := point/Sheet.SIZE
		var hue := s.accent.lerp(s.lower,ratio.y)
		tones.append(hue.darkened(0.11).lerp(hue.lightened(0.22),ratio.x))
		uv.append(ratio)
	s.canvas.draw_polygon(path,tones)
	s.canvas.draw_colored_polygon(path,Color(1,1,1,0.095),uv,Stock.grain())

static func _paper(s: Sheet, y: float) -> void:
	# 卡种行露出与题栏同源的底纸，右侧直接接到浅色卡文区。
	var body := PackedVector2Array([Vector2(17,y+32),Vector2(432,y+32),Vector2(462,y),
		Vector2(483,y),Vector2(483,650),Vector2(17,650)])
	s.canvas.draw_line(Vector2(17,y),Vector2(483,y),INK,2,true)
	var uv := PackedVector2Array()
	for p in body: uv.append(p/Sheet.SIZE)
	var shade := s.lower.lightened(0.81)
	var light := s.lower.lightened(0.96)
	s.canvas.draw_polygon(body,[shade,light,light,light,shade,light])
	s.canvas.draw_colored_polygon(body,Color(1,1,1,0.08),uv,Stock.grain())
	s.canvas.draw_polyline(body.slice(0,4),s.lower.darkened(0.64),1.5,true)
	s.canvas.draw_rect(Rect2(17,650,466,36),INK)

static func _foil(s: Sheet) -> void:
	var area := Rect2(Vector2.ZERO,Sheet.SIZE)
	Full.border(s,8)
	var path := Contour.outline(area.grow(-6),19)
	var tints := PackedColorArray()
	for p in path:
		var light := 0.5+0.5*sin(p.x*0.017+p.y*0.016)
		var hue := s.accent.lerp(s.lower,smoothstep(230,540,p.y))
		tints.append(hue.darkened(0.38).lerp(hue.lightened(0.81),light))
	s.canvas.draw_polyline_colors(path+PackedVector2Array([path[0]]),tints+PackedColorArray([tints[0]]),4,true)
	Contour.stroke(s.canvas,Contour.outline(area.grow(-9),17),Color(INK,0.77),1.6)
