extends ColorRect

## 公寓/卡店一楼公共商铺独立模态窗：展示已开业状态、一次开设费用、预计净收与昨夜实收。
## 不自行释放，父级拦截 Esc 并调用 cancel()，确认态优先退回浏览态。
signal dismissed
signal confirmed(action: String, data: Dictionary)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const STORE_ICON := preload("res://generated/starcity/art/icons/store.svg")
const VenueCard := preload("venue_card.gd")

const IDLE := -2
const MOUSE := -1
const DRAG_LIMIT := 22.0

var _words: Dictionary = {}
var _venues: Dictionary = {}
var _items: Array = []
var _dp := 0
var _today := 0
var _yesterday := 0
var _demand := 0

var _selected_index := -1
var _confirming := false
var _submitting := false
var _dismissing := false
var _compact := false

var _sheet: PanelContainer
var _sheet_pad: MarginContainer
var _root_col: VBoxContainer
var _title_lbl: Label
var _built_pill: PanelContainer
var _balance_pill: PanelContainer
var _close_btn: Button
var _summary_bar: PanelContainer
var _summary_note: Label
var _split: BoxContainer
var _list_panel: PanelContainer
var _list_scroll: ScrollContainer
var _list_col: VBoxContainer
var _detail_panel: PanelContainer
var _detail_scroll: ScrollContainer
var _detail_col: VBoxContainer
var _action_box: VBoxContainer
var _cards: Array[VenueCard] = []
var _group := ButtonGroup.new()

var _build_btn: Button
var _cancel_btn: Button
var _confirm_btn: Button

var _pointer := IDLE
var _press_origin := Vector2.ZERO
var _window: Window
var _tween: Tween
var _initial_focused := false

func _init() -> void:
	name = "VenuePanel"

func setup(words: Dictionary, venues: Dictionary) -> void:
	name = "VenuePanel"
	_words = words if words is Dictionary else {}
	_venues = venues if venues is Dictionary else {}
	_dp = int(_venues.get("dp", 0))
	_today = int(_venues.get("today", 0))
	_yesterday = int(_venues.get("yesterday", 0))
	_demand = maxi(0, int(_venues.get("demand", 0)))
	var raw_items = _venues.get("items", [])
	_items = raw_items if raw_items is Array else []

	_selected_index = -1
	_confirming = false
	_submitting = false
	_dismissing = false
	_initial_focused = false
	_cards.clear()
	_build_btn = null
	_cancel_btn = null
	_confirm_btn = null

	for child in get_children():
		remove_child(child)
		child.queue_free()

	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_STOP
	color = Color(Palette.night(), 0.64)

	_sheet = PanelContainer.new()
	_sheet.name = "VenueSheet"
	_sheet.mouse_filter = Control.MOUSE_FILTER_STOP
	var sheet_style := Skylight.panel(Palette.paper(), 14)
	sheet_style.border_width_top = 4
	sheet_style.border_color = Palette.primary()
	sheet_style.shadow_color = Color(Palette.night(), 0.42)
	sheet_style.shadow_size = 24
	sheet_style.shadow_offset = Vector2(0, 10)
	_sheet.add_theme_stylebox_override("panel", sheet_style)
	add_child(_sheet)

	_sheet_pad = Skylight.pad(_sheet, 22, 18)
	Skylight.fill(_sheet_pad)
	Skylight.fill(_sheet_pad, true)

	_root_col = Skylight.column(_sheet_pad, 12)
	Skylight.fill(_root_col)
	Skylight.fill(_root_col, true)

	_build_header(_root_col)
	_build_summary_bar(_root_col)

	var divider := HSeparator.new()
	divider.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_root_col.add_child(divider)

	if _items.is_empty():
		_build_empty(_root_col)
	else:
		_build_workspace(_root_col)
		_select_item(0)

	if not resized.is_connected(_arrange):
		resized.connect(_arrange)
	_bind_window()
	_arrange()
	_arrange.call_deferred()
	_play_entrance()
	_sync_focus_neighbors.call_deferred()
	_focus_initial.call_deferred()

func _enter_tree() -> void:
	_bind_window()
	if _sheet:
		_arrange.call_deferred()
		_sync_focus_neighbors.call_deferred()
		if not _initial_focused:
			_focus_initial.call_deferred()

func _exit_tree() -> void:
	if _tween:
		_tween.kill()
		_tween = null
	if is_instance_valid(_window) and _window.focus_exited.is_connected(_clear_pointer):
		_window.focus_exited.disconnect(_clear_pointer)
	_window = null

func cancel() -> bool:
	if _submitting:
		return true
	if not _confirming:
		return false
	_confirming = false
	var item := _selected_item()
	_rebuild_action_area(item)
	_sync_focus_neighbors.call_deferred()
	var restore: Control = _build_btn if (is_instance_valid(_build_btn) and not _build_btn.disabled) else _selected_card()
	if restore:
		_focus_control.call_deferred(restore)
	return true

