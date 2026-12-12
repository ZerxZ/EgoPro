extends "res://frontend/rpg/stage_panel.gd"
## 委托板只展示世界快照。接单、行动计数、移动和发奖均由后端处理。

var _host: Control
var _previous: Control
var _old_focus: Control.FocusBehaviorRecursive
var _root: Control
var _selected := ""
var _confirming := false
var _feedback := ""
var _queued := false


func bind(host: Control, world_map: Control) -> void:
	hide()
	name = "CommissionBoard"
	_host = host
	z_index = 350
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	theme = world_map.theme
	_setup_font()
	resized.connect(_schedule)
	BackendBridge.SystemEventEmitted.connect(func(event: String, _payload: Dictionary):
		if visible and event in ["project_hot_reloaded", "locale_changed", "ui_theme_changed"]:
			_feedback = ""
			_confirming = false
			_schedule())


func open_panel() -> void:
	if visible: return
	_previous = get_viewport().gui_get_focus_owner()
	_old_focus = _host.focus_behavior_recursive
	_host.focus_behavior_recursive = FOCUS_BEHAVIOR_DISABLED
	_host.call("set_input_suspended", true, true)
	_feedback = ""
	_confirming = false
	show()
	_render()


func close_panel() -> void:
	if not visible: return
	hide()
	_host.call("set_input_suspended", false, false)
	_host.focus_behavior_recursive = _old_focus
	if is_instance_valid(_previous) and _previous.is_visible_in_tree():
		_previous.grab_focus()
	_previous = null


func handle_back_action() -> void:
	if _confirming:
		_confirm(false)
	else:
		close_panel()


func _input(event: InputEvent) -> void:
	if visible and event.is_action_pressed("ui_cancel"):
		get_viewport().set_input_as_handled()
		handle_back_action()


func _schedule() -> void:
	if not visible or _queued: return
	_queued = true
	_render.call_deferred()


func _select(id: String) -> void:
	_selected = id
	_feedback = ""
	_confirming = false
	_render("primary")


func _confirm(value: bool) -> void:
	_confirming = value
	_render("primary")


func _send(action: String) -> void:
	_confirming = false
	var result: Dictionary = BackendBridge.commission_action(action, _selected)
	if action == "focus" and result.success:
		close_panel()
		return
	_feedback = result.message
	_render("primary")


func _status(code: String) -> String:
	match code:
		"open": return BackendBridge.ui_text("rpg.commission.open")
		"active": return BackendBridge.ui_text("rpg.commission.active")
		"ready": return BackendBridge.ui_text("rpg.commission.ready")
		"claimed": return BackendBridge.ui_text("rpg.commission.claimed")
		_: return BackendBridge.ui_text("rpg.commission.blocked")


func _render(focus_key := "") -> void:
	_queued = false
	if not visible: return
	if focus_key == "":
		var last = _keys.find_key(get_viewport().gui_get_focus_owner())
		if last != null: focus_key = last
	_keys.clear()
	if is_instance_valid(_root):
		_root.hide()
		_root.queue_free()
	_context = _host.call("market_context")
	_c = _context.colors
	_scale = _context.scale
	color = _c.canvas
	var data: Dictionary = BackendBridge.commission_view()
	_root = Control.new()
	add_child(_root)
	_root.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	if _context.image:
		var cover := _photo(_root, _context.image)
		cover.modulate.a = 0.22
		cover.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_root.draw.connect(StageSkin.body.bind(_root, _c))
	var safe: Vector4 = _context.safe
	var area := size - Vector2(safe.x + safe.z, safe.y + safe.w) - Vector2(48, 36)
	var vertical := area.x < area.y or area.x < 650 * _scale
	var main := _column(_root, 14)
	main.position = Vector2(24 + safe.x, 18 + safe.y)
	main.size = area
	var header := _bar(main)
	header.custom_minimum_size.y = 64
	header.draw.connect(StageSkin.header.bind(header, _c, minf(area.x * 0.85, 270 * _scale)))
	var back := _button(header, BackendBridge.ui_text("rpg.common.back"), handle_back_action, false, "back", "back")
	back.size_flags_horizontal = SIZE_SHRINK_BEGIN
	back.custom_minimum_size.x = minf(114 * _scale, area.x * 0.4)
	_label(header, BackendBridge.ui_text("rpg.commission.title"), 21, Color.WHITE, true)
	var balance: String = BackendBridge.format_ui_text("rpg.commission.day", {"day": data.day, "amount": data.coins})
	if area.x > 565 * _scale:
		_label(header, balance, 18, _c.ink, true).horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	var body := BoxContainer.new()
	body.vertical = vertical
	body.size_flags_vertical = SIZE_EXPAND_FILL
	body.add_theme_constant_override("separation", 14)
	main.add_child(body)
	var left := _scroll(body)
	(left.get_parent() as Control).size_flags_stretch_ratio = 0.54 if not vertical else 0.42
	var list := _column(left, 12)
	if area.x <= 565 * _scale: _label(list, balance, 17, _c.ink, true, true)
	if data.entries.is_empty():
		_label(list, BackendBridge.ui_text("rpg.commission.empty"), 20, _c.ink, true, true)
		back.grab_focus.call_deferred()
		return
	if not data.entries.any(func(x): return x.id == _selected):
		_selected = data.entries.front().id
		_confirming = false
	var current: Dictionary
	for entry in data.entries:
		var active: bool = entry.id == _selected
		if active: current = entry
		var summary: String = BackendBridge.format_ui_text("rpg.commission.summary",
			{"status": _status(entry.status), "step": entry.step, "total": entry.total})
		var tile := _button(list, entry.title + "\n" + summary, _select.bind(entry.id), active, "", "offer:" + entry.id)
		tile.custom_minimum_size.y = 32 + 48 * _scale
		if active: tile.draw.connect(StageSkin.tab.bind(tile, _c))
	_label(list, BackendBridge.ui_text("rpg.commission.policy"), 16, _c.ink, false, true)
	_details(body, current)
	var next: Button = _keys.get(focus_key, _keys["offer:" + _selected])
	next.grab_focus.call_deferred()


