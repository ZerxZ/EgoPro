extends "res://frontend/rpg/stage_panel.gd"
## 角色任务与世界委托各自独立。这里只消费任务快照，奖励由当前存档的进度服务发放。

var _host: Control
var _previous: Control
var _old_focus: Control.FocusBehaviorRecursive
var _root: Control
var _list: ScrollContainer
var _tabs: ScrollContainer
var _view: Dictionary
var _category := "all"
var _feedback := ""
var _queued := false
var _busy := false


func bind(host: Control, world_map: Control) -> void:
	hide()
	name = "StoryMissions"
	_host = host
	z_index = 350
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	theme = world_map.theme
	_setup_font()
	resized.connect(_schedule)
	_host.connect("OpenStoryMissionsRequested", open_panel, CONNECT_DEFERRED)
	BackendBridge.SystemEventEmitted.connect(_on_system_event)


func open_panel() -> void:
	if visible: return
	_previous = get_viewport().gui_get_focus_owner()
	_old_focus = _host.focus_behavior_recursive
	_host.focus_behavior_recursive = FOCUS_BEHAVIOR_DISABLED
	_host.call("set_input_suspended", true, true)
	_feedback = ""
	show()
	_render("", true)


func handle_back_action() -> bool:
	if not visible: return false
	hide()
	_host.call("set_input_suspended", false, false)
	_host.focus_behavior_recursive = _old_focus
	if is_instance_valid(_previous) and _previous.is_visible_in_tree():
		_previous.grab_focus()
	_previous = null
	return true


func _input(event: InputEvent) -> void:
	if not visible: return
	if event.is_action_pressed("ui_cancel") or (event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_RIGHT):
		handle_back_action()
		get_viewport().set_input_as_handled()
		return
	var shift := 0
	if event is InputEventKey and event.pressed and not event.echo:
		if event.keycode == KEY_Q: shift = -1
		if event.keycode == KEY_E: shift = 1
	elif event is InputEventJoypadButton and event.pressed:
		if event.button_index == JOY_BUTTON_LEFT_SHOULDER: shift = -1
		if event.button_index == JOY_BUTTON_RIGHT_SHOULDER: shift = 1
	if shift == 0: return
	var tabs: Array = _view.categories
	var index := tabs.find_custom(func(tab): return tab.id == _category)
	if index >= 0:
		_select(tabs[posmod(index + shift, tabs.size())].id)
		get_viewport().set_input_as_handled()


func _on_system_event(kind: String, _payload: Dictionary) -> void:
	if not visible or _busy: return
	if kind in ["project_hot_reloaded", "locale_changed", "ui_theme_changed", "card_shop_updated"]:
		if kind in ["project_hot_reloaded", "locale_changed"]: _feedback = ""
		_schedule()


func _schedule() -> void:
	if not visible or _queued: return
	_queued = true
	_render.call_deferred()


func _select(id: String) -> void:
	if _category == id: return
	_category = id
	_feedback = ""
	_render("tab:" + id)


func _claim(id: String, all: bool) -> void:
	if _busy or not visible: return
	_busy = true
	var result: Dictionary = BackendBridge.claim_story_missions(_view.character, id, all)
	_feedback = result.message
	_busy = false
	_render("all" if all else "item:" + id)


