extends Control
## 纪念卡只复用卡面排版，不伪造卡密、攻守或可发动效果。
const Sheet := preload("../card_sheet.gd")
const Legend := preload("../card_legend.gd")
const Contour := preload("../card_contour.gd")
const Excerpt := preload("../card_excerpt.gd")
const Band := preload("../card_rules_band.gd")
const Imprint := preload("../imprint.gd")
const Styles := preload("../card_styles.gd")
const RDPrint := preload("../rd_print.gd")
const CardTexture := preload("../card_texture.gd")
const INK := Color("061125")
var _person: Dictionary
var _print: Dictionary
var _card: Dictionary
var _portrait: Texture2D
var _monster := false
var _mode := "framed"
var _active := PackedInt32Array()


static func art_end(monster: bool, mode: String, card: Dictionary) -> float:
	if not monster: return 430.
	if Styles.is_rd(mode): return RDPrint.boundary(card,Styles.base(mode))-44.0
	if mode == "full": return 560.
	if mode == "full_rules": return 370.
	return 340.


func setup(person: Dictionary, text: Dictionary, monster: bool, mode: String) -> void:
	size = Sheet.SIZE
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	_person = person
	_print = person.keepsake
	_mode = mode
	if mode=="rd_framed":
		_portrait = CardTexture.read(person.monster.art)
	elif mode == "framed":
		_portrait = load(person.portrait)
	else:
		texture_filter = CanvasItem.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
		_portrait = CardTexture.read(person.monster.full_art.portrait)
	_monster = monster
	if monster:
		_card = person.monster
		return
	var style: String = text["design." + _print.motif]
	_card = {"name": person.name, "level": _print.stars, "frame": _print.motif,
		"attribute": _print.element, "attribute_text": text["design.attr." + str(_print.element)],
		"class_text": text["album.type"].format({"lineage": _print.lineage, "style": style})}


func highlight(active: PackedInt32Array) -> void:
	if active == _active: return
	_active = active
	queue_redraw()


func _draw() -> void:
	var s := Sheet.new(self, _card, _portrait, null)
	if not _monster:
		s.heading = get_tree().root.get_meta("album_title",s.heading)
		s.body = get_tree().root.get_meta("album_inscription",s.body)
	var tint := Color(_print.aura).lightened(.38)
	s.active = _active
	var bottom := art_end(_monster,_mode,_card)
	if _monster and Styles.is_rd(_mode):
		var layout := Styles.base(_mode)
		if layout!="framed": _full_body(bottom)
		RDPrint.paint(s,layout,layout!="framed")
		Imprint.paint(s)
		return
	if _mode == "framed":
		_picture(s, bottom)
	else:
		_full_body(bottom)
	_frame(s, tint)
	Legend.heading(s, Color.WHITE)
	if _monster:
		if _mode == "full":
			Legend.caption(s, 579, tint, 24)
			Legend.figures(s, 623, 45, Color.WHITE, s.spark)
		else:
			Band.paint(s, bottom + 2, tint)
		Imprint.paint(s)
		return
	Legend.caption(s, 448, tint, 26)
	s.band(_person.role, Rect2(36, 473, 428, 36), 23, tint, HORIZONTAL_ALIGNMENT_CENTER, s.print_face)
	_quote(s)
	draw_line(Vector2(32, 637), Vector2(468, 637), Color(tint,.45), 1.25, true)
	s.band(_person.family,Rect2(34,649,120,28),18,tint,HORIZONTAL_ALIGNMENT_LEFT,s.print_face)
	s.band(_print.credit,Rect2(156,649,188,28),15,Color("d4e5f6"))
	s.band(_print.edition,Rect2(350,649,116,28),19,Color.WHITE,HORIZONTAL_ALIGNMENT_RIGHT)


func _quote(s: Sheet) -> void:
	var lines: PackedStringArray = _print.inscription.split("\n", false)
	if lines.size() == 2:
		for i in 2:
			s.band(lines[i], Rect2(46,540 + i * 36,408,32),23,Color.WHITE,HORIZONTAL_ALIGNMENT_CENTER,s.body)
	else:
		var quote := Excerpt.fit(_print.inscription, s.body, 23, 392, 3)
		quote.alignment = HORIZONTAL_ALIGNMENT_CENTER
		s.print_lines(quote, Vector2(54, 574 - quote.get_size().y * .5), 1., Color.WHITE)


func _full_body(bottom: float) -> void:
	# 全身层等比放进标题和图注之间，不沿用头像的裁切或暗角。
	var box := Rect2(18, 64, 464, bottom - 72)
	var src := _portrait.get_size()
	var extent := src * minf(box.size.x / src.x, box.size.y / src.y)
	draw_texture_rect(_portrait, Rect2(box.get_center() - extent * .5, extent), false)


func _picture(s: Sheet, bottom: float) -> void:
	if not _portrait: return
	# 按原图上部取景，先用横向锚点居中，再夹紧到有效源区域。
	var source := _portrait.get_size()
	var dst := Rect2(8, 80, 484, bottom-80)
	var factor := maxf(dst.size.x / source.x, dst.size.y / (source.y * .333))
	var crop := dst.size / factor
	var x := clampf(source.x * _print.focus_x * .01 - crop.x * .5, 0, source.x - crop.x)
	draw_texture_rect_region(_portrait, dst, Rect2(Vector2(x, 0), crop))
	var step := 4 if _monster else 7
	for i in 12:
		var a := Color(INK, smoothstep(0, 12, i))
		var b := Color(INK, smoothstep(0, 12, i + 1))
		s.gradient(Rect2(7, bottom + (i-12) * step, 486, step), a, a, b, b)


func _frame(s: Sheet, tint: Color) -> void:
	var rect := Rect2(Vector2.ZERO, Sheet.SIZE)
	var path := Contour.outline(rect.grow(-4), 22)
	var tones := PackedColorArray()
	for p in path:
		var shine := .5 + .5 * sin(p.x * .018 + p.y * .011)
		tones.append(s.accent.lerp(tint, .36).lerp(Color.WHITE, shine * .76))
	draw_polyline_colors(path + PackedVector2Array([path[0]]), tones + PackedColorArray([tones[0]]), 7, true)
	Contour.stroke(self, Contour.outline(rect.grow(-9), 18), Color(tint,.62), 1.2)
	if _monster: return
	for side in [-1,1]:
		var inner := Vector2(250 + side * 33,520)
		draw_line(inner, inner + Vector2(66*side,0), Color(tint,.42), 1.0, true)
		var mid := Vector2(250 + side * 17,520)
		draw_colored_polygon([mid + Vector2.UP*3, mid + Vector2.RIGHT*4,
			mid + Vector2.DOWN*3, mid + Vector2.LEFT*4], tint)
	draw_colored_polygon([Vector2(250,512),Vector2(256,520),Vector2(250,528),Vector2(244,520)],s.accent)
	draw_colored_polygon([Vector2(250,512),Vector2(250,523),Vector2(244,520)],Color.WHITE)