func _details(body: Control, entry: Dictionary) -> void:
	var section := _column(body, 12)
	section.size_flags_vertical = SIZE_EXPAND_FILL
	var detail := _column(_scroll(section), 15)
	_label(detail, entry.title, 24, _c.ink, true, true)
	_label(detail, entry.detail, 18, _c.ink, false, true)
	var contact := _bar(detail)
	for person in _context.people:
		if person.id == entry.npc and person.face:
			var photo := _photo(contact, person.face)
			photo.custom_minimum_size = Vector2.ONE * 78
			photo.size_flags_vertical = SIZE_SHRINK_CENTER
			break
	var address := _column(contact)
	_label(address, BackendBridge.format_ui_text("rpg.commission.position", {"npc": entry.name}), 19, _c.ink, true, true)
	if entry.location != "": _label(address, entry.location, 16, _c.ink, false, true)
	_label(detail, BackendBridge.ui_text("rpg.commission.objectives"), 17, _c.ink, true, true)
	for i in entry.objectives.size():
		var prefix := "✓ " if i < entry.step else "%d. " % (i + 1)
		_label(detail, prefix + entry.objectives[i], 18, _c.ink, i == entry.step, true)
	if entry.reward > 0:
		_label(detail, BackendBridge.format_ui_text("rpg.commission.reward", {"amount": entry.reward}), 20, _c.ink, true, true)
	if entry.status == "open":
		_label(detail, BackendBridge.ui_text("rpg.commission.hint"), 16, _c.ink, false, true)
	if entry.status == "blocked":
		_label(detail, BackendBridge.ui_text("rpg.commission.unavailable"), 16, _c.ink, false, true)
	if entry.status == "claimed":
		_label(detail, BackendBridge.ui_text("rpg.commission.tomorrow"), 16, _c.ink, false, true)
	if _feedback != "" or _confirming:
		var note: String = BackendBridge.ui_text("rpg.commission.reset") if _confirming else _feedback
		_label(section, note, 17, _c.ink, true, true)
	var controls := _bar(section)
	if _confirming:
		_button(controls, BackendBridge.ui_text("rpg.commission.cancel"), _confirm.bind(false), true, "", "primary")
		_button(controls, BackendBridge.ui_text("rpg.commission.confirm"), _send.bind("abandon"), false, "", "confirm")
		return
	if entry.can_abandon:
		_button(controls, BackendBridge.ui_text("rpg.commission.abandon"), _confirm.bind(true), false, "", "abandon")
	match entry.status:
		"open": _button(controls, BackendBridge.ui_text("rpg.commission.accept"), _send.bind("accept"), true, "", "primary")
		"active":
			var label: String = BackendBridge.ui_text("rpg.commission.focus") if entry.here else BackendBridge.ui_text("rpg.commission.travel")
			_button(controls, label, _send.bind("focus"), true, "", "primary")
		"ready": _button(controls, BackendBridge.ui_text("rpg.commission.claim"), _send.bind("claim"), true, "", "primary")
