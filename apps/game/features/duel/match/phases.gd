extends Control
## 六阶段共用战斗进度，伤害计算等细分状态在顶部显示完整名称。
signal pick(choice: Dictionary)
signal request_menu

const UI := preload("chrome.gd")
const ORDER := ["Draw","Standby","Main1","Battle","Main2","End"]
const TRANSITIONS := {"to_battle_phase":"Battle","to_m2":"Main2","to_end_phase":"End"}
var _choices := {}
var _dial: Button
var _rim := ShaderMaterial.new()
var _code := UI.Style.label("", 25, Color.WHITE)
var _caption := UI.Style.label("", 14, UI.GOLD)
var _words: Dictionary
var _last_style := ""

func setup(words: Dictionary) -> void:
	_words = words
	for phase in ORDER:
		var b := Button.new()
		b.name = "Phase"+phase
		b.text = words["table.phase."+phase]
		b.accessibility_name = words["arena.phase."+phase]
		b.tooltip_text = b.accessibility_name
		b.add_theme_font_size_override("font_size",17)
		b.pressed.connect(_press.bind(phase))
		add_child(b)
	_dial = Button.new()
	_dial.name = "PhaseDial"
	_dial.tooltip_text = words["table.phases_hint"]
	_dial.pressed.connect(request_menu.emit)
	add_child(_dial)
	var compass := TextureRect.new()
	compass.texture_filter = TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	compass.texture = UI.compass_texture()
	compass.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	compass.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	_rim.shader = preload("phase_compass.gdshader")
	compass.material = _rim
	_dial.add_child(compass)
	compass.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	var label := UI.Style.column(compass, -4)
	label.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	label.alignment = BoxContainer.ALIGNMENT_CENTER
	_code.add_theme_font_override("font", get_tree().root.get_meta("card_numbers"))
	for line in [_code, _caption]:
		line.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		line.clip_text = true
		label.add_child(line)
	_dial.resized.connect(_fit_text)
	present({},[])

func _fit_text() -> void:
	var font := _caption.get_theme_font("font")
	var px := 14
	while px > 11 and font.get_string_size(_caption.text, HORIZONTAL_ALIGNMENT_LEFT, -1, px).x > _dial.size.x * 0.69:
		px -= 1
	_caption.add_theme_font_size_override("font_size", px)

func fit(rects: Array[Rect2], full := false) -> void:
	if not rects: return
	for i in mini(rects.size(),get_child_count()):
		var button: Button = get_child(i)
		button.visible = not full
		button.size = rects[i].size
		button.position = rects[i].position
	_dial.visible = full
	if full:
		_dial.size = Vector2.ONE*clampf(rects[5].size.x*1.72,88,102)
		_dial.position = (rects[4].get_center()+rects[5].get_center()-_dial.size)/2

func _press(phase: String) -> void:
	if _choices.has(phase): pick.emit(_choices[phase])

func available() -> bool:
	return not _choices.is_empty()

func present(frame: Dictionary, choices: Array) -> void:
	_choices.clear()
	for item in choices:
		if TRANSITIONS.has(item.kind): _choices[TRANSITIONS[item.kind]] = item
	var phase: String = frame.get("phase","")
	if phase.begins_with("Battle") or phase.begins_with("Damage"): phase = "Battle"
	var enemy: bool = frame.get("team") == "B"
	var tint := UI.PINK if enemy else UI.LIGHT
	var code: String = _words.get("table.phase."+phase,"")
	_code.text = code if code else "—"
	_caption.text = _words.get("arena.phase."+phase,"")
	_caption.visible = not _caption.text.is_empty()
	_dial.accessibility_name = _caption.text
	var state := str(enemy,phase,_choices.keys())
	if _last_style == state: return
	_last_style = state
	_fit_text()
	_dial.disabled = not available()
	_dial.mouse_filter = MOUSE_FILTER_IGNORE if _dial.disabled else MOUSE_FILTER_STOP
	_dial.focus_mode = FOCUS_NONE if _dial.disabled else FOCUS_ALL
	_dial.mouse_default_cursor_shape = CURSOR_ARROW if _dial.disabled else CURSOR_POINTING_HAND
	_rim.set_shader_parameter("hue", Color("f6406e") if enemy else Color("1597cf"))
	_caption.add_theme_color_override("font_color",tint if _dial.disabled else UI.GOLD)
	var ring := UI.Style.panel(UI.INK,52)
	ring.set_border_width_all(2)
	ring.border_color = tint if _dial.disabled else UI.GOLD
	ring.set_expand_margin_all(1 if _dial.disabled else 3)
	ring.shadow_color = Color("030e20b0")
	ring.shadow_offset = Vector2(0,5)
	ring.shadow_size = 8
	for mode in ["normal","disabled"]: _dial.add_theme_stylebox_override(mode,ring)
	var hot := ring.duplicate() as StyleBoxFlat
	hot.border_color = Color.WHITE
	hot.shadow_color = Color("ffcd68a0")
	for mode in ["hover","pressed","focus"]: _dial.add_theme_stylebox_override(mode,hot)
	for i in ORDER.size():
		var b: Button = get_child(i)
		var active: bool = ORDER[i] == phase
		b.disabled = not _choices.has(ORDER[i])
		b.focus_mode = FOCUS_NONE if b.disabled else FOCUS_ALL
		b.mouse_filter = MOUSE_FILTER_IGNORE if b.disabled else MOUSE_FILTER_STOP
		b.mouse_default_cursor_shape = CURSOR_POINTING_HAND
		var fill := tint if active else Color("082238") if b.disabled else Color("204565")
		var box := UI.Style.panel(fill,4)
		box.skew.x = 0.08
		box.corner_radius_bottom_right = 1
		box.set_border_width_all(1 if b.disabled else 2)
		box.border_color = tint if active else Color("477797") if b.disabled else UI.GOLD
		for mode in ["normal","disabled"]: b.add_theme_stylebox_override(mode,box)
		b.add_theme_color_override("font_color",UI.GOLD)
		b.add_theme_color_override("font_disabled_color",UI.INK if active else Color("b3cfde"))
		var hover := box.duplicate() as StyleBoxFlat
		hover.bg_color = Color("147cb7")
		b.add_theme_stylebox_override("hover",hover)
		b.add_theme_stylebox_override("pressed",hover)
