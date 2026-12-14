extends PanelContainer
## 仅记录本局可见卡片。翻看记录不改变当前操作、候选或已选择的顺序。

const Style := preload("res://generated/egogui/skin.gd")
const Zoom := preload("res://generated/egogui/cards/card_zoom.gd")
const LIMIT := 16
signal dismiss

var _words: Dictionary
var _active := {}
var _history: Array[Dictionary] = []
var _index := -1
var _zoom: Zoom
var _pending := false


func _ready() -> void:
	var plate := Style.panel(Color("091e35f5"), 13)
	plate.set_content_margin_all(16)
	plate.border_width_top = 3
	plate.border_color = Color("7edcff")
	add_theme_stylebox_override("panel", plate)
	%Previous.pressed.connect(_move.bind(-1))
	%Next.pressed.connect(_move.bind(1))
	%InspectArt.pressed.connect(open_zoom)
	%Zoom.pressed.connect(open_zoom)
	%CloseDrawer.pressed.connect(dismiss.emit)
	for button in [%Previous, %Next, %Zoom, %InspectArt, %CloseDrawer]:
		_skin(button)
	var viewport := get_tree().root
	if viewport.has_meta("card_heading"):
		%CardName.add_theme_font_override("font", viewport.get_meta("card_heading"))
	if viewport.has_meta("card_body"):
		for label in [%Traits,%Number]:
			label.add_theme_font_override("font",viewport.get_meta("card_body"))
	resized.connect(_update_heading)
	visibility_changed.connect(_refresh_visible)

func _update_heading() -> void:
	if not _words: return
	%Heading.text = _words["table.info" if size.x<284 else "inspect.title"]
	%Heading.add_theme_font_size_override("font_size",17 if size.x<284 else 21)
	if _index >= 0 and _index < _history.size() and _history.size()>1:
		%Heading.text += "  %d/%d" % [_index+1,_history.size()]


func _skin(button: Button) -> void:
	button.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	var ring := Style.panel(Color.TRANSPARENT, 8)
	ring.set_border_width_all(2)
	ring.border_color = Style.SUN
	button.add_theme_stylebox_override("focus", ring)
	if button == %InspectArt:
		for state in ["normal", "hover", "pressed", "disabled"]:
			button.add_theme_stylebox_override(state, StyleBoxEmpty.new())
		return
	button.add_theme_font_size_override("font_size", 17 if button in [%Zoom, %CloseDrawer] else 26)
	button.add_theme_color_override("font_color", Color("ceefff"))
	button.add_theme_color_override("font_disabled_color", Color("7898af"))
	for state in ["normal", "hover", "pressed", "disabled"]:
		var ink: Color = {
			"normal": Color("1d4568"), "hover": Color("215e8b"),
			"pressed": Color("18517a"), "disabled": Color("112d48")
		}[state]
		button.add_theme_stylebox_override(state, Style.panel(ink, 7))


func setup(words: Dictionary) -> void:
	_words = words
	%Face.feature(true)
	%Heading.text = words["inspect.title"]
	%Previous.accessibility_name = words["inspect.previous"]
	%Next.accessibility_name = words["inspect.next"]
	%InspectArt.accessibility_name = words["inspect.zoom"]
	%Zoom.text = words["inspect.zoom"]
	%CloseDrawer.text = words["table.close"]
	clear_card()

func set_drawer(enabled: bool) -> void:
	%CloseDrawer.visible = enabled

func focus_drawer() -> void:
	%CloseDrawer.grab_focus()

func browse(step: int) -> void:
	_move(step)


func inspect(card: Dictionary) -> void:
	if has_modal(): return
	if card.get("hidden", false) or card.get("id", 0) <= 0:
		_index = _history.size()
		_display()
		return
	if _index >= 0 and _index < _history.size() and _history[_index] == card: return
	if _index >= 0 and _index < _history.size() - 1:
		_history.resize(_index + 1)
	if _history.is_empty() or _history.back() != card:
		_history.append(card.duplicate())
	if _history.size() > LIMIT: _history.pop_front()
	_index = _history.size() - 1
	_display()


func clear_card() -> void:
	close_modal()
	_active = {}
	_history.clear()
	_index = -1
	_display()


func _move(step: int) -> void:
	var next := _index + step
	if next < 0 or next >= _history.size() or has_modal(): return
	_index = next
	_display()
	if not get_viewport().gui_get_focus_owner():
		%InspectArt.grab_focus.call_deferred()


func _refresh_visible() -> void:
	if _pending and is_visible_in_tree(): _display()


func _display() -> void:
	# 抽屉收起时只更新记录，展开时才加载当前大图并排版效果。
	_pending = not is_visible_in_tree()
	if _pending: return
	var known := _index >= 0 and _index < _history.size()
	var hidden := _index == _history.size()
	var card: Dictionary = _history[_index] if known else {}
	%Face.setup(card)
	%Face.highlight(_marks(card))
	%Previous.disabled = _index < 1
	%Next.disabled = _index + 1 >= _history.size()
	_update_heading()
	%Zoom.visible = known
	%InspectArt.disabled = not known
	%InspectArt.mouse_default_cursor_shape = CURSOR_POINTING_HAND if known else CURSOR_ARROW
	%CardName.text = card.name if known else _words["inspect.hidden"] if hidden else ""
	%Stats.text = " ".join(card.stats.split(" ", false)) if known and card.frame not in ["spell","trap"] else ""
	%Traits.text = card.get("class_text", "")
	%Effect.display(card,_words,20,true,_marks(card),_words["inspect.unknown" if hidden else "inspect.hint"])
	%Number.text = _words["inspect.id"].format(card) if known else ""
	for label in [%CardName, %Stats, %Traits, %Number]:
		label.visible = not label.text.is_empty()
	%Details.scroll_vertical = 0


func set_activations(entries: Dictionary) -> void:
	if _active == entries: return
	var current: Dictionary = _history[_index] if _index >= 0 and _index < _history.size() else {}
	var old := _marks(current)
	_active = entries
	if not is_visible_in_tree():
		_pending = true
		return
	if not current.is_empty() and _marks(current) != old:
		%Face.highlight(_marks(current))
		%Effect.display(current,_words,20,true,_marks(current))


func _marks(card: Dictionary) -> PackedInt32Array:
	return _active.get(card.get("effect_key",""),PackedInt32Array())


func open_zoom() -> void:
	if has_modal() or _index < 0 or _index >= _history.size(): return
	%Face.feature(false)
	_zoom = Zoom.new()
	add_child(_zoom)
	_zoom.dismiss.connect(close_modal)
	_zoom.show_card(_words, _history[_index], _marks(_history[_index]))


func has_modal() -> bool:
	return is_instance_valid(_zoom) and _zoom.visible


func close_modal() -> bool:
	if not has_modal(): return false
	%Face.feature(true)
	_zoom.close()
	_zoom = null
	return true
