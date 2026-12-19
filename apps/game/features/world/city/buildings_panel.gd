extends ColorRect

## 横屏楼栋导航、增建分馆与跨楼换房弹层。不自行释放，父级处理 Esc 调用 cancel()，确认态优先退回。
signal dismissed
signal confirmed(action: String, data: Dictionary)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const BuildingRow := preload("building_row.gd")

const HOME_ICON := preload("res://generated/starcity/art/icons/home.svg")
const MOVE_ICON := preload("res://generated/starcity/art/icons/arrow-left-right.svg")
const GO_ICON := preload("res://generated/starcity/art/icons/chevron-right.svg")
const ANNEX_ICON := preload("res://generated/starcity/art/icons/layers.svg")

const IDLE := -2
const MOUSE := -1
const DRAG_LIMIT := 22.0

var _words: Dictionary = {}
var _housing: Dictionary = {}
var _source: Dictionary = {}
var _buildings: Array[Dictionary] = []

var _current_building := 0
var _dp := 0
var _annex_cost := 0
var _is_relocate := false

var _selected_id := -1
var _picked_target := 0
var _confirm_mode := ""
var _confirm_origin := ""
var _sent := false
var _closed := false
var _compact := false

var _sheet: PanelContainer
var _sheet_pad: MarginContainer
var _subtitle_lbl: Label
var _count_pill: PanelContainer
var _source_pill: PanelContainer
var _close_btn: Button
var _split: BoxContainer
var _rail_panel: PanelContainer
var _rail_scroll: ScrollContainer
var _rail_list: VBoxContainer
var _annex_btn: Button
var _stage_scroll: ScrollContainer
var _stage_body: VBoxContainer
var _footer_bar: HBoxContainer

var _row_group := ButtonGroup.new()
var _suite_group := ButtonGroup.new()
var _rows: Array[BuildingRow] = []

var _pointer := IDLE
var _press_origin := Vector2.ZERO
var _window: Window
var _tween: Tween

func _init() -> void:
	name = "BuildingsPanel"

func setup(words: Dictionary, housing: Dictionary, source: Dictionary = {}) -> void:
	name = "BuildingsPanel"
	_clear_children(self)
	if _tween:
		_tween.kill()
		_tween = null

	_words = words if words is Dictionary else {}
	_housing = housing if housing is Dictionary else {}
	_source = source if source is Dictionary else {}
	_is_relocate = not _source.is_empty()
	_current_building = int(_housing.get("building", 0))
	_dp = int(_housing.get("dp", 0))
	_annex_cost = int(_housing.get("annex_cost", 0))

	_buildings.clear()
	var raw_list = _housing.get("buildings", [])
	if raw_list is Array:
		for raw in raw_list:
			if raw is Dictionary:
				_buildings.append(raw)

	_selected_id = -1
	_picked_target = 0
	_confirm_mode = ""
	_confirm_origin = ""
	_sent = false
	_closed = false
	_rows.clear()
	_row_group = ButtonGroup.new()
	_suite_group = ButtonGroup.new()
	_annex_btn = null
	_count_pill = null
	_source_pill = null

	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_STOP
	color = Color(Palette.night(), 0.66)

	_sheet = PanelContainer.new()
	_sheet.name = "BuildingsSheet"
	_sheet.mouse_filter = Control.MOUSE_FILTER_STOP
	var sheet_style := Skylight.panel(Palette.paper(), 14)
	sheet_style.border_width_top = 4
	sheet_style.border_color = Palette.gold() if _is_relocate else Palette.primary()
	sheet_style.shadow_color = Color(Palette.night(), 0.42)
	sheet_style.shadow_size = 24
	sheet_style.shadow_offset = Vector2(0, 10)
	_sheet.add_theme_stylebox_override("panel", sheet_style)
	add_child(_sheet)

	_sheet_pad = Skylight.pad(_sheet, 22, 18)
	var frame := Skylight.column(_sheet_pad, 12)
	Skylight.fill(frame)
	Skylight.fill(frame, true)

	_build_header(frame)
	frame.add_child(HSeparator.new())

	if _buildings.is_empty():
		_build_empty_state(frame)
	else:
		_build_workspace(frame)
		_select_initial_building()

	if not resized.is_connected(_arrange):
		resized.connect(_arrange)
	_bind_window()
	_arrange()
	_arrange.call_deferred()
	_play_entrance()
	_sync_focus_neighbors.call_deferred()
	_focus_control.call_deferred(_close_btn)

func _enter_tree() -> void:
	_bind_window()
	if _sheet:
		_arrange.call_deferred()
		_sync_focus_neighbors.call_deferred()

func _exit_tree() -> void:
	if _tween:
		_tween.kill()
		_tween = null
	if is_instance_valid(_window) and _window.focus_exited.is_connected(_clear_pointer):
		_window.focus_exited.disconnect(_clear_pointer)
	_window = null

func cancel() -> bool:
	if _confirm_mode.is_empty():
		return false
	var restore_name := _confirm_origin
	_confirm_mode = ""
	_confirm_origin = ""
	_sent = false
	_render_stage()
	_sync_focus_neighbors.call_deferred()
	var restore := find_child(restore_name, true, false) as Control if not restore_name.is_empty() else null
	if is_instance_valid(restore) and not (restore is BaseButton and restore.disabled):
		_focus_control.call_deferred(restore)
	else:
		_focus_control.call_deferred(_close_btn)
	return true

