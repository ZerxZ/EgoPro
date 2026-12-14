extends "res://frontend/rpg/stage_panel.gd"
## 持有当前询问的只读展示。对象与动作均由后端重验，面板绝不提交牌局选择。

const DuelLabels := preload("res://frontend/duel/duel_labels.gd")

var _host: Control
var _session := ""
var _prompt_id := 0
var _index := 0
var _box: PanelContainer
var _previous: Control
var _reply: Label
var _line := ""


func bind(host: Control) -> void:
	hide()
	_host = host
	z_index = 400
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	theme = Theme.new()
	var face := SystemFont.new()
	face.font_names = PackedStringArray(["Microsoft YaHei UI", "Noto Sans CJK SC", "PingFang SC", "Droid Sans Fallback"])
	theme.default_font = face
	_setup_font()
	resized.connect(_refresh.bind(false), CONNECT_DEFERRED)
	BackendBridge.SystemEventEmitted.connect(func(event: String, _payload: Dictionary):
		if visible and event in ["project_hot_reloaded", "locale_changed"]: _refresh.call_deferred(true))


func open_panel(session: String, prompt_id: int) -> bool:
	if visible: return true
	_session = session
	_prompt_id = prompt_id
	_context = _host.call("monster_talk_view", _session, _prompt_id)
	if _context.is_empty(): return false
	_previous = get_viewport().gui_get_focus_owner()
	_host.call("set_monster_panel_open", true)
	_index = 0
	_line = ""
	show()
	_build()
	return true


func close_panel() -> void:
	if not visible: return
	hide()
	_host.call("set_monster_panel_open", false)
	if is_instance_valid(_box): _box.queue_free()
	_box = null
	_keys.clear()
	_context = {}
	if is_instance_valid(_previous) and _previous.is_visible_in_tree(): _previous.grab_focus()
	_previous = null


func _refresh(clear_reply: bool) -> void:
	if not visible: return
	var last: Dictionary = {} if _context.targets.is_empty() else _context.targets[_index]
	_context = _host.call("monster_talk_view", _session, _prompt_id)
	if _context.is_empty():
		close_panel()
		return
	_index = 0
	if clear_reply: _line = ""
	for i in _context.targets.size():
		var target: Dictionary = _context.targets[i]
		if target.zone == last.get("zone") and target.code == last.get("code"):
			_index = i
			break
	_build()


func _input(event: InputEvent) -> void:
	if not visible: return
	if event.is_action_pressed("ui_cancel") or (event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_RIGHT):
		get_viewport().set_input_as_handled()
		close_panel()
	elif event is InputEventJoypadButton and event.pressed and event.button_index in [JOY_BUTTON_LEFT_SHOULDER, JOY_BUTTON_RIGHT_SHOULDER]:
		get_viewport().set_input_as_handled()
		_turn(-1 if event.button_index == JOY_BUTTON_LEFT_SHOULDER else 1)


func _build() -> void:
	if is_instance_valid(_box):
		_box.hide()
		_box.queue_free()
	_keys.clear()
	_c = _context.colors
	_scale = _context.scale
	color = _c.scrim
	var safe: Vector4 = _context.safe
	var origin := Vector2(safe.x, safe.y)
	var area := size - origin - Vector2(safe.z, safe.w)
	_box = PanelContainer.new()
	var frame := StageSkin.raised(_c.paper, _c, _c.line)
	frame.set_content_margin_all(18)
	_box.add_theme_stylebox_override("panel", frame)
	add_child(_box)
	_box.size = Vector2(minf(area.x - 24, 730 * _scale), minf(area.y - 24, 475 * _scale))
	_box.position = origin + (area - _box.size) * 0.5
	var layout := _column(_box, 14)
	var header := _bar(layout)
	header.draw.connect(func(): StageSkin.header(header, _c, minf(header.size.x * 0.48, 170 * _scale)))
	header.custom_minimum_size.y = maxf(50, 37 * _scale)
	_label(header, "  " + BackendBridge.ui_text("duel.spirit.title"), 20, _c.sky, true)
	var scroll := _scroll(layout)
	var body := _column(scroll, 15)
	if _context.targets.is_empty():
		_label(body, BackendBridge.ui_text("duel.spirit.empty"), 20, _c.ink, false, true)
	else:
		_show_target(body)
	var footer := _bar(layout)
	_button(footer, BackendBridge.ui_text("duel.spirit.partner"), _partner)
	var back := _button(footer, BackendBridge.ui_text("duel.spirit.back"), close_panel, true)
	if _context.targets.is_empty(): back.grab_focus()
	else: _keys[_context.actions[0].id].grab_focus()


func _show_target(body: Control) -> void:
	var target: Dictionary = _context.targets[_index]
	var total: int = _context.targets.size()
	var slot: String = BackendBridge.format_ui_text("duel.spirit.slot", {"index": _index + 1, "total": total, "zone": DuelLabels.log_zone_tag(target.zone)})
	if total > 1:
		var nav := _bar(body)
		_button(nav, BackendBridge.ui_text("duel.spirit.previous"), _turn.bind(-1))
		_label(nav, slot, 15, _c.muted, true).horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		_button(nav, BackendBridge.ui_text("duel.spirit.next"), _turn.bind(1))
	else:
		_label(body, slot, 15, _c.muted, true)
	var row := _bar(body)
	var detail: Dictionary = BackendBridge.get_card_detail(target.code)
	var art := CardTextureCache.get_card_art(target.code, detail.get("art_path", ""), detail.get("type", 0), detail.get("attribute", 0))
	var card := _photo(row, art)
	card.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	card.custom_minimum_size = Vector2(129, 188) * minf(_scale, _box.size.x / 590)
	var dialogue := _column(row)
	_label(dialogue, target.name, 22, _c.ink, true, true)
	_reply = _label(dialogue, _line if not _line.is_empty() else BackendBridge.format_ui_text("duel.spirit.ready", {"name": target.name}), 19, _c.ink, false, true)
	var choices := GridContainer.new()
	choices.columns = clampi(int((_box.size.x - 72) / (130 * _scale)), 1, mini(3, _context.actions.size()))
	choices.add_theme_constant_override("h_separation", 10)
	choices.add_theme_constant_override("v_separation", 8)
	body.add_child(choices)
	for item in _context.actions:
		_button(choices, item.label, _speak.bind(item.id), false, "", item.id)


func _turn(offset: int) -> void:
	if _context.targets.size() <= 1: return
	_index = posmod(_index + offset, _context.targets.size())
	_line = ""
	_build()


func _speak(action: String) -> void:
	if not visible or _context.targets.is_empty(): return
	var target: Dictionary = _context.targets[_index]
	_line = _host.call("monster_talk_response", _session, _prompt_id, target.zone, target.code, action)
	if _line.is_empty():
		_refresh(true)
		return
	_reply.text = _line


func _partner() -> void:
	close_panel()
	BackendBridge.trigger_era_talk("duel_talk")
