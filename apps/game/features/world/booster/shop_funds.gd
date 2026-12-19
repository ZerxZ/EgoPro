extends VBoxContainer
## 同一份日结在两天之间切换。只展示已落账的金额，不把预览工资和计划补货计入余额。

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Style := preload("counter_style.gd")

signal expanded(value: bool)

var _words: Dictionary
var _balance: Label
var _change: Label
var _toggle: Button
var _scroll := ScrollContainer.new()
var _lines: VBoxContainer

func setup(words: Dictionary) -> void:
	_words = words
	add_theme_constant_override("separation",12)
	var bar := Skylight.row(self,14)
	_balance = Skylight.label("",22,Color.WHITE)
	_balance.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Skylight.fill(_balance)
	bar.add_child(_balance)
	_change = Skylight.label("",23,Palette.gold())
	bar.add_child(_change)
	_toggle = Style.button(bar,"JournalFunds",_text("expand"),_switch)
	_toggle.custom_minimum_size = Vector2(148,52)
	add_child(_scroll)
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_scroll.focus_mode = FOCUS_ALL
	Skylight.fill(_scroll,true)
	_scroll.hide()
	var paper := PanelContainer.new()
	paper.add_theme_stylebox_override("panel",Skylight.panel(Palette.paper(),10))
	Skylight.fill(paper)
	_scroll.add_child(paper)
	_lines = Skylight.column(Skylight.pad(paper,22,18),13)

func present(funds: Dictionary) -> void:
	visible = not funds.is_empty()
	if not visible:
		if _scroll.visible: _switch()
		return
	_balance.text = _text("balance").format(funds)
	_balance.tooltip_text = _balance.text
	_change.text = _signed(funds.change)
	_change.add_theme_color_override("font_color", Palette.gold() if funds.change < 0 else Palette.glow())
	for child in _lines.get_children():
		_lines.remove_child(child)
		child.queue_free()
	_line("opening",funds.opening)
	for key in ["register","wholesale","cards","rent","venues","improvements","debt","other"]:
		if key == "register" or funds[key] != 0:
			_line(key,funds[key],true)
	_lines.add_child(HSeparator.new())
	_line("closing",funds.closing)
	var hint := Skylight.label(_text("hint"),19,Palette.muted())
	hint.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_lines.add_child(hint)
	_scroll.scroll_vertical = 0

func _line(key: String, value: int, delta := false) -> void:
	var row := Skylight.row(_lines,14)
	var caption := Skylight.label(_text(key),22,Palette.muted() if delta else Palette.ink())
	caption.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	Skylight.fill(caption)
	row.add_child(caption)
	var text: String = _signed(value) if delta else _words["staff.amount"].format({"amount":value})
	var amount := Skylight.label(text,23,Palette.accent() if delta and value > 0 else Palette.ink())
	row.add_child(amount)

func _switch() -> void:
	_scroll.visible = not _scroll.visible
	size_flags_vertical = SIZE_EXPAND_FILL if _scroll.visible else SIZE_FILL
	_toggle.text = _text("collapse" if _scroll.visible else "expand")
	Style.paint(_toggle,_scroll.visible)
	expanded.emit(_scroll.visible)

func _signed(amount: int) -> String:
	var prefix := "+" if amount > 0 else ""
	return _words["staff.amount"].format({"amount":prefix + str(amount)})

func _text(key: String) -> String:
	return _words["shop_funds."+key]