func _build_header(parent: Control) -> void:
	var header := Skylight.column(parent, 5)
	header.mouse_filter = Control.MOUSE_FILTER_IGNORE

	var bar := Skylight.row(header, 12)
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
	icon.texture = MOVE_ICON if _is_relocate else HOME_ICON
	icon.modulate = Palette.gold() if _is_relocate else Palette.glow()
	icon.custom_minimum_size = Vector2(22, 22)
	icon.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	icon.mouse_filter = Control.MOUSE_FILTER_IGNORE
	emblem.add_child(icon)
	bar.add_child(emblem)

	var title_text := _t("title_relocate") if _is_relocate else _t("title_nav")
	var title := Skylight.label(title_text, 28, Palette.ink())
	var heading := _font("card_heading")
	var em := _font("card_emphasis")
	if heading:
		title.add_theme_font_override("font", heading)
	elif em:
		title.add_theme_font_override("font", em)
	bar.add_child(title)

	if _is_relocate:
		_source_pill = _pill(_t("source_pill", {
			"name": str(_source.get("name", "")),
			"building": _building_name(_current_building),
			"suite": int(_source.get("suite", 0))
		}), Palette.deep(), Palette.gold())
		bar.add_child(_source_pill)
	else:
		_count_pill = _pill(
			_t("count_pill", {"count": _buildings.size()}),
			Palette.paper().lerp(Palette.primary(), 0.20),
			Palette.ink()
		)
		bar.add_child(_count_pill)
		bar.add_child(_pill(_t("dp_pill", {"dp": _dp}), Palette.deep(), Palette.gold()))

	var spacer := Control.new()
	spacer.mouse_filter = Control.MOUSE_FILTER_IGNORE
	Skylight.fill(spacer)
	bar.add_child(spacer)

	_close_btn = Skylight.button(_t("close"), false)
	_close_btn.name = "CloseBuildings"
	_close_btn.custom_minimum_size = Vector2(112, 48)
	_close_btn.add_theme_font_size_override("font_size", 20)
	_close_btn.accessibility_name = _close_btn.text
	_close_btn.pressed.connect(_emit_dismissed)
	bar.add_child(_close_btn)

	_subtitle_lbl = Skylight.label(_t("subtitle_relocate" if _is_relocate else "subtitle_nav"), 16, Palette.muted())
	_subtitle_lbl.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	header.add_child(_subtitle_lbl)

func _build_empty_state(parent: Control) -> void:
	var holder := CenterContainer.new()
	holder.mouse_filter = Control.MOUSE_FILTER_IGNORE
	Skylight.fill(holder)
	Skylight.fill(holder, true)
	parent.add_child(holder)

	var card := PanelContainer.new()
	card.custom_minimum_size = Vector2(440, 0)
	var style := Skylight.panel(Palette.deep(), 12)
	style.border_width_top = 4
	style.border_color = Palette.glow()
	card.add_theme_stylebox_override("panel", style)
	holder.add_child(card)

	var msg := Skylight.label(_t("empty_buildings"), 21, Color.WHITE)
	msg.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	msg.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	Skylight.pad(card, 24, 24).add_child(msg)

func _build_workspace(parent: Control) -> void:
	_split = BoxContainer.new()
	_split.name = "BuildingsSplit"
	_split.add_theme_constant_override("separation", 14)
	Skylight.fill(_split)
	Skylight.fill(_split, true)
	parent.add_child(_split)

	_build_rail(_split)
	_build_stage(_split)

func _build_rail(parent: Control) -> void:
	_rail_panel = PanelContainer.new()
	_rail_panel.name = "BuildingsRail"
	var rail_style := Skylight.panel(Palette.paper().lerp(Palette.ink(), 0.045), 11)
	rail_style.set_border_width_all(1)
	rail_style.border_color = Color(Palette.muted(), 0.24)
	_rail_panel.add_theme_stylebox_override("panel", rail_style)
	Skylight.fill(_rail_panel)
	Skylight.fill(_rail_panel, true)
	_rail_panel.size_flags_stretch_ratio = 0.80
	parent.add_child(_rail_panel)

	var rail_col := Skylight.column(Skylight.pad(_rail_panel, 9, 9), 8)
	Skylight.fill(rail_col)
	Skylight.fill(rail_col, true)

	_rail_scroll = ScrollContainer.new()
	_rail_scroll.name = "BuildingsListScroll"
	_rail_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_rail_scroll.vertical_scroll_mode = ScrollContainer.SCROLL_MODE_AUTO
	_rail_scroll.scroll_deadzone = 14
	_rail_scroll.follow_focus = true
	Skylight.fill(_rail_scroll)
	Skylight.fill(_rail_scroll, true)
	rail_col.add_child(_rail_scroll)

	_rail_list = Skylight.column(_rail_scroll, 8)
	Skylight.fill(_rail_list)

	for item: Dictionary in _buildings:
		var bid := int(item.get("id", 0))
		var row := BuildingRow.new()
		_rail_list.add_child(row)
		row.setup(item, _words, bid == _current_building, _is_relocate, _row_group)
		row.picked.connect(_select_building)
		_rows.append(row)

	if not _is_relocate:
		rail_col.add_child(HSeparator.new())
		_build_annex_footer(rail_col)

