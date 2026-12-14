extends "res://frontend/rpg/stage_panel.gd"
## 所有课程、费用、许可和结果来自当前项目。这里仅维护浏览对象与光标。
var _host: Control
var _panel: Control
var _old_focus: Control.FocusBehaviorRecursive
var _previous: Control
var _code: int
var _npc := ""
var _reply := ""
var _queued := false


func bind(host: Control, world_map: Control) -> void:
	hide()
	name = "PartnerActivity"
	_host = host
	z_index = 350
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	theme = world_map.theme
	_setup_font()
	resized.connect(_schedule)
	BackendBridge.SystemEventEmitted.connect(func(event: String, _payload: Dictionary):
		if visible and event in ["project_hot_reloaded", "locale_changed", "ui_theme_changed"]:
			_reply = ""
			_schedule()
	)


func open_panel(code: int) -> void:
	if visible: return
	_previous = get_viewport().gui_get_focus_owner()
	_old_focus = _host.focus_behavior_recursive
	_host.focus_behavior_recursive = FOCUS_BEHAVIOR_DISABLED
	_host.call("set_input_suspended", true, true)
	_code = code
	_npc = ""
	_reply = ""
	show()
	_render()


func handle_back_action() -> void:
	if not visible: return
	hide()
	_host.call("set_input_suspended", false, false)
	_host.focus_behavior_recursive = _old_focus
	if is_instance_valid(_previous) and _previous.is_visible_in_tree():
		_previous.grab_focus()
	_previous = null


func _input(event: InputEvent) -> void:
	if visible and event.is_action_pressed("ui_cancel"):
		get_viewport().set_input_as_handled()
		handle_back_action()


func _schedule() -> void:
	if visible and not _queued:
		_queued = true
		_render.call_deferred()


func _select(id: String) -> void:
	_npc = id
	_reply = ""
	_render("npc:" + id)


func _send(id: String, revision: int) -> void:
	var result: Dictionary = BackendBridge.call("partner_activity_action", _code, _npc, id, revision)
	_reply = result.message
	_render(id)


func _render(focus_id := "") -> void:
	_queued = false
	if not visible: return
	var data: Dictionary = BackendBridge.call("partner_activity_view", _code, _npc)
	if data.is_empty():
		handle_back_action()
		return
	if focus_id == "":
		var active = _keys.find_key(get_viewport().gui_get_focus_owner())
		if active != null: focus_id = active
	if is_instance_valid(_panel):
		_panel.hide()
		_panel.queue_free()
	_keys.clear()
	_context = _host.call("market_context")
	_c = _context.colors
	_scale = _context.scale
	color = _c.canvas
	_npc = data.npc
	_panel = Control.new()
	add_child(_panel)
	_panel.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	if _context.image:
		var photo := _photo(_panel, _context.image)
		photo.modulate.a = 0.21
		photo.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_panel.draw.connect(StageSkin.body.bind(_panel, _c))
	var safe: Vector4 = _context.safe
	var area := size - Vector2(safe.x + safe.z, safe.y + safe.w) - Vector2(48, 36)
	var main := _column(_panel, 14)
	main.position = Vector2(24 + safe.x, 18 + safe.y)
	main.size = area
	var header := _bar(main)
	header.custom_minimum_size.y = 64
	header.draw.connect(StageSkin.header.bind(header, _c, area.x))
	var back := _button(header, BackendBridge.ui_text("rpg.common.back"), handle_back_action, false, "back", "back")
	back.size_flags_horizontal = SIZE_SHRINK_BEGIN
	back.custom_minimum_size.x = minf(114 * _scale, area.x * 0.4)
	_label(header, data.title, 22, Color.WHITE, true)
	var body := BoxContainer.new()
	body.vertical = area.x < area.y or area.x < 625 * _scale
	body.size_flags_vertical = SIZE_EXPAND_FILL
	body.add_theme_constant_override("separation", 14)
	main.add_child(body)
	var side := _scroll(body)
	(side.get_parent() as Control).size_flags_stretch_ratio = 0.65
	var info := _column(side, 13)
	_label(info, data.name, 24, _c.ink, true, true)
	_label(info, data.clock, 17, _c.muted, false, true)
	_label(info, data.stats, 19, _c.ink, true, true)
	_label(info, data.guide if _reply.is_empty() else _reply, 18, _c.ink, false, true)
	for person in data.people:
		_button(info, person.name, _select.bind(person.id), person.id == _npc, "", "npc:" + person.id)
	var list := _column(_scroll(body), 10)
	var initial: Button = back
	for item in data.entries:
		var button := _button(list, item.title, _send.bind(item.id, data.revision), false, "", item.id)
		button.disabled = not item.enabled
		if item.enabled and initial == back: initial = button
		_label(list, item.detail, 17, _c.ink, false, true)
		_label(list, item.preview, 16, _c.muted, true, true)
	if _keys.has(focus_id) and not _keys[focus_id].disabled:
		initial = _keys[focus_id]
	initial.grab_focus.call_deferred()
