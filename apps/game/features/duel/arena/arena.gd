extends "res://generated/egogui/page.gd"

const Formation := preload("../formation/formation.gd")
const Scoreboard = preload("res://features/duel/arena/scoreboard.gd")
const SeatPicker = preload("res://features/duel/arena/seat_picker.gd")
const Art = preload("res://features/duel/arena/seat_art.gd")
const HUD := preload("../match/chrome.gd")
const PlayIcon = preload("res://generated/starcity/art/icons/play.svg")
const PauseIcon = preload("res://generated/starcity/art/icons/pause.svg")
const EyeIcon = preload("res://generated/starcity/art/icons/eye.svg")
const Scout := preload("../scout/scout.gd")
const LocalSource := preload("ygopro_source.gd")
const WatchTrust := preload("watch_trust.gd")
const Catalog := preload("../lineup_catalog.gd")
const DeckPicker := preload("../prep/free_picker.gd")
const Trial := preload("res://generated/egogui/decks/local_trial.gd")
const EditorStyle := preload("res://generated/egogui/decks/editor_style.gd")

var _watch: Callable
var _read: Callable
var _status: Callable
var _scout: Callable
var _viewer: Scout
var _mode: Button
var _inspect: Button
var _pause: Button
var _next: Button
var _speed: Button
var _caption: Label
var _caption_style := Skylight.panel(HUD.Palette.paper(),8)
var _back: Button
var _end: Scoreboard
var _picker: Control
var _catalog: Catalog
var _permission: Trial
var _request: Callable
var _source: LocalSource
var _trust: WatchTrust
var _return_focus: Control
var _editing: Button
var _seats: Array[Dictionary] = []
var _lines: Dictionary
var _paused := false
var _rate := 1
var _poll := 0.0

func _ready() -> void:
	set_process(false)

func bind_ygopro2(request: Callable) -> void:
	_request = request

func bind_catalog(request: Callable, cover: Callable, authorize: Callable) -> void:
	_catalog = Catalog.new(request,cover,authorize)

func bind_feed(watch: Callable, read: Callable, status: Callable, scout: Callable) -> void:
	_watch = watch
	_read = read
	_status = status
	_scout = scout

func setup(model: Dictionary) -> void:
	mount(model)
	model = model.duplicate()
	if _catalog and not await _catalog.populate(self,model): return
	_lines = model.duel_lines
	_back = action(%Header, "Back", "arena.back", "back")
	Formation.back(_back)
	%Table.prepare(words,model.sleeve,%Shade)
	var plate_box := PanelContainer.new()
	_caption_style.bg_color = Color.TRANSPARENT
	_caption_style.content_margin_left = 10
	_caption_style.content_margin_right = 20
	plate_box.add_theme_stylebox_override("panel", _caption_style)
	Skylight.fill(plate_box)
	%Header.add_child(plate_box)
	_caption = Skylight.label(words["arena.title"], 24 if tall else 32,HUD.Palette.ink())
	_caption.add_theme_font_override("font",Formation.heavy(self))
	_caption.name = "Status"
	_caption.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	plate_box.add_child(_caption)
	_mode = HUD.button(%Header,"OpenHands","",_mode_changed,false,60)
	_mode.toggle_mode = true
	_mode.custom_minimum_size.x = 178
	_mode.clip_text = false
	_mode.icon = EyeIcon
	_mode.add_theme_constant_override("icon_max_width",21)
	_mode.tooltip_text = words["scout.mode_hint"]
	_mode_changed()
	_inspect = HUD.button(%Table.navigation,"OpenScout",words["scout.view"],_open_viewer)
	_inspect.custom_minimum_size.x = 100
	_inspect.icon = EyeIcon
	_inspect.add_theme_constant_override("icon_max_width",21)
	_inspect.hide()
	_pause = HUD.button(%Table.playback, "Pause", words["arena.pause"], _toggle_pause, true, 52)
	_pause.add_theme_constant_override("icon_max_width",21)
	_next = HUD.button(%Table.playback,"WatchNext","",_step_once,false,52)
	_next.icon = preload("res://generated/starcity/art/icons/skip-forward.svg")
	_next.add_theme_constant_override("icon_max_width",23)
	_next.custom_minimum_size.x = 52
	_next.tooltip_text = words["duel.cue.next"]
	_next.accessibility_name = _next.tooltip_text
	_next.hide()
	_speed = HUD.button(%Table.playback, "Speed", "", _toggle_speed, false, 52)
	for btn: Button in [_pause, _speed]:
		btn.custom_minimum_size.x = 106
		btn.visible = false
	if model.get("ygopro2_desktop",false) and _request.is_valid():
		_source = LocalSource.new()
	%Lineup.setup(model, _start, %Header, _source)
	if _source:
		_source.setup(model,_request)
		_source.changed.connect(_change_pool)
	%Lineup.pick_requested.connect(_pick)
	%Lineup.focus_first()