func _build_annex_footer(parent: Control) -> void:
	var box := PanelContainer.new()
	var can_build := _annex_cost > 0
	var affordable := can_build and _dp >= _annex_cost
	var style := Skylight.panel(Palette.deep() if can_build else Palette.paper().lerp(Palette.ink(), 0.07), 9)
	style.border_width_left = 4
	style.border_color = Palette.gold() if affordable else (Palette.glow() if can_build else Palette.muted())
	box.add_theme_stylebox_override("panel", style)
	parent.add_child(box)

	var col := Skylight.column(Skylight.pad(box, 10, 8), 6)
	var top_row := Skylight.row(col, 6)
	var label_color := Palette.glow() if can_build else Palette.muted()
	var cost_text := _t("annex_footer_max") if not can_build else (
		_t("annex_footer_cost", {"cost": _annex_cost}) if affordable else _t("annex_footer_short", {"cost": _annex_cost})
	)
	var cost_lbl := Skylight.label(cost_text, 15, Palette.gold() if affordable else label_color)
	cost_lbl.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	var em := _font("card_emphasis")
	if em:
		cost_lbl.add_theme_font_override("font", em)
	Skylight.fill(cost_lbl)
	top_row.add_child(cost_lbl)

	_annex_btn = Skylight.button(_t("annex_button" if can_build else "annex_button_max"), can_build)
	_annex_btn.name = "BuildAnnex"
	_annex_btn.disabled = not can_build
	_annex_btn.custom_minimum_size = Vector2(0, 46)
	_annex_btn.add_theme_font_size_override("font_size", 18)
	_annex_btn.accessibility_name = _annex_btn.text + "  " + cost_text
	if can_build:
		Skylight.line_icon(_annex_btn, ANNEX_ICON, 20)
	_annex_btn.pressed.connect(_open_annex_confirm)
	col.add_child(_annex_btn)

func _build_stage(parent: Control) -> void:
	var stage := PanelContainer.new()
	stage.name = "BuildingsStage"
	var stage_style := Skylight.panel(Palette.paper().lerp(Palette.ink(), 0.035), 11)
	stage_style.set_border_width_all(1)
	stage_style.border_color = Color(Palette.muted(), 0.22)
	stage.add_theme_stylebox_override("panel", stage_style)
	Skylight.fill(stage)
	Skylight.fill(stage, true)
	stage.size_flags_stretch_ratio = 1.24
	parent.add_child(stage)

	var col := Skylight.column(Skylight.pad(stage, 16, 14), 12)
	Skylight.fill(col)
	Skylight.fill(col, true)

	_stage_scroll = ScrollContainer.new()
	_stage_scroll.name = "BuildingsDetailScroll"
	_stage_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_stage_scroll.vertical_scroll_mode = ScrollContainer.SCROLL_MODE_AUTO
	_stage_scroll.scroll_deadzone = 14
	_stage_scroll.follow_focus = true
	Skylight.fill(_stage_scroll)
	Skylight.fill(_stage_scroll, true)
	col.add_child(_stage_scroll)

	_stage_body = Skylight.column(_stage_scroll, 14)
	Skylight.fill(_stage_body)

	col.add_child(HSeparator.new())

	_footer_bar = Skylight.row(col, 12)
	_footer_bar.alignment = BoxContainer.ALIGNMENT_END

func _select_initial_building() -> void:
	if _is_relocate:
		var first_other := -1
		for item: Dictionary in _buildings:
			var bid := int(item.get("id", 0))
			if bid == _current_building:
				continue
			if first_other < 0:
				first_other = bid
			if not _empty_suites(item).is_empty():
				_selected_id = bid
				break
		if _selected_id < 0:
			_selected_id = first_other
	else:
		if not _find_building(_current_building).is_empty():
			_selected_id = _current_building
		elif not _buildings.is_empty():
			_selected_id = int(_buildings[0].get("id", 0))

	_sync_row_selection()
	_render_stage()

func _select_building(building_id: int) -> void:
	if _is_relocate and building_id == _current_building:
		return
	var same := building_id == _selected_id
	if same and _confirm_mode.is_empty():
		_sync_row_selection()
		return
	_selected_id = building_id
	_picked_target = 0
	_confirm_mode = ""
	_confirm_origin = ""
	_sent = false
	_sync_row_selection()
	_render_stage()
	_sync_focus_neighbors.call_deferred()

func _sync_row_selection() -> void:
	var active_row: BuildingRow = null
	for row: BuildingRow in _rows:
		var is_sel := row.building_id == _selected_id
		row.set_selected(is_sel)
		if is_sel:
			active_row = row
	if active_row and _rail_scroll and is_inside_tree():
		_rail_scroll.ensure_control_visible.call_deferred(active_row)

func _render_stage() -> void:
	if not _stage_body or not _footer_bar:
		return
	_clear_children(_stage_body)
	_clear_children(_footer_bar)
	_stage_scroll.scroll_vertical = 0

	if _confirm_mode == "annex":
		_render_annex_confirm()
	elif _confirm_mode == "relocate":
		_render_relocate_confirm()
	elif _is_relocate:
		_render_relocate_picker()
	else:
		_render_nav_detail()

