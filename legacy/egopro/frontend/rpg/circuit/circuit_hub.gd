extends "res://frontend/rpg/stage_panel.gd"
## 频道切换与焦点归还。持久进度只接受当前后端快照。

const Channel := preload("res://frontend/rpg/circuit/circuit_channel.gd")
const History := preload("res://frontend/rpg/circuit/circuit_history.gd")
var _history: Control
var _compact := false
var _host: Control
var _previous: Control
var _focus_mode: Control.FocusBehaviorRecursive
var _view: Dictionary
var _confirm := false
var _offer: Dictionary
var _feedback := ""
var _queued := false
var _dirty := true
var _leaving := false


func bind(host: Control, world_map: Control) -> void:
	_host = host
	theme = world_map.theme
	_setup_font()
	_host.connect("OpenCircuitRequested", open_panel, CONNECT_DEFERRED)
	BackendBridge.SystemEventEmitted.connect(_on_event)
	resized.connect(_schedule)
	draw.connect(_paint)
	%Header.draw.connect(_paint_header)


func _paint_header() -> void:
	if _c.is_empty(): return
	var cut := 290 if _compact else 424
	StageSkin.header(%Header, _c, minf(%Header.size.x * 0.48, cut * _scale))


func _paint() -> void:
	if not _c.is_empty(): StageSkin.body(self, _c)


func open_panel(page := "hayate", feedback := "") -> void:
	if visible: return
	_previous = get_viewport().gui_get_focus_owner()
	_focus_mode = _host.focus_behavior_recursive
	_host.focus_behavior_recursive = FOCUS_BEHAVIOR_DISABLED
	_host.call("set_input_suspended", true, true)
	_confirm = false
	_feedback = feedback
	show()
	_render(page)


func handle_back_action() -> bool:
	if not visible: return false
	if is_instance_valid(_history):
		_history.close()
		return true
	if _confirm:
		_ask(false)
		return true
	hide()
	_host.call("set_input_suspended", false, false)
	_host.focus_behavior_recursive = _focus_mode
	if is_instance_valid(_previous) and _previous.is_visible_in_tree(): _previous.grab_focus()
	_previous = null
	return true


func _input(event: InputEvent) -> void:
	if not visible or _leaving: return
	if event.is_action_pressed("ui_cancel") or (event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_RIGHT):
		handle_back_action()
		get_viewport().set_input_as_handled()
		return
	if _confirm or is_instance_valid(_history): return
	var step := 0
	if event is InputEventKey and event.pressed and not event.echo:
		if event.keycode == KEY_Q: step = -1
		if event.keycode == KEY_E: step = 1
	elif event is InputEventJoypadButton and event.pressed:
		if event.button_index == JOY_BUTTON_LEFT_SHOULDER: step = -1
		if event.button_index == JOY_BUTTON_RIGHT_SHOULDER: step = 1
	if step != 0:
		var tabs: Array = _view.tabs
		var idx := tabs.find_custom(func(t): return t.id == _view.id)
		_select(tabs[posmod(idx + step, tabs.size())].id)
		get_viewport().set_input_as_handled()


func _on_event(kind: String, _payload: Dictionary) -> void:
	if kind in ["project_hot_reloaded", "locale_changed", "ui_theme_changed"]:
		_dirty = true
		if is_instance_valid(_history): _history.invalidate()
		_feedback = ""
		_confirm = false
		_schedule()


func _schedule() -> void:
	if _queued or not visible: return
	_queued = true
	_refresh.call_deferred()


func _refresh() -> void:
	_queued = false
	if not visible or _view.is_empty(): return
	var current = _keys.find_key(get_viewport().gui_get_focus_owner())
	_render(_view.id, current if current != null else "", _dirty)


func _select(page: String) -> void:
	if _confirm or page == _view.id: return
	_feedback = ""
	_render(page, "tab:" + page)


func _ask(value: bool) -> void:
	_offer = BackendBridge.circuit_deck_offer() if value else {}
	_confirm = value
	_render(_view.id, "cancel" if value else "duel")


func _launch(owned_id := "") -> void:
	if _leaving or not _confirm: return
	var params: Dictionary = BackendBridge.prepare_circuit_duel(_view.stamp, owned_id)
	if params.is_empty():
		_feedback = BackendBridge.ui_text("circuit.changed")
		_ask(false)
		return
	_leaving = true
	SceneRouter.goto_circuit_duel(params)


func _choose(option: Dictionary, stamp: String) -> void:
	if stamp != _view.stamp or _confirm or not visible: return
	if option.to == "duel":
		_ask(true)
	elif not option.to.is_empty():
		_select(option.to)
	else:
		_feedback = BackendBridge.circuit_action(_view.id, option.id, stamp)
		_render(_view.id, option.id)


