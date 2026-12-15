extends Button

signal changed(fast: bool)
const UI := preload("chrome.gd")
var tempo := preload("duel_tempo.gd").new()
var _words: Dictionary

func setup(words: Dictionary) -> void:
	_words = words
	visible = not get_tree().root.get_meta("reduce_motion",false)
	if not visible: return
	icon = preload("res://generated/starcity/art/icons/fast-forward.svg")
	add_theme_constant_override("icon_max_width",21)
	add_theme_constant_override("h_separation",6)
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	pressed.connect(toggle_speed)
	_show_rate(get_tree().root.get_meta("fast_duel_motion",false))

func toggle_speed() -> void:
	if not is_visible_in_tree(): return
	var fast := tempo.rate == 1.0
	_show_rate(fast)
	get_tree().root.set_meta("fast_duel_motion",fast)
	changed.emit(fast)

func _show_rate(fast: bool) -> void:
	tempo.set_fast(fast)
	UI.dress(self,fast)
	text = "%d×" % int(tempo.rate)
	accessibility_name = _words["home.duel_fast" if fast else "home.duel_normal"]
	tooltip_text = _words["table.duel_speed"]