func _render_nav_detail() -> void:
	var item := _find_building(_selected_id)
	if item.is_empty():
		var msg := Skylight.label(_t("empty_buildings"), 20, Palette.muted())
		msg.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		_stage_body.add_child(msg)
		return

	var bid := int(item.get("id", 0))
	var bname := _building_name(bid)
	var is_here := bid == _current_building
	var occupied := int(item.get("occupied", 0))
	var capacity := int(item.get("capacity", 0))
	var tonight := int(item.get("tonight", 0))
	var empty := _empty_suites(item)

	var hero := PanelContainer.new()
	var hero_style := Skylight.panel(Palette.deep(), 12)
	hero_style.border_width_top = 4
	hero_style.border_color = Palette.gold() if is_here else Palette.primary()
	hero.add_theme_stylebox_override("panel", hero_style)
	_stage_body.add_child(hero)

	var hero_col := Skylight.column(Skylight.pad(hero, 18, 14), 12)
	var title_row := Skylight.row(hero_col, 10)
	var name_lbl := Skylight.label(bname, 26, Color.WHITE)
	name_lbl.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	var em := _font("card_emphasis")
	if em:
		name_lbl.add_theme_font_override("font", em)
	Skylight.fill(name_lbl)
	title_row.add_child(name_lbl)

	if is_here:
		title_row.add_child(_pill(_t("tag_here_full"), Palette.gold(), Palette.on_gold()))
	else:
		var kind_text := _t("badge_main") if bid == 0 else _t("badge_annex", {"id": bid})
		title_row.add_child(_pill(kind_text, Palette.primary(), Palette.on_primary()))

	var metrics := Skylight.row(hero_col, 10)
	_metric_tile(metrics, _t("metric_occupied"), _t("metric_occupied_val", {"occupied": occupied, "capacity": capacity}), Color.WHITE)
	_metric_tile(metrics, _t("metric_vacant"), _t("metric_vacant_val", {"vacant": empty.size()}), Palette.glow() if not empty.is_empty() else Color.WHITE)
	_metric_tile(metrics, _t("metric_tonight"), _t("metric_tonight_val", {"tonight": tonight}), Palette.gold())

	var vacant_head := Skylight.label(_t("vacant_heading"), 18, Palette.ink())
	if em:
		vacant_head.add_theme_font_override("font", em)
	_stage_body.add_child(vacant_head)

	if empty.is_empty():
		var none_lbl := Skylight.label(_t("vacant_none"), 17, Palette.muted())
		none_lbl.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		_stage_body.add_child(none_lbl)
	else:
		var chips := HFlowContainer.new()
		chips.add_theme_constant_override("h_separation", 8)
		chips.add_theme_constant_override("v_separation", 8)
		_stage_body.add_child(chips)
		for suite: int in empty:
			var chip := PanelContainer.new()
			var chip_style := Skylight.panel(Palette.paper(), 7)
			chip_style.set_border_width_all(1)
			chip_style.border_width_left = 4
			chip_style.border_color = Palette.primary()
			chip.add_theme_stylebox_override("panel", chip_style)
			var chip_lbl := Skylight.label(_t("suite_chip", {"suite": suite}), 16, Palette.ink())
			if em:
				chip_lbl.add_theme_font_override("font", em)
			Skylight.pad(chip, 11, 5).add_child(chip_lbl)
			chips.add_child(chip)

	var note_card := PanelContainer.new()
	var note_style := Skylight.panel(Palette.paper().lerp(Palette.primary(), 0.08), 8)
	note_style.border_width_left = 4
	note_style.border_color = Palette.primary() if _annex_cost > 0 else Palette.muted()
	note_card.add_theme_stylebox_override("panel", note_style)
	var note_text := _t("annex_info", {"cost": _annex_cost}) if _annex_cost > 0 else _t("annex_info_max")
	var note_lbl := Skylight.label(note_text, 16, Palette.muted())
	note_lbl.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	Skylight.pad(note_card, 12, 9).add_child(note_lbl)
	_stage_body.add_child(note_card)

	var hint := Skylight.label(_t("enter_hint_here" if is_here else "enter_hint_other"), 16, Palette.muted())
	hint.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	Skylight.fill(hint)
	_footer_bar.add_child(hint)

	var enter := _tight_button(_t("enter_here" if is_here else "enter_other"), not is_here, 19)
	enter.name = "EnterBuilding"
	enter.disabled = is_here
	enter.custom_minimum_size = Vector2(152, 50)
	enter.accessibility_name = enter.text + "  " + bname
	if not is_here:
		Skylight.line_icon(enter, GO_ICON, 20)
	enter.pressed.connect(_submit_enter.bind(bid, enter))
	_footer_bar.add_child(enter)

func _open_annex_confirm() -> void:
	if _annex_cost <= 0 or _is_relocate:
		return
	_confirm_mode = "annex"
	_confirm_origin = "BuildAnnex"
	_sent = false
	_render_stage()
	_sync_focus_neighbors.call_deferred()

func _render_annex_confirm() -> void:
	var next_id := _buildings.size()
	var affordable := _annex_cost > 0 and _dp >= _annex_cost
	var after := _dp - _annex_cost
	var shortfall := maxi(0, _annex_cost - _dp)
	var em := _font("card_emphasis")

	var hero := PanelContainer.new()
	var hero_style := Skylight.panel(Palette.deep(), 12)
	hero_style.border_width_top = 4
	hero_style.border_color = Palette.gold()
	hero.add_theme_stylebox_override("panel", hero_style)
	_stage_body.add_child(hero)

	var hero_col := Skylight.column(Skylight.pad(hero, 18, 16), 10)
	var badge := _pill(_t("confirm_tag_annex"), Palette.gold(), Palette.on_gold())
	badge.size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
	hero_col.add_child(badge)

	var ask := Skylight.label(_t("annex_ask", {"next_id": next_id}), 25, Color.WHITE)
	ask.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	if em:
		ask.add_theme_font_override("font", em)
	hero_col.add_child(ask)

	var scope := Skylight.label(_t("annex_scope"), 18, Palette.glow())
	scope.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	hero_col.add_child(scope)

	var ledger := PanelContainer.new()
	var ledger_style := Skylight.panel(Palette.paper(), 10)
	ledger_style.set_border_width_all(1)
	ledger_style.border_width_left = 5
	ledger_style.border_color = Palette.gold() if affordable else Palette.accent()
	ledger.add_theme_stylebox_override("panel", ledger_style)
	_stage_body.add_child(ledger)

	var ledger_col := Skylight.column(Skylight.pad(ledger, 16, 12), 8)
	_ledger_line(ledger_col, _t("annex_field_cost"), _t("dp_amount", {"amount": _annex_cost}), Palette.ink())
	_ledger_line(ledger_col, _t("annex_field_dp"), _t("dp_amount", {"amount": _dp}), Palette.ink())
	ledger_col.add_child(HSeparator.new())
	if affordable:
		_ledger_line(ledger_col, _t("annex_field_after"), _t("dp_amount", {"amount": after}), Palette.accent(), true)
	else:
		_ledger_line(ledger_col, _t("annex_field_short"), _t("dp_amount", {"amount": shortfall}), Palette.accent(), true)

	var note_key := "annex_note" if affordable else "annex_shortfall_note"
	var note := Skylight.label(_t(note_key, {"shortfall": shortfall}), 17, Palette.muted() if affordable else Palette.accent())
	note.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_stage_body.add_child(note)

	var cancel_btn := _tight_button(_t("cancel_action"), false, 19)
	cancel_btn.name = "CancelBuilding"
	cancel_btn.custom_minimum_size = Vector2(0, 52)
	cancel_btn.size_flags_stretch_ratio = 0.85
	cancel_btn.accessibility_name = cancel_btn.text
	cancel_btn.pressed.connect(cancel)
	Skylight.fill(cancel_btn)
	_footer_bar.add_child(cancel_btn)

	var confirm_btn := _tight_button(_t("annex_confirm", {"cost": _annex_cost}), true, 19)
	confirm_btn.name = "ConfirmBuilding"
	confirm_btn.disabled = not affordable
	confirm_btn.custom_minimum_size = Vector2(0, 52)
	confirm_btn.size_flags_stretch_ratio = 1.35
	confirm_btn.accessibility_name = confirm_btn.text
	confirm_btn.pressed.connect(_submit_annex.bind(confirm_btn))
	Skylight.fill(confirm_btn)
	_footer_bar.add_child(confirm_btn)

	_focus_control.call_deferred(cancel_btn)

