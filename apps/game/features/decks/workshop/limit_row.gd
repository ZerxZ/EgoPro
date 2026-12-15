extends HBoxContainer
## 编号可能来自尚未载入的卡库。缺卡行仍能核对规则，不创建空的详情入口。

signal chosen(code: int)
signal inspect(code: int)

const Skylight := preload("res://generated/egogui/skin.gd")
const Ui := preload("res://generated/egogui/decks/editor_style.gd")
const Thumbnail := preload("thumbnail.gd")
const Eye := preload("res://generated/starcity/art/icons/eye.svg")
const INKS := [Ui.WARNING,Ui.GOLD,Ui.CYAN]

var code: int
var _pick: Button

func setup(words: Dictionary, item: Dictionary, card: Dictionary) -> void:
	code = item.id
	var known := not card.is_empty()
	add_theme_constant_override("separation",6)
	_pick = Ui.button(self,"BanPick_"+str(code),"",false,true)
	_pick.theme_type_variation = &"WorkshopTile"
	_pick.custom_minimum_size.y = 80
	_pick.disabled = not known
	_pick.mouse_default_cursor_shape = CURSOR_POINTING_HAND if known else CURSOR_ARROW
	var row := Skylight.row(_pick,12)
	row.mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED
	row.set_anchors_and_offsets_preset(PRESET_FULL_RECT,PRESET_MODE_MINSIZE,7)
	var number := "#"+str(code)
	if known:
		var thumbnail := Thumbnail.new()
		thumbnail.custom_minimum_size.x = 48
		thumbnail.face.thumbnail_caption = false
		row.add_child(thumbnail)
		thumbnail.setup(card)
		_pick.pressed.connect(chosen.emit.bind(code))
		_pick.tooltip_text = card.name
		var zoom := Ui.button(self,"BanCard_"+str(code),"")
		zoom.custom_minimum_size.x = 56
		zoom.icon = Eye
		zoom.icon_alignment = HORIZONTAL_ALIGNMENT_CENTER
		zoom.tooltip_text = words["workshop.inspect"]
		zoom.accessibility_name = zoom.tooltip_text+" "+card.name
		zoom.pressed.connect(inspect.emit.bind(code))
	var info := Skylight.column(row,1)
	info.alignment = BoxContainer.ALIGNMENT_CENTER
	Skylight.fill(info)
	var title := Skylight.label(card.name if known else number,21,Ui.PAPER)
	title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	info.add_child(title)
	info.add_child(Skylight.label(number if known else words["workshop.ban_unknown"],17,Ui.MUTED))
	var over: bool = item.copies>item.limit
	var usage := Skylight.label(words["workshop.ban_over" if over else "workshop.ban_usage"].format(item),18,
			Ui.WARNING if over else (Ui.PAPER if item.copies else Ui.MUTED))
	row.add_child(usage)
	var tint: Color = INKS[item.limit]
	var badge := Skylight.label(words["workshop.limit"+str(item.limit)],18,tint)
	badge.custom_minimum_size = Vector2(80,40)
	badge.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	badge.size_flags_vertical = SIZE_SHRINK_CENTER
	badge.add_theme_stylebox_override("normal",Ui.panel(Ui.INK,3,Color(tint,0.65),6))
	row.add_child(badge)
	_pick.accessibility_name = title.text+"  "+badge.text+"  "+usage.text

func select(active: bool) -> void:
	if active:
		var glow := Ui.Palette.glow()
		_pick.add_theme_stylebox_override("normal",Ui.panel(Ui.Palette.deep().lerp(glow,0.12),0,glow,8))
	else: _pick.remove_theme_stylebox_override("normal")
