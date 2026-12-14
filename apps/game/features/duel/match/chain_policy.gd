extends RefCounted
## 决斗者的连锁询问偏好。只接受核心明确给出的 pass_chain。
const MODES := ["auto","ask","skip"]
var _index := 0
var _held: Array[Key] = []

func mode() -> String:
	if _held: return "ask" if _held.back() == KEY_A else "skip"
	return MODES[_index]

func cycle() -> void:
	_index = (_index+1)%MODES.size()

func hold(key: Key, pressed: bool) -> void:
	_held.erase(key)
	if pressed: _held.append(key)

func reset_keys() -> void:
	_held.clear()

func pass_option(question: Dictionary) -> Dictionary:
	if question.get("type","") != "select_chain": return {}
	for choice in question.choices:
		if choice.kind == "pass_chain": return choice
	return {}

func automatic(question: Dictionary) -> Dictionary:
	var option := pass_option(question)
	if option.is_empty() or mode() == "ask": return {}
	if mode() == "skip" or question.choices.size() == 1: return option
	return {}