func _build_header(parent: Control) -> void:
	var header := Skylight.column(parent, 4)
	header.mouse_filter = Control.MOUSE_FILTER_IGNORE

	var bar := Skylight.row(header, 12)
	bar.alignment = BoxContainer.ALIGNMENT_CENTER
	bar.mouse_filter = Control.MOUSE_FILTER_IGNORE

	var emblem := PanelContainer.new()
	emblem.mouse_filter = Control.MOUSE_FILTER_IGNORE
	emblem.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	var emblem_style := Skylight.panel(Palette.deep(), 8)
	emblem_style.skew = Vector2(-0.08, 0.0)
	emblem_style.content_margin_left = 9
	emblem_style.content_margin_right = 9
	emblem_style.content_margin_top = 8
	emblem_style.content_margin_bottom = 8
	emblem.add_theme_stylebox_override("panel", emblem_style)
	var icon := TextureRect.new()
	icon.texture = STORE_ICON
	icon.modulate = Palette.glow()
	icon.custom_minimum_size = Vector2(22, 22)
	icon.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	icon.mouse_filter = Control.MOUSE_FILTER_IGNORE
	emblem.add_child(icon)
	bar.add_child(emblem)

	_title_lbl = Skylight.label(_t("title"), 28, Palette.ink())
	var heading := _font("card_heading")
	var em := _font("card_emphasis")
	if heading:
		_title_lbl.add_theme_font_override("font", heading)
	elif em:
		_title_lbl.add_theme_font_override("font", em)
	bar.add_child(_title_lbl)

	if not _items.is_empty():
		var built_n := _built_count()
		var all_built := built_n >= _items.size()
		_built_pill = _pill(
			_t("built_count", {"built": built_n, "total": _items.size()}),
			Palette.gold() if all_built else Palette.paper().lerp(Palette.primary(), 0.20),
			Palette.on_gold() if all_built else Palette.ink()
		)
		bar.add_child(_built_pill)

	var spacer := Control.new()
	spacer.mouse_filter = Control.MOUSE_FILTER_IGNORE
	Skylight.fill(spacer)
	bar.add_child(spacer)

	_balance_pill = _pill(_t("balance", {"dp": _dp}), Palette.deep(), Palette.gold(), Palette.gold())
	bar.add_child(_balance_pill)

	_close_btn = Skylight.button(_t("close"), false)
	_close_btn.name = "CloseVenues"
	_close_btn.action_mode = BaseButton.ACTION_MODE_BUTTON_RELEASE
	_close_btn.custom_minimum_size = Vector2(108, 46)
	_close_btn.add_theme_font_size_override("font_size", 19)
	_close_btn.accessibility_name = _close_btn.text
	_close_btn.pressed.connect(_request_dismiss)
	bar.add_child(_close_btn)

func _build_summary_bar(parent: Control) -> void:
	_summary_bar = PanelContainer.new()
	_summary_bar.mouse_filter = Control.MOUSE_FILTER_IGNORE
	var bar_style := Skylight.panel(Palette.deep(), 10)
	bar_style.border_width_left = 5
	bar_style.border_color = Palette.gold() if _today > 0 else Palette.primary()
	_summary_bar.add_theme_stylebox_override("panel", bar_style)
	parent.add_child(_summary_bar)

	var row := Skylight.row(Skylight.pad(_summary_bar, 16, 10), 16)
	row.alignment = BoxContainer.ALIGNMENT_CENTER
	row.mouse_filter = Control.MOUSE_FILTER_IGNORE

	_add_summary_stat(row, _t("stat_demand"), _t("demand_value", {"demand": _demand}), Color.WHITE)
	_add_vrule(row)
	_add_summary_stat(
		row,
		_t("stat_today"),
		_dp_signed(_today),
		Palette.gold() if _today > 0 else Color.WHITE
	)
	_add_vrule(row)
	_add_summary_stat(
		row,
		_t("stat_yesterday"),
		_dp_signed(_yesterday),
		Palette.glow() if _yesterday > 0 else Color.WHITE
	)

	var note_text := _demand_note_text()
	_summary_note = Skylight.label(note_text, 15, Palette.glow())
	_summary_note.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	_summary_note.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Skylight.fill(_summary_note)
	row.add_child(_summary_note)

func _add_summary_stat(parent: Control, caption: String, value: String, value_color: Color) -> void:
	var col := Skylight.column(parent, 1)
	col.mouse_filter = Control.MOUSE_FILTER_IGNORE
	col.add_child(Skylight.label(caption, 13, Palette.glow()))
	var val := Skylight.label(value, 19, value_color)
	var em := _font("card_emphasis")
	if em:
		val.add_theme_font_override("font", em)
	col.add_child(val)

