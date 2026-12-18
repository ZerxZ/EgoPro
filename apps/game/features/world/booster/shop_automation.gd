extends VBoxContainer
## 只改本页草稿。保存后等营业簿收到新的存档快照，再返回当时查看的流水。

signal cancelled
signal saved(options: Dictionary)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Style := preload("counter_style.gd")
const Interior := preload("res://generated/starcity/art/scenes/card_shop.png")
const On := preload("res://generated/starcity/art/icons/switch_on.svg")
const Off := preload("res://generated/starcity/art/icons/switch_off.svg")
const MODES := {"manual":"JournalManual","today":"JournalOnlyToday","daily":"JournalDaily"}
const PRODUCTS := ["pack","box","single","built"]

var _words: Dictionary
var _draft: Dictionary
var _body := BoxContainer.new()
var _sales := PanelContainer.new()
var _stock := PanelContainer.new()
var _mode_buttons: Dictionary
var _mode_help: Label
var _restock: Button
var _product_buttons: Dictionary
var _budget: LineEdit
var _reserve: LineEdit
var _hint: Label
var _save: Button

func setup(words: Dictionary, journal: Dictionary) -> void:
	_words = words
	_draft = journal.automation.duplicate()
	add_theme_constant_override("separation",16)
	var header := _bar()
	var title := Skylight.label(_text("settings"),31,Color.WHITE)
	Skylight.fill(title)
	header.add_child(title)
	header.add_child(Skylight.label(_text("spent").format(journal.today),21,Palette.gold()))
	header.add_child(Skylight.label(_text("clock").format(journal),22,Palette.glow()))
	var scroll := ScrollContainer.new()
	scroll.follow_focus = true
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	Skylight.fill(scroll,true)
	add_child(scroll)
	Skylight.fill(_body)
	Skylight.fill(_body,true)
	_body.add_theme_constant_override("separation",18)
	scroll.add_child(_body)
	for pane in [_sales,_stock]:
		Skylight.fill(pane)
		Skylight.fill(pane,true)
		_body.add_child(pane)
	_build_sales(journal.enabled)
	_build_restock()
	var footer := _bar()
	_hint = _note(footer,"save_hint",Skylight.FOG)
	Skylight.fill(_hint)
	var cancel := Style.button(footer,"JournalCancel",_text("cancel"),cancelled.emit)
	cancel.custom_minimum_size.x = 128
	_save = Style.button(footer,"JournalSave",_text("save"),_submit)
	_save.custom_minimum_size.x = 176
	Style.paint(_save,false,true)
	resized.connect(_arrange)
	_arrange()
	_select(_draft.mode)
	_repaint()
	var focus: Button = _mode_buttons[_draft.mode]
	if focus.disabled: focus = _mode_buttons.manual
	focus.grab_focus()

func _bar() -> HBoxContainer:
	var panel := PanelContainer.new()
	panel.add_theme_stylebox_override("panel",Style.glass(0.99))
	add_child(panel)
	return Skylight.row(Skylight.pad(panel,22,12),18)

func _arrange() -> void:
	_body.vertical = size.x < 1160
	_sales.size_flags_stretch_ratio = 0.81

func _text(key: String) -> String:
	return _words["shop_journal."+key]

func _note(parent: Control, key: String, color: Color) -> Label:
	var line := Skylight.label(_text(key),20,color)
	line.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	parent.add_child(line)
	return line

func _build_sales(enabled: bool) -> void:
	_sales.add_theme_stylebox_override("panel",Skylight.sheet())
	var column := Skylight.column(Skylight.pad(_sales,22,20),15)
	column.add_child(Skylight.label(_text("sales"),27,Palette.ink()))
	var view := TextureRect.new()
	view.texture = Interior
	view.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	view.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	view.custom_minimum_size.y = 156
	Skylight.fill(view,true)
	column.add_child(view)
	var caption := PanelContainer.new()
	caption.add_theme_stylebox_override("panel",Skylight.panel(Color(Palette.night(),0.93),0))
	view.add_child(caption)
	caption.set_anchors_and_offsets_preset(Control.PRESET_BOTTOM_WIDE)
	caption.grow_vertical = Control.GROW_DIRECTION_BEGIN
	_mode_help = _note(Skylight.pad(caption,14,10),"hint_manual",Color.WHITE)
	var tabs := Skylight.row(column,10)
	for mode in MODES:
		var tab := Style.button(tabs,MODES[mode],_text("pick_"+mode),_select.bind(mode))
		tab.disabled = not enabled and mode != "manual"
		Skylight.fill(tab)
		_mode_buttons[mode] = tab
	if not enabled: _note(column,"unavailable",Palette.accent())
	_note(column,"how",Palette.ink())
	_note(column,"rule",Palette.muted())

