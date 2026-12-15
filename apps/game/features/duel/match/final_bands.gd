extends Control
## 限定在牌桌左右侧，不遮挡手牌、战报和 LP。两侧反向滑入，倒带时直接按进度定位。
var _bands: Array[Label] = []

func setup(words: String, heading: Font) -> void:
	mouse_filter = MOUSE_FILTER_IGNORE
	var face := heading.duplicate() as FontVariation
	face.spacing_glyph = 2
	for side in [-1,1]:
		var band := Label.new()
		band.mouse_filter = MOUSE_FILTER_IGNORE
		band.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		band.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
		band.add_theme_font_override("font",face)
		band.add_theme_color_override("font_color",Color("221726"))
		var fill := StyleBoxFlat.new()
		fill.bg_color = Color("ffda40")
		fill.border_color = Color("fff5be")
		fill.border_width_bottom = 2
		fill.border_width_top = 2
		fill.skew = Vector2(-.24,0)
		fill.shadow_color = Color(1.,.51,.06,.65)
		fill.shadow_size = 12
		band.add_theme_stylebox_override("normal",fill)
		band.rotation = side*PI*.5
		band.text = "›››   "+words+"   /   FINAL BLOW   ›››"
		band.clip_text = true
		add_child(band)
		_bands.append(band)

func sample(court: Rect2, t: float) -> void:
	var enter := 1.-pow(1.-clampf(t/.065,0.,1.),3.)
	var fade := smoothstep(.49,.65,t)
	var height := minf(court.size.y*.76,court.size.x*.85)
	var width := clampf(height*.082,22.,49.)
	visible = t>0. and fade<1.
	if not visible: return
	var alarm := preload("strike_clock.gd").alert(t)
	modulate.a = (1.-fade)*enter
	for i in 2:
		var side := -1. if i==0 else 1.
		var band := _bands[i]
		var fill := band.get_theme_stylebox("normal") as StyleBoxFlat
		fill.bg_color = Color("ffda40").lerp(Color("ff8545"),alarm)
		fill.shadow_color = Color(1.,.51,.06,.65).lerp(Color("ff3024"),alarm)
		fill.shadow_size = int(12.+alarm*16.)
		var point := court.get_center()
		point.x += side*(court.size.x*.47-width*.5+width*(1.-enter+fade)*1.6)
		point.y += side*height*((enter-1.)*.36+.09*(t-.24)+fade*.26)
		var font := band.get_theme_font("font")
		var base := int(width*.58)
		var measured := font.get_string_size(band.text,HORIZONTAL_ALIGNMENT_LEFT,-1,base).x
		band.add_theme_font_size_override("font_size",mini(base,int(base*height*.92/measured)))
		band.size = Vector2(height,width)
		band.pivot_offset = band.size*.5
		band.position = point-band.pivot_offset
