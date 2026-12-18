extends "res://generated/egogui/page.gd"
## 街区对战的公开盘面。随时只向宿主取一帧，没有席位、应答或结算接口。

const HUD := preload("../match/chrome.gd")
const Table := preload("../arena/table.gd")
const Transport := preload("transport.gd")
const STEP_SECONDS := 0.42

@onready var _table: Table = %Table
@onready var _bar: Transport = %Transport

var _read: Callable
var _result: Dictionary
var _back: Button
var _length := 0
var _index := -1
var _pending := -1
var _playing := false
var _refresh_cards := false
var _rate := 1
var _elapsed := 0.0

func bind_replay(read: Callable) -> void:
	_read = read

func setup(model: Dictionary) -> void:
	mount(model)
	canvas.oversampling_with_scale = CanvasItem.OVERSAMPLING_WITH_SCALE_ENABLED
	_back = HUD.button(_table.navigation,"Back",words["challenge.return"],_leave)
	_back.custom_minimum_size.x = 146
	_length = model.get("length",0)
	var seats: Array[Dictionary] = []
	for seat: Dictionary in model.get("seats",[]): seats.append(seat)
	if _length<=0 or not _read.is_valid() or seats.size()!=2:
		_unavailable()
		return
	_result = model.result
	_table.prepare(words,model.sleeve,%Shade)
	_table.reset(words,seats,{},false)
	_bar.setup(words,_length,model.personal)
	_bar.seek_requested.connect(_request_seek)
	_bar.toggle_requested.connect(_toggle)
	_bar.speed_requested.connect(_speed)
	adapt()
	if not _present(0): return
	if _length>1: _bar.focus_play()
	else: _back.grab_focus.call_deferred()

func adapt() -> void:
	if _bar: _bar.fit(tall)

func refresh_story_cards(_model: Dictionary) -> void:
	_refresh_cards = true

func _process(delta: float) -> void:
	if not is_visible_in_tree() or _index<0: return
	if _table.inspecting():
		if _playing: _pause()
		_pending = -1
		return
	# 高采样率的拖动只显示本渲染帧最后一次请求的位置。
	if _pending>=0:
		var frame := _pending
		_pending = -1
		_present(frame)
		return
	if _refresh_cards: _present(_index,false,true)
	if not _playing: return
	_elapsed += delta*_rate
	if _elapsed>=STEP_SECONDS:
		_elapsed = fmod(_elapsed,STEP_SECONDS)
		_present(_index+1,true)

func _present(index: int, advance := false, refresh := false) -> bool:
	if index==_index and not refresh: return true
	_refresh_cards = false
	var snapshot: Variant = _read.call(index) if _read.is_valid() else null
	if not snapshot is Dictionary or not snapshot.has_all(["turn","team","phase","first","seat","a","b"]):
		_unavailable()
		return false
	var frame: Dictionary = snapshot.duplicate()
	frame.erase("voices")
	frame.erase("hands")
	if not advance: _table.clear_banner()
	_table.present(frame,advance and _rate==1)
	_index = index
	var last := index==_length-1
	if last: _playing = false
	_table.status.text = ""
	if last:
		var outcome: String = words["arena.outcome."+_result.winner]
		var reason := preload("../arena/scoreboard.gd").outcome_reason(_result,words)
		_table.status.text = outcome if reason.is_empty() else outcome+"\n"+reason
		_table.status.add_theme_color_override("font_color",HUD.GOLD)
	_bar.display(_index,_playing,_rate)
	return true

func _request_seek(index: int) -> void:
	if _index<0 or _table.inspecting(): return
	_playing = false
	_elapsed = 0.0
	_table.clear_banner()
	_pending = clampi(index,0,_length-1)
	if _pending==_index: _bar.display(_index,false,_rate)

func _pause() -> void:
	_playing = false
	_elapsed = 0.0
	_table.clear_banner()
	_bar.display(_index,false,_rate)

func _toggle() -> void:
	if _index<0 or _length<2 or _table.inspecting(): return
	if _playing:
		_pause()
		return
	if _pending>=0:
		var target := _pending
		_pending = -1
		if not _present(target): return
	if _index==_length-1 and not _present(0): return
	_elapsed = 0.0
	_playing = true
	_bar.display(_index,true,_rate)

func _speed() -> void:
	if _index<0 or _table.inspecting(): return
	_rate = 1 if _rate==4 else _rate*2
	_table.clear_banner()
	_bar.display(_index,_playing,_rate)

func _unavailable() -> void:
	_index = -1
	_pending = -1
	_playing = false
	set_process(false)
	_table.hide()
	_bar.hide()
	var warning := PanelContainer.new()
	warning.custom_minimum_size.x = 630
	HUD.panel(warning,HUD.GOLD,30)
	%ReplayError.add_child(warning)
	var box := Skylight.column(warning,24)
	box.add_child(line(words["replay.unavailable"],24,HUD.FOREGROUND))
	_back.reparent(box,false)
	%ReplayError.show()
	_back.grab_focus.call_deferred()

func _input(event: InputEvent) -> void:
	if _index<0 or not is_visible_in_tree() or _table.inspecting() or not event.is_pressed(): return
	var target := _pending if _pending>=0 else _index
	if event is InputEventKey:
		if event.is_command_or_control_pressed() or event.alt_pressed: return
		match event.keycode:
			KEY_HOME: _request_seek(0)
			KEY_END: _request_seek(_length-1)
			KEY_LEFT: _request_seek(target-1)
			KEY_RIGHT: _request_seek(target+1)
			KEY_SPACE:
				if not event.echo: _toggle()
			KEY_F:
				if not event.echo: _speed()
			KEY_V:
				if not event.echo: _table.switch_view()
			_: return
	elif event is InputEventJoypadButton:
		match event.button_index:
			JOY_BUTTON_LEFT_SHOULDER: _request_seek(target-1)
			JOY_BUTTON_RIGHT_SHOULDER: _request_seek(target+1)
			_: return
	else: return
	get_viewport().set_input_as_handled()

func close_modal() -> bool:
	if not _table.inspecting(): return false
	_pause()
	_table.close_card()
	return true

func _leave() -> void:
	if not close_modal(): intent.emit("back",{})

func _exit_tree() -> void:
	_read = Callable()