func _render_relocate_picker() -> void:
	var em := _font("card_emphasis")
	var from_name := _building_name(_current_building)
	var from_suite := int(_source.get("suite", 0))
	var is_free := bool(_source.get("free", false))
	var rent := int(_source.get("rent", 0))

	var banner := PanelContainer.new()
	var banner_style := Skylight.panel(Palette.deep(), 12)
	banner_style.border_width_top = 4
	banner_style.border_color = Palette.gold()
	banner.add_theme_stylebox_override("panel", banner_style)
	_stage_body.add_child(banner)

	var bcol := Skylight.column(Skylight.pad(banner, 16, 12), 4)
	var bhead := Skylight.row(bcol, 10)
	var who := Skylight.label(str(_source.get("name", "")), 24, Color.WHITE)
	if em:
		who.add_theme_font_override("font", em)
	bhead.add_child(who)
	var rate_text := _t("relocate_rate_free") if is_free else _t("relocate_rate_paid", {"rent": rent})
	bhead.add_child(_pill(rate_text, Palette.night().lerp(Palette.gold(), 0.22), Palette.gold()))
	var from_lbl := Skylight.label(_t("relocate_from", {"building": from_name, "suite": from_suite}), 17, Palette.glow())
	from_lbl.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	bcol.add_child(from_lbl)

	var target_item := _find_building(_selected_id)
	var valid_target := not target_item.is_empty() and _selected_id != _current_building
	var target_name := _building_name(_selected_id) if valid_target else ""
	var empty: Array[int] = _empty_suites(target_item) if valid_target else []

	if not valid_target:
		var no_other := Skylight.label(_t("relocate_no_other"), 19, Palette.muted())
		no_other.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		_stage_body.add_child(no_other)
	else:
		var heading := Skylight.label(_t("relocate_target_heading", {"building": target_name}), 20, Palette.ink())
		if em:
			heading.add_theme_font_override("font", em)
		_stage_body.add_child(heading)

		var sub := Skylight.label(_t("relocate_target_sub"), 16, Palette.muted())
		sub.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		_stage_body.add_child(sub)

		if empty.is_empty():
			var full_lbl := Skylight.label(_t("relocate_empty_building", {"building": target_name}), 18, Palette.muted())
			full_lbl.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
			_stage_body.add_child(full_lbl)
		else:
			_suite_group = ButtonGroup.new()
			var flow := HFlowContainer.new()
			flow.name = "TargetSuites"
			flow.add_theme_constant_override("h_separation", 10)
			flow.add_theme_constant_override("v_separation", 10)
			_stage_body.add_child(flow)
			for suite: int in empty:
				var btn := _build_suite_button(suite, target_name, suite == from_suite)
				flow.add_child(btn)

	var hint_text := _t("relocate_picked_hint", {
		"building": target_name,
		"suite": _picked_target
	}) if (_picked_target > 0 and valid_target) else _t("relocate_pick_hint")
	var hint := Skylight.label(hint_text, 16, Palette.accent() if _picked_target > 0 else Palette.muted())
	hint.name = "RelocateHint"
	hint.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	Skylight.fill(hint)
	_footer_bar.add_child(hint)

	var move_btn := _tight_button(_t("relocate_next"), true, 19)
	move_btn.name = "MoveAcross"
	move_btn.disabled = not valid_target or _picked_target <= 0
	move_btn.custom_minimum_size = Vector2(158, 50)
	move_btn.accessibility_name = move_btn.text
	Skylight.line_icon(move_btn, MOVE_ICON, 20)
	move_btn.pressed.connect(_open_relocate_confirm)
	_footer_bar.add_child(move_btn)

