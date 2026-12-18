extends ColorRect

## 街区日历弹层：浏览未来 30 天的公开去处。不自行释放，父级处理 Esc 与返回，只发出 closed 与 preview(place)。
signal closed
signal preview(place: String)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const COMPASS := preload("res://generated/starcity/art/icons/compass.svg")
const OutingsList := preload("outings_list.gd")
const OutingsDetail := preload("outings_detail.gd")

const IDLE := -2
const MOUSE := -1
const DRAG_LIMIT := 22.0

var _words: Dictionary = {}
var _outings: Array = []
var _selected_index := -1

var _sheet: PanelContainer
var _count_pill: PanelContainer
var _close_btn: Button
var _split: BoxContainer
var _list: OutingsList
var _detail: OutingsDetail
var _pointer := IDLE
var _press_origin := Vector2.ZERO
var _window: Window
var _tween: Tween

func _init() -> void:
	name = "Outings"

func setup(model: Dictionary, previous: Dictionary = {}) -> void:
	name = "Outings"
	_words = model.get("text", {}) if model.get("text", {}) is Dictionary else {}
	var district: Dictionary = model.get("district", {}) if model.get("district", {}) is Dictionary else {}
	var raw_outings = district.get("outings", [])
	_outings = raw_outings if raw_outings is Array else []
	_selected_index = -1

	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_STOP
	color = Color(Palette.night(), 0.62)

	_sheet = PanelContainer.new()
	_sheet.name = "OutingsSheet"
	_sheet.mouse_filter = Control.MOUSE_FILTER_STOP
	var sheet_style := Skylight.panel(Palette.paper(), 14)
	sheet_style.border_width_top = 4
	sheet_style.border_color = Palette.primary()
	sheet_style.shadow_color = Color(Palette.night(), 0.42)
	sheet_style.shadow_size = 24
	sheet_style.shadow_offset = Vector2(0, 10)
	_sheet.add_theme_stylebox_override("panel", sheet_style)
	add_child(_sheet)

	var root_col := Skylight.column(Skylight.pad(_sheet, 22, 18), 12)
	Skylight.fill(root_col)
	Skylight.fill(root_col, true)

	_build_header(root_col)
	root_col.add_child(HSeparator.new())

	if _outings.is_empty():
		_build_empty(root_col)
	else:
		_split = BoxContainer.new()
		_split.name = "OutingsSplit"
		_split.add_theme_constant_override("separation", 14)
		Skylight.fill(_split)
		Skylight.fill(_split, true)
		root_col.add_child(_split)

		_list = OutingsList.new()
		Skylight.fill(_list)
		Skylight.fill(_list, true)
		_list.size_flags_stretch_ratio = 0.78
		_split.add_child(_list)
		_list.setup(_outings, _words)
		_list.selected.connect(_select)

		_detail = OutingsDetail.new()
		Skylight.fill(_detail)
		Skylight.fill(_detail, true)
		_detail.size_flags_stretch_ratio = 1.22
		_split.add_child(_detail)
		_detail.setup(_words)
		_detail.preview.connect(preview.emit)

		_select(maxi(0, _outings.find(previous)))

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

func _exit_tree() -> void:
	if _tween:
		_tween.kill()
		_tween = null
	if is_instance_valid(_window) and _window.focus_exited.is_connected(_clear_pointer):
		_window.focus_exited.disconnect(_clear_pointer)
	_window = null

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
	icon.texture = COMPASS
	icon.modulate = Palette.glow()
	icon.custom_minimum_size = Vector2(22, 22)
	icon.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	icon.mouse_filter = Control.MOUSE_FILTER_IGNORE
	emblem.add_child(icon)
	bar.add_child(emblem)

	var title := Skylight.label(_t("title"), 29, Palette.ink())
	var heading := _font("card_heading")
	var em := _font("card_emphasis")
	if heading:
		title.add_theme_font_override("font", heading)
	elif em:
		title.add_theme_font_override("font", em)
	bar.add_child(title)

	bar.add_child(_header_pill(_t("window"), Palette.deep(), Palette.glow()))
	if not _outings.is_empty():
		_count_pill = _header_pill(
			_t("count", {"count": _outings.size()}),
			Palette.paper().lerp(Palette.primary(), 0.20),
			Palette.ink()
		)
		bar.add_child(_count_pill)

	var spacer := Control.new()
	spacer.mouse_filter = Control.MOUSE_FILTER_IGNORE
	Skylight.fill(spacer)
	bar.add_child(spacer)

	_close_btn = Skylight.button(_t("close"), false)
	_close_btn.name = "CloseOutings"
	_close_btn.custom_minimum_size = Vector2(114, 48)
	_close_btn.add_theme_font_size_override("font_size", 20)
	_close_btn.accessibility_name = _close_btn.text
	_close_btn.pressed.connect(closed.emit)
	bar.add_child(_close_btn)

	var subtitle := Skylight.label(_t("subtitle"), 17, Palette.muted())
	subtitle.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	header.add_child(subtitle)

