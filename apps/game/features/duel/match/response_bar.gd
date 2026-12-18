extends Button
## 保留正在回应的一环。点这里查发动源，下面的候选仍是自己的牌。
signal inspect(card: Dictionary)
const UI := preload("chrome.gd")
const Face := preload("res://generated/egogui/cards/card_face.gd")
const Eye := preload("res://generated/starcity/art/icons/eye.svg")
var _source := {}
var _face := Face.new()
var _side := UI.Style.label("",19,UI.LIGHT)
var _title := UI.Style.label("",22,UI.FOREGROUND)
var _targets := UI.Style.label("",18,UI.FOREGROUND)

func _ready() -> void:
	custom_minimum_size.y = 84
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	var pad := UI.Style.pad(self,14,7)
	pad.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	pad.mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED
	var row := UI.Style.row(pad,14)
	row.add_child(_face)
	_face.thumbnail_caption = false
	_face.compact_border = 2
	_face.custom_minimum_size = Vector2(50,70)
	var lines := UI.Style.column(row,3)
	UI.Style.fill(lines)
	lines.alignment = BoxContainer.ALIGNMENT_CENTER
	var header := UI.Style.row(lines,16)
	header.add_child(_side)
	header.add_child(_title)
	lines.add_child(_targets)
	_title.add_theme_font_override("font",get_tree().root.get_meta("card_heading"))
	for label: Label in [_title,_targets]:
		UI.Style.fill(label)
		label.clip_text = true
		label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	var eye := TextureRect.new()
	row.add_child(eye)
	eye.texture = Eye
	eye.custom_minimum_size.x = 24
	eye.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	eye.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	eye.self_modulate = UI.LIGHT
	pressed.connect(func(): inspect.emit(_source))

func clear() -> void:
	hide()
	if not _source.is_empty(): _face.setup({},true)
	_source = {}

func expand(value: bool) -> void:
	visible = value and not _source.is_empty()

func present(ask: Dictionary, words: Dictionary) -> void:
	var response: Dictionary = ask.get("response_to",{})
	if response.is_empty(): return
	_source = response.card
	var enemy: bool = response.side == "B"
	var accent := UI.PINK if enemy else UI.LIGHT
	for state in ["normal","hover","pressed","focus"]:
		var box := UI.Style.panel(UI.INK.lerp(accent,.11 if state=="normal" else .23),6)
		box.border_color = accent
		if state=="focus": box.set_border_width_all(2)
		box.border_width_left = 4
		add_theme_stylebox_override(state,box)
	_face.setup(_source,true)
	_side.add_theme_color_override("font_color",accent)
	_side.text = words["duel.cue.source"].format({"side":words["duel.enemy" if enemy else "duel.you"],"n":response.link})
	_title.text = _source.name
	var names := PackedStringArray()
	for target: Dictionary in response.targets:
		var owner: String = words["duel.enemy" if target.side=="B" else "duel.you"]
		names.append(owner+" "+(words["inspect.hidden"] if target.name.is_empty() else target.name))
	_targets.visible = not names.is_empty()
	_targets.text = "" if names.is_empty() else words["duel.response_targets"].format({"names":"、".join(names)})
	tooltip_text = _side.text+"   "+_title.text+"\n"+_targets.text
	accessibility_name = words["inspect.zoom"]+" "+tooltip_text
	show()
