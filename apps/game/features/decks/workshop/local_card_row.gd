extends Button
## 同一个卡位在列表、网格之间重排。缩略图只绑定一次，缺图时仍可读卡名。

const Skylight := preload("res://generated/egogui/skin.gd")
const Ui := preload("res://generated/egogui/decks/editor_style.gd")
const Thumbnail := preload("thumbnail.gd")

var card: Dictionary
var _thumbnail := Thumbnail.new()
var _row: HBoxContainer
var _copies: Label
var _title: Label
var _number: Label
var _traits: Label
var _caption: Label
var _badge: Label
var _selected := false
var _grid := false

func build() -> void:
	theme_type_variation = &"WorkshopTile"
	mouse_filter = Control.MOUSE_FILTER_PASS
	custom_minimum_size.y = 72
	Skylight.fill(self)
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	add_child(_thumbnail)
	_thumbnail.face.thumbnail_caption = false
	_thumbnail.set_anchors_and_offsets_preset(PRESET_FULL_RECT,PRESET_MODE_MINSIZE,6)
	_thumbnail.anchor_right = 0.0
	_thumbnail.offset_right = 54
	_row = Skylight.row(self,14)
	_row.mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED
	_row.set_anchors_and_offsets_preset(PRESET_FULL_RECT,PRESET_MODE_MINSIZE,6)
	_row.offset_left = 68
	var info := Skylight.column(_row,1)
	info.alignment = BoxContainer.ALIGNMENT_CENTER
	Skylight.fill(info)
	_title = Skylight.label("",21,Ui.PAPER)
	_title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	info.add_child(_title)
	var meta := Skylight.row(info,14)
	_number = Skylight.label("",17,Ui.MUTED)
	meta.add_child(_number)
	_traits = Skylight.label("",17,Ui.PAPER)
	_traits.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Skylight.fill(_traits)
	meta.add_child(_traits)
	_copies = Skylight.label("",18,Ui.PAPER)
	_copies.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_copies.custom_minimum_size = Vector2(108,40)
	_copies.size_flags_vertical = SIZE_SHRINK_CENTER
	_row.add_child(_copies)
	_caption = Skylight.label("",17,Ui.PAPER)
	_caption.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_caption.max_lines_visible = 2
	_caption.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	_caption.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	_caption.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	add_child(_caption)
	_caption.set_anchors_and_offsets_preset(PRESET_BOTTOM_WIDE)
	_caption.offset_top = -53
	_caption.offset_bottom = -3
	_caption.offset_left = 4
	_caption.offset_right = -4
	_caption.hide()
	_badge = Skylight.label("",16,Ui.PAPER)
	_badge.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	add_child(_badge)
	_badge.set_anchors_and_offsets_preset(PRESET_TOP_RIGHT)
	_badge.hide()

func display(words: Dictionary, item: Dictionary) -> void:
	if _selected: select(false)
	card = item
	name = "LocalPick_"+str(card.id)
	tooltip_text = card.name
	_title.text = card.name
	_caption.text = card.name
	_number.text = "#"+str(card.id)
	_traits.text = (card.level_text+"  "+card.class_text).strip_edges()
	_traits.add_theme_color_override("font_color",Ui.KIND_COLORS[card.kind])
	_thumbnail.setup(card)
	# 从「我的卡组」独立查卡时没有正在编辑的牌组，不展示虚构的投入张数。
	_copies.visible = card.has("add_error")
	if _copies.visible: set_copies(words,card.copies)
	else:
		_badge.text = ""
		_badge.hide()
		accessibility_name = card.name+"  "+card.class_text

static func height_for(grid: bool, width: float) -> float:
	return ceilf(maxf(width-12,54)*1.4)+59 if grid else 72.0

