extends ColorRect

## 201 客厅「同住安排」模态窗：选择成年申请人与空卧室、免费同住二次确认、查看室友当前所在与同住记忆。
signal closed
signal chosen(action: String, id: String)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Portrait := preload("invite_portrait.gd")

var _words: Dictionary = {}
var _home: Dictionary = {}
var _mates: Array = []
var _selected_id := ""
var _picked_bedroom := ""
var _pending := ""
var _sent := false

var _sheet: PanelContainer
var _header_block: VBoxContainer
var _close_btn: Button
var _scroll: ScrollContainer
var _body: VBoxContainer
var _split: BoxContainer
var _portrait: Portrait
var _detail_box: VBoxContainer
var _action_box: VBoxContainer
var _tween: Tween

func setup(model: Dictionary) -> void:
	name = "HousematePanel"
	_words = model.text
	_home = model.district.home
	_mates = _home.get("housemates", [])

	color = Color(Palette.night(), 0.72)
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_STOP

	var center := CenterContainer.new()
	center.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	center.mouse_filter = Control.MOUSE_FILTER_PASS
	add_child(center)

	_sheet = PanelContainer.new()
	_sheet.name = "HousemateSheet"
	_sheet.mouse_filter = Control.MOUSE_FILTER_STOP
	_sheet.add_theme_stylebox_override("panel", Skylight.sheet())
	center.add_child(_sheet)

	var frame := Skylight.column(Skylight.pad(_sheet, 28, 22), 14)
	Skylight.fill(frame)
	Skylight.fill(frame, true)

	_header_block = Skylight.column(frame, 8)
	_build_header(_header_block)
	_header_block.add_child(HSeparator.new())

	_scroll = ScrollContainer.new()
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_scroll.vertical_scroll_mode = ScrollContainer.SCROLL_MODE_AUTO
	_scroll.follow_focus = true
	Skylight.fill(_scroll)
	Skylight.fill(_scroll, true)
	frame.add_child(_scroll)

	_body = Skylight.column(_scroll, 14)
	Skylight.fill(_body)

	if _mates.is_empty():
		_build_empty(_body)
	else:
		_build_roster(_body)

	resized.connect(_arrange)
	_body.minimum_size_changed.connect(_arrange)
	_arrange()
	_arrange.call_deferred()
	_play_entrance()
	_focus_control.call_deferred(_close_btn)

func _exit_tree() -> void:
	if _tween:
		_tween.kill()
		_tween = null

func cancel() -> bool:
	if _pending.is_empty():
		return false
	var restore := "AskFarewell" if _pending == "farewell" else "AskInvite"
	_pending = ""
	_sent = false
	_rebuild_actions(_selected_mate())
	var btn := find_child(restore, true, false) as Control
	if btn:
		_focus_control.call_deferred(btn)
	return true

func _build_header(parent: Control) -> void:
	var top := Skylight.row(parent, 12)
	var title := Skylight.label(_t("title"), 30, Palette.ink())
	var heading_font := _font("card_emphasis")
	if heading_font:
		title.add_theme_font_override("font", heading_font)
	top.add_child(title)

	var free_pill := _pill(_t("free_badge"), Palette.gold(), Palette.on_gold())
	top.add_child(free_pill)

	var settled := _settled_count()
	if settled > 0:
		top.add_child(_pill(_t("settled_count", {"count": settled}), Palette.deep(), Palette.glow()))

	var spacer := Control.new()
	spacer.mouse_filter = Control.MOUSE_FILTER_IGNORE
	Skylight.fill(spacer)
	top.add_child(spacer)

	_close_btn = Skylight.button(_t("close"), false)
	_close_btn.name = "CloseHousemates"
	_close_btn.custom_minimum_size = Vector2(118, 52)
	_close_btn.add_theme_font_size_override("font_size", 20)
	_close_btn.accessibility_name = _close_btn.text
	_close_btn.pressed.connect(closed.emit)
	top.add_child(_close_btn)

	var subtitle := Skylight.label(_t("free_note"), 19, Palette.muted())
	subtitle.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	parent.add_child(subtitle)

func _build_empty(parent: Control) -> void:
	var box := PanelContainer.new()
	var style := Skylight.panel(Palette.deep(), 12)
	style.border_width_top = 3
	style.border_color = Palette.glow()
	box.add_theme_stylebox_override("panel", style)
	var msg := Skylight.label(_t("empty"), 21, Color.WHITE)
	msg.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	Skylight.pad(box, 22, 24).add_child(msg)
	parent.add_child(box)