func _build_suite_button(suite: int, target_name: String, same_number: bool) -> Button:
	var caption := _t("suite_chip", {"suite": suite})
	if same_number:
		caption += " · " + _t("relocate_same_tag")
	var btn := Button.new()
	btn.name = "TargetSuite_%d" % suite
	btn.text = caption
	btn.toggle_mode = true
	btn.button_group = _suite_group
	btn.action_mode = BaseButton.ACTION_MODE_BUTTON_RELEASE
	btn.custom_minimum_size = Vector2(114 if same_number else 92, 52)
	btn.add_theme_font_size_override("font_size", 18)
	var em := _font("card_emphasis")
	if em:
		btn.add_theme_font_override("font", em)
	btn.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	btn.accessibility_name = _t("relocate_suite_a11y", {"building": target_name, "suite": suite})
	btn.tooltip_text = btn.accessibility_name

	for state: String in ["normal", "hover", "pressed", "hover_pressed", "disabled"]:
		var active := state.contains("pressed")
		var bg := Palette.deep() if active else Palette.paper()
		if state == "hover":
			bg = Palette.paper().lerp(Palette.primary(), 0.14)
		elif state == "hover_pressed":
			bg = Palette.deep().lerp(Palette.primary(), 0.16)
		var face := Skylight.panel(bg, 8)
		face.set_border_width_all(2 if active else 1)
		face.border_width_bottom = 3
		face.content_margin_left = 14
		face.content_margin_right = 14
		face.border_color = Palette.gold() if active else (Palette.primary() if state == "hover" else Color(Palette.primary(), 0.55))
		btn.add_theme_stylebox_override(state, face)

	btn.add_theme_color_override("font_color", Palette.ink())
	btn.add_theme_color_override("font_hover_color", Palette.ink())
	btn.add_theme_color_override("font_focus_color", Palette.ink())
	btn.add_theme_color_override("font_pressed_color", Color.WHITE)
	btn.add_theme_color_override("font_hover_pressed_color", Color.WHITE)
	var ring := Palette.ring()
	ring.skew = Vector2.ZERO
	ring.set_corner_radius_all(8)
	btn.add_theme_stylebox_override("focus", ring)

	btn.set_pressed_no_signal(suite == _picked_target)
	btn.pressed.connect(_pick_target_suite.bind(suite, target_name))
	return btn

func _pick_target_suite(suite: int, target_name: String) -> void:
	_picked_target = suite
	var hint := _footer_bar.find_child("RelocateHint", true, false) as Label
	if hint:
		hint.text = _t("relocate_picked_hint", {"building": target_name, "suite": suite})
		hint.add_theme_color_override("font_color", Palette.accent())
	var move_btn := _footer_bar.find_child("MoveAcross", true, false) as Button
	if move_btn:
		move_btn.disabled = false
	_sync_focus_neighbors()

func _open_relocate_confirm() -> void:
	if not _is_relocate or _selected_id < 0 or _selected_id == _current_building or _picked_target <= 0:
		return
	_confirm_mode = "relocate"
	_confirm_origin = "MoveAcross"
	_sent = false
	_render_stage()
	_sync_focus_neighbors.call_deferred()

func _render_relocate_confirm() -> void:
	var em := _font("card_emphasis")
	var resident_name := str(_source.get("name", ""))
	var from_building := _building_name(_current_building)
	var from_suite := int(_source.get("suite", 0))
	var to_building := _building_name(_selected_id)
	var to_suite := _picked_target
	var is_free := bool(_source.get("free", false))
	var rent := int(_source.get("rent", 0))

	var hero := PanelContainer.new()
	var hero_style := Skylight.panel(Palette.deep(), 12)
	hero_style.border_width_top = 4
	hero_style.border_color = Palette.gold()
	hero.add_theme_stylebox_override("panel", hero_style)
	_stage_body.add_child(hero)

	var hero_col := Skylight.column(Skylight.pad(hero, 18, 16), 10)
	var badge := _pill(_t("confirm_tag_relocate"), Palette.gold(), Palette.on_gold())
	badge.size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
	hero_col.add_child(badge)

	var ask := Skylight.label(_t("relocate_ask", {
		"name": resident_name,
		"to_building": to_building,
		"to_suite": to_suite
	}), 24, Color.WHITE)
	ask.name = "RelocationDestination"
	ask.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	if em:
		ask.add_theme_font_override("font", em)
	hero_col.add_child(ask)

	var route_card := PanelContainer.new()
	var route_style := Skylight.panel(Palette.paper(), 10)
	route_style.set_border_width_all(1)
	route_style.border_width_left = 5
	route_style.border_color = Palette.primary()
	route_card.add_theme_stylebox_override("panel", route_style)
	_stage_body.add_child(route_card)

	var route_row := Skylight.row(Skylight.pad(route_card, 16, 12), 14)
	route_row.alignment = BoxContainer.ALIGNMENT_CENTER
	_ledger_cell(route_row, _t("relocate_origin_label"), _t("relocate_place_suite", {
		"building": from_building,
		"suite": from_suite
	}), Palette.ink())

	var arrow := Skylight.label("→", 26, Palette.accent())
	if em:
		arrow.add_theme_font_override("font", em)
	route_row.add_child(arrow)

	_ledger_cell(route_row, _t("relocate_dest_label"), _t("relocate_place_suite", {
		"building": to_building,
		"suite": to_suite
	}), Palette.accent())

	var terms_card := PanelContainer.new()
	var terms_style := Skylight.panel(Palette.paper().lerp(Palette.primary(), 0.09), 9)
	terms_style.border_width_left = 4
	terms_style.border_color = Palette.gold()
	terms_card.add_theme_stylebox_override("panel", terms_style)
	var terms_key := "relocate_terms_free" if is_free else "relocate_terms_paid"
	var terms_lbl := Skylight.label(_t(terms_key, {
		"rent": rent,
		"from_building": from_building,
		"from_suite": from_suite
	}), 18, Palette.ink())
	terms_lbl.name = "RelocationTerms"
	terms_lbl.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	Skylight.pad(terms_card, 14, 11).add_child(terms_lbl)
	_stage_body.add_child(terms_card)

	var cancel_btn := _tight_button(_t("cancel_action"), false, 19)
	cancel_btn.name = "CancelBuilding"
	cancel_btn.custom_minimum_size = Vector2(0, 52)
	cancel_btn.size_flags_stretch_ratio = 0.85
	cancel_btn.accessibility_name = cancel_btn.text
	cancel_btn.pressed.connect(cancel)
	Skylight.fill(cancel_btn)
	_footer_bar.add_child(cancel_btn)

	var confirm_btn := _tight_button(_t("relocate_confirm"), true, 19)
	confirm_btn.name = "ConfirmBuilding"
	confirm_btn.custom_minimum_size = Vector2(0, 52)
	confirm_btn.size_flags_stretch_ratio = 1.25
	confirm_btn.accessibility_name = confirm_btn.text
	confirm_btn.pressed.connect(_submit_relocate.bind(confirm_btn))
	Skylight.fill(confirm_btn)
	_footer_bar.add_child(confirm_btn)

	_focus_control.call_deferred(cancel_btn)

