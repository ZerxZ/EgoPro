extends RefCounted
## 连锁快捷键只暂时覆盖常驻模式。松开最近按键时恢复上一个仍在按住的按键。
var _held: Array[int] = []


func set_pressed(source: int, down: bool) -> bool:
	if source not in [KEY_A, KEY_S, MOUSE_BUTTON_RIGHT] or _held.has(source) == down:
		return false
	if down:
		_held.append(source)
	else:
		_held.erase(source)
	return true


func reset() -> bool:
	if _held.is_empty():
		return false
	_held.clear()
	return true


func mode(preference: String) -> String:
	if _held.is_empty():
		return preference
	return "on" if _held.back() == KEY_A else "off"


func hint() -> String:
	if _held.is_empty():
		return ""
	match _held.back():
		KEY_A: return BackendBridge.ui_text("duel.settings.hold_a")
		KEY_S: return BackendBridge.ui_text("duel.settings.hold_s")
		_: return BackendBridge.ui_text("duel.settings.hold")
