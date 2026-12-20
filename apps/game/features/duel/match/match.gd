extends "res://generated/egogui/page.gd"

const Prep := preload("res://features/duel/prep/prep.tscn")
const Play := preload("res://features/duel/match/play.tscn")
const Failure := preload("seat_failure.tscn")
const Trial := preload("res://generated/egogui/decks/local_trial.gd")
const EditorStyle := preload("res://generated/egogui/decks/editor_style.gd")
const Catalog := preload("../lineup_catalog.gd")
var _model: Dictionary
var _screen: Control
var _start: Callable
var _read: Callable
var _answer: Callable
var _stop: Callable
var _scout: Callable
var _materials: Callable
var _fault: Callable
var _catalog: Catalog
var _permission: Trial

func bind_catalog(catalog: Callable, cover: Callable, authorize: Callable) -> void:
	_catalog = Catalog.new(catalog,cover,authorize)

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
	# 席位、封面回调只属于本页，不能回填到桥接层持有的视图。
	_model = model.duplicate()
	if _catalog and not await _catalog.populate(self,_model): return
	if _direct_match(): _battle(model.deck_id,model.opponent_id)
	else: _prepare()

func _direct_match() -> bool:
	return _model.get("family_tag",false) or _model.get("borrowed",false) or _model.get("local_trial",false)

func _page(scene: PackedScene) -> void:
	if is_instance_valid(_screen):
		_screen.hide()
		_screen.queue_free()
	_screen = scene.instantiate()
	canvas.add_child(_screen)
	_screen.set_anchors_and_offsets_preset(PRESET_FULL_RECT)

func _prepare() -> void:
	if _direct_match():
		intent.emit("back",{})
		return
	_stop.call()
	_page(Prep)
	_screen.start_match.connect(_request_match)
	_screen.back_requested.connect(func(): intent.emit("back",{}))
	_screen.setup(_model)

func _lineup(mine: String, opponent: String) -> PackedStringArray:
	var seats := PackedStringArray()
	for seat in _model.get("tag_seats",[]): seats.append(seat.deck.id)
	return PackedStringArray([mine,opponent]) if seats.is_empty() else seats

func _request_match(mine: String, opponent: String) -> void:
	if _permission: return
	var seats := _lineup(mine,opponent)
	if _catalog and _catalog.needs_approval(seats):
		_stop.call()
		_model.deck_id = mine
		_model.opponent_id = opponent
		_screen.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_DISABLED
		_screen.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
		_screen.process_mode = Node.PROCESS_MODE_DISABLED
		_permission = Trial.new()
		_permission.theme = EditorStyle.make_theme(get_theme_default_font(),get_tree().root.get_meta("card_emphasis"))
		canvas.add_child(_permission)
		_permission.dismissed.connect(_cancel_match)
		_permission.accepted.connect(_launch.bind(mine,opponent))
		var mode := int(_model.get("partner_mode",0))
		_permission.setup_match(words,func(action: String, index: int):
			return _catalog.authorize.call(seats,mode,action,index))
		return
	_battle(mine,opponent)

func _cancel_match() -> void:
	_permission.close()
	_permission = null
	_prepare()

func _launch(mine: String, opponent: String) -> void:
	_permission.close()
	_permission = null
	_battle(mine,opponent)

func _battle(mine: String, opponent: String) -> void:
	_model.deck_id = mine
	_model.opponent_id = opponent
	if not _start.call(_lineup(mine,opponent),_model.get("partner_mode",0)):
		_prepare()
		return
	_page(Play)
	_screen.restart.connect(_request_match.bind(mine,opponent))
	_screen.retry_save.connect(func(): intent.emit("retry_challenge",{}))
	_screen.leave.connect(_prepare)
	_screen.interrupted.connect(_interrupted.bind(mine,opponent))
	_screen.speed_changed.connect(func(fast: bool): intent.emit("duel_motion",{"fast_duel_motion":fast}))
	_screen.setup(_model,_read,_answer,_scout,_materials,_fault)

func _interrupted(result: Dictionary, mine: String, opponent: String) -> void:
	# 整页撤下旧手牌、演出和查卡弹窗。新页面只接收后端遮蔽后的盘面。
	var sleeve: Texture2D = _screen.get_node("Field").sleeve
	var flat: bool = _screen.flat
	_stop.call()
	_page(Failure)
	_screen.restart.connect(_request_match.bind(mine,opponent))
	_screen.leave.connect(_prepare)
	_screen.setup(_model,result,sleeve,flat)

func close_modal() -> bool:
	if _permission:
		_cancel_match()
		return true
	return is_instance_valid(_screen) and _screen.close_modal()