func _add_vrule(parent: Control) -> void:
	var sep := VSeparator.new()
	sep.mouse_filter = Control.MOUSE_FILTER_IGNORE
	sep.custom_minimum_size.y = 32
	sep.modulate = Color(Palette.glow(), 0.35)
	parent.add_child(sep)

func _build_empty(parent: Control) -> void:
	var holder := CenterContainer.new()
	holder.mouse_filter = Control.MOUSE_FILTER_IGNORE
	Skylight.fill(holder)
	Skylight.fill(holder, true)
	parent.add_child(holder)

	var card := PanelContainer.new()
	card.custom_minimum_size = Vector2(420, 0)
	var style := Skylight.panel(Palette.deep(), 12)
	style.border_width_top = 4
	style.border_color = Palette.glow()
	card.add_theme_stylebox_override("panel", style)
	holder.add_child(card)

	var col := Skylight.column(Skylight.pad(card, 26, 22), 8)
	var empty_title := Skylight.label(_t("empty_title"), 23, Color.WHITE)
	var em := _font("card_emphasis")
	if em:
		empty_title.add_theme_font_override("font", em)
	empty_title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	empty_title.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	col.add_child(empty_title)

	var empty_body := Skylight.label(_t("empty_body"), 17, Palette.glow())
	empty_body.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	empty_body.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	col.add_child(empty_body)

func _build_workspace(parent: Control) -> void:
	_split = BoxContainer.new()
	_split.name = "VenueSplit"
	_split.add_theme_constant_override("separation", 14)
	Skylight.fill(_split)
	Skylight.fill(_split, true)
	parent.add_child(_split)

	_list_panel = PanelContainer.new()
	_list_panel.name = "VenueList"
	var list_style := Skylight.panel(Palette.paper().lerp(Palette.ink(), 0.045), 11)
	list_style.set_border_width_all(1)
	list_style.border_color = Color(Palette.muted(), 0.24)
	_list_panel.add_theme_stylebox_override("panel", list_style)
	Skylight.fill(_list_panel)
	Skylight.fill(_list_panel, true)
	_list_panel.size_flags_stretch_ratio = 0.88
	_split.add_child(_list_panel)

	_list_scroll = ScrollContainer.new()
	_list_scroll.name = "VenueListScroll"
	_list_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_list_scroll.vertical_scroll_mode = ScrollContainer.SCROLL_MODE_AUTO
	_list_scroll.scroll_deadzone = 16
	_list_scroll.follow_focus = true
	Skylight.fill(_list_scroll)
	Skylight.fill(_list_scroll, true)
	_list_panel.add_child(_list_scroll)

	var list_pad := Skylight.pad(_list_scroll, 8, 8)
	Skylight.fill(list_pad)
	_list_col = Skylight.column(list_pad, 8)
	Skylight.fill(_list_col)

	for idx in _items.size():
		var item: Dictionary = _items[idx] if _items[idx] is Dictionary else {}
		var card := VenueCard.new()
		_list_col.add_child(card)
		card.setup(item, _dp, _words, _group)
		card.pressed.connect(_on_card_pressed.bind(idx))
		_cards.append(card)

	_detail_panel = PanelContainer.new()
	_detail_panel.name = "VenueDetail"
	var detail_style := Skylight.panel(Palette.paper().lerp(Palette.ink(), 0.03), 11)
	detail_style.set_border_width_all(1)
	detail_style.border_color = Color(Palette.muted(), 0.20)
	_detail_panel.add_theme_stylebox_override("panel", detail_style)
	Skylight.fill(_detail_panel)
	Skylight.fill(_detail_panel, true)
	_detail_panel.size_flags_stretch_ratio = 1.12
	_split.add_child(_detail_panel)

	_detail_scroll = ScrollContainer.new()
	_detail_scroll.name = "VenueDetailScroll"
	_detail_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_detail_scroll.vertical_scroll_mode = ScrollContainer.SCROLL_MODE_AUTO
	_detail_scroll.scroll_deadzone = 16
	_detail_scroll.follow_focus = true
	Skylight.fill(_detail_scroll)
	Skylight.fill(_detail_scroll, true)
	_detail_panel.add_child(_detail_scroll)

	var detail_pad := Skylight.pad(_detail_scroll, 16, 14)
	Skylight.fill(detail_pad)
	_detail_col = Skylight.column(detail_pad, 12)
	Skylight.fill(_detail_col)

func _on_card_pressed(index: int) -> void:
	if _submitting:
		if _selected_index >= 0 and _selected_index < _cards.size():
			_cards[_selected_index].set_selected(true)
		return
	if index == _selected_index:
		if index >= 0 and index < _cards.size():
			_cards[index].set_selected(true)
		return
	_select_item(index)

func _select_item(index: int) -> void:
	if index < 0 or index >= _items.size():
		return
	_selected_index = index
	_confirming = false
	for idx in _cards.size():
		_cards[idx].set_selected(idx == index)
	if is_inside_tree() and index < _cards.size():
		_list_scroll.ensure_control_visible.call_deferred(_cards[index])
	_render_detail(_selected_item())
	_sync_focus_neighbors.call_deferred()

