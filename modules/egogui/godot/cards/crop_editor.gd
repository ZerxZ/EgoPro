extends VBoxContainer
## 编辑中的 AtlasTexture 仅传给当前预览。宿主确认保存后再通知同卡缩图。

signal preview(art: LocalPrint)
signal closed

const LocalPrint := preload("local_print.gd")
const Style := preload("res://generated/egogui/skin.gd")
const Header := preload("zoom_header.gd")
const Picker := preload("crop_picker.gd")

var _picker := Picker.new()
var _view := LocalPrint.new()
var _scale := HSlider.new()
var _value := Style.label("",20,Header.AQUA)
var _hint: Label
var _auto: Button
var _skin: Callable
var _code: int
var _error: String
var _automatic: Rect2
var _using_auto := false


func setup(words: Dictionary, card: Dictionary, image: Texture2D, skin: Callable) -> void:
	_code = card.id
	_skin = skin
	_error = words["design.crop_error"]
	_view.atlas = image
	_picker.image = image
	_automatic = LocalPrint.automatic(image.get_size(),card.get("pendulum",false))
	add_theme_constant_override("separation",16)
	var modes := Style.row(self)
	var title := Style.label(words["design.crop"],30,Header.IVORY)
	Style.fill(title)
	modes.add_child(title)
	_auto = _button(modes,"CropAuto",words["design.crop_auto"],_reset.bind(Rect2()))
	var square := Vector2.ONE*minf(image.get_width(),image.get_height())/image.get_size()
	var square_mode := _button(modes,"CropSquare",words["design.crop_square"],
		_reset.bind(Rect2((Vector2.ONE-square)*0.5,square)))
	square_mode.disabled = minf(square.x,square.y)<Picker.MIN_SIDE
	_button(modes,"CropAll",words["design.crop_whole"],_reset.bind(LocalPrint.WHOLE))
	_picker.name = "CropPicker"
	_picker.custom_minimum_size.y = 230
	Style.fill(_picker,true)
	add_child(_picker)
	_picker.adjusted.connect(_update)
	_zoom_row()
	_hint = Style.label(words["design.crop_help"],19,Color("bad8e8"))
	_hint.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	add_child(_hint)
	var actions := Style.row(self,16)
	Style.fill(_button(actions,"CropCancel",words["common.cancel"],closed.emit))
	Style.fill(_button(actions,"CropSave",words["design.crop_apply"],_apply,true))
	_reset(LocalPrint.saved(_code))
	_picker.grab_focus.call_deferred()


func _button(row: Control, tag: String, caption: String, action: Callable, primary := false) -> Button:
	var btn := Style.button(caption,primary)
	btn.name = tag
	btn.custom_minimum_size.x = maxf(64,btn.get_minimum_size().x)
	_skin.call(btn,primary)
	btn.pressed.connect(action)
	row.add_child(btn)
	return btn


func _zoom_row() -> void:
	var row := Style.row(self,16)
	_button(row,"CropOut","−",func(): _picker.zoom_to(_picker.zoom()/1.15))
	_scale.min_value = 1.0
	_scale.step = 0.01
	_scale.custom_minimum_size.y = 52
	_scale.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	_scale.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	_scale.value_changed.connect(_picker.zoom_to)
	for state in ["slider","grabber_area","grabber_area_highlight"]:
		var track := Style.panel(Color("2f536c") if state=="slider" else Header.AQUA,4)
		track.content_margin_top = 4
		track.content_margin_bottom = 4
		_scale.add_theme_stylebox_override(state,track)
	Style.fill(_scale)
	row.add_child(_scale)
	_button(row,"CropIn","+",func(): _picker.zoom_to(_picker.zoom()*1.15))
	_value.custom_minimum_size.x = 78
	row.add_child(_value)


func _reset(area: Rect2) -> void:
	_picker.area = area if area.has_area() else _automatic
	_picker.queue_redraw()
	_update(not area.has_area())


func _update(automatic := false) -> void:
	_using_auto = automatic
	_auto.disabled = automatic
	_scale.set_block_signals(true)
	_scale.max_value = _picker.max_zoom()
	_scale.value = _picker.zoom()
	_scale.set_block_signals(false)
	_value.text = "%.2f×" % _picker.zoom()
	_view.frame(_picker.area)
	preview.emit(_view)


func _apply() -> void:
	var save: Callable = get_tree().root.get_meta("save_art_window",Callable())
	var area := Rect2() if _using_auto else _picker.area
	if not save.is_valid() or not save.call(_code,area):
		_hint.text = _error
		_hint.add_theme_color_override("font_color",Header.GOLD)
		return
	LocalPrint.remember(_code,area)
	get_tree().call_group(LocalPrint.viewers(_code),&"refresh_art_window")
	closed.emit()
