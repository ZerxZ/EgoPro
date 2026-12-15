extends RefCounted
## 与大卡共用全幅画窗和双色轮廓。牌盘以认图为主，手牌保留读得清的卡名和数值。
const Sheet := preload("card_sheet.gd")
const Full := preload("print_full.gd")
const ArtWindow := preload("art_window.gd")
const Compact := preload("print_compact.gd")
const Arrows := preload("link_arrows.gd")
const Star := preload("star_mark.gd")
const Pendulum := preload("pendulum.gd")

static func paint(s: Sheet, board: bool, figure: Texture2D, border: float, show_caption: bool) -> void:
	var caption := show_caption and not board and s.bounds.size.x >= 90
	if figure:
		var aura := Color(s.data.full_art.aura)
		var ink := Sheet.NIGHT.lerp(aura,0.12)
		s.gradient(Rect2(Vector2.ZERO,Sheet.SIZE),ink,ink,aura.darkened(0.42),ink)
		var box := Rect2(12,86,476,510) if caption else Rect2(12,12,476,676)
		var src := figure.get_size()
		var extent := src*minf(box.size.x/src.x,box.size.y/src.y)
		s.canvas.draw_texture_rect(figure,Rect2(box.get_center()-extent*0.5,extent),false)
	elif caption:
		Full.Spread.paint(s,Full.ART,586)
	else:
		ArtWindow.paint(s,Rect2(5,105,490,490),true)
	# 色框按控件宽度折算到印刷画布。窄格最多占单侧 8%，有卡名时避开文字。
	var width := border*Sheet.SIZE.x/s.bounds.size.x
	Full.border(s,clampf(width,10,15) if caption else clampf(width,15,40))
	if caption:
		var title: String = s.data.name
		title = title.get_slice(" · ",title.get_slice_count(" · ")-1)
		s.band(title,Rect2(22,9,456,76),62,Color.WHITE)
		s.band(Compact.stat_line(s),Rect2(22,587,456,96),76,Color.WHITE)
		Star.badge(s,Vector2(76,149),54)
		s.speed_icon(Vector2(76,149),52)
		if s.frame != "link": s.crest(Vector2(427,149),52)
	elif board:
		Star.badge(s,Vector2(104,105),80)
		s.speed_icon(Vector2(98,100),70)
	Pendulum.scales(s,395 if caption else 510,78,52 if caption else 64)
	if not board:
		Arrows.paint(s,Rect2(16,87,468,494),true)
	elif s.frame == "link":
		s.canvas.draw_set_transform(Vector2.ZERO)
		Arrows.field(s.canvas,Rect2(Vector2.ZERO,s.canvas.size),s.data.link_markers,s.data.get("opponent",false))