func _submit_enter(building_id: int, btn: Button) -> void:
	if _sent or building_id == _current_building:
		return
	_sent = true
	if is_instance_valid(btn):
		btn.disabled = true
	confirmed.emit("housing_enter", {"building": building_id})

func _submit_annex(btn: Button) -> void:
	if _sent or _annex_cost <= 0 or _dp < _annex_cost:
		return
	_sent = true
	if is_instance_valid(btn):
		btn.disabled = true
	confirmed.emit("housing_annex", {"building": _buildings.size(), "cost": _annex_cost})

func _submit_relocate(btn: Button) -> void:
	if _sent or not _is_relocate or _selected_id < 0 or _selected_id == _current_building or _picked_target <= 0:
		return
	_sent = true
	if is_instance_valid(btn):
		btn.disabled = true
	confirmed.emit("housing_relocate", {
		"id": str(_source.get("id", "")),
		"suite": int(_source.get("suite", 0)),
		"building": _selected_id,
		"target": _picked_target
	})

func _emit_dismissed() -> void:
	if _closed:
		return
	_closed = true
	dismissed.emit()

func _arrange() -> void:
	if not _sheet or size.x <= 0.0 or size.y <= 0.0:
		return
	var tight := size.x <= 860.0 or size.y <= 620.0
	var pad_x := 20.0 if tight else 24.0
	var pad_y := 18.0 if tight else 20.0
	var width := clampf(size.x - pad_x * 2.0, 320.0, 1220.0)
	var height := clampf(size.y - pad_y * 2.0, 340.0, 640.0 if _buildings.size() <= 3 else 760.0)
	if _buildings.is_empty():
		width = clampf(size.x - pad_x * 2.0, 320.0, 720.0)
		height = clampf(size.y - pad_y * 2.0, 280.0, 380.0)

	_sheet.size = Vector2(width, height).round()
	_sheet.position = ((size - _sheet.size) * 0.5).round()

	var compact := width < 920.0 or height < 630.0
	if compact != _compact:
		_compact = compact
		if _sheet_pad:
			var mh := 16 if compact else 22
			var mv := 14 if compact else 18
			for side: String in ["left", "right"]:
				_sheet_pad.add_theme_constant_override("margin_" + side, mh)
			for side: String in ["top", "bottom"]:
				_sheet_pad.add_theme_constant_override("margin_" + side, mv)
		for row: BuildingRow in _rows:
			row.set_compact(compact)

	if _count_pill:
		_count_pill.visible = width >= 660.0
	if _source_pill:
		_source_pill.visible = width >= 780.0
	if _subtitle_lbl:
		_subtitle_lbl.visible = height >= 560.0

	if _split:
		var stacked := width < 660.0 or size.y > size.x * 1.05
		_split.vertical = stacked
		if _rail_panel:
			if stacked:
				_rail_panel.custom_minimum_size = Vector2(0.0, minf(210.0, height * 0.36))
			else:
				_rail_panel.custom_minimum_size = Vector2(clampf(width * 0.34, 256.0, 380.0), 0.0)

func _sync_focus_neighbors() -> void:
	if not is_inside_tree() or not is_instance_valid(_close_btn):
		return
	var close_path := _close_btn.get_path()
	var enabled_rows: Array[BuildingRow] = []
	for row: BuildingRow in _rows:
		if is_instance_valid(row) and not row.disabled:
			enabled_rows.append(row)

	var active_row: Control = null
	for row: BuildingRow in enabled_rows:
		if row.building_id == _selected_id:
			active_row = row
			break
	if not active_row and not enabled_rows.is_empty():
		active_row = enabled_rows[0]

	var right_target := _primary_stage_focus()
	var right_path := right_target.get_path() if right_target else close_path
	var first_down := active_row.get_path() if active_row else right_path

	_close_btn.focus_neighbor_top = close_path
	_close_btn.focus_neighbor_bottom = first_down
	_close_btn.focus_neighbor_left = first_down
	_close_btn.focus_neighbor_right = right_path

	var annex_ok := is_instance_valid(_annex_btn) and not _annex_btn.disabled
	for i in enabled_rows.size():
		var row := enabled_rows[i]
		row.focus_neighbor_left = row.get_path()
		row.focus_neighbor_right = right_path
		row.focus_neighbor_top = close_path if i == 0 else enabled_rows[i - 1].get_path()
		if i == enabled_rows.size() - 1:
			row.focus_neighbor_bottom = _annex_btn.get_path() if annex_ok else row.get_path()
		else:
			row.focus_neighbor_bottom = enabled_rows[i + 1].get_path()

	if annex_ok:
		_annex_btn.focus_neighbor_left = _annex_btn.get_path()
		_annex_btn.focus_neighbor_right = right_path
		_annex_btn.focus_neighbor_top = enabled_rows[enabled_rows.size() - 1].get_path() if not enabled_rows.is_empty() else close_path
		_annex_btn.focus_neighbor_bottom = _annex_btn.get_path()

	var cancel_btn := _footer_bar.find_child("CancelBuilding", true, false) as Button if _footer_bar else null
	var confirm_btn := _footer_bar.find_child("ConfirmBuilding", true, false) as Button if _footer_bar else null
	if is_instance_valid(cancel_btn):
		var left_path := active_row.get_path() if active_row else close_path
		var confirm_ok := is_instance_valid(confirm_btn) and not confirm_btn.disabled
		cancel_btn.focus_neighbor_left = left_path
		cancel_btn.focus_neighbor_top = close_path
		cancel_btn.focus_neighbor_bottom = cancel_btn.get_path()
		cancel_btn.focus_neighbor_right = confirm_btn.get_path() if confirm_ok else cancel_btn.get_path()
		if confirm_ok:
			confirm_btn.focus_neighbor_left = cancel_btn.get_path()
			confirm_btn.focus_neighbor_top = close_path
			confirm_btn.focus_neighbor_right = confirm_btn.get_path()
			confirm_btn.focus_neighbor_bottom = confirm_btn.get_path()