func _render(page: String, focus := "", query := true) -> void:
	var next_view: Dictionary = BackendBridge.circuit_view(page) if query else _view
	_dirty = false
	if _confirm and next_view.stamp != _view.get("stamp"):
		_confirm = false
		_offer.clear()
		_feedback = BackendBridge.ui_text("circuit.changed")
	_view = next_view
	_context = _host.call("circuit_context")
	_c = _context.colors
	_scale = clampf(_context.scale, 0.85, 2.0)
	color = _c.canvas
	queue_redraw()
	_keys.clear()
	for parent in [%Header, %Channels, %Actions, %Message]:
		for child in parent.get_children():
			parent.remove_child(child)
			child.queue_free()
	# expand 竖屏仍会给出 1600 个逻辑像素，按短边统一放大字、图标和触摸区。
	var layout_scale := clampf(size.y / size.x, 1.0, 2.0) if size.x > 0 else 1.0
	$Safe.set_anchors_preset(PRESET_TOP_LEFT)
	$Safe.scale = Vector2.ONE * layout_scale
	$Safe.size = size / layout_scale
	var safe: Vector4 = _context.safe / layout_scale
	var area := size / layout_scale - Vector2(safe.x + safe.z, safe.y + safe.w)
	var compact := area.x < 890 * _scale or area.y < maxf(800, 530 * _scale) or area.x < area.y
	_compact = compact
	var pad := clampi(roundi(area.x * 0.029), 12, 72) if not compact else 12
	for i in 4:
		var key: String = ["left", "top", "right", "bottom"][i]
		$Safe.add_theme_constant_override("margin_" + key, ceili(safe[i]) + (pad if i % 2 == 0 else 16))
	$Safe/Layout.add_theme_constant_override("separation", 10 if compact else 20)
	%Body.vertical = compact
	%Body.add_theme_constant_override("separation", 12 if compact else 24)
	%Channels.vertical = not compact
	%Header.custom_minimum_size.y = 68 if compact else 76
	%Channels.custom_minimum_size.x = 0 if compact else maxf(326 * _scale, area.x * 0.217)
	%Channels.size_flags_horizontal = SIZE_EXPAND_FILL if compact else SIZE_FILL
	%Channels.add_theme_constant_override("separation", 6 if compact else 16)
	_nav(compact, area.x)
	%Header.queue_redraw()
	%Hero.custom_minimum_size.y = minf(area.x * 0.56, 330) if compact else 280
	%Hero.setup(_view, _c, _font, _scale)
	var content_width: float = area.x - 2 * pad - (0.0 if compact else %Channels.custom_minimum_size.x + 24)
	_message(compact, content_width)
	_actions()
	_fit_actions(content_width)
	var target = _keys.get(focus, _keys["tab:" + _view.id])
	if target.disabled: target = _keys["back"]
	if is_instance_valid(_history):
		_history.refresh(_c, _scale, _context.safe)
	else:
		target.grab_focus()
	%Content.scroll_vertical = 0


