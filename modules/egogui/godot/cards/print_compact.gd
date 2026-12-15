extends RefCounted

const Arrows := preload("link_arrows.gd")
const Pendulum := preload("pendulum.gd")
const Sheet := preload("card_sheet.gd")

const Star := preload("star_mark.gd")

## 手牌与场上缩略图优先保证卡名和数值。看全文时使用检视器。
static func paint(s: Sheet) -> void:
	var accent := s.accent
	var metal := accent.darkened(0.65)
	var narrow := s.bounds.size.x < 86
	var margin := 28
	s.gradient(Rect2(Vector2.ZERO, Sheet.SIZE), accent, accent, s.lower, s.lower)
	s.rim(Rect2(Vector2.ZERO, Sheet.SIZE), metal, 6.0)
	var head := Rect2(margin, 13, 500 - margin * 2, 98)
	var foot := Rect2(margin, 587, 500 - margin * 2, 100)
	s.canvas.draw_rect(head, accent)
	s.canvas.draw_rect(foot, s.lower if s.pendulum else Sheet.NIGHT.lerp(s.lower, 0.19))
	var art_y := 111
	s.foil_edge(Rect2(margin-9,art_y-8,518-margin*2,595-art_y),Color("46516a"))
	s.illustration(Rect2(margin, art_y, 500 - margin * 2, 587-art_y))
	Arrows.paint(s,Rect2(margin,art_y,500-margin*2,587-art_y),true)
	Pendulum.scales(s,509,77,52)
	Star.badge(s,Vector2(89,182),64)
	if s.frame != "link" and (not narrow or s.frame in ["spell","trap"]):
		s.crest(Vector2(409,182),64)
	s.speed_icon(Vector2(90,180),55)
	var title: String = s.data.name
	title = title.get_slice(" · ", title.get_slice_count(" · ") - 1)
	s.band(title,head.grow(-12),72,Sheet.PAPER if s.dark else Sheet.NIGHT)
	s.band(stat_line(s,narrow), foot.grow(-5), 86, Sheet.NIGHT if s.pendulum else Color.WHITE)

static func stat_line(s: Sheet, narrow := false) -> String:
	var attack := "?" if s.data.get("atk",0)<0 else str(s.data.get("atk",0))
	if s.frame == "link":
		return "%s / L%d" % [attack,s.data.level]
	if s.data.get("level", 0) > 0:
		return attack if narrow else attack+" / "+("?" if s.data.def<0 else str(s.data.def))
	return s.data.get("class_text",s.data.get("stats",""))


## 场面另有实时攻守，不能用印刷数值覆盖效果结算值。
static func field(s: Sheet, zone: Rect2, opposite: bool) -> void:
	var area := Rect2(Vector2.ZERO,Sheet.SIZE)
	s.gradient(area,s.accent,s.accent,s.lower,s.lower)
	s.rim(area,s.accent.lightened(0.35),9)
	s.illustration(Rect2(24,35,452,635))
	Pendulum.scales(s,542,89,67)
	if s.frame in ["spell","trap","link"]:
		s.canvas.draw_rect(Rect2(13,10,474,100),s.accent)
		s.speed_icon(Vector2(79,98),64)
		s.band(s.data.attribute_text if s.frame!="link" else "LINK "+str(s.data.level),
			Rect2(15,4,470,96),76,Color.WHITE if s.dark else Sheet.NIGHT)
	else:
		Star.badge(s,Vector2(113,119),93)
	if s.frame == "link":
		s.canvas.draw_set_transform(Vector2.ZERO)
		Arrows.field(s.canvas,zone,s.data.link_markers,opposite)

static func back(s: Sheet) -> void:
	var base := Rect2(Vector2.ZERO, Sheet.SIZE)
	var ink := Color("8acadf")
	s.canvas.draw_rect(base, Color("0d243e"))
	if s.trim:
		s.canvas.draw_texture_rect(s.trim, base, false)
		return
	s.rim(base.grow(-9), ink, 7)
	s.rim(base.grow(-32), Color("42749b"), 3)
	var center := base.get_center()
	for i in 3:
		var arm := Vector2(0, 88 + i * 56)
		var across := arm.orthogonal() * 0.68
		s.canvas.draw_polyline([center + arm, center + across, center - arm, center - across,
			center + arm], Color(ink, 1.0 - i * 0.26), 6, true)
	s.canvas.draw_circle(center, 22, ink)
