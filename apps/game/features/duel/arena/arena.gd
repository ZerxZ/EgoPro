extends "res://generated/egogui/page.gd"

const Scoreboard = preload("res://features/duel/arena/scoreboard.gd")
const SeatPicker = preload("res://features/duel/arena/seat_picker.gd")
const Art = preload("res://features/duel/arena/seat_art.gd")
const PlayIcon = preload("res://generated/starcity/art/icons/play.svg")
const PauseIcon = preload("res://generated/starcity/art/icons/pause.svg")

var _watch: Callable
var _read: Callable
var _status: Callable
var _pause: Button
var _speed: Button
var _caption: Label
var _back: Button
var _end: Scoreboard
var _picker: SeatPicker
var _editing: Button
var _seats: Array[Dictionary] = []
var _paused := false
var _rate := 1
var _elapsed := 0.0
var _poll := 0.0

func _ready() -> void:
	set_process(false)

func bind_feed(watch: Callable, read: Callable, status: Callable) -> void:
	_watch = watch
	_read = read
	_status = status

func setup(model: Dictionary) -> void:
	mount(model)
	_back = action(%Header, "Back", "arena.back", "back")
	%Table.prepare(words,model.sleeve)
	var plate_box := PanelContainer.new()
	var surface := Skylight.panel(Color("dff5ff"), 12)
	surface.content_margin_left = 20
	surface.content_margin_right = 20
	plate_box.add_theme_stylebox_override("panel", surface)
	Skylight.fill(plate_box)
	%Header.add_child(plate_box)
	_caption = Skylight.label(words["arena.title"], 22 if tall else 26)
	_caption.name = "Status"
	_caption.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	plate_box.add_child(_caption)
	_pause = Skylight.button(words["arena.pause"])
	_pause.name = "Pause"
	for tint in ["icon_normal_color","icon_hover_color","icon_focus_color","icon_pressed_color"]:
		_pause.add_theme_color_override(tint, Skylight.BLUE)
	_pause.add_theme_constant_override("icon_max_width",21)
	_pause.pressed.connect(_toggle_pause)
	_speed = Skylight.button("", true)
	_speed.name = "Speed"
	_speed.pressed.connect(_toggle_speed)
	for btn: Button in [_pause, _speed]:
		for mode in ["normal","hover","pressed"]:
			var box := btn.get_theme_stylebox(mode)
			box.content_margin_left = 14
			box.content_margin_right = 14
		btn.visible = false
		%Table.playback.add_child(btn)
	%Lineup.setup(model, _start, %Header)
	%Lineup.pick_requested.connect(_pick)
	%Lineup.focus_first()

func adapt() -> void:
	var side := roundi(maxf(28.0, (canvas.size.x - 1560) * 0.5))
	for edge in ["margin_left", "margin_right"]:
		%Layout.add_theme_constant_override(edge, side if %Header.visible else 0)
	for edge in ["margin_top", "margin_bottom"]:
		%Layout.add_theme_constant_override(edge, 22 if %Header.visible else 0)
	if _caption:
		_caption.add_theme_font_size_override("font_size",22 if tall else 26)

func _pick(seat: String, source: Button, options: Array) -> void:
	if is_instance_valid(_picker): return
	_editing = source
	%Layout.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_DISABLED
	%Layout.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	_picker = SeatPicker.new()
	canvas.add_child(_picker)
	_picker.closed.connect(close_modal)
	_picker.setup(words,seat,source,options)

func close_modal() -> bool:
	if not is_instance_valid(_picker): return false
	_picker.hide()
	_picker.queue_free()
	_picker = null
	%Layout.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_INHERITED
	%Layout.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_INHERITED
	_editing.grab_focus.call_deferred()
	return true

func _start() -> void:
	if is_processing() or is_instance_valid(_picker): return
	_clear_result()
	_seats = %Lineup.seats()
	_paused = false
	_rate = 1
	_elapsed = 0.0
	_poll = 0.0
	%Shade.color.a = 0.90
	%Lineup.hide()
	_back.reparent(%Table.navigation,false)
	%Table.navigation.move_child(_back,0)
	%Header.hide()
	adapt()
	%Table.offset_bottom = 0.0
	%Table.modulate = Color.WHITE
	%Table.reset(words,_seats)
	%Table.show()
	var people := PackedStringArray()
	var decks := PackedStringArray()
	for seat in _seats:
		people.append(seat.id)
		decks.append(seat.deck_id)
	if not _watch.is_valid() or not _read.is_valid() or not _status.is_valid():
		_finish({"error":"error.arena"})
		return
	if not _watch.call(people,decks):
		_finish({"error":"error.arena_lineup"})
		return
	%Table.status.text = words["arena.waiting"]
	_speed.text = words["arena.speed"].format({"speed":_rate})
	_pause.text = words["arena.pause"]
	_pause.icon = PauseIcon
	_speed.show()
	_pause.show()
	_pause.grab_focus.call_deferred()
	set_process(true)

