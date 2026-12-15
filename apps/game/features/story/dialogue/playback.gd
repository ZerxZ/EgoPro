extends Node

## 只在本页内推进一句话。计时跟随节点生命周期，离场后不会向下一页补发输入。
signal finished

enum Mode { CONFIRM, DELAY, REVEAL, DONE }

var _body: Label
var _button: Button
var _continue_label: String
var _last_label: String
var _beats: Array
var _index := 0
var _mode := Mode.DONE
var _remaining := 0.0
var _rate := 30.0
var _visible := 0.0

func start(body: Label, button: Button, beats: Array, speed: float, next_label: String) -> void:
	_body = body
	_button = button
	_continue_label = next_label
	_last_label = button.text
	_beats = beats
	_rate = 30.0 * speed
	_button.pressed.connect(_confirm)
	_show_beat()

func _show_beat() -> void:
	var beat: Dictionary = _beats[_index]
	if beat["clear"]:
		_body.text = ""
	_visible = _body.text.length()
	_body.text += beat.text
	_body.visible_characters = -1
	_button.text = _last_label if _index == _beats.size() - 1 else _continue_label
	if not beat.has("delay"):
		_mode = Mode.CONFIRM
	else:
		_remaining = beat.delay
		if _remaining > 0.0:
			_mode = Mode.DELAY
		else:
			# 自动继续时按显示速度揭示末段，避免整句话只闪一帧。
			_mode = Mode.REVEAL
			_body.visible_characters = int(_visible)
	set_process(_mode != Mode.CONFIRM)

func _process(delta: float) -> void:
	if not _body.is_visible_in_tree() or is_queued_for_deletion():
		return
	match _mode:
		Mode.DELAY:
			_remaining -= delta
			if _remaining <= 0.0:
				_advance()
		Mode.REVEAL:
			_visible += delta * _rate
			if _visible >= _body.text.length():
				_body.visible_characters = -1
				_advance()
			else:
				_body.visible_characters = int(_visible)

func _confirm() -> void:
	if not _body.is_visible_in_tree(): return
	if _mode == Mode.CONFIRM:
		_advance()
	elif _mode == Mode.REVEAL:
		_visible = _body.text.length()
		_body.visible_characters = -1

func _advance() -> void:
	_index += 1
	if _index < _beats.size():
		_show_beat()
		return
	set_process(false)
	_mode = Mode.DONE
	finished.emit()