func _render_detail(item: Dictionary) -> void:
	if not _detail_col:
		return
	for child in _detail_col.get_children():
		_detail_col.remove_child(child)
		child.queue_free()
	_action_box = null
	_build_btn = null
	_cancel_btn = null
	_confirm_btn = null
	if item.is_empty():
		return

	var built := bool(item.get("built", false))
	var cost := maxi(0, int(item.get("cost", 0)))
	var income := int(item.get("income", 0))
	var yesterday := int(item.get("yesterday", 0))
	var day := int(item.get("day", 0))
	var title_text := str(item.get("name", item.get("id", "")))
	var detail_text := str(item.get("detail", ""))
	var icon_path := str(item.get("icon", ""))
	var affordable := built or _dp >= cost
	var shortfall := maxi(0, cost - _dp)

	var hero := PanelContainer.new()
	var hero_style := Skylight.panel(Palette.deep(), 12)
	hero_style.border_width_top = 4
	hero_style.border_color = Palette.gold() if built else (Palette.primary() if affordable else Color(Palette.gold(), 0.72))
	hero.add_theme_stylebox_override("panel", hero_style)
	_detail_col.add_child(hero)

	var hero_row := Skylight.row(Skylight.pad(hero, 16, 14), 14)
	hero_row.alignment = BoxContainer.ALIGNMENT_CENTER

	var medallion := PanelContainer.new()
	medallion.custom_minimum_size = Vector2(54, 54) if not _compact else Vector2(46, 46)
	medallion.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	var med_style := Skylight.panel(Palette.night().lerp(Palette.gold() if built else Palette.primary(), 0.20), 10)
	med_style.set_border_width_all(1)
	med_style.border_color = Palette.gold() if built else Palette.glow()
	medallion.add_theme_stylebox_override("panel", med_style)
	var med_center := CenterContainer.new()
	medallion.add_child(med_center)
	var hero_icon := TextureRect.new()
	hero_icon.texture = _load_icon(icon_path)
	hero_icon.modulate = Palette.gold() if built else Palette.glow()
	hero_icon.custom_minimum_size = Vector2(28, 28) if not _compact else Vector2(24, 24)
	hero_icon.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	hero_icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	med_center.add_child(hero_icon)
	hero_row.add_child(medallion)

	var hero_copy := Skylight.column(hero_row, 5)
	Skylight.fill(hero_copy)

	var title_row := Skylight.row(hero_copy, 10)
	title_row.alignment = BoxContainer.ALIGNMENT_CENTER
	var name_lbl := Skylight.label(title_text, 24 if _compact else 27, Color.WHITE)
	name_lbl.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Skylight.fill(name_lbl)
	var em := _font("card_emphasis")
	if em:
		name_lbl.add_theme_font_override("font", em)
	title_row.add_child(name_lbl)

	if built:
		title_row.add_child(_pill(_t("status_built"), Palette.gold(), Palette.on_gold()))
	elif affordable:
		title_row.add_child(_pill(_t("status_ready"), Palette.primary(), Palette.on_primary()))
	else:
		title_row.add_child(_pill(_t("status_short"), Palette.night(), Palette.gold(), Palette.gold()))

	if built and day > 0:
		var day_lbl := Skylight.label(_t("opened_day", {"day": day}), 15, Palette.gold())
		hero_copy.add_child(day_lbl)

	if not detail_text.is_empty():
		var desc := Skylight.label(detail_text, 17 if _compact else 18, Palette.glow().lerp(Color.WHITE, 0.52))
		desc.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		hero_copy.add_child(desc)

	var metrics := HBoxContainer.new()
	metrics.add_theme_constant_override("separation", 10)
	Skylight.fill(metrics)
	_detail_col.add_child(metrics)

	var demand_sub := _demand_sub_text(income)
	if built:
		_add_metric_card(
			metrics,
			_t("field_income"),
			_dp_rate(income),
			demand_sub,
			Palette.accent(),
			Palette.gold() if income > 0 else Palette.primary()
		)
		var y_value := _dp_signed(yesterday)
		var y_sub := _t("opened_day", {"day": day}) if (yesterday > 0 and day > 0) else (
			_t("auto_settle_short") if yesterday > 0 else _t("yesterday_none")
		)
		_add_metric_card(
			metrics,
			_t("field_yesterday"),
			y_value,
			y_sub,
			Palette.ink(),
			Palette.primary()
		)
	else:
		_add_metric_card(
			metrics,
			_t("field_cost"),
			_t("dp_cost", {"cost": cost}),
			_t("cost_once") if affordable else "",
			Palette.ink(),
			Palette.primary() if affordable else Palette.gold(),
			_t("shortfall_inline", {"shortfall": shortfall}) if not affordable else ""
		)
		_add_metric_card(
			metrics,
			_t("field_income"),
			_dp_rate(income),
			demand_sub,
			Palette.accent(),
			Palette.primary()
		)

	_action_box = Skylight.column(_detail_col, 10)
	Skylight.fill(_action_box)
	_rebuild_action_area(item, false)
	_detail_scroll.scroll_vertical = 0

