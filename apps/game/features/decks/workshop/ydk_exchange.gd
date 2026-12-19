extends CenterContainer

signal applied(draft: Dictionary)
signal dismissed

const Style := preload("res://generated/egogui/skin.gd")
const Ui := preload("res://generated/egogui/decks/editor_style.gd")
var _words: Dictionary
var _edit: Callable
var _revision: int
var _sheet: PanelContainer
var _text: TextEdit
var _note: Label
var _apply: Button
var _source: String

func setup(words: Dictionary, edit: Callable, revision: int) -> void:
	_words = words
	_edit = edit
	_revision = revision
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_sheet = PanelContainer.new()
	_sheet.add_theme_stylebox_override("panel",Ui.pane(0,0.99))
	add_child(_sheet)
	var body := Style.column(Style.pad(_sheet,28,24),17)
	var header := Style.row(body)
	var title := Style.label(words["workshop.ydk_title"],30,Ui.PAPER)
	Style.fill(title)
	header.add_child(title)
	_button(header,"CloseYdk","common.back",dismissed.emit)
	var help := Style.label(words["workshop.ydk_hint"],21,Ui.MUTED)
	help.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	body.add_child(help)
	_text = TextEdit.new()
	_text.name = "YdkText"
	_text.add_theme_font_size_override("font_size",22)
	_text.add_theme_color_override("font_color",Color.WHITE)
	_text.add_theme_color_override("caret_color",Style.SUN)
	var area := Ui.panel(Ui.Palette.deep(),15)
	_text.add_theme_stylebox_override("normal",area)
	_text.add_theme_stylebox_override("focus",Ui.panel(Color.TRANSPARENT,0,Ui.Palette.glow()))
	Style.fill(_text,true)
	body.add_child(_text)
	_note = Style.label("",21,Ui.CYAN)
	_note.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	body.add_child(_note)
	var buttons := Style.row(body,16)
	_button(buttons,"CopyYdk","workshop.copy",_copy)
	_button(buttons,"CopyYdke","recipe.ydke",_copy_link)
	_button(buttons,"PasteYdk","workshop.paste",_paste)
	_apply = _button(buttons,"ImportYdk","workshop.apply",_import,true)
	Style.fill(_apply)
	resized.connect(_fit)
	_fit()
	var result: Dictionary = edit.call(revision,"export",0,"","")
	if result.has("error"):
		_message(result.error,true)
		_apply.disabled = true
		return
	_source = result.ydk
	_text.text_changed.connect(_changed)
	_text.text_set.connect(_changed)
	_text.text = _source
	_changed()
	_text.grab_focus.call_deferred()

func _fit() -> void:
	_sheet.custom_minimum_size = Vector2(minf(size.x-56,990),minf(size.y-60,940))

func _button(parent: Control, id: String, key: String, action: Callable, primary := false) -> Button:
	var button := Ui.button(parent,id,_words[key],primary)
	button.custom_minimum_size = Vector2(108,52)
	button.pressed.connect(action)
	return button

func _message(key: String, error := false) -> void:
	_note.text = _words[key]
	_note.add_theme_color_override("font_color",Ui.WARNING if error else Ui.CYAN)

func _changed() -> void:
	_apply.disabled = _text.text == _source or _text.text.strip_edges().is_empty()
	_message("workshop.ydk_ready" if _text.text == _source else "workshop.ydk_replace")

func _copy() -> void:
	DisplayServer.clipboard_set(_text.text)
	_message("workshop.copied")

func _copy_link() -> void:
	var result: Dictionary = _edit.call(_revision,"ydke",0,"","")
	if result.has("error"):
		_message(result.error,true)
		return
	DisplayServer.clipboard_set(result.ydk)
	_message("recipe.link_copied")

func _paste() -> void:
	var text := DisplayServer.clipboard_get()
	if text.is_empty(): return
	_text.text = text
	_changed()

func _import() -> void:
	var result: Dictionary = _edit.call(_revision,"import",0,"",_text.text)
	if result.has("error"):
		_message(result.error,true)
		var line := int(result.get("line",0))
		if line > 0 and line <= _text.get_line_count():
			_note.text = _words["workshop.ydk_line"].format({"line":line})
			if result.error != "error.draft_ydk": _note.text += " " + _words[result.error]
			_text.grab_focus()
			_text.set_caret_line(line-1)
			_text.select(line-1,0,line-1,_text.get_line(line-1).length())
			_text.center_viewport_to_caret()
		return
	applied.emit(result)