func _nav(compact: bool, width: float) -> void:
	var back := _button(%Header, BackendBridge.ui_text("circuit.close"), handle_back_action, false, "back", "back")
	back.size_flags_horizontal = SIZE_SHRINK_BEGIN
	back.custom_minimum_size = Vector2(116 * _scale, 60)
	back.size_flags_vertical = SIZE_SHRINK_CENTER
	back.size_flags_horizontal = SIZE_SHRINK_CENTER
	for state in ["normal", "hover", "pressed"]:
		var style := StageSkin.box(Color(_c.sky, 0.08 if state == "normal" else 0.26))
		style.content_margin_left = 14
		back.add_theme_stylebox_override(state, style)
	for item in ["font_color", "font_hover_color", "font_pressed_color", "font_focus_color", "icon_normal_color", "icon_hover_color", "icon_focus_color", "icon_pressed_color"]:
		back.add_theme_color_override(item, Color.WHITE)
	var title := _label(%Header, BackendBridge.ui_text("circuit.title"), 32, Color.WHITE, true)
	title.text_overrun_behavior = TextServer.OVERRUN_NO_TRIMMING
	title.size_flags_horizontal = SIZE_SHRINK_BEGIN
	if not compact:
		_label(%Header, BackendBridge.ui_text("circuit.subtitle"), 18, _c.sky, true)
	if width > 700 * _scale:
		var time := _label(%Header, _view.date, 19, _c.ink, true)
		time.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	else:
		var spacer := Control.new()
		spacer.size_flags_horizontal = SIZE_EXPAND_FILL
		%Header.add_child(spacer)
	var log_btn := _button(%Header, BackendBridge.ui_text("circuit.history"), _open_history, false, "log", "history")
	log_btn.size_flags_horizontal = SIZE_SHRINK_END
	log_btn.size_flags_vertical = SIZE_SHRINK_CENTER
	log_btn.disabled = _confirm
	log_btn.add_theme_color_override("icon_disabled_color", _c.muted)
	log_btn.custom_minimum_size.x = 158 * _scale
	if width < 510 * _scale:
		log_btn.text = ""
		log_btn.custom_minimum_size.x = 56
		back.text = ""
		back.custom_minimum_size.x = 56
		back.icon_alignment = HORIZONTAL_ALIGNMENT_CENTER
		log_btn.icon_alignment = HORIZONTAL_ALIGNMENT_CENTER
	if not compact:
		var channels := _label(%Channels, BackendBridge.ui_text("circuit.channels"), 18, _c.muted, true)
		channels.custom_minimum_size.y = 34
	for tab: Dictionary in _view.tabs:
		var btn := Channel.new()
		%Channels.add_child(btn)
		btn.setup(tab, tab.id == _view.id, compact, _c, _font, _scale)
		btn.pressed.connect(_select.bind(tab.id))
		btn.disabled = _confirm
		_keys["tab:" + tab.id] = btn


func _message(compact: bool, width: float) -> void:
	var panel := StageSkin.box(_c.paper, _c.line, 1, 0)
	panel.set_content_margin_all(15 if compact else 24)
	panel.content_margin_top = 15
	panel.content_margin_bottom = 18
	%Letter.add_theme_stylebox_override("panel", panel)
	var bar := _bar(%Message)
	var speaker := _label(bar, _view.speaker, 22, _c.accent, true)
	speaker.text_overrun_behavior = TextServer.OVERRUN_NO_TRIMMING
	speaker.size_flags_horizontal = SIZE_SHRINK_BEGIN
	var note: String = _view.note
	if _confirm and not _offer.summary.is_empty(): note = _offer.summary
	var note_width := theme.default_font.get_string_size(note, HORIZONTAL_ALIGNMENT_LEFT, -1, roundi(16 * _scale)).x
	var stacked := compact or note_width + speaker.get_combined_minimum_size().x + 88 > width
	if not stacked:
		var schedule := _label(bar, note, 16, _c.muted)
		schedule.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	_label(%Message, BackendBridge.ui_text("circuit.confirm_detail") if _confirm else _view.body, 23, _c.ink, false, true)
	if stacked and not note.is_empty(): _label(%Message, note, 16, _c.muted, false, true)
	if not _feedback.is_empty(): _label(%Message, _feedback, 16, _c.accent, true, true)


func _open_history() -> void:
	if _confirm or is_instance_valid(_history): return
	_history = History.new()
	_history.theme = theme
	add_child(_history)
	$Safe.hide()
	_history.closed.connect(func():
		_history = null
		$Safe.show()
		_keys.history.grab_focus()
	)
	_history.refresh(_c, _scale, _context.safe)


func _fit_actions(width: float) -> void:
	var count := %Actions.get_child_count()
	if count == 0: return
	var slot: float = (width - 24 - (count - 1) * %Actions.get_theme_constant("separation")) / count
	%Actions.vertical = false
	for button: Button in %Actions.get_children():
		var px := button.get_theme_font_size("font_size")
		var needed := _font.get_string_size(button.text, HORIZONTAL_ALIGNMENT_LEFT, -1, px).x + 36
		if needed > slot: %Actions.vertical = true
		button.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		button.clip_text = false


func _actions() -> void:
	%Actions.visible = not _view.options.is_empty()
	%Gap.visible = %Actions.visible
	if _confirm:
		_button(%Actions, BackendBridge.ui_text("circuit.cancel"), _ask.bind(false), false, "", "cancel")
		_button(%Actions, BackendBridge.ui_text("circuit.confirm"), _launch, true, "", "confirm")
		if not _offer.id.is_empty():
			_button(%Actions, BackendBridge.ui_text("circuit.use_own"), _launch.bind(_offer.id), false, "", "owned")
		return
	for entry: Dictionary in _view.options:
		var btn := _button(%Actions, entry.text, _choose.bind(entry, _view.stamp),
				entry == _view.options.front(), "", entry.id)
		btn.custom_minimum_size.y = 68
		btn.add_theme_font_size_override("font_size", roundi(21 * _scale))