func _build_roster(parent: Control) -> void:
	var tabs := HFlowContainer.new()
	tabs.add_theme_constant_override("h_separation", 12)
	tabs.add_theme_constant_override("v_separation", 8)
	parent.add_child(tabs)

	var group := ButtonGroup.new()
	for mate: Dictionary in _mates:
		var mate_id := str(mate.get("id", ""))
		var bedroom := str(mate.get("bedroom", ""))
		var caption := _t("tab_living", {
			"name": str(mate.get("name", "")),
			"room": _default_room_name(bedroom)
		}) if not bedroom.is_empty() else _t("tab_applicant", {"name": str(mate.get("name", ""))})
		var tab := _toggle_button("Housemate_" + mate_id, caption, group)
		tabs.add_child(tab)
		tab.pressed.connect(_select_mate.bind(mate))

	var first: Dictionary = _mates[0]
	_selected_id = str(first.get("id", ""))
	var first_tab := tabs.get_node_or_null("Housemate_" + _selected_id) as Button
	if first_tab:
		first_tab.set_pressed_no_signal(true)

	_split = BoxContainer.new()
	_split.add_theme_constant_override("separation", 24)
	Skylight.fill(_split)
	parent.add_child(_split)

	_detail_box = Skylight.column(_split, 14)
	Skylight.fill(_detail_box)
	_detail_box.alignment = BoxContainer.ALIGNMENT_CENTER

	_show_mate(first)

func _select_mate(mate: Dictionary) -> void:
	_selected_id = str(mate.get("id", ""))
	_picked_bedroom = ""
	_pending = ""
	_sent = false
	_show_mate(mate)

func _show_mate(mate: Dictionary) -> void:
	for child in _detail_box.get_children():
		_detail_box.remove_child(child)
		child.queue_free()
	if _portrait:
		_split.remove_child(_portrait)
		_portrait.queue_free()
		_portrait = null

	var bedroom := str(mate.get("bedroom", ""))
	var room := str(mate.get("room", ""))
	var settled := not bedroom.is_empty()
	var at_home := settled and not room.is_empty()
	var path := str(mate.get("portrait", ""))
	if not path.is_empty() and ResourceLoader.exists(path):
		_portrait = Portrait.new()
		_split.add_child(_portrait)
		_split.move_child(_portrait, 0)
		_portrait.setup(load(path), "due" if at_home else "normal")
		_portrait.custom_minimum_size = Vector2(280, 326)
		if settled and not at_home:
			_portrait.modulate = Color(0.82, 0.87, 0.94, 0.86)

	var head := Skylight.row(_detail_box, 12)
	var name_lbl := Skylight.label(str(mate.get("name", "")), 30, Palette.ink())
	name_lbl.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Skylight.fill(name_lbl)
	head.add_child(name_lbl)

	if settled:
		var loc_badge := _t("status_home", {"location": _location_badge(mate)}) if at_home else _t("status_away")
		head.add_child(_pill(loc_badge, Palette.deep(), Palette.glow() if at_home else Color.WHITE))
	else:
		head.add_child(_pill(_t("status_applicant"), Palette.deep(), Palette.glow()))

	var card := PanelContainer.new()
	var card_style := Skylight.panel(Palette.deep(), 12)
	card_style.border_width_top = 4
	card_style.border_color = Palette.gold() if settled else Palette.glow()
	card.add_theme_stylebox_override("panel", card_style)
	var card_col := Skylight.column(Skylight.pad(card, 18, 14), 10)
	_detail_box.add_child(card)

	if settled:
		_info_row(card_col, _t("field_bedroom"),
			_t("bedroom_private", {"room": _default_room_name(bedroom)}), Palette.gold())
		_info_row(card_col, _t("field_memory"), _memory_text(mate), Color.WHITE)
	else:
		var note := Skylight.label(_t("applicant_note", {"name": str(mate.get("name", ""))}), 20, Color.WHITE)
		note.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		card_col.add_child(note)
		if int(mate.get("visits", 0)) > 0:
			_info_row(card_col, _t("field_memory"), _memory_text(mate), Palette.glow())

	_action_box = Skylight.column(_detail_box, 12)
	_rebuild_actions(mate)
	_arrange.call_deferred()

func _rebuild_actions(mate: Dictionary) -> void:
	if not is_instance_valid(_action_box):
		return
	for child in _action_box.get_children():
		_action_box.remove_child(child)
		child.queue_free()
	if mate.is_empty():
		return

	var bedroom := str(mate.get("bedroom", ""))
	if not bedroom.is_empty():
		if _pending == "farewell":
			_build_farewell_confirm(mate)
		else:
			var farewell := _action_btn(_action_box, "AskFarewell", _t("farewell"), false)
			farewell.pressed.connect(func():
				_pending = "farewell"
				_rebuild_actions(mate))
	else:
		if _pending == "invite":
			_build_invite_confirm(mate)
		else:
			_build_invite_picker(mate)
	_arrange.call_deferred()

