extends "res://generated/egogui/page.gd"

const Prep := preload("res://features/duel/prep/prep.tscn")
const Play := preload("res://features/duel/match/play.tscn")
var _model: Dictionary
var _screen: Control
var _start: Callable
var _read: Callable
var _answer: Callable
var _stop: Callable

func bind_match(start: Callable, read: Callable, answer: Callable, stop: Callable) -> void:
	_start = start
	_read = read
	_answer = answer
	_stop = stop

func setup(model: Dictionary) -> void:
	mount(model)
	_model = model
	_prepare()

func _page(scene: PackedScene) -> void:
	if is_instance_valid(_screen):
		_screen.hide()
		_screen.queue_free()
	_screen = scene.instantiate()
	canvas.add_child(_screen)
	_screen.set_anchors_and_offsets_preset(PRESET_FULL_RECT)

func _prepare() -> void:
	_stop.call()
	_page(Prep)
	_screen.start_match.connect(_battle)
	_screen.back_requested.connect(func(): intent.emit("back",{}))
	_screen.setup(_model)

func _battle(mine: String, opponent: String) -> void:
	_model.deck_id = mine
	_model.opponent_id = opponent
	_page(Play)
	_screen.restart.connect(_battle.bind(mine,opponent))
	_screen.leave.connect(_prepare)
	_screen.setup(_model,_read,_answer)
	_start.call(mine,opponent)

func close_modal() -> bool:
	return is_instance_valid(_screen) and _screen.close_modal()
