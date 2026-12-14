extends ColorRect
## 对手、搭档、卡组与可选赌约都取自当前快照。只有明确确认后才发送出战意图。
const StageSkin := preload("res://frontend/rpg/stage_skin.gd")

var _host: Control
var _panel: PanelContainer
var _restore: Control
var _prior_focus: Control.FocusBehaviorRecursive
var _view: Dictionary
var _colors: Dictionary
var _scale := 1.0
var _choice := ""
var _cards: Array[Button] = []
var _confirm: Button
var _sent := false
var _queued := false


func bind(host: Control) -> void:
	name = "DuelInvitation"
	z_index = 315
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	hide()
	_host = host
	_host.connect("DuelInvitationChanged", _receive)
	resized.connect(_schedule)
	var prior := SceneRouter.resume_duel_invitation
	if not prior.is_empty():
		SceneRouter.resume_duel_invitation = {}
		_host.call_deferred("resume_duel_invitation", prior.mode, prior.npc, prior.partner, prior.choice)


func _receive(view: Dictionary) -> void:
	if view.is_empty():
		hide()
		_host.focus_behavior_recursive = _prior_focus
		if is_instance_valid(_restore) and _restore.is_visible_in_tree():
			_restore.grab_focus()
		_restore = null
		_view = {}
		return
	if not visible:
		_restore = get_viewport().gui_get_focus_owner()
		_prior_focus = _host.focus_behavior_recursive
		_host.focus_behavior_recursive = FOCUS_BEHAVIOR_DISABLED
		_choice = view.selected
	_view = view
	_colors = view.colors
	_scale = clampf(view.scale, 1.0, 2.0)
	if not view.terms.any(func(term): return term.id == _choice):
		_choice = view.selected
	_sent = false
	color = _colors.scrim
	show()
	_schedule()


func _schedule() -> void:
	if not visible or _queued: return
	_queued = true
	_layout.call_deferred()


func _label(parent: Control, copy: String, height: int, ink: Color, wrap := false) -> Label:
	var label := Label.new()
	label.text = copy
	label.add_theme_font_size_override("font_size", roundi(height * _scale))
	label.add_theme_color_override("font_color", ink)
	label.size_flags_horizontal = SIZE_EXPAND_FILL
	label.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART if wrap else TextServer.AUTOWRAP_OFF
	label.clip_text = not wrap
	label.text_overrun_behavior = TextServer.OVERRUN_NO_TRIMMING if wrap else TextServer.OVERRUN_TRIM_ELLIPSIS
	label.mouse_filter = MOUSE_FILTER_IGNORE
	parent.add_child(label)
	return label


func _button(parent: Control, title: String, callback: Callable, primary := false) -> Button:
	var btn := Button.new()
	btn.text = title
	btn.clip_text = true
	btn.custom_minimum_size = Vector2(48, maxf(50, _scale * 30 + 8))
	btn.size_flags_horizontal = SIZE_EXPAND_FILL
	btn.add_theme_font_size_override("font_size", roundi(17 * _scale))
	StageSkin.style(btn, _colors, primary)
	btn.pressed.connect(callback)
	parent.add_child(btn)
	return btn


func _layout() -> void:
	_queued = false
	if not visible: return
	if is_instance_valid(_panel):
		remove_child(_panel)
		_panel.queue_free()
	_cards.clear()
	var edge: Vector4 = _view.safe
	var safe := Rect2(edge.x, edge.y, size.x - edge.x - edge.z, size.y - edge.y - edge.w)
	var w := floorf(minf(1060 + (_scale - 1) * 300, safe.size.x * 0.94))
	var h := floorf(minf(626 * _scale, safe.size.y * 0.92))
	var pad := 12 if w < 640 else 24
	_panel = PanelContainer.new()
	_panel.add_theme_stylebox_override("panel", StageSkin.raised(_colors.surface, _colors, _colors.line))
	add_child(_panel)
	var body := VBoxContainer.new()
	body.add_theme_constant_override("separation", 0)
	_panel.add_child(body)
	var head := Control.new()
	head.custom_minimum_size.y = maxf(62, 42 * _scale)
	head.draw.connect(StageSkin.header.bind(head, _colors, minf(w - 62, 145 * _scale)))
	body.add_child(head)
	var title := _label(head, BackendBridge.ui_text("duel.launch.invitation"), 22, Color.WHITE)
	title.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	title.offset_left = pad
	var inset := MarginContainer.new()
	inset.size_flags_vertical = SIZE_EXPAND_FILL
	for side in ["left", "right", "bottom", "top"]:
		inset.add_theme_constant_override("margin_" + side, pad if side != "top" else 10)
	body.add_child(inset)
	var stack := VBoxContainer.new()
	stack.add_theme_constant_override("separation", 12)
	inset.add_child(stack)
	var scroller := ScrollContainer.new()
	scroller.size_flags_vertical = SIZE_EXPAND_FILL
	scroller.follow_focus = true
	scroller.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	stack.add_child(scroller)
	var feed := VBoxContainer.new()
	feed.add_theme_constant_override("separation", 10)
	feed.size_flags_horizontal = SIZE_EXPAND_FILL
	scroller.add_child(feed)
	_label(feed, _view.title, 21, _colors.ink, true)
	_deck_summary(feed, w - pad * 2)
	if not _view.deck_warning.is_empty():
		_label(feed, _view.deck_warning, 17, _colors.ink, true)
	var grid := GridContainer.new()
	grid.columns = 2 if w - pad * 2 > 705 * _scale else 1
	grid.add_theme_constant_override("h_separation", 12)
	grid.add_theme_constant_override("v_separation", 10)
	feed.add_child(grid)
	for term: Dictionary in _view.terms:
		_add_term(grid, term)
	var footer := HBoxContainer.new()
	footer.add_theme_constant_override("separation", 10)
	stack.add_child(footer)
	_button(footer, BackendBridge.ui_text("ui.exploration.exploration_ego_ui_modals.wager_launch_modal.false"), _send.bind("cancel"))
	var edit := _button(footer, BackendBridge.ui_text("duel.launch.edit_deck"), _send.bind("edit"))
	edit.size_flags_stretch_ratio = 1.24
	_confirm = _button(footer, "", _send.bind("play"), true)
	_confirm.size_flags_stretch_ratio = 1.7
	_panel.size = Vector2(w, h)
	_panel.position = (safe.get_center() - _panel.size * 0.5).round()
	_choose(_choice)
	if _confirm.disabled:
		edit.grab_focus.call_deferred()
		return
	for btn in _cards:
		if btn.button_pressed:
			btn.grab_focus.call_deferred()
			break