func _build_empty(parent: Control) -> void:
	var holder := CenterContainer.new()
	holder.mouse_filter = Control.MOUSE_FILTER_IGNORE
	Skylight.fill(holder)
	Skylight.fill(holder, true)
	parent.add_child(holder)

	var card := PanelContainer.new()
	card.custom_minimum_size = Vector2(460, 0)
	var style := Skylight.panel(Palette.deep(), 12)
	style.border_width_top = 4
	style.border_color = Palette.glow()
	card.add_theme_stylebox_override("panel", style)
	holder.add_child(card)

	var col := Skylight.column(Skylight.pad(card, 28, 24), 10)
	var empty_title := Skylight.label(_t("empty_title"), 24, Color.WHITE)
	var em := _font("card_emphasis")
	if em:
		empty_title.add_theme_font_override("font", em)
	empty_title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	empty_title.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	col.add_child(empty_title)

	var empty_body := Skylight.label(_t("empty_body"), 18, Palette.glow())
	empty_body.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	empty_body.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	col.add_child(empty_body)

func selected_outing() -> Dictionary:
	return _outings[_selected_index] if _selected_index >= 0 else {}

func _select(index: int) -> void:
	if index < 0 or index >= _outings.size():
		return
	if index == _selected_index:
		return
	_selected_index = index
	var item: Dictionary = _outings[index] if _outings[index] is Dictionary else {}
	if _list:
		_list.set_selected(index)
	if _detail:
		_detail.show_outing(item)
	_sync_focus_neighbors()

func _arrange() -> void:
	if not _sheet or size.x <= 0.0 or size.y <= 0.0:
		return
	var available := size - Vector2(48.0, 40.0)
	var width := clampf(available.x, 320.0, 1240.0)
	var height := clampf(available.y, 340.0, 760.0)
	if _outings.is_empty():
		width = clampf(available.x, 320.0, 760.0)
		height = clampf(available.y, 300.0, 420.0)
	_sheet.size = Vector2(width, height).round()
	_sheet.position = ((size - _sheet.size) * 0.5).round()
	if _count_pill:
		_count_pill.visible = width >= 580.0
	if _split:
		var stacked := width < 760.0 or size.y > size.x * 1.08
		_split.vertical = stacked
		if _list:
			_list.custom_minimum_size = Vector2(0.0, minf(220.0, height * 0.34)) if stacked else Vector2(310.0, 0.0)
	if _detail:
		_detail.set_compact(width < 1040.0 or height < 670.0)

func _sync_focus_neighbors() -> void:
	if not is_inside_tree() or not _close_btn:
		return
	if _outings.is_empty() or not _list or not _detail:
		var close_path := _close_btn.get_path()
		_close_btn.focus_neighbor_top = close_path
		_close_btn.focus_neighbor_bottom = close_path
		_close_btn.focus_neighbor_left = close_path
		_close_btn.focus_neighbor_right = close_path
		return
	var active_btn := _list.selected_button()
	var preview_btn := _detail.preview_button()
	var rows := _list.buttons()
	if not active_btn or not preview_btn or rows.is_empty():
		return
	var close_path := _close_btn.get_path()
	var active_path := active_btn.get_path()
	var preview_enabled := not preview_btn.disabled
	var preview_path := preview_btn.get_path() if preview_enabled else close_path

	_close_btn.focus_neighbor_top = close_path
	_close_btn.focus_neighbor_bottom = active_path
	_close_btn.focus_neighbor_left = active_path
	_close_btn.focus_neighbor_right = preview_path

	preview_btn.focus_neighbor_top = close_path
	preview_btn.focus_neighbor_left = active_path
	preview_btn.focus_neighbor_right = preview_btn.get_path()
	preview_btn.focus_neighbor_bottom = preview_btn.get_path()

	for i in rows.size():
		var btn := rows[i]
		btn.focus_neighbor_left = btn.get_path()
		btn.focus_neighbor_right = preview_path
		btn.focus_neighbor_top = close_path if i == 0 else rows[i - 1].get_path()
		btn.focus_neighbor_bottom = btn.get_path() if i == rows.size() - 1 else rows[i + 1].get_path()

func _focus_initial() -> void:
	var target: Control = _list.selected_button() if _list else _close_btn
	if is_instance_valid(target) and target.is_inside_tree() and target.is_visible_in_tree():
		if target.get_focus_mode_with_override() != Control.FOCUS_NONE:
			target.grab_focus()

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
				closed.emit()
		accept_event()

func _header_pill(caption: String, bg: Color, fg: Color) -> PanelContainer:
	var pill := PanelContainer.new()
	pill.mouse_filter = Control.MOUSE_FILTER_IGNORE
	pill.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	var style := Skylight.panel(bg, 6)
	style.skew = Vector2(-0.08, 0.0)
	style.content_margin_left = 11
	style.content_margin_right = 11
	style.content_margin_top = 4
	style.content_margin_bottom = 4
	pill.add_theme_stylebox_override("panel", style)
	var lbl := Skylight.label(caption, 16, fg)
	var em := _font("card_emphasis")
	if em:
		lbl.add_theme_font_override("font", em)
	pill.add_child(lbl)
	return pill

func _t(key: String, params: Dictionary = {}) -> String:
	var raw := str(_words.get("outings." + key, ""))
	if raw.is_empty() or params.is_empty():
		return raw
	return raw.format(params)

func _font(meta_key: String) -> Font:
	var tree := get_tree()
	if tree and tree.root and tree.root.has_meta(meta_key):
		return tree.root.get_meta(meta_key) as Font
	return null