func _add_metric_card(
	parent: Control,
	caption: String,
	value_text: String,
	sub_text: String,
	value_color: Color,
	stripe_color: Color,
	warning_pill := ""
) -> void:
	var card := PanelContainer.new()
	var style := Skylight.panel(Palette.paper(), 10)
	style.set_border_width_all(1)
	style.border_width_top = 3
	style.border_color = stripe_color
	card.add_theme_stylebox_override("panel", style)
	Skylight.fill(card)
	parent.add_child(card)

	var col := Skylight.column(Skylight.pad(card, 14, 10), 4)
	Skylight.fill(col)
	col.add_child(Skylight.label(caption, 15, Palette.muted()))

	var val := Skylight.label(value_text, 22 if _compact else 25, value_color)
	var em := _font("card_emphasis")
	if em:
		val.add_theme_font_override("font", em)
	val.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	col.add_child(val)

	if not warning_pill.is_empty():
		var chip := _pill(warning_pill, Palette.deep(), Palette.gold(), Palette.gold())
		chip.size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
		col.add_child(chip)
	elif not sub_text.is_empty():
		var sub := Skylight.label(sub_text, 14 if _compact else 15, Palette.muted())
		sub.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		col.add_child(sub)

func _rebuild_action_area(item: Dictionary, focus_cancel := true) -> void:
	if not is_instance_valid(_action_box):
		return
	for child in _action_box.get_children():
		_action_box.remove_child(child)
		child.queue_free()
	_build_btn = null
	_cancel_btn = null
	_confirm_btn = null
	if item.is_empty():
		return

	var built := bool(item.get("built", false))
	var cost := maxi(0, int(item.get("cost", 0)))
	var income := int(item.get("income", 0))
	var title_text := str(item.get("name", item.get("id", "")))
	var affordable := _dp >= cost
	var shortfall := maxi(0, cost - _dp)

	if built:
		_add_callout(
			_action_box,
			_t("built_note_title"),
			_t("built_note_body"),
			Palette.paper().lerp(Palette.primary(), 0.10),
			Palette.gold(),
			Palette.ink(),
			Palette.muted()
		)
		return

	if _confirming:
		var after := _dp - cost
		var box := PanelContainer.new()
		var box_style := Skylight.panel(Palette.paper().lerp(Palette.primary(), 0.14), 10)
		box_style.set_border_width_all(1)
		box_style.border_width_left = 5
		box_style.border_color = Palette.gold()
		box.add_theme_stylebox_override("panel", box_style)
		_action_box.add_child(box)

		var col := Skylight.column(Skylight.pad(box, 16, 12), 6)
		var ask := Skylight.label(_t("ask_build", {"name": title_text}), 21 if _compact else 23, Palette.ink())
		var em := _font("card_emphasis")
		if em:
			ask.add_theme_font_override("font", em)
		ask.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		col.add_child(ask)

		var cost_line := Skylight.label(
			_t("confirm_cost", {"cost": cost, "dp": _dp, "after": after}),
			17 if _compact else 18,
			Palette.ink()
		)
		cost_line.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		col.add_child(cost_line)

		var rule_line := Skylight.label(
			_t("confirm_income", {"demand": _demand, "rate": _dp_signed(income)}),
			16 if _compact else 17,
			Palette.muted()
		)
		rule_line.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		col.add_child(rule_line)

		var btn_row := Skylight.row(_action_box, 14)

		_cancel_btn = Skylight.button(_t("cancel_build"), false)
		_cancel_btn.name = "CancelBuildVenue"
		_cancel_btn.action_mode = BaseButton.ACTION_MODE_BUTTON_RELEASE
		_cancel_btn.custom_minimum_size = Vector2(0, 52 if _compact else 58)
		_cancel_btn.add_theme_font_size_override("font_size", 19 if _compact else 21)
		_cancel_btn.accessibility_name = _cancel_btn.text
		_cancel_btn.pressed.connect(cancel)
		Skylight.fill(_cancel_btn)
		btn_row.add_child(_cancel_btn)

		_confirm_btn = Skylight.button(_t("confirm_build", {"cost": cost}), true)
		_confirm_btn.name = "ConfirmBuildVenue"
		_confirm_btn.action_mode = BaseButton.ACTION_MODE_BUTTON_RELEASE
		_confirm_btn.custom_minimum_size = Vector2(0, 52 if _compact else 58)
		_confirm_btn.add_theme_font_size_override("font_size", 19 if _compact else 21)
		_paint_gold(_confirm_btn)
		if em:
			_confirm_btn.add_theme_font_override("font", em)
		_confirm_btn.accessibility_name = _confirm_btn.text
		_confirm_btn.pressed.connect(_submit_build.bind(item))
		Skylight.fill(_confirm_btn)
		btn_row.add_child(_confirm_btn)

		_sync_focus_neighbors.call_deferred()
		if focus_cancel:
			_focus_control.call_deferred(_cancel_btn)
		return

	if not affordable:
		_add_callout(
			_action_box,
			_t("shortfall_banner", {"dp": _dp, "name": title_text, "shortfall": shortfall}),
			"",
			Palette.deep(),
			Palette.gold(),
			Palette.gold(),
			Color.WHITE
		)
	else:
		var hint := Skylight.label(
			_t("ready_hint", {"cost": cost, "after": _dp - cost}),
			16 if _compact else 17,
			Palette.muted()
		)
		hint.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		_action_box.add_child(hint)

	var build_caption := _t("build_button", {"cost": cost}) if affordable else _t("build_insufficient", {"cost": cost})
	_build_btn = Skylight.button(build_caption, affordable)
	_build_btn.name = "BuildVenue"
	_build_btn.action_mode = BaseButton.ACTION_MODE_BUTTON_RELEASE
	_build_btn.custom_minimum_size = Vector2(0, 54 if _compact else 60)
	_build_btn.add_theme_font_size_override("font_size", 19 if _compact else 21)
	_build_btn.disabled = not affordable
	_build_btn.accessibility_name = build_caption
	if affordable:
		var em := _font("card_emphasis")
		if em:
			_build_btn.add_theme_font_override("font", em)
		_build_btn.pressed.connect(_begin_confirm)
	Skylight.fill(_build_btn)
	_action_box.add_child(_build_btn)
	_sync_focus_neighbors.call_deferred()