func _change_pool(local: bool, choices: Array) -> void:
	if local and not choices.is_empty():
		choices = _catalog.present(choices,words)
	var title: String = words["arena.local_loading" if _source.busy else "arena.local_blocked"]
	%Lineup.change_pool(local,choices,{"id":"","name":title,"art":"","tag":words["arena.local_source"]})

func adapt() -> void:
	var side := roundi(maxf(28.0, (canvas.size.x - 1560) * 0.5))
	for edge in ["margin_left", "margin_right"]:
		%Layout.add_theme_constant_override(edge, side if %Header.visible else 0)
	for edge in ["margin_top", "margin_bottom"]:
		%Layout.add_theme_constant_override(edge, 22 if %Header.visible else 0)
	if _caption:
		_caption.add_theme_font_size_override("font_size",24 if tall else 32)

func _mode_changed() -> void:
	var enabled := _mode.button_pressed
	_mode.text = words["scout.open" if enabled else "scout.public"]
	Formation.paint(_mode,"tab")

func _open_viewer() -> void:
	if not is_processing() or _reading() or not _mode.button_pressed or not _scout.is_valid(): return
	var seats: Array[Dictionary] = []
	# 下一帧可能已入演出队列。只补固定配方，持牌席、手牌和张数均以桌面这一帧为准。
	var recipes := {}
	for item: Dictionary in _scout.call(): recipes[item.seat] = item
	for hand: Dictionary in %Table._frame.get("hands",[]):
		var index: int = hand.seat
		if index<0 or index>=_seats.size() or not recipes.has(index): continue
		var entry := hand.duplicate()
		entry.main = recipes[index].main
		entry.extra = recipes[index].extra
		entry.label = Art.code(index,_seats.size())
		entry.name = _seats[index].name
		entry.deck_name = _seats[index].deck
		seats.append(entry)
	if seats.is_empty(): return
	%Layout.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_DISABLED
	%Layout.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	_viewer = Scout.new()
	canvas.add_child(_viewer)
	_viewer.closed.connect(_close_viewer)
	_viewer.setup(words,seats,%Table.acting_seat())
	%Table.status.text = words["arena.paused"]

func _close_viewer() -> void:
	if not is_instance_valid(_viewer): return
	_viewer.hide()
	# 强制结束时放大卡是独立 CanvasLayer，仅隐藏父控件不能收回这层。
	if not is_processing(): _viewer.close_modal()
	_viewer.queue_free()
	_viewer = null
	%Layout.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_INHERITED
	%Layout.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_INHERITED
	if is_processing():
		_inspect.grab_focus.call_deferred()
		_poll = 0.0

func _reading() -> bool:
	return is_instance_valid(_viewer) or %Table.inspecting()

func _pick(seat: String, source: Button, options: Array) -> void:
	if is_instance_valid(_picker): return
	_editing = source
	%Layout.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_DISABLED
	%Layout.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	if source.item.has("art") and _catalog:
		_picker = DeckPicker.new()
		canvas.add_child(_picker)
		_picker.cancel.connect(close_modal)
		_picker.chosen.connect(func(index: int):
			_editing.select(options[index])
			close_modal())
		_picker.setup(words,options,source.item.index,seat,true)
		return
	_picker = SeatPicker.new()
	canvas.add_child(_picker)
	_picker.closed.connect(close_modal)
	_picker.setup(words,seat,source,options)

func close_modal() -> bool:
	if is_instance_valid(_permission):
		_close_permission()
		return true
	if is_instance_valid(_trust):
		_dismiss_trust()
		return true
	if is_instance_valid(_viewer): return _viewer.close_modal()
	if %Table.inspecting():
		%Table.close_card()
		return true
	if not is_instance_valid(_picker): return false
	_picker.hide()
	_picker.queue_free()
	_picker = null
	%Layout.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_INHERITED
	%Layout.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_INHERITED
	_editing.grab_focus.call_deferred()
	return true

