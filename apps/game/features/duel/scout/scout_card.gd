extends Button
## 没有可见卡片时只显示统一背面，不保留旧提示和点击数据。
signal inspect(card: Dictionary)

const UI := preload("../match/chrome.gd")
var _face := preload("res://generated/egogui/cards/card_face.gd").new()
var _card := {}

func _init() -> void:
	mouse_filter = MOUSE_FILTER_PASS
	for state in ["normal","disabled","hover","focus","pressed"]:
		var ring := UI.Style.panel(Color.TRANSPARENT,8)
		if state in ["hover","focus","pressed"]:
			ring.border_color = UI.LIGHT if state=="hover" else UI.GOLD
			ring.set_border_width_all(3)
			ring.set_expand_margin_all(4)
		add_theme_stylebox_override(state,ring)
	_face.compact_border = 4
	add_child(_face)
	_face.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	pressed.connect(_read)

func present(card: Dictionary, unknown: String) -> void:
	disabled = card.get("id",0)<=0 or card.get("hidden",false)
	focus_mode = FOCUS_NONE if disabled else FOCUS_ALL
	_card = {} if disabled else card
	accessibility_name = unknown if disabled else _card.name
	tooltip_text = accessibility_name
	mouse_default_cursor_shape = CURSOR_ARROW if disabled else CURSOR_POINTING_HAND
	_face.setup(_card,true)

func _read() -> void:
	if disabled: return
	grab_focus()
	inspect.emit(_card)
