extends VBoxContainer
## 同名副本按本次询问分开预览。切换预览从不向核心发送回复。
signal cancelled
signal chosen(item: Dictionary)
const UI := preload("chrome.gd")
const Face := preload("res://generated/egogui/cards/card_face.gd")
var _current := {}
var _title := UI.Style.label("",24,UI.LIGHT)
var _effect := UI.Style.label("",19,UI.FOREGROUND)
var _confirm: Button
var _cards: HBoxContainer
var _scroll := ScrollContainer.new()
var _rail := ScrollContainer.new()
var _words: Dictionary

func present(items: Array, words: Dictionary) -> void:
	_words = words
	UI.Style.fill(self,true)
	add_theme_constant_override("separation",10)
	_rail.custom_minimum_size.y = 228
	_rail.follow_focus = true
	_rail.vertical_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	add_child(_rail)
	_cards = UI.Style.row(_rail,14)
	UI.Style.fill(_cards)
	_cards.alignment = BoxContainer.ALIGNMENT_CENTER
	var group := ButtonGroup.new()
	for item: Dictionary in items:
		var tile := UI.button(_cards,"Extra_"+str(item.id),"",_preview.bind(item))
		tile.custom_minimum_size = Vector2(148,205)
		tile.size_flags_vertical = SIZE_SHRINK_CENTER
		tile.accessibility_name = item.card.name+"  "+item.label
		tile.toggle_mode = true
		tile.button_group = group
		var active := UI.Style.panel(UI.INK,7)
		active.set_border_width_all(4)
		active.border_color = UI.GOLD
		tile.add_theme_stylebox_override("pressed",active)
		tile.add_theme_stylebox_override("hover_pressed",active)
		tile.focus_entered.connect(_preview.bind(item))
		var face := Face.new()
		tile.add_child(face)
		face.set_anchors_and_offsets_preset(PRESET_FULL_RECT,PRESET_MODE_MINSIZE,6)
		face.setup(item.card,true)
	_title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	add_child(_title)
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	add_child(_scroll)
	UI.Style.fill(_scroll,true)
	_effect.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	UI.Style.fill(_effect)
	_scroll.add_child(_effect)
	var buttons := UI.Style.row(self,20)
	UI.Style.fill(UI.button(buttons,"Resume",words["play.cancel"],cancelled.emit))
	_confirm = UI.button(buttons,"ConfirmExtra","",func(): chosen.emit(_current),true)
	UI.Style.fill(_confirm)
	_preview(items[0])
	_cards.get_child(0).grab_focus()

func _preview(item: Dictionary) -> void:
	if _current == item: return
	_current = item
	var tile: Button = _cards.get_node("Extra_"+str(item.id))
	tile.button_pressed = true
	_rail.ensure_control_visible(tile)
	_title.text = _words["duel.extra_preview"].format({"name":item.card.name,
		"index":tile.get_index()+1,"count":_cards.get_child_count()})
	_title.tooltip_text = _title.text
	var details := PackedStringArray()
	for field in ["materials","restriction"]:
		if item.card.get(field,""): details.append(item.card[field])
	if item.effect: details.append(item.effect)
	else: details.append_array(item.card.get("printed",PackedStringArray()))
	_effect.text = "\n".join(details)
	_scroll.scroll_vertical = 0
	_confirm.text = item.label
