extends Button

const Thumbnail = preload("thumbnail.gd")
const Skylight = preload("res://generated/egogui/skin.gd")

var data: Dictionary
var zone: String
var _thumbnail := Thumbnail.new()
var _count: Label
var _shade: StyleBoxFlat
var _limit: Label
var _favorite: PanelContainer
var star: Texture2D
var _summary: Label
var _caption: Label

func setup(card: Dictionary, area: String, key: String) -> void:
	name = key
	zone = area
	button_mask = 0 # 鼠标和触屏交由手势裁决，保留键盘及手柄的原生激活。
	mouse_filter = Control.MOUSE_FILTER_PASS
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	_shade = Skylight.panel(Color.TRANSPARENT,3)
	for key_name in ["pressed","normal","hover","hover_pressed"]:
		add_theme_stylebox_override(key_name,_shade)
	var focus := Skylight.panel(Color.TRANSPARENT,3)
	focus.border_color = Color("fff083")
	focus.set_border_width_all(3)
	add_theme_stylebox_override("focus",focus)
	add_child(_thumbnail)
	_thumbnail.set_anchors_and_offsets_preset(PRESET_FULL_RECT,PRESET_MODE_MINSIZE,3)
	mouse_entered.connect(func(): _thumbnail.modulate = Color(1.13,1.13,1.13))
	mouse_exited.connect(func(): _thumbnail.modulate = Color.WHITE)
	_thumbnail.face.item_rect_changed.connect(_fit_badges)
	if area=="pool":
		_caption = Skylight.label("",16)
		_caption.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		_caption.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		add_child(_caption)
		_caption.set_anchors_and_offsets_preset(PRESET_BOTTOM_WIDE)
		_caption.offset_top = -24
		_thumbnail.offset_bottom = -24
		_count = _badge("",Color("0a314de6"))
	show_card(card)

func refresh_style() -> void:
	_thumbnail.face.refresh_style()

func show_card(card: Dictionary) -> void:
	if data.get("id")==card.id: return
	data = card
	tooltip_text = card.name
	accessibility_name = card.kind_text+"　"+card.name
	_thumbnail.setup(card)
	if _caption: _caption.text = card.name
	if _limit:
		_limit.hide()
		_limit.queue_free()
		_limit = null
	if card.limit < 3:
		_limit = _badge(str(card.limit),Color("922535") if card.limit==0 else Color("953915"))
	_fit_badges()

func _badge(caption: String, tint: Color) -> Label:
	var label := Skylight.label(caption,14,Color.WHITE)
	var style := Skylight.panel(tint,4)
	style.content_margin_left = 4
	style.content_margin_right = 4
	label.add_theme_stylebox_override("normal",style)
	label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	add_child(label)
	return label

func _fit_badges() -> void:
	var area := _thumbnail.image_rect()
	if not area.has_area(): return
	# 数量、限卡和收藏标记留在色框以内，避开标题与数值行。
	var inset := minf(area.size.x*0.08,_thumbnail.face.compact_border)
	var top := area.position.y+roundf(area.size.y*0.22)
	if _count:
		_count.reset_size()
		_count.position = Vector2(area.end.x-inset,area.position.y+roundf(area.size.y*0.80))-_count.size
	if _limit:
		_limit.reset_size()
		_limit.position = Vector2(area.position.x+inset,top)
	if _favorite:
		_favorite.reset_size()
		_favorite.position = Vector2(area.end.x-inset-_favorite.size.x,top)

func list_mode(enabled: bool) -> void:
	if enabled and not _summary:
		_summary = Skylight.label("",18)
		_summary.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		_summary.add_theme_constant_override("line_spacing",4)
		_summary.text = data.name+"\n"+data.attribute_text+"  "+data.class_text+"\n"+data.stats
		add_child(_summary)
		_summary.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
		_summary.offset_left = 96
	if _summary: _summary.visible = enabled
	_caption.visible = not enabled
	_thumbnail.offset_bottom = -3 if enabled else -24
	_thumbnail.anchor_right = 0.0 if enabled else 1.0
	_thumbnail.offset_right = 84.0 if enabled else -3.0
	_fit_badges()

func mark(selected: bool, copies: int, favorite := false) -> void:
	_shade.bg_color = Skylight.SUN if selected else Color.TRANSPARENT
	if favorite and not _favorite:
		_favorite = PanelContainer.new()
		_favorite.add_theme_stylebox_override("panel",Skylight.panel(Color("745001"),4))
		_favorite.mouse_filter = MOUSE_FILTER_IGNORE
		var glyph := TextureRect.new()
		glyph.mouse_filter = MOUSE_FILTER_IGNORE
		glyph.texture = star
		glyph.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		glyph.custom_minimum_size = Vector2(18,18)
		glyph.self_modulate = Skylight.SUN
		_favorite.add_child(glyph)
		add_child(_favorite)
	if _favorite:
		_favorite.visible = favorite
		_fit_badges()
	if _count:
		_count.visible = copies>0
		_count.text = str(copies)
		_fit_badges()
