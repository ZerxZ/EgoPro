extends Button

const Thumbnail = preload("thumbnail.gd")
const Skylight = preload("res://generated/egogui/skin.gd")
const Ui = preload("res://generated/egogui/decks/editor_style.gd")

var data: Dictionary
var zone: String
var binding_revision := 0
var _thumbnail := Thumbnail.new()
var _count: Label
var _copies := 0
var _shade: StyleBoxFlat
var _limit: Label
var _shown_limit := -2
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
	_shade = Ui.panel(Color.TRANSPARENT,0,Color.TRANSPARENT,5)
	_shade.set_border_width_all(2)
	for key_name in ["pressed","normal","hover","hover_pressed"]:
		add_theme_stylebox_override(key_name,_shade)
	var glow := Ui.Palette.glow()
	var focus := Ui.panel(Color(glow,0.15),0,glow,5)
	focus.set_border_width_all(2)
	add_theme_stylebox_override("focus",focus)
	add_child(_thumbnail)
	_thumbnail.set_anchors_and_offsets_preset(PRESET_FULL_RECT,PRESET_MODE_MINSIZE,3)
	mouse_entered.connect(func(): _thumbnail.modulate = Color(1.13,1.13,1.13))
	mouse_exited.connect(func(): _thumbnail.modulate = Color.WHITE)
	_thumbnail.face.item_rect_changed.connect(_fit_badges)
	if area=="pool":
		_caption = Skylight.label("",16,Ui.PAPER)
		_caption.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		_caption.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		add_child(_caption)
		_caption.set_anchors_and_offsets_preset(PRESET_BOTTOM_WIDE)
		_caption.offset_top = -24
		_thumbnail.offset_bottom = -24
		_count = _badge("",Color("061827f8"))
	show_card(card)

func refresh_style() -> void:
	_thumbnail.face.refresh_style()

func show_card(card: Dictionary) -> void:
	if is_same(data,card):
		refresh_limit()
		return
	if data.get("id")!=card.id:
		binding_revision += 1
		if _caption and not data.is_empty(): mark(false,0,false)
	data = card
	tooltip_text = card.name
	accessibility_name = card.kind_text+"　"+card.name
	_thumbnail.setup(card)
	if _caption: _caption.text = card.name
	if _summary: _summary.text = _summary_text()
	refresh_limit()

## 牌盘和卡池复用同一卡位。切换禁限表会原地更新 data，不需要重画缩略图。
func refresh_limit() -> void:
	var next: int = -1 if data.get("unavailable",false) else data.limit
	if _shown_limit==next: return
	_shown_limit = next
	if _shown_limit<3 and not _limit: _limit = _badge("",Color.TRANSPARENT)
	if _limit:
		_limit.visible = _shown_limit<3
		_limit.text = "!" if _shown_limit<0 else str(_shown_limit)
		var style := _limit.get_theme_stylebox("normal") as StyleBoxFlat
		style.bg_color = Color("ad133a") if _shown_limit<=0 else Color("ac4214")
	if _count: _show_count()
	_fit_badges()

func _show_count() -> void:
	if data.has("owned"):
		_count.visible = true
		var owned: int = data.owned
		_count.text = "%d/%d" % [_copies,owned]
		_count.add_theme_color_override("font_color",Ui.WARNING if _copies>owned else (Ui.CYAN if owned else Ui.MUTED))
		return
	_count.visible = _copies>0
	var over := _copies>_shown_limit
	_count.text = ("!" if over else "")+str(_copies)
	_count.add_theme_color_override("font_color",Ui.WARNING if over else Color.WHITE)

func _badge(caption: String, tint: Color) -> Label:
	var label := Skylight.label(caption,17,Color.WHITE)
	label.theme_type_variation = &"WorkshopBadge"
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
	if _count and _count.visible:
		_count.reset_size()
		_count.position = Vector2(area.end.x-inset,area.position.y+roundf(area.size.y*0.80))-_count.size
	if _limit and _limit.visible:
		_limit.reset_size()
		_limit.position = Vector2(area.position.x+inset,top)
	if _favorite and _favorite.visible:
		_favorite.reset_size()
		_favorite.position = Vector2(area.end.x-inset-_favorite.size.x,top)

func _summary_text() -> String:
	return data.name+"\n"+data.attribute_text+"  "+data.class_text+"\n"+data.stats

func list_mode(enabled: bool) -> void:
	if enabled and not _summary:
		_summary = Skylight.label("",18,Ui.PAPER)
		_summary.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		_summary.add_theme_constant_override("line_spacing",4)
		_summary.text = _summary_text()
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
	var gold := Ui.Palette.gold() if selected else Color.TRANSPARENT
	_shade.bg_color = Color(gold,0.12) if selected else Color.TRANSPARENT
	_shade.border_color = gold
	if _caption: _caption.add_theme_color_override("font_color",gold if selected else Ui.PAPER)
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
	if _count and (copies!=_copies or data.has("owned")):
		_copies = copies
		_show_count()
		_fit_badges()