func _render(focus_key := "", opening := false) -> void:
	_queued = false
	if not visible: return
	if focus_key.is_empty() and not opening:
		var last = _keys.find_key(get_viewport().gui_get_focus_owner())
		if last != null: focus_key = last
	var keep_list: bool = not opening and _view.get("category") == _category and is_instance_valid(_list)
	var scroll_y := _list.scroll_vertical if keep_list else 0
	var tab_offset := _tabs.scroll_horizontal if is_instance_valid(_tabs) else 0
	_keys.clear()
	if is_instance_valid(_root):
		_root.hide()
		_root.queue_free()
	_context = _host.call("market_context")
	_c = _context.colors
	_scale = clampf(_context.scale, 0.85, 2.0)
	_view = BackendBridge.story_missions_view(_category, opening)
	_category = _view.category
	color = _c.canvas
	_root = Control.new()
	add_child(_root)
	_root.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	if _context.image:
		var cover := _photo(_root, _context.image)
		cover.modulate.a = 0.17
		cover.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_root.draw.connect(StageSkin.body.bind(_root, _c))
	var safe: Vector4 = _context.safe
	var pad := Vector2(22, 16) if size.x > 660 else Vector2(12, 10)
	var area := size - Vector2(safe.x + safe.z, safe.y + safe.w) - pad * 2.0
	var vertical := area.x < area.y or area.x < 860 * _scale
	var main := _column(_root, 12)
	main.position = Vector2(safe.x, safe.y) + pad
	main.size = area
	_header(main, area.x)
	var body := BoxContainer.new()
	body.vertical = vertical
	body.size_flags_vertical = SIZE_EXPAND_FILL
	body.add_theme_constant_override("separation", 14)
	main.add_child(body)
	_categories(body, vertical, area.x)
	var paper := _column(body, 10)
	paper.size_flags_vertical = SIZE_EXPAND_FILL
	_list = _scroll(paper)
	var rows := _column(_list, 12)
	var compact := area.x < 600 * _scale
	if _view.entries.is_empty():
		_label(rows, BackendBridge.ui_text("rpg.missions.empty"), 20, _c.ink, true, true)
	for entry: Dictionary in _view.entries:
		_row(rows, entry, compact)
	_footer(paper, compact)
	if keep_list: _list.set_deferred("scroll_vertical", scroll_y)
	if vertical: _tabs.set_deferred("scroll_horizontal", tab_offset)
	var target: Control = _keys.get(focus_key, _keys.get("tab:" + _category, _keys.back))
	if target is Button and target.disabled: target = _keys["tab:" + _category]
	target.grab_focus.call_deferred()


func _header(parent: Control, width: float) -> void:
	var head := _bar(parent)
	head.custom_minimum_size.y = maxf(64, 42 * _scale)
	head.draw.connect(StageSkin.header.bind(head, _c, minf(width - 48, 278 * _scale)))
	var back := _button(head, BackendBridge.ui_text("rpg.common.back"), handle_back_action, false, "back", "back")
	back.size_flags_horizontal = SIZE_SHRINK_BEGIN
	back.custom_minimum_size.x = minf(112 * _scale, width * 0.28)
	_label(head, BackendBridge.ui_text("rpg.missions.title"), 22, Color.WHITE, true)
	var balance: String = BackendBridge.format_ui_text("rpg.missions.balance", {"coins": _view.coins})
	if width >= 820 * _scale:
		_label(head, _view.summary, 18, _c.ink, true).horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	if width >= 546 * _scale:
		var wallet := _label(head, balance, 19, _c.ink, true)
		wallet.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		wallet.size_flags_stretch_ratio = 0.68
	if width < 820 * _scale:
		var status := _bar(parent)
		_label(status, _view.summary, 16, _c.ink, true)
		if width < 546 * _scale:
			_wallet_label(status, balance)


func _wallet_label(parent: Control, copy: String) -> void:
	var wallet := _label(parent, copy, 16, _c.ink, true)
	wallet.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	wallet.size_flags_stretch_ratio = 0.6


func _categories(body: Control, vertical: bool, width: float) -> void:
	_tabs = ScrollContainer.new()
	_tabs.follow_focus = true
	body.add_child(_tabs)
	var rail := BoxContainer.new()
	rail.vertical = not vertical
	rail.add_theme_constant_override("separation", 10)
	rail.size_flags_horizontal = SIZE_EXPAND_FILL
	_tabs.add_child(rail)
	if vertical:
		_tabs.vertical_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
		_tabs.custom_minimum_size.y = maxf(76, 48 + 25 * _scale)
	else:
		_tabs.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
		_tabs.custom_minimum_size.x = minf(width * 0.26, 238 * _scale)
	for tab: Dictionary in _view.categories:
		var active: bool = tab.id == _category
		var btn := _button(rail, tab.label, _select.bind(tab.id), active, "", "tab:" + tab.id)
		if vertical: btn.custom_minimum_size.x = minf(180 * _scale, width * 0.83)
		if active: btn.draw.connect(StageSkin.tab.bind(btn, _c))
		if tab.ready > 0: btn.draw.connect(_ready_badge.bind(btn))


