extends Control

## 201 室内同住者短对话底栏。读完末句才发出交谈意图；本时段已聊过允许本地重复回看。
signal closed
signal speaker_changed(id: String)
signal chat_completed(id: String)

const ReadingBar := preload("../../story/dialogue/reading_bar.gd")
const Actions := preload("../../story/dialogue/reading_actions.gd")

var _mates: Array = []
var _words: Dictionary = {}
var _current: Dictionary = {}
var _lines := PackedStringArray()
var _index := 0
var _sent := false
var _host := Control.new()

func setup(mates: Array, initial_id: String, words: Dictionary) -> void:
	name = "HousemateTalk"
	_mates = mates
	_words = words
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	mouse_filter = MOUSE_FILTER_STOP
	add_child(_host)
	_host.set_anchors_and_offsets_preset(PRESET_FULL_RECT)

	var picked: Dictionary = mates[0]
	for mate: Dictionary in mates:
		if str(mate.get("id", "")) == initial_id:
			picked = mate
			break
	_select(picked, false)

func _select(mate: Dictionary, notify := true) -> void:
	_current = mate
	_index = 0
	_sent = false
	_lines = _split_lines(mate)
	if notify:
		speaker_changed.emit(str(mate.get("id", "")))
	_render()

func _split_lines(mate: Dictionary) -> PackedStringArray:
	var result := PackedStringArray()
	var raw := str(mate.get("line", "")).replace("\r\n", "\n").replace("\r", "\n")
	for chunk: String in raw.split("\n", false):
		var trimmed := chunk.strip_edges()
		if not trimmed.is_empty():
			result.append(trimmed)
	if result.is_empty():
		result.append(_t("quiet_line", {"name": str(mate.get("name", ""))}))
	return result

func _render() -> void:
	for child in _host.get_children():
		_host.remove_child(child)
		child.queue_free()

	var speaker := str(_current.get("name", ""))
	var chatted := bool(_current.get("chatted", false))
	var status := _t("talk_reread") if chatted else ""
	var final_line := _index >= _lines.size() - 1

	var bar := ReadingBar.new()
	_host.add_child(bar)
	bar.setup(speaker, str(_words.get("dialogue.advance", "")), false, status)
	bar.body.text = _lines[_index]
	bar.advance.pressed.connect(_advance)

	if _mates.size() > 1:
		var current_id := str(_current.get("id", ""))
		for mate: Dictionary in _mates:
			var mate_id := str(mate.get("id", ""))
			var switch_btn := Button.new()
			switch_btn.name = "SwitchSpeaker_" + mate_id
			switch_btn.text = str(mate.get("name", ""))
			switch_btn.toggle_mode = true
			switch_btn.button_pressed = mate_id == current_id
			bar.alternative.add_child(switch_btn)
			Actions.header(switch_btn)
			if mate_id != current_id:
				switch_btn.pressed.connect(_select.bind(mate, true))
			else:
				switch_btn.mouse_default_cursor_shape = CURSOR_ARROW
				switch_btn.pressed.connect(func(): switch_btn.set_pressed_no_signal(true))

	if not chatted or not final_line:
		var close_btn := Button.new()
		close_btn.name = "CloseTalk"
		close_btn.text = _t("talk_close")
		bar.alternative.add_child(close_btn)
		Actions.decorate(close_btn, Actions.Back)
		close_btn.pressed.connect(closed.emit)

	bar.arrange()
	bar.advance.grab_focus.call_deferred()

func _advance() -> void:
	if _index < _lines.size() - 1:
		_index += 1
		_render()
		return
	if bool(_current.get("chatted", false)):
		closed.emit()
		return
	if _sent:
		return
	_sent = true
	chat_completed.emit(str(_current.get("id", "")))

func _t(key: String, params: Dictionary = {}) -> String:
	var raw := str(_words.get("housemates." + key, ""))
	if raw.is_empty() or params.is_empty():
		return raw
	return raw.format(params)