func _begin_confirm() -> void:
	if _submitting or _confirming:
		return
	var item := _selected_item()
	if item.is_empty() or bool(item.get("built", false)):
		return
	if _dp < maxi(0, int(item.get("cost", 0))):
		return
	_confirming = true
	_rebuild_action_area(item)

func _submit_build(item: Dictionary) -> void:
	if _submitting or not _confirming:
		return
	var item_id := str(item.get("id", ""))
	var cost := maxi(0, int(item.get("cost", 0)))
	if item_id.is_empty() or _dp < cost:
		return
	_submitting = true
	if is_instance_valid(_confirm_btn):
		_confirm_btn.disabled = true
	if is_instance_valid(_cancel_btn):
		_cancel_btn.disabled = true
	confirmed.emit("housing_venue", {"id": item_id, "cost": cost})

func _request_dismiss() -> void:
	if _submitting or _dismissing:
		return
	_dismissing = true
	dismissed.emit()

func _arrange() -> void:
	if not _sheet or size.x <= 0.0 or size.y <= 0.0:
		return
	var pad_x := 28.0 if size.x < 920.0 else 48.0
	var pad_y := 24.0 if size.y < 680.0 else 40.0
	var available := size - Vector2(pad_x, pad_y)
	var width := clampf(available.x, 320.0, 1220.0)
	var height := clampf(available.y, 340.0, 760.0)
	if _items.is_empty():
		width = clampf(available.x, 320.0, 740.0)
		height = clampf(available.y, 300.0, 420.0)

	_sheet.size = Vector2(width, height).round()
	_sheet.position = ((size - _sheet.size) * 0.5).round()

	var next_compact := width < 960.0 or height < 660.0
	var compact_changed := next_compact != _compact
	_compact = next_compact

	if _sheet_pad:
		var h_pad := 16 if _compact else 22
		var v_pad := 12 if _compact else 18
		_sheet_pad.add_theme_constant_override("margin_left", h_pad)
		_sheet_pad.add_theme_constant_override("margin_right", h_pad)
		_sheet_pad.add_theme_constant_override("margin_top", v_pad)
		_sheet_pad.add_theme_constant_override("margin_bottom", v_pad)
	if _root_col:
		_root_col.add_theme_constant_override("separation", 8 if _compact else 12)
	if _title_lbl:
		_title_lbl.add_theme_font_size_override("font_size", 24 if _compact else 28)
	if _built_pill:
		_built_pill.visible = width >= 560.0
	if _summary_note:
		_summary_note.visible = width >= 660.0

	if _split:
		var stacked := width < 680.0 or size.y > size.x * 1.05
		_split.vertical = stacked
		_split.add_theme_constant_override("separation", 10 if _compact else 14)
		if _list_panel:
			if stacked:
				_list_panel.custom_minimum_size = Vector2(0.0, minf(210.0, height * 0.34))
			else:
				_list_panel.custom_minimum_size = Vector2(280.0 if _compact else 356.0, 0.0)
		if _list_col:
			_list_col.add_theme_constant_override("separation", 6 if _compact else 8)
		for card in _cards:
			card.set_compact(_compact)

	if compact_changed and not _items.is_empty() and _selected_index >= 0:
		var focused := get_viewport().gui_get_focus_owner() if is_inside_tree() else null
		var focused_name := str(focused.name) if (is_instance_valid(focused) and _detail_col and _detail_col.is_ancestor_of(focused)) else ""
		_render_detail(_selected_item())
		if not focused_name.is_empty():
			var restored := _detail_col.find_child(focused_name, true, false) as Control
			if restored:
				_focus_control.call_deferred(restored)

