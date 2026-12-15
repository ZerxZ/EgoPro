extends "res://generated/egogui/page.gd"

const Prep := preload("res://features/duel/prep/prep.tscn")
const Play := preload("res://features/duel/match/play.tscn")
const Failure := preload("seat_failure.tscn")
var _model: Dictionary
var _screen: Control
var _start: Callable
var _read: Callable
var _answer: Callable
var _stop: Callable
var _scout: Callable
var _materials: Callable
var _fault: Callable

func bind_match(start: Callable, read: Callable, answer: Callable, stop: Callable, scout: Callable,
		materials: Callable, fault: Callable = Callable()) -> void:
	_start = start
	_read = read
	_answer = answer
	_stop = stop
	_scout = scout
	_materials = materials
	_fault = fault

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
	_screen.interrupted.connect(_interrupted.bind(mine,opponent))
	_screen.speed_changed.connect(func(fast: bool): intent.emit("duel_motion",{"fast_duel_motion":fast}))
	_screen.setup(_model,_read,_answer,_scout,_materials,_fault)
	var lineup := PackedStringArray()
	for seat in _model.get("tag_seats",[]): lineup.append(seat.deck.id)
	if lineup.is_empty(): lineup = PackedStringArray([mine,opponent])
	_start.call(lineup,_model.get("partner_mode",0))

func _interrupted(result: Dictionary, mine: String, opponent: String) -> void:
	# 整页撤下旧手牌、演出和查卡弹窗。新页面只接收后端遮蔽后的盘面。
	var sleeve: Texture2D = _screen.get_node("Field").sleeve
	var flat: bool = _screen.flat
	_stop.call()
	_page(Failure)
	_screen.restart.connect(_battle.bind(mine,opponent))
	_screen.leave.connect(_prepare)
	_screen.setup(_model,result,sleeve,flat)

func close_modal() -> bool:
	return is_instance_valid(_screen) and _screen.close_modal()
