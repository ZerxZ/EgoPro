extends VBoxContainer

## 轻量触屏租金输入组件。支持步进、快捷档位与原生数字输入。
signal changed(amount: int, valid: bool)
signal submitted

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")

var amount := 0
var valid := true
var _min_rent := 0
var _max_rent := 999999
var _input := LineEdit.new()
var _error: Label
var _down5: Button
var _down1: Button
var _up1: Button
var _up5: Button
var _syncing := false
var _words: Dictionary

func setup(words: Dictionary, options: Dictionary) -> void:
	_words = words
	_min_rent = int(options.get("min", 0))
	_max_rent = int(options.get("max", 999999))
	amount = clampi(int(options.get("value", _min_rent)), _min_rent, _max_rent)
	add_theme_constant_override("separation", 12)

	var stepper := Skylight.row(self, 8)
	_down5 = _step_btn("RentDown5", "lease.step_down_5", -5)
	_down1 = _step_btn("RentDown1", "lease.step_down_1", -1)
	stepper.add_child(_down5)
	stepper.add_child(_down1)

	_input.name = "RentInput"
	_input.accessibility_name = words["lease.input_label"]
	_input.alignment = HORIZONTAL_ALIGNMENT_CENTER
	_input.custom_minimum_size = Vector2(130, 56)
	_input.max_length = 6
	_input.virtual_keyboard_type = LineEdit.KEYBOARD_TYPE_NUMBER
	_input.select_all_on_focus = true
	_input.add_theme_font_size_override("font_size", 25)
	_input.add_theme_color_override("font_color", Color.WHITE)
	_input.add_theme_color_override("caret_color", Palette.glow())
	var field := Skylight.panel(Palette.night(), 8)
	field.border_width_bottom = 2
	field.border_color = Palette.glow()
	_input.add_theme_stylebox_override("normal", field)
	_input.add_theme_stylebox_override("focus", Palette.ring())
	_input.text = str(amount)
	_input.text_changed.connect(_on_text)
	_input.text_submitted.connect(func(_v: String): submitted.emit())
	Skylight.fill(_input)
	stepper.add_child(_input)

	var unit := Skylight.label(words["lease.unit"], 20, Palette.muted())
	stepper.add_child(unit)

	_up1 = _step_btn("RentUp1", "lease.step_up_1", 1)
	_up5 = _step_btn("RentUp5", "lease.step_up_5", 5)
	stepper.add_child(_up1)
	stepper.add_child(_up5)

	var presets := HFlowContainer.new()
	presets.add_theme_constant_override("h_separation", 8)
	presets.add_theme_constant_override("v_separation", 8)
	if bool(options.get("allow_zero", false)) and _min_rent == 0:
		presets.add_child(_preset("RentPresetFree", words["lease.preset_free"], 0))
	var default_rent := int(options.get("default_rent", -1))
	if default_rent >= _min_rent and bool(options.get("show_default", false)):
		presets.add_child(_preset("RentPresetDefault",
			words["lease.preset_default"].format({"rent": default_rent}), default_rent))
	var keep_rent := int(options.get("keep_rent", -1))
	if keep_rent >= _min_rent and bool(options.get("show_keep", false)):
		presets.add_child(_preset("RentPresetKeep",
			words["lease.preset_keep"].format({"rent": keep_rent}), keep_rent))
	if presets.get_child_count() > 0:
		add_child(presets)
	else:
		presets.free()

	_error = Skylight.label("", 19, Palette.accent())
	_error.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_error.visible = false
	add_child(_error)
	_update_steppers()

func set_value(value: int) -> void:
	amount = clampi(value, _min_rent, _max_rent)
	valid = true
	_syncing = true
	_input.text = str(amount)
	_syncing = false
	_error.visible = false
	_update_steppers()
	changed.emit(amount, true)

func _step_btn(node_name: String, key: String, delta: int) -> Button:
	var btn := Skylight.button(_words[key], false)
	btn.name = node_name
	btn.custom_minimum_size = Vector2(56, 56)
	btn.add_theme_font_size_override("font_size", 20)
	for state in ["normal", "hover", "pressed", "hover_pressed", "disabled"]:
		var face := btn.get_theme_stylebox(state) as StyleBoxFlat
		if face:
			face.content_margin_left = 8
			face.content_margin_right = 8
	btn.pressed.connect(func(): set_value((amount if valid else _min_rent) + delta))
	return btn

func _preset(node_name: String, caption: String, target: int) -> Button:
	var btn := Skylight.button(caption, false)
	btn.name = node_name
	btn.custom_minimum_size = Vector2(0, 48)
	btn.add_theme_font_size_override("font_size", 18)
	for state in ["normal", "hover", "pressed", "hover_pressed", "disabled"]:
		var face := btn.get_theme_stylebox(state) as StyleBoxFlat
		if face:
			face.content_margin_left = 14
			face.content_margin_right = 14
	btn.pressed.connect(func(): set_value(target))
	return btn

func _on_text(raw: String) -> void:
	if _syncing: return
	var trimmed := raw.strip_edges()
	var ok := not trimmed.is_empty() and trimmed.length() <= 6 and trimmed.is_valid_int() \
		and not trimmed.begins_with("-") and not trimmed.begins_with("+")
	if ok:
		var parsed := trimmed.to_int()
		if parsed >= _min_rent and parsed <= _max_rent:
			amount = parsed
			valid = true
			_error.visible = false
			_update_steppers()
			changed.emit(amount, true)
			return
	valid = false
	_error.text = _words["lease.invalid_range"].format({"min": _min_rent, "max": _max_rent})
	_error.visible = true
	_update_steppers()
	changed.emit(amount, false)

func _update_steppers() -> void:
	var current := amount if valid else _min_rent
	_down5.disabled = current <= _min_rent
	_down1.disabled = current <= _min_rent
	_up1.disabled = current >= _max_rent
	_up5.disabled = current >= _max_rent
