extends RefCounted

static func gamepad(event: InputEventJoypadButton) -> String:
	if not event.pressed: return ""
	match event.button_index:
		JOY_BUTTON_A: return "add"
		JOY_BUTTON_X: return "remove"
		JOY_BUTTON_Y: return "inspect"
	return ""

## 编辑文本与输入法拥有全部按键。卡位之间通过 Godot 焦点邻居移动。
static func action(event: InputEventKey, focus: Control, tile: bool) -> String:
	if not event.pressed or event.echo or event.alt_pressed: return ""
	if focus is LineEdit or focus is TextEdit: return ""
	if event.is_command_or_control_pressed():
		match event.keycode:
			KEY_S: return "save"
			KEY_F: return "search"
			KEY_Z: return "redo" if event.shift_pressed else "undo"
			KEY_Y: return "redo"
		return ""
	match event.keycode:
		KEY_S: return "sort"
		KEY_R: return "shuffle"
		KEY_T: return "draw"
		KEY_TAB: return "filters"
		KEY_SPACE: return "inspect"
		KEY_LEFT: return "" if tile else "prev"
		KEY_RIGHT: return "" if tile else "next"
		KEY_ENTER,KEY_KP_ENTER: return "add" if tile else ""
		KEY_DELETE: return "remove" if tile else ""
		KEY_X: return "switch" if tile else ""
	return ""