func _select(mode: String) -> void:
	_draft.mode = mode
	_mode_help.text = _text("hint_"+mode)
	for key in _mode_buttons:
		Style.paint(_mode_buttons[key],key == mode)

func _build_restock() -> void:
	_stock.add_theme_stylebox_override("panel",Style.glass(0.99))
	var box := Skylight.column(Skylight.pad(_stock,24,20),14)
	var title := Skylight.row(box)
	var heading := Skylight.label(_text("restock"),27,Color.WHITE)
	Skylight.fill(heading)
	title.add_child(heading)
	_restock = Style.button(title,"JournalRestock","",_flip.bind("restock"))
	_restock.custom_minimum_size.x = 147
	_note(box,"restock_hint",Skylight.FOG)
	var tabs := Skylight.row(box,10)
	for kind in PRODUCTS:
		var tab := Style.button(tabs,"Journal"+kind.capitalize(),"",_flip.bind(kind))
		Skylight.fill(tab)
		_product_buttons[kind] = tab
	var source := PanelContainer.new()
	source.add_theme_stylebox_override("panel",Skylight.panel(Palette.night(),9))
	Skylight.fill(source,true)
	box.add_child(source)
	var rules := Skylight.column(Skylight.pad(source,16,14),10)
	rules.alignment = BoxContainer.ALIGNMENT_CENTER
	_note(rules,"supplier",Palette.glow())
	_note(rules,"spares",Skylight.FOG)
	var limits := Skylight.row(box,20)
	_budget = _amount(limits,"budget")
	_reserve = _amount(limits,"reserve")
	_budget.text_submitted.connect(func(_value: String): _reserve.grab_focus.call_deferred())
	_reserve.text_submitted.connect(func(_value: String):
		if not _save.disabled: _save.grab_focus.call_deferred())
	_note(box,"limit_hint",Palette.glow())

func _amount(row: Control, key: String) -> LineEdit:
	var stack := Skylight.column(row,9)
	Skylight.fill(stack)
	var caption := _text("input_"+key)
	stack.add_child(Skylight.label(caption,21,Color.WHITE))
	var input := LineEdit.new()
	input.name = "Journal"+key.capitalize()
	input.accessibility_name = caption
	input.select_all_on_focus = true
	input.virtual_keyboard_type = LineEdit.KEYBOARD_TYPE_NUMBER
	input.alignment = HORIZONTAL_ALIGNMENT_CENTER
	input.custom_minimum_size.y = 60
	input.add_theme_font_size_override("font_size",25)
	input.add_theme_color_override("font_color",Color.WHITE)
	input.add_theme_color_override("caret_color",Palette.glow())
	var field := Skylight.panel(Palette.night(),8)
	field.border_width_bottom = 2
	field.border_color = Palette.glow()
	input.add_theme_stylebox_override("normal",field)
	input.add_theme_stylebox_override("focus",Palette.ring())
	input.text = str(_draft[key])
	input.text_changed.connect(func(_value: String): _validate())
	stack.add_child(input)
	return input

func _flip(key: String) -> void:
	_draft[key] = not _draft[key]
	_repaint()

func _repaint() -> void:
	_restock.icon = On if _draft.restock else Off
	_restock.text = _text("on" if _draft.restock else "off")
	for kind in PRODUCTS:
		var tab: Button = _product_buttons[kind]
		tab.text = ("✓  " if _draft[kind] else "")+_text("item_"+kind)
		Style.paint(tab,_draft[kind])
	_validate()

func _valid(value: String) -> bool:
	return value.length() <= 6 and value.is_valid_int() and not value.begins_with("-") and not value.begins_with("+")

func _validate() -> void:
	var issue := ""
	if not _valid(_budget.text): issue = "bad_budget"
	elif not _valid(_reserve.text): issue = "bad_reserve"
	elif _draft.restock and not PRODUCTS.any(func(kind): return _draft[kind]): issue = "no_products"
	_save.disabled = not issue.is_empty()
	_hint.text = _text(issue if _save.disabled else "save_hint")
	_hint.add_theme_color_override("font_color",Palette.gold() if _save.disabled else Skylight.FOG)

func _submit() -> void:
	_validate()
	if _save.disabled: return
	_draft.budget = _budget.text.to_int()
	_draft.reserve = _reserve.text.to_int()
	saved.emit(_draft.duplicate())