func _process(delta: float) -> void:
	if not is_visible_in_tree(): return
	# 房间进度独立于变速和暂停。故障立即展示，不能在旧帧队列之后才提示。
	_poll -= delta
	if _poll <= 0.0:
		_poll = 0.20
		var live: Dictionary = _status.call()
		if live.get("state") == "fault":
			_finish(_read.call())
			return
		%Table.status.text = _progress(live)
	if _paused or %Table.inspecting(): return
	_elapsed += delta * _rate
	if _elapsed < 0.12: return
	_elapsed = fmod(_elapsed,0.12)
	var frame: Dictionary = _read.call()
	if frame.is_empty(): return
	if frame.has("winner") or frame.has("error"):
		_finish(frame)
	else:
		%Table.present(frame, _rate==1)

func _waiting(info: Dictionary) -> String:
	var actors := PackedStringArray()
	for index: int in info.get("waiting", PackedInt32Array()):
		if index >= 0 and index < _seats.size():
			actors.append(Art.code(index,_seats.size()) + " " + _seats[index].name)
	return "  /  ".join(actors)

func _progress(live: Dictionary) -> String:
	var state: String = live.get("state","protocol")
	var seconds: int = live.get("seconds",0)
	var actors := _waiting(live)
	if not actors.is_empty() and (state=="ai" or seconds>=1):
		var key := "arena.state.playing_ai" if state=="playback" else "arena.state.ai"
		if _paused: key = "arena.state.paused_ai"
		var heading: String = words[key].format({"seconds":seconds})
		return heading + ("\n" if tall else "    ") + actors
	if _paused or %Table.inspecting(): return words["arena.paused"]
	if state=="playback":
		if live.buffered == 0: return words["arena.settling"]
		return words["arena.playing_tag" if _seats.size()==4 else "arena.playing_single"]
	return words["arena.state.protocol"].format({"seconds":seconds})

func _toggle_pause() -> void:
	%Table.clear_banner()
	_paused = not _paused
	_pause.icon = PlayIcon if _paused else PauseIcon
	_pause.text = words["arena.continue" if _paused else "arena.pause"]
	%Table.status.text = _progress(_status.call())

func _unhandled_key_input(event: InputEvent) -> void:
	if not is_processing() or %Table.inspecting() or not event.pressed or event.echo: return
	match event.keycode:
		KEY_V: %Table.switch_view()
		KEY_F: _toggle_speed()
		_: return
	get_viewport().set_input_as_handled()

func _toggle_speed() -> void:
	%Table.clear_banner()
	_rate = 1 if _rate == 4 else _rate * 2
	_speed.text = words["arena.speed"].format({"speed":_rate})

func _finish(result: Dictionary) -> void:
	set_process(false)
	%Table.close_card()
	%Table.clear_banner()
	%Table.status.text = ""
	%Table.navigation.hide()
	_back.reparent(%Header,false)
	%Header.move_child(_back,0)
	%Header.show()
	adapt()
	_pause.hide()
	_speed.hide()
	%Lineup.hide()
	if result.has("last") and not result.last.is_empty():
		%Table.present(result.last,false)
	if result.has("error"):
		%Table.visible = %Table.has_frame()
	else:
		%Table.modulate = Color("ffffff55")
	_caption.text = words["arena.failed" if result.has("error") else "arena.result"]
	_end = Scoreboard.new()
	_end.name = "Failure" if result.has("error") else "Result"
	_end.z_index = 4
	%Stage.add_child(_end)
	_end.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_end.footer_changed.connect(func(height: float): %Table.offset_bottom = -height)
	_end.setup(result, words, _waiting(result), _start, _menu)

func _clear_result() -> void:
	if is_instance_valid(_end):
		_end.hide()
		_end.queue_free()
		_end = null

func _menu() -> void:
	_clear_result()
	%Shade.color.a = 0.48
	_caption.text = words["arena.title"]
	%Table.hide()
	%Lineup.show()
	%Lineup.focus_first()
