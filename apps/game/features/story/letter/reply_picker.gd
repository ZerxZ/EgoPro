extends Control

## 在信纸上预览选句。只有确认寄出才把原始分支 ID 交回故事模块。
signal submitted(id: String)
signal deferred
signal inspect_notes

const Style := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Actions := preload("../dialogue/reading_actions.gd")
const ReadingBar := preload("../dialogue/reading_bar.gd")
var _letter := ReadingBar.new()
var _scroll := ScrollContainer.new()
var _notes := Button.new()
var _options: VBoxContainer
var _ending: Label
var _choice := ""
var _group := ButtonGroup.new()

func setup(model: Dictionary) -> void:
	var words: Dictionary = model.text
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	add_child(_letter)
	_letter.setup(words["letter.address"],words["letter.send"],true)
	_letter.body.text = words["letter.note"]
	_letter.body.add_theme_font_size_override("font_size",29)
	var row := HBoxContainer.new()
	_letter.add_postscript(row)
	_ending = Style.label("",26,Palette.glow())
	_ending.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	Style.fill(_ending)
	row.add_child(_ending)
	row.add_child(Style.label(words["letter.sign"].format(model),22,Color("d4e3ef")))
	var later := Button.new()
	later.name = "Back"
	later.text = words["letter.defer"]
	_letter.alternative.add_child(later)
	Actions.decorate(later,Actions.Back)
	later.pressed.connect(deferred.emit)
	_letter.advance.name = "Send"
	_letter.advance.hide()
	_letter.advance.pressed.connect(func() -> void:
		if _choice: submitted.emit(_choice)
	)
	_notes.name = "Notebook"
	_notes.text = words["letter.clues"]
	_notes.icon = Actions.Book
	add_child(_notes)
	Actions.header(_notes)
	_notes.pressed.connect(inspect_notes.emit)
	add_child(_scroll)
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_scroll.follow_focus = true
	var center := CenterContainer.new()
	Style.fill(center)
	Style.fill(center,true)
	_scroll.add_child(center)
	_options = Style.column(center,16)
	var hint := Style.label(words["letter.hint"],23,Color.WHITE)
	hint.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	hint.add_theme_color_override("font_outline_color",Color(Palette.night(),.82))
	hint.add_theme_constant_override("outline_size",6)
	_options.add_child(hint)
	for choice: Dictionary in model.choices:
		_add_choice(choice,words)
	if _group.get_buttons().is_empty(): later.grab_focus.call_deferred()
	else: _group.get_buttons()[0].grab_focus.call_deferred()
	_letter.resized.connect(_arrange)
	_letter.body.resized.connect(_arrange)
	resized.connect(_arrange)
	_arrange.call_deferred()

func _add_choice(choice: Dictionary, words: Dictionary) -> void:
	var button := Button.new()
	button.text = choice.title
	button.name = "Reply_"+choice.id
	button.toggle_mode = true
	button.button_group = _group
	button.custom_minimum_size.y = 79
	button.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	button.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	button.add_theme_font_size_override("font_size",30)
	button.add_theme_font_override("font", get_tree().root.get_meta("card_emphasis"))
	for state: String in ["normal","hover","pressed","hover_pressed","focus"]:
		var selected := state.ends_with("pressed")
		var current := state == "focus"
		var base := Color(Palette.night(),.87) if state == "normal" else Palette.deep()
		var face := Style.panel(Palette.paper() if selected else base,7)
		face.skew = Vector2(-.105,0)
		face.set_content_margin_all(12)
		face.border_width_left = 6
		face.border_color = Palette.glow() if state != "normal" else Color(Palette.glow(),.58)
		if current:
			face.bg_color = Color.TRANSPARENT
			face.set_border_width_all(2)
			face.set_expand_margin_all(3)
		button.add_theme_stylebox_override(state,face)
		var prefix := "" if state == "normal" else state+"_"
		if not current: button.add_theme_color_override("font_"+prefix+"color",Palette.ink() if selected else Color.WHITE)
	button.add_theme_color_override("font_focus_color",Color.WHITE)
	_options.add_child(button)
	button.toggled.connect(func(active: bool) -> void:
		button.add_theme_color_override("font_focus_color",Palette.ink() if active else Color.WHITE)
		button.accessibility_name = words["letter.selected"].format(choice) if active else choice.title
		if not active: return
		_choice = choice.id
		_ending.text = words["letter.ending"].format(choice)
		_letter.advance.show()
	)

func _arrange() -> void:
	if not _options or not is_inside_tree(): return
	_letter.arrange()
	_notes.size = _notes.get_combined_minimum_size()
	_notes.position = Vector2(size.x-_notes.size.x-44,25)
	var width := minf(720,size.x*.8)
	_options.custom_minimum_size.x = width
	_scroll.size = Vector2(width+64,maxf(100,_letter.top()-115))
	_scroll.position = Vector2((size.x-_scroll.size.x)*.5,94)

func restore_focus() -> void:
	_notes.grab_focus()