func _sync_focus_neighbors() -> void:
	if not is_inside_tree() or not is_instance_valid(_close_btn):
		return
	var close_path := _close_btn.get_path()
	if _cards.is_empty():
		_close_btn.focus_neighbor_top = close_path
		_close_btn.focus_neighbor_bottom = close_path
		_close_btn.focus_neighbor_left = close_path
		_close_btn.focus_neighbor_right = close_path
		return

	var active_card := _selected_card()
	var active_path := active_card.get_path() if is_instance_valid(active_card) else close_path

	var right_target: Control = null
	if _confirming and is_instance_valid(_cancel_btn) and not _cancel_btn.disabled:
		right_target = _cancel_btn
	elif is_instance_valid(_build_btn) and not _build_btn.disabled:
		right_target = _build_btn
	var right_path := right_target.get_path() if right_target else close_path

	_close_btn.focus_neighbor_top = close_path
	_close_btn.focus_neighbor_left = active_path
	_close_btn.focus_neighbor_bottom = active_path
	_close_btn.focus_neighbor_right = right_path

	for i in _cards.size():
		var card := _cards[i]
		card.focus_neighbor_left = card.get_path()
		card.focus_neighbor_right = right_path
		card.focus_neighbor_top = close_path if i == 0 else _cards[i - 1].get_path()
		card.focus_neighbor_bottom = (
			(right_path if (_split and _split.vertical and right_target) else card.get_path())
			if i == _cards.size() - 1
			else _cards[i + 1].get_path()
		)

	if _confirming and is_instance_valid(_cancel_btn) and is_instance_valid(_confirm_btn):
		var cancel_path := _cancel_btn.get_path()
		var confirm_path := _confirm_btn.get_path()
		_cancel_btn.focus_neighbor_top = close_path
		_cancel_btn.focus_neighbor_left = active_path
		_cancel_btn.focus_neighbor_right = confirm_path
		_cancel_btn.focus_neighbor_bottom = cancel_path

		_confirm_btn.focus_neighbor_top = close_path
		_confirm_btn.focus_neighbor_left = cancel_path
		_confirm_btn.focus_neighbor_right = confirm_path
		_confirm_btn.focus_neighbor_bottom = confirm_path
	elif is_instance_valid(_build_btn) and not _build_btn.disabled:
		var build_path := _build_btn.get_path()
		_build_btn.focus_neighbor_top = close_path
		_build_btn.focus_neighbor_left = active_path
		_build_btn.focus_neighbor_right = build_path
		_build_btn.focus_neighbor_bottom = build_path

func _focus_initial() -> void:
	if _initial_focused or not is_inside_tree():
		return
	var target: Control = _selected_card() if not _cards.is_empty() else _close_btn
	if _focus_control(target):
		_initial_focused = true

func _focus_control(target: Control) -> bool:
	if is_instance_valid(target) and target.is_inside_tree() and target.is_visible_in_tree():
		if target.get_focus_mode_with_override() != Control.FOCUS_NONE:
			target.grab_focus()
			return true
	return false

func _play_entrance() -> void:
	var tree := get_tree()
	if not tree or not tree.root or tree.root.get_meta("reduce_motion", false):
		return
	if _tween:
		_tween.kill()
	var target_alpha := color.a
	color.a = 0.0
	_sheet.modulate.a = 0.0
	_tween = create_tween().set_parallel(true).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
	_tween.tween_property(self, "color:a", target_alpha, 0.14)
	_tween.tween_property(_sheet, "modulate:a", 1.0, 0.16)

func _bind_window() -> void:
	if not is_inside_tree():
		return
	var win := get_window()
	if win == _window:
		return
	if is_instance_valid(_window) and _window.focus_exited.is_connected(_clear_pointer):
		_window.focus_exited.disconnect(_clear_pointer)
	_window = win
	if is_instance_valid(_window) and not _window.focus_exited.is_connected(_clear_pointer):
		_window.focus_exited.connect(_clear_pointer)

func _clear_pointer() -> void:
	_pointer = IDLE