func _start() -> void:
	if is_processing() or is_instance_valid(_picker) or is_instance_valid(_trust) or _permission: return
	if _source and _source.blocked: return
	if _source and _source.active:
		var directory := _source.directory
		_return_focus = get_viewport().gui_get_focus_owner()
		%Layout.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_DISABLED
		%Layout.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
		_trust = WatchTrust.new()
		canvas.add_child(_trust)
		_trust.resolved.connect(_resolve_trust.bind(directory),CONNECT_ONE_SHOT)
		_trust.setup(words,directory)
		return
	var lineup := PackedStringArray()
	for seat in %Lineup.seats(): lineup.append(seat.deck_id)
	if _catalog and _catalog.needs_approval(lineup):
		_return_focus = get_viewport().gui_get_focus_owner()
		%Layout.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_DISABLED
		%Layout.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
		_permission = Trial.new()
		_permission.theme = EditorStyle.make_theme(get_theme_default_font(),get_tree().root.get_meta("card_emphasis"))
		canvas.add_child(_permission)
		_permission.dismissed.connect(_close_permission)
		_permission.accepted.connect(_accept_permission)
		var open := _mode.button_pressed
		_permission.setup_match(words,func(action: String, index: int):
			return _catalog.authorize.call(lineup,open,action,index))
		return
	_begin("")

func _close_permission() -> void:
	_permission.close()
	_permission = null
	_restore_controls()

func _accept_permission() -> void:
	_close_permission()
	_begin("")

func _dismiss_trust() -> void:
	_trust.hide()
	_trust.queue_free()
	_trust = null
	_restore_controls()

func _restore_controls() -> void:
	%Layout.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_INHERITED
	%Layout.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_INHERITED
	if is_instance_valid(_return_focus): _return_focus.grab_focus()

func _resolve_trust(allow: bool, directory: String) -> void:
	if not is_instance_valid(_trust): return
	_dismiss_trust()
	if allow and _source.active and directory==_source.directory: _begin(directory)

func _begin(confirmed_directory: String) -> void:
	_clear_result()
	_seats = %Lineup.seats()
	_paused = false
	_rate = 1
	_poll = 0.0
	%Shade.color.a = 0.90
	%Daylight.hide()
	_back.text = words["arena.back"]
	_back.icon = null
	_back.custom_minimum_size = Vector2(115,49)
	HUD.dress(_back,false,true)
	%Lineup.hide()
	_back.reparent(%Table.navigation,false)
	%Table.navigation.move_child(_back,0)
	%Header.hide()
	adapt()
	%Table.offset_bottom = 0.0
	%Table.modulate = Color.WHITE
	# 实况的全屏特效可越过安全区；结算和录像仍需裁掉底栏后的手牌。
	%Table.clip_contents = false
	%Table.reset(words,_seats,_lines,_mode.button_pressed)
	%Table.show()
	var people := PackedStringArray()
	var decks := PackedStringArray()
	for seat in _seats:
		people.append(seat.id)
		decks.append(seat.deck_id)
	if not _watch.is_valid() or not _read.is_valid() or not _status.is_valid():
		_finish({"error":"error.arena"})
		return
	if not _watch.call(people,decks,_mode.button_pressed,confirmed_directory):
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
		if live.is_empty():
			_poll = 0.0
			return
		if live.get("state") == "fault":
			var fault: Dictionary = _read.call()
			if not fault.is_empty(): _finish(fault)
			return
		%Table.status.text = _progress(live)
	if _reading() or not %Table.sequence.advance(delta,_rate,_paused): return
	var frame: Dictionary = _read.call()
	if frame.is_empty(): return
	if frame.has("winner") or frame.has("error"):
		_finish(frame)
	else:
		if not %Table.has_frame(): $DuelMusic.begin(_paused)
		%Table.sequence.receive(frame,_rate,_paused)
		_inspect.visible = _mode.button_pressed and %Table._frame.has("hands")
		%Table.status.text = _progress(_status.call())

func _waiting(info: Dictionary) -> String:
	var actors := PackedStringArray()
	for index: int in info.get("waiting", PackedInt32Array()):
		if index >= 0 and index < _seats.size():
			actors.append(Art.code(index,_seats.size()) + " " + _seats[index].name)
	return "  /  ".join(actors)