func arrange(grid: bool, width: float) -> void:
	custom_minimum_size.y = height_for(grid,width)
	if grid: _fit_name(width-9)
	if grid==_grid: return
	_grid = grid
	_row.visible = not grid
	_caption.visible = grid
	_badge.visible = grid and not _badge.text.is_empty()
	_thumbnail.anchor_right = 1.0 if grid else 0.0
	_thumbnail.offset_right = -6 if grid else 54
	_thumbnail.offset_bottom = -53 if grid else -6
	select(_selected)

func _fit_name(width: float) -> void:
	# 优先在称号和人名之间换行，避免将两个字的人名拆开。
	var font := _caption.get_theme_font("font")
	var title: String = card.name
	var lines := title.split(" ",false,1)
	var pixels := 17
	if font.get_string_size(title,HORIZONTAL_ALIGNMENT_LEFT,-1,pixels).x>width:
		if lines.size()==2:
			var tail := lines[1].trim_prefix("· ")
			# 保留印刷名内的间隔符，优先把它放在行末。
			if tail!=lines[1] and lines[0].length()<6: lines[0] += "·"
			elif tail!=lines[1]: tail = lines[1]
			title = lines[0]+"\n"+tail
		while pixels>14 and font.get_multiline_string_size(title,HORIZONTAL_ALIGNMENT_LEFT,-1,pixels).x>width:
			pixels -= 1
	_caption.add_theme_font_size_override("font_size",pixels)
	_caption.text = title

func set_copies(words: Dictionary, copies: int) -> void:
	card.copies = copies
	var full: bool = copies>=card.limit or "error.draft_limit" in [card.add_error,card.side_error]
	var tint := Ui.GOLD if full else (Ui.CYAN if copies else Ui.MUTED)
	if copies>card.limit or card.limit==0: tint = Ui.WARNING
	_copies.text = words["workshop.limit0"] if card.limit==0 else words["workshop.ban_usage"].format(
		{"copies":copies,"limit":card.limit})
	if full and copies<card.limit: _copies.text = words["workshop.local_shared"]
	_copies.add_theme_color_override("font_color",tint)
	_copies.add_theme_stylebox_override("normal",Ui.panel(Ui.INK,4,Color(tint,0.42),6))
	accessibility_name = card.name+"  "+card.class_text+"  "+_copies.text
	# 通常上限且尚未投入时完整留出插画。其余显示实际用量或禁限状态。
	_badge.text = ""
	if full and copies<card.limit: _badge.text = words["workshop.local_shared"]
	elif card.limit==0: _badge.text = words["workshop.limit0"]
	elif copies>0 or card.limit<3: _badge.text = "%d/%d" % [copies,card.limit]
	_badge.visible = _grid and not _badge.text.is_empty()
	_badge.add_theme_color_override("font_color",tint if full else Ui.PAPER)
	var plate := Ui.panel(Color("061827f8"),1,tint,6)
	plate.content_margin_left = 6
	plate.content_margin_right = 6
	_badge.add_theme_stylebox_override("normal",plate)
	var extent := _badge.get_combined_minimum_size()
	_badge.offset_left = -extent.x-1
	_badge.offset_right = -1
	_badge.offset_bottom = extent.y

func select(active: bool) -> void:
	_selected = active
	_caption.add_theme_color_override("font_color",Ui.INK if active else Ui.PAPER)
	if active:
		var glow := Ui.Palette.glow()
		var highlight := Ui.panel(glow if _grid else Ui.Palette.deep().lerp(glow,0.12),0,glow,8)
		if _grid:
			highlight.shadow_color = Color(glow,0.38)
			highlight.shadow_size = 5
		for state in ["normal","hover","pressed"]: add_theme_stylebox_override(state,highlight)
	else:
		remove_theme_stylebox_override("hover")
		remove_theme_stylebox_override("pressed")
		if _grid: add_theme_stylebox_override("normal",Ui.panel(Ui.Palette.night(),0,Color.TRANSPARENT,8))
		else: remove_theme_stylebox_override("normal")