func _build_invite_picker(mate: Dictionary) -> void:
	var empty_beds := _empty_bedrooms()
	_action_box.add_child(Skylight.label(_t("pick_bedroom"), 20, Palette.ink()))
	if empty_beds.is_empty():
		var full := Skylight.label(_t("no_bedrooms"), 20, Palette.muted())
		full.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		_action_box.add_child(full)
		return

	var choices := HFlowContainer.new()
	choices.add_theme_constant_override("h_separation", 10)
	choices.add_theme_constant_override("v_separation", 8)
	_action_box.add_child(choices)

	var hint := Skylight.label("", 19, Palette.muted())
	hint.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_action_box.add_child(hint)

	var ask := _action_btn(_action_box, "AskInvite", _t("invite"), true)
	var group := ButtonGroup.new()

	var refresh_pick := func() -> void:
		ask.disabled = _picked_bedroom.is_empty()
		if _picked_bedroom.is_empty():
			hint.text = _t("pick_bedroom_hint")
		else:
			hint.text = _t("picked_bedroom_hint", {"room": _room_name(_picked_bedroom)})

	for bed_id: String in empty_beds:
		var pick_btn := _toggle_button("PickBedroom_" + bed_id, _room_name(bed_id), group, 126)
		if bed_id == _picked_bedroom:
			pick_btn.set_pressed_no_signal(true)
		pick_btn.pressed.connect(func():
			_picked_bedroom = bed_id
			refresh_pick.call())
		choices.add_child(pick_btn)

	refresh_pick.call()
	ask.pressed.connect(func():
		if _picked_bedroom.is_empty():
			return
		_pending = "invite"
		_rebuild_actions(mate))

func _build_invite_confirm(mate: Dictionary) -> void:
	var params := {
		"name": str(mate.get("name", "")),
		"room": _room_name(_picked_bedroom)
	}
	_callout(_t("ask_invite", params), _t("detail_invite", params))
	var row := Skylight.row(_action_box, 14)
	var back := _action_btn(row, "CancelHousemateAction", _t("cancel_invite"), false)
	back.pressed.connect(cancel)
	var confirm := _action_btn(row, "ConfirmInvite", _t("confirm_invite"), true)
	confirm.pressed.connect(func():
		if _sent or _picked_bedroom.is_empty():
			return
		_sent = true
		chosen.emit("home_invite", str(mate.get("id", "")) + "|" + _picked_bedroom)
		_sent = false)
	_focus_control.call_deferred(back)

func _build_farewell_confirm(mate: Dictionary) -> void:
	var params := {
		"name": str(mate.get("name", "")),
		"room": _default_room_name(str(mate.get("bedroom", "")))
	}
	_callout(_t("ask_farewell", params), _t("detail_farewell", params))
	var row := Skylight.row(_action_box, 14)
	var back := _action_btn(row, "CancelHousemateAction", _t("cancel_farewell"), true)
	back.pressed.connect(cancel)
	var confirm := _action_btn(row, "ConfirmFarewell", _t("confirm_farewell"), false)
	confirm.pressed.connect(func():
		if _sent:
			return
		_sent = true
		chosen.emit("home_farewell", str(mate.get("id", "")))
		_sent = false)
	_focus_control.call_deferred(back)

func _callout(title_text: String, detail_text: String) -> void:
	var box := PanelContainer.new()
	var style := Skylight.panel(Palette.paper().lerp(Palette.primary(), 0.11), 8)
	style.border_width_left = 4
	style.border_color = Palette.primary()
	box.add_theme_stylebox_override("panel", style)
	_action_box.add_child(box)
	var col := Skylight.column(Skylight.pad(box, 16, 12), 6)
	var head := Skylight.label(title_text, 22, Palette.ink())
	head.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	col.add_child(head)
	var desc := Skylight.label(detail_text, 19, Palette.muted())
	desc.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	col.add_child(desc)

func _info_row(parent: Control, label_text: String, value_text: String, value_color: Color) -> void:
	var block := Skylight.column(parent, 2)
	block.add_child(Skylight.label(label_text, 17, Palette.glow()))
	var value := Skylight.label(value_text, 20, value_color)
	value.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	block.add_child(value)

func _location_badge(mate: Dictionary) -> String:
	var room := str(mate.get("room", ""))
	if room == str(mate.get("bedroom", "")):
		return _default_room_name(room)
	return _room_name(room)

func _memory_text(mate: Dictionary) -> String:
	var visits := int(mate.get("visits", 0))
	if visits <= 0:
		return _t("memory_none")
	var parts := PackedStringArray([_t("memory_count", {"visits": visits})])
	var last_day := int(mate.get("last_day", 0))
	if last_day > 0:
		parts.append(_t("memory_last", {"last_day": last_day}))
	if bool(mate.get("chatted", false)):
		parts.append(_t("memory_chatted"))
	return "  ·  ".join(parts)