func _primary_stage_focus() -> Control:
	if _footer_bar:
		var cancel_btn := _footer_bar.find_child("CancelBuilding", true, false) as Button
		if is_instance_valid(cancel_btn) and not cancel_btn.disabled:
			return cancel_btn
	if _stage_body and _is_relocate and _confirm_mode.is_empty():
		var suites := _stage_body.find_child("TargetSuites", true, false)
		if suites and suites.get_child_count() > 0:
			var first_suite := suites.get_child(0) as Control
			if is_instance_valid(first_suite):
				return first_suite
	if _footer_bar:
		for node_name: String in ["EnterBuilding", "MoveAcross"]:
			var btn := _footer_bar.find_child(node_name, true, false) as Button
			if is_instance_valid(btn) and not btn.disabled:
				return btn
	return null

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
				if not cancel():
					_emit_dismissed()
		accept_event()

func _metric_tile(parent: Control, label_text: String, value_text: String, value_color: Color) -> void:
	var card := PanelContainer.new()
	var style := Skylight.panel(Palette.night().lerp(Palette.deep(), 0.45), 8)
	card.add_theme_stylebox_override("panel", style)
	Skylight.fill(card)
	parent.add_child(card)
	var col := Skylight.column(Skylight.pad(card, 10, 8), 2)
	col.add_child(Skylight.label(label_text, 14, Palette.glow()))
	var val := Skylight.label(value_text, 20, value_color)
	var em := _font("card_emphasis")
	if em:
		val.add_theme_font_override("font", em)
	val.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	val.tooltip_text = value_text
	col.add_child(val)

func _ledger_line(parent: Control, label_text: String, value_text: String, value_color: Color, emphasize := false) -> void:
	var row := Skylight.row(parent, 12)
	var name_lbl := Skylight.label(label_text, 17, Palette.muted())
	Skylight.fill(name_lbl)
	row.add_child(name_lbl)
	var val := Skylight.label(value_text, 22 if emphasize else 19, value_color)
	var em := _font("card_emphasis")
	if em:
		val.add_theme_font_override("font", em)
	row.add_child(val)

func _tight_button(caption: String, primary: bool, font_size := 19) -> Button:
	var btn := Skylight.button(caption, primary)
	btn.add_theme_font_size_override("font_size", font_size)
	for state: String in ["normal", "hover", "pressed", "hover_pressed", "disabled"]:
		var face := btn.get_theme_stylebox(state) as StyleBoxFlat
		if face:
			face.content_margin_left = 14
			face.content_margin_right = 14
	return btn

func _ledger_cell(parent: Control, label_text: String, value_text: String, value_color: Color) -> void:
	var col := Skylight.column(parent, 2)
	Skylight.fill(col)
	col.add_child(Skylight.label(label_text, 15, Palette.muted()))
	var val := Skylight.label(value_text, 20, value_color)
	val.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	var em := _font("card_emphasis")
	if em:
		val.add_theme_font_override("font", em)
	col.add_child(val)

func _pill(caption: String, bg: Color, fg: Color) -> PanelContainer:
	var pill := PanelContainer.new()
	pill.mouse_filter = Control.MOUSE_FILTER_IGNORE
	pill.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	var style := Skylight.panel(bg, 6)
	style.skew = Vector2(-0.08, 0.0)
	style.content_margin_left = 10
	style.content_margin_right = 10
	style.content_margin_top = 4
	style.content_margin_bottom = 4
	pill.add_theme_stylebox_override("panel", style)
	var lbl := Skylight.label(caption, 15, fg)
	var em := _font("card_emphasis")
	if em:
		lbl.add_theme_font_override("font", em)
	pill.add_child(lbl)
	return pill

func _find_building(building_id: int) -> Dictionary:
	for item: Dictionary in _buildings:
		if int(item.get("id", -1)) == building_id:
			return item
	return {}

func _building_name(building_id: int) -> String:
	# 两边可能是同号房。换房时用与楼栋列表一致的短标识，避免长公寓名挤掉楼号。
	if _is_relocate:
		return _t("badge_main") if building_id == 0 else _t("badge_annex", {"id": building_id})
	var item := _find_building(building_id)
	var raw := str(item.get("name", ""))
	if not raw.is_empty():
		return raw
	return _t("main_fallback") if building_id == 0 else _t("annex_fallback", {"id": building_id})

func _empty_suites(item: Dictionary) -> Array[int]:
	var result: Array[int] = []
	var raw = item.get("empty", [])
	if raw is Array:
		for entry in raw:
			result.append(int(entry))
	return result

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
	var raw := str(_words.get("buildings_panel." + key, ""))
	if raw.is_empty() or params.is_empty():
		return raw
	return raw.format(params)

static func _clear_children(parent: Node) -> void:
	for child in parent.get_children():
		parent.remove_child(child)
		child.queue_free()
