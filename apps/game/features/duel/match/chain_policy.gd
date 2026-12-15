extends RefCounted
## 决斗者的连锁询问偏好。只接受核心明确给出的 pass_chain。
const MODES := ["auto","ask","skip"]
var _index := 0
var _held: Array[int] = []

func preference() -> String:
	return MODES[_index]

func set_preference(value: String) -> void:
	var index := MODES.find(value)
	if index >= 0: _index = index

func overridden() -> bool:
	return not _held.is_empty()

func mode() -> String:
	if _held: return "ask" if _held.back() == KEY_A else "skip"
	return preference()

func cycle() -> void:
	_index = (_index+1)%MODES.size()

func hold(source: int, pressed: bool) -> bool:
	if source not in [KEY_A,KEY_S,MOUSE_BUTTON_RIGHT] or _held.has(source) == pressed: return false
	if pressed: _held.append(source)
	else: _held.erase(source)
	return true

func reset_keys() -> void:
	_held.clear()

func pass_option(question: Dictionary) -> Dictionary:
	if question.get("type","") != "select_chain" or not question.get("cancel",false): return {}
	for choice in question.choices:
		if choice.kind == "pass_chain": return choice
	return {}

func automatic(question: Dictionary) -> Dictionary:
	match mode():
		"skip": return pass_option(question)
		"auto":
			if question.get("free_chain",false): return pass_option(question)
	return {}