func _deck_summary(feed: VBoxContainer, available: float) -> void:
	var opponent: String = _view.get("opponent_deck", "")
	if opponent.is_empty():
		_label(feed, _view.deck, 16, _colors.accent, true)
		return
	var pairing := GridContainer.new()
	pairing.columns = 2 if available > 705 * _scale else 1
	pairing.add_theme_constant_override("h_separation", 12)
	pairing.add_theme_constant_override("v_separation", 6)
	feed.add_child(pairing)
	for title in [_view.deck, opponent]:
		var tile := PanelContainer.new()
		tile.size_flags_horizontal = SIZE_EXPAND_FILL
		var bg := StageSkin.box(_colors.ice, _colors.line, 1)
		bg.content_margin_left = 14
		bg.content_margin_right = 14
		bg.content_margin_top = 9
		bg.content_margin_bottom = 9
		tile.add_theme_stylebox_override("panel", bg)
		pairing.add_child(tile)
		_label(tile, title, 16, _colors.ink, true)


func _add_term(grid: GridContainer, term: Dictionary) -> void:
	var btn := _button(grid, "", _choose.bind(term.id))
	btn.toggle_mode = true
	btn.accessibility_name = "%s  %s  %s" % [term.label, term.reward, term.risk]
	var inset := MarginContainer.new()
	inset.mouse_filter = MOUSE_FILTER_IGNORE
	btn.add_child(inset)
	inset.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	for side in ["left", "right", "bottom", "top"]:
		inset.add_theme_constant_override("margin_" + side, 14 if side in ["left","right"] else 9)
	var lines := VBoxContainer.new()
	lines.mouse_filter = MOUSE_FILTER_IGNORE
	lines.add_theme_constant_override("separation", 2)
	inset.add_child(lines)
	_label(lines, term.label, 18, _colors.ink)
	_label(lines, term.reward, 15, _colors.ink, true)
	_label(lines, term.risk, 15, _colors.muted, true)
	inset.minimum_size_changed.connect(func():
		btn.custom_minimum_size.y = maxf(96, inset.get_combined_minimum_size().y + 2))
	btn.custom_minimum_size.y = 96 * _scale
	_cards.append(btn)


func _choose(id: String) -> void:
	_choice = id
	_confirm.disabled = true
	for index in _cards.size():
		var term: Dictionary = _view.terms[index]
		var selected: bool = id == term.id
		var btn := _cards[index]
		btn.set_pressed_no_signal(selected)
		var lines := btn.get_child(0).get_child(0)
		var heading := lines.get_child(0) as Label
		heading.text = ("✓  " if selected else "") + term.label
		heading.add_theme_color_override("font_color", _colors.accent if selected else _colors.ink)
		btn.add_theme_stylebox_override("pressed", StageSkin.box(_colors.ice, _colors.accent, 2))
		btn.add_theme_stylebox_override("hover_pressed", StageSkin.box(_colors.ice, _colors.accent, 2))
		if selected:
			_confirm.disabled = not _view.deck_warning.is_empty()
			_confirm.text = BackendBridge.format_ui_text("duel.launch.begin", {"wager": term.badge})


func _send(action: String) -> void:
	if _sent: return
	_sent = true
	if action == "edit":
		SceneRouter.resume_duel_invitation = {
			"mode": _view.mode, "npc": _view.npc, "partner": _view.partner, "choice": _choice,
		}
	_host.call("respond_duel_invitation", action, _choice)


func _input(event: InputEvent) -> void:
	if not visible: return
	if event.is_action_pressed("ui_cancel") or (event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_RIGHT):
		_send("cancel")
		get_viewport().set_input_as_handled()
	elif event is InputEventKey and event.pressed and not event.echo and event.keycode == KEY_E:
		_send("edit")
		get_viewport().set_input_as_handled()