func _progress(live: Dictionary) -> String:
	var staged: bool = %Table.sequence.show.visible
	%Table.dock_status(staged)
	var state: String = live.get("state","protocol")
	var seconds: int = live.get("seconds",0)
	var actors := _waiting(live)
	if not actors.is_empty() and (state=="ai" or seconds>=1):
		var key := "arena.state.playing_ai" if state=="playback" else "arena.state.ai"
		if _paused or _reading(): key = "arena.state.paused_ai"
		var heading: String = words[key].format({"seconds":seconds})
		return heading + ("\n" if tall else "    ") + actors
	if staged: return ""
	if _paused or _reading(): return words["arena.paused"]
	if %Table.sequence.caption(): return %Table.sequence.caption()
	if state=="playback":
		if live.buffered == 0: return words["arena.settling"]
		return words["arena.playing_tag" if _seats.size()==4 else "arena.playing_single"]
	return words["arena.state.protocol"].format({"seconds":seconds})

func _toggle_pause() -> void:
	if not is_processing() or _reading(): return
	%Table.clear_banner()
	_paused = not _paused
	$DuelMusic.stream_paused = _paused
	%Table.sequence.pause(_paused)
	_next.visible = _paused
	%Table.fit_playback()
	_pause.icon = PlayIcon if _paused else PauseIcon
	_pause.text = words["arena.continue" if _paused else "arena.pause"]
	%Table.status.text = _progress(_status.call())

func _step_once() -> void:
	if not is_processing() or _reading(): return
	if not _paused: _toggle_pause()
	%Table.sequence.next()

func _unhandled_key_input(event: InputEvent) -> void:
	if not is_processing() or _reading() or not event.pressed or event.echo: return
	match event.keycode:
		KEY_V: %Table.switch_view()
		KEY_F: _toggle_speed()
		KEY_M:
			if not is_visible_in_tree() or not $DuelMusic.toggle_mute(event): return
		KEY_K: _toggle_pause()
		KEY_N: _step_once()
		_: return
	get_viewport().set_input_as_handled()

func _toggle_speed() -> void:
	if not is_processing() or _reading(): return
	%Table.clear_banner()
	_rate = 1 if _rate == 4 else _rate * 2
	_speed.text = words["arena.speed"].format({"speed":_rate})

func _finish(result: Dictionary) -> void:
	set_process(false)
	$DuelMusic.finish()
	_paused = false
	_close_viewer()
	_inspect.hide()
	_mode.hide()
	_back.reparent(%Header,false)
	%Header.move_child(_back,0)
	%Header.show()
	adapt()
	_pause.hide()
	_next.hide()
	_speed.hide()
	%Lineup.hide()
	%Table.clip_contents = true
	%Table.finish(result.get("last",{}))
	if result.has("error"):
		%Table.visible = %Table.has_frame()
	else:
		%Table.modulate = Color("ffffff55")
	_set_title("arena.failed" if result.has("error") else "arena.result")
	_end = Scoreboard.new()
	_end.name = "Failure" if result.has("error") else "Result"
	_end.z_index = 4
	%Stage.add_child(_end)
	_end.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_end.footer_changed.connect(_fit_footer)
	_end.setup(result, words, _waiting(result), _start, _menu)
	if result.has("winner") and not result.has("error"):
		GameSfx.play(_end,&"finish")

func _set_title(key: String) -> void:
	var interrupted := key == "arena.failed"
	_caption_style.bg_color = HUD.Palette.night() if interrupted else HUD.Palette.paper()
	_caption_style.border_width_left = 5 if interrupted else 0
	_caption_style.border_color = HUD.GOLD
	_caption.add_theme_color_override("font_color",HUD.GOLD if interrupted else HUD.Palette.ink())
	_caption.text = words[key]

func _fit_footer(height: float) -> void:
	%Table.offset_bottom = -height

func _clear_result() -> void:
	if is_instance_valid(_end):
		$DuelMusic.stop()
		_end.footer_changed.disconnect(_fit_footer)
		_end.hide()
		_end.queue_free()
		_end = null

func _menu() -> void:
	_clear_result()
	%Shade.color.a = 0.48
	%Daylight.show()
	Formation.back(_back)
	_set_title("arena.title")
	_caption_style.bg_color = Color.TRANSPARENT
	%Table.hide()
	_mode.set_pressed_no_signal(false)
	_mode_changed()
	_mode.show()
	%Lineup.show()
	%Lineup.focus_first()
