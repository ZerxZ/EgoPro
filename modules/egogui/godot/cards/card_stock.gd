extends RefCounted
## 所有卡面共享纸纹。纹理只生成一次，卡名、插画和说明在纸纹之上独立排版。
const Sheet := preload("card_sheet.gd")
const ArtWindow := preload("art_window.gd")
const Contour := preload("card_contour.gd")
static var _texture: ImageTexture

static func grain() -> ImageTexture:
	if not _texture:
		var noise := FastNoiseLite.new()
		noise.seed = 1523
		noise.frequency = 0.038
		noise.noise_type = FastNoiseLite.TYPE_SIMPLEX_SMOOTH
		noise.fractal_octaves = 5
		noise.fractal_gain = 0.64
		_texture = ImageTexture.create_from_image(noise.get_image(500,700))
	return _texture

static func paper(s: Sheet) -> void:
	var area := Rect2(Vector2.ZERO,Sheet.SIZE)
	var outer := Contour.outline(area.grow(-1),27)
	s.canvas.draw_colored_polygon(outer,Sheet.NIGHT)
	Contour.stroke(s.canvas,outer,s.accent.lightened(0.24),1.6)
	var inner := area.grow(-8)
	var page := Contour.outline(inner,21)
	var tones := PackedColorArray()
	for point in page:
		var ratio := (point-inner.position)/inner.size
		var base := s.accent.lerp(s.lower,ratio.y)
		tones.append(base.darkened(0.14).lerp(base.lightened(0.18),absf(ratio.y-ratio.x)))
	s.canvas.draw_polygon(page,tones)
	Contour.textured(s.canvas,inner,21,grain(),Color(1,1,1,0.065 if s.dark else 0.14))
	Contour.stroke(s.canvas,page,s.accent.lightened(0.48),1.4)
	if s.frame=="rank":
		for i in 112:
			var p := Vector2(18+(i*113)%464,18+(i*i*73+i*19)%662)
			var direction := p-Vector2(250,349)
			s.canvas.draw_line(p,p+direction*(0.01+i%4*0.008),Color(s.spark,0.64),1.25,true)
	if s.frame=="link":
		for y in range(46,662,47):
			for x in [36,464]:
				var c := Vector2(x,y)
				var corners := PackedVector2Array()
				for i in 7: corners.append(c + Vector2.UP.rotated(TAU*i/6.0)*23)
				s.canvas.draw_polyline(corners,Color("62caff5a"),1.5,true)

static func art(s: Sheet, rect: Rect2, ink: Color) -> void:
	# 画窗和图注共享整块衬底，只有最外侧一条轮廓。
	var bed := Contour.outline(Rect2(17,rect.position.y-5,466,693-rect.position.y),19)
	s.canvas.draw_colored_polygon(bed,Sheet.NIGHT)
	Contour.stroke(s.canvas,bed,s.accent.lightened(0.55),1.6)
	ArtWindow.paint(s,rect)
	# 从画窗末端逐渐收光，图注、数值和卡文落在同一片有色底上。
	var clear := Color(ink,0)
	var mid := Color(ink,0.36)
	var x := rect.position.x
	var w := rect.size.x
	s.gradient(Rect2(x,rect.end.y-62,w,36),clear,clear,mid,mid)
	s.gradient(Rect2(x,rect.end.y-26,w,26),mid,mid,ink,ink)
	var tint := Color(s.lower,0.07)
	var transition := rect.end.y+107
	s.gradient(Rect2(x,rect.end.y,w,650-rect.end.y),ink,ink,clear,clear)
	s.gradient(Rect2(x,rect.end.y-20,w,127),Color(tint,0),Color(tint,0),tint,tint)
	s.gradient(Rect2(x,transition,w,650-transition),tint,tint,Color(tint,0),Color(tint,0))