func _empty_bedrooms() -> Array[String]:
	var occupied := {}
	var own_bed := str(_home.get("bedroom", ""))
	if not own_bed.is_empty():
		occupied[own_bed] = true
	for mate: Dictionary in _mates:
		var bed := str(mate.get("bedroom", ""))
		if not bed.is_empty():
			occupied[bed] = true
	var free: Array[String] = []
	for bed_id: String in _home.get("bedrooms", []):
		if not occupied.has(bed_id):
			free.append(bed_id)
	return free

func _settled_count() -> int:
	var total := 0
	for mate: Dictionary in _mates:
		if not str(mate.get("bedroom", "")).is_empty():
			total += 1
	return total

func _selected_mate() -> Dictionary:
	for mate: Dictionary in _mates:
		if str(mate.get("id", "")) == _selected_id:
			return mate
	return {}

func _default_room_name(room_id: String) -> String:
	return str(_words.get("flat." + room_id, room_id))

func _room_name(room_id: String) -> String:
	var designs: Dictionary = _home.get("designs", {})
	var custom := str(designs.get(room_id, {}).get("title", ""))
	return custom if not custom.is_empty() else _default_room_name(room_id)

func _pill(text: String, bg: Color, fg: Color) -> PanelContainer:
	var badge := PanelContainer.new()
	badge.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	badge.add_theme_stylebox_override("panel", Skylight.panel(bg, 6))
	Skylight.pad(badge, 12, 4).add_child(Skylight.label(text, 18, fg))
	return badge

func _toggle_button(node_name: String, caption: String, group: ButtonGroup, min_w := 156) -> Button:
	var btn := Skylight.button(caption)
	btn.name = node_name
	btn.toggle_mode = true
	btn.button_group = group
	btn.custom_minimum_size = Vector2(min_w, 50)
	btn.add_theme_font_size_override("font_size", 20)
	btn.accessibility_name = caption
	for state: String in ["pressed", "hover_pressed"]:
		var active := Skylight.panel(Palette.deep(), 7)
		active.border_width_bottom = 4
		active.border_color = Palette.primary()
		btn.add_theme_stylebox_override(state, active)
		btn.add_theme_color_override("font_" + state + "_color", Color.WHITE)
	return btn

func _action_btn(parent: Control, node_name: String, caption: String, primary: bool) -> Button:
	var btn := Skylight.button(caption, primary)
	btn.name = node_name
	btn.custom_minimum_size = Vector2(0, 56)
	btn.add_theme_font_size_override("font_size", 21)
	btn.accessibility_name = caption
	Skylight.fill(btn)
	parent.add_child(btn)
	return btn

func _arrange() -> void:
	if not _sheet or size.x <= 0.0 or size.y <= 0.0:
		return
	var max_w := clampf(size.x - 48.0, 320.0, 960.0)
	_sheet.custom_minimum_size.x = max_w
	var stacked := max_w < 720.0 or size.y > size.x * 1.05
	if _split:
		_split.vertical = stacked
	if _portrait:
		_portrait.visible = not stacked
	var max_sheet_h := maxf(280.0, size.y - 48.0)
	var header_h := _header_block.get_combined_minimum_size().y if _header_block else 112.0
	var available_h := maxf(180.0, max_sheet_h - header_h - 68.0)
	var content_h := _body.get_combined_minimum_size().y + 8.0 if _body else available_h
	_scroll.custom_minimum_size.y = minf(content_h, available_h)

func _play_entrance() -> void:
	var tree := get_tree()
	if not tree or not tree.root or tree.root.get_meta("reduce_motion", false):
		return
	var target_alpha := color.a
	color.a = 0.0
	_sheet.modulate.a = 0.0
	_tween = create_tween().set_parallel(true).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
	_tween.tween_property(self, "color:a", target_alpha, 0.14)
	_tween.tween_property(_sheet, "modulate:a", 1.0, 0.16)

func _focus_control(target: Control) -> void:
	if is_instance_valid(target) and target.is_inside_tree() and target.is_visible_in_tree():
		if target.get_focus_mode_with_override() != Control.FOCUS_NONE:
			target.grab_focus()

func _font(meta_key: String) -> Font:
	var tree := get_tree()
	if tree and tree.root and tree.root.has_meta(meta_key):
		return tree.root.get_meta(meta_key) as Font
	return null

func _t(key: String, params: Dictionary = {}) -> String:
	var raw := str(_words.get("housemates." + key, ""))
	if raw.is_empty() or params.is_empty():
		return raw
	return raw.format(params)