func _gui_input(event: InputEvent) -> void:
	if _submitting or _dismissing:
		return
	if event is InputEventMouseMotion or event is InputEventScreenDrag:
		if event is InputEventScreenDrag and event.index != _pointer:
			return
		if _pointer != IDLE and _press_origin.distance_to(event.position) > DRAG_LIMIT:
			_clear_pointer()
		return
	if event is InputEventScreenTouch or (event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT):
		var pointer: int = event.index if event is InputEventScreenTouch else MOUSE
		if event.pressed and _pointer == IDLE:
			_pointer = pointer
			_press_origin = event.position
		elif not event.pressed and pointer == _pointer:
			_clear_pointer()
			if not event.canceled and _press_origin.distance_to(event.position) <= DRAG_LIMIT:
				if _confirming:
					cancel()
				else:
					_request_dismiss()
		accept_event()

func _add_callout(
	parent: Control,
	title_text: String,
	body_text: String,
	bg: Color,
	border: Color,
	title_color: Color,
	body_color: Color
) -> void:
	var box := PanelContainer.new()
	var style := Skylight.panel(bg, 10)
	style.border_width_left = 5
	style.border_color = border
	box.add_theme_stylebox_override("panel", style)
	parent.add_child(box)

	var col := Skylight.column(Skylight.pad(box, 16, 11), 4)
	if not title_text.is_empty():
		var head := Skylight.label(title_text, 18 if _compact else 19, title_color)
		var em := _font("card_emphasis")
		if em:
			head.add_theme_font_override("font", em)
		head.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		col.add_child(head)
	if not body_text.is_empty():
		var body := Skylight.label(body_text, 16 if _compact else 17, body_color)
		body.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		col.add_child(body)

func _pill(caption: String, bg: Color, fg: Color, left_border := Color.TRANSPARENT) -> PanelContainer:
	var badge := PanelContainer.new()
	badge.mouse_filter = Control.MOUSE_FILTER_IGNORE
	badge.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	var style := Skylight.panel(bg, 6)
	style.skew = Vector2(-0.08, 0.0)
	style.content_margin_left = 10
	style.content_margin_right = 10
	style.content_margin_top = 4
	style.content_margin_bottom = 4
	if left_border.a > 0.0:
		style.border_width_left = 4
		style.border_color = left_border
	badge.add_theme_stylebox_override("panel", style)
	var lbl := Skylight.label(caption, 15, fg)
	var em := _font("card_emphasis")
	if em:
		lbl.add_theme_font_override("font", em)
	badge.add_child(lbl)
	return badge

func _paint_gold(btn: Button) -> void:
	for state: String in ["normal", "hover", "pressed", "hover_pressed"]:
		var face := btn.get_theme_stylebox(state) as StyleBoxFlat
		if not face:
			continue
		var delta := 0.0 if state == "normal" else (0.14 if state.contains("pressed") else 0.07)
		face.bg_color = Palette.gold().lerp(Palette.on_gold(), delta)
		face.border_color = face.bg_color.lerp(Palette.on_gold(), 0.24)
		var key := "font_color" if state == "normal" else "font_" + state + "_color"
		btn.add_theme_color_override(key, Palette.on_gold())
	btn.add_theme_color_override("font_focus_color", Palette.on_gold())
	btn.add_theme_color_override("font_disabled_color", Palette.muted())

func _selected_item() -> Dictionary:
	if _selected_index >= 0 and _selected_index < _items.size():
		var item = _items[_selected_index]
		if item is Dictionary:
			return item
	return {}

func _selected_card() -> VenueCard:
	if _selected_index >= 0 and _selected_index < _cards.size():
		return _cards[_selected_index]
	return _cards[0] if not _cards.is_empty() else null

func _built_count() -> int:
	var count := 0
	for entry in _items:
		if entry is Dictionary and bool(entry.get("built", false)):
			count += 1
	return count

func _demand_note_text() -> String:
	if _demand <= 0 and _today <= 0:
		return _t("demand_zero_hint")
	return _t("demand_rule", {"demand": _demand})

func _demand_sub_text(income: int) -> String:
	if _demand <= 0 and income <= 0:
		return _t("demand_zero_hint")
	return _t("demand_rule", {"demand": _demand})

func _dp_signed(amount: int) -> String:
	if amount > 0:
		return _t("dp_plus", {"amount": amount})
	return _t("dp_zero")

func _dp_rate(amount: int) -> String:
	if amount > 0:
		return _t("dp_rate", {"amount": amount})
	return _t("dp_rate_zero")

func _load_icon(path: String) -> Texture2D:
	if not path.is_empty() and ResourceLoader.exists(path):
		var loaded := load(path)
		if loaded is Texture2D:
			return loaded
	return STORE_ICON

func _t(key: String, params: Dictionary = {}) -> String:
	var raw := str(_words.get("venue_panel." + key, ""))
	if raw.is_empty() or params.is_empty():
		return raw
	return raw.format(params)

func _font(meta_key: String) -> Font:
	var tree := get_tree()
	if tree and tree.root and tree.root.has_meta(meta_key):
		return tree.root.get_meta(meta_key) as Font
	return null