func _ready_badge(btn: Button) -> void:
	var mark := Vector2(btn.size.x - 12, 11)
	btn.draw_circle(mark, 6, _c.navy)
	btn.draw_circle(mark, 4.5, _c.highlight)


func _row(parent: Control, entry: Dictionary, compact: bool) -> void:
	var tile := PanelContainer.new()
	var surface := StageSkin.raised(_c.paper, _c, _c.accent if entry.ready else _c.line)
	surface.set_content_margin_all(15)
	surface.border_width_left = 5 if entry.ready else 1
	tile.add_theme_stylebox_override("panel", surface)
	parent.add_child(tile)
	var content := BoxContainer.new()
	content.vertical = compact
	content.add_theme_constant_override("separation", 14)
	tile.add_child(content)
	var info := _column(content, 7)
	var top := _bar(info)
	_label(top, entry.title, 19, _c.ink, true, true)
	if not entry.meta.is_empty() and not compact:
		var meta := _label(top, entry.meta, 15, _c.muted)
		meta.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
		meta.size_flags_stretch_ratio = 0.25
	if compact and not entry.meta.is_empty(): _label(info, entry.meta, 15, _c.muted, false, true)
	var reward: String = entry.reward
	if not entry.glyph.is_empty() and _font.has_char(entry.glyph.unicode_at(0)):
		reward = entry.glyph + "  " + reward
	_label(info, reward, 17, _c.accent, true, true)
	var meter := _bar(info)
	var progress := ProgressBar.new()
	progress.max_value = entry.target
	progress.value = entry.current
	progress.show_percentage = false
	progress.size_flags_horizontal = SIZE_EXPAND_FILL
	progress.size_flags_vertical = SIZE_SHRINK_CENTER
	progress.custom_minimum_size.y = 10
	progress.add_theme_stylebox_override("background", StageSkin.box(_c.line))
	progress.add_theme_stylebox_override("fill", StageSkin.box(_c.muted if entry.claimed else _c.accent))
	meter.add_child(progress)
	var counter := _label(meter, entry.progress, 16, _c.ink, true)
	counter.size_flags_horizontal = SIZE_SHRINK_END
	counter.custom_minimum_size.x = 95 * _scale
	counter.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	var key := "item:" + String(entry.id)
	var claim := _button(content, entry.action, _claim.bind(entry.id, false), entry.ready, "", key)
	claim.disabled = not entry.ready
	claim.accessibility_name = "%s  %s  %s  %s" % [entry.title, entry.reward, entry.progress, entry.action]
	if not compact:
		claim.size_flags_horizontal = SIZE_SHRINK_END
		claim.size_flags_vertical = SIZE_SHRINK_CENTER
		claim.custom_minimum_size.x = 146 * _scale
	if claim.disabled:
		# 允许手柄逐项浏览未达成的任务，即使整页都没有可领奖项。
		tile.focus_mode = FOCUS_ALL
		tile.accessibility_name = claim.accessibility_name
		tile.focus_entered.connect(func(): surface.border_color = _c.accent)
		tile.focus_exited.connect(func(): surface.border_color = _c.line)
		_keys[key] = tile


func _footer(parent: Control, compact: bool) -> void:
	var footer := BoxContainer.new()
	footer.vertical = compact
	footer.add_theme_constant_override("separation", 12)
	parent.add_child(footer)
	var copy: String = _view.guide if _feedback.is_empty() else _feedback
	var note := _label(footer, copy, 16, _c.ink, not _feedback.is_empty(), true)
	note.max_lines_visible = 3
	note.tooltip_text = copy
	note.mouse_filter = MOUSE_FILTER_PASS
	var take_all := _button(footer, _view.claim_all, _claim.bind("", true), _view.ready > 0, "pack" if _view.ready > 0 else "", "all")
	if not compact:
		take_all.size_flags_horizontal = SIZE_SHRINK_END
		take_all.custom_minimum_size.x = 220 * _scale
	take_all.disabled = _view.ready == 0
