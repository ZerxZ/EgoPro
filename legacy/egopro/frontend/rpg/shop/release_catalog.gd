extends "res://frontend/rpg/stage_panel.gd"
## 离线资料视图。筛选、重读、选中不触发交易。搜索输入框不随搜索结果重建。
signal closed(message: String)

const Rows := preload("res://frontend/rpg/shop/release_rows.gd")

var _year := -1
var _query := ""
var _page := 0
var _card_page := -1
var _selected := ""
var _data: Dictionary
var _picker := false
var _area := Vector2.ZERO
var _main: VBoxContainer
var _input_box: LineEdit
var _totals: Label
var _note: Label
var _rows: Rows
var _timer: Timer
var _pending := false


func _ready() -> void:
	_setup_font()
	_timer = Timer.new()
	_timer.one_shot = true
	_timer.timeout.connect(_refresh)
	add_child(_timer)


func _text(key: String, values: Dictionary = {}) -> String:
	return BackendBridge.format_ui_text("shop.release." + key, values)


func display(context: Dictionary) -> void:
	show()
	layout(context)
	_keys.back.call_deferred("grab_focus")


func dismiss(silent := false) -> void:
	if not visible: return
	hide()
	_timer.stop()
	_picker = false
	if not silent: closed.emit("")


func back() -> void:
	if _input_box.has_focus():
		_input_box.release_focus()
	elif _picker:
		_picker = false
		_refresh()
	else:
		dismiss()


func _input(event: InputEvent) -> void:
	if not visible: return
	if event.is_action_pressed("ui_cancel"):
		get_viewport().set_input_as_handled()
		back()
	elif not _input_box.has_focus() and event is InputEventJoypadButton and event.pressed:
		if event.button_index in [JOY_BUTTON_LEFT_SHOULDER, JOY_BUTTON_RIGHT_SHOULDER]:
			_shift_year(-1 if event.button_index == JOY_BUTTON_LEFT_SHOULDER else 1)
			get_viewport().set_input_as_handled()


func layout(context: Dictionary) -> void:
	if not visible: return
	if is_instance_valid(_main):
		_main.hide()
		_main.queue_free()
	_rows = null
	_keys = {}
	_context = context.duplicate()
	_c = context.colors
	_scale = context.scale
	color = _c.canvas
	var inset: Vector4 = context.safe
	_area = size - Vector2(inset.x + inset.z + 48, inset.y + inset.w + 36)
	var portrait := _area.x < _area.y
	if portrait:
		_scale = maxf(_scale, minf(1.7, _area.x / 800.0))
		_context.scale = _scale
	_main = _column(self, 12)
	_main.position = Vector2(inset.x + 24, inset.y + 18)
	_main.size = _area
	var header := _bar(_main)
	header.custom_minimum_size.y = maxf(62, 36 * _scale)
	var cut := minf(395 * _scale, _area.x * 0.55)
	header.draw.connect(StageSkin.header.bind(header, _c, cut))
	var back_btn := _button(header, BackendBridge.ui_text("rpg.common.back"), dismiss, false, "back", "back")
	back_btn.size_flags_horizontal = SIZE_SHRINK_BEGIN
	back_btn.custom_minimum_size.x = 108 * _scale
	var title := _label(header, _text("title"), 22, Color.WHITE, true)
	title.size_flags_horizontal = SIZE_SHRINK_BEGIN
	title.custom_minimum_size.x = maxf(0, cut - back_btn.custom_minimum_size.x - 12)
	_totals = _label(header, "", 18, _c.ink, true)
	_totals.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	var filters := BoxContainer.new()
	filters.vertical = portrait or _area.x < 970 * _scale
	filters.add_theme_constant_override("separation", 10)
	_main.add_child(filters)
	var dates := _bar(filters)
	dates.size_flags_horizontal = SIZE_EXPAND_FILL
	_button(dates, _text("previous"), _shift_year.bind(-1), false, "", "previous")
	_button(dates, _text("all"), _choose, true, "", "year")
	_button(dates, _text("next"), _shift_year.bind(1), false, "", "next")
	_button(dates, _text("all"), _select_year.bind(0), false, "", "all")
	var search := _bar(filters)
	search.size_flags_horizontal = SIZE_EXPAND_FILL
	_create_search(search)
	var reload_button := _button(search, _text("refresh"), _rescan, false, "", "refresh")
	reload_button.size_flags_horizontal = SIZE_SHRINK_END
	reload_button.custom_minimum_size.x = 134 * _scale
	_note = _label(_main, _text("read_only"), 16, _c.muted, false, true)
	_refresh()


func _create_search(parent: Control) -> void:
	_input_box = LineEdit.new()
	_input_box.text = _query
	_input_box.max_length = 96
	_input_box.clear_button_enabled = true
	_input_box.placeholder_text = _text("search")
	_input_box.size_flags_horizontal = SIZE_EXPAND_FILL
	_input_box.custom_minimum_size.y = maxf(52, 33 * _scale)
	_input_box.add_theme_font_size_override("font_size", roundi(18 * _scale))
	_input_box.add_theme_color_override("font_color", _c.ink)
	_input_box.add_theme_color_override("font_placeholder_color", _c.muted)
	_input_box.add_theme_color_override("caret_color", _c.accent)
	var box := StageSkin.box(_c.paper, _c.line, 1)
	box.set_content_margin_all(10)
	_input_box.add_theme_stylebox_override("normal", box)
	_input_box.add_theme_stylebox_override("focus", StageSkin.box(Color.TRANSPARENT, _c.primary, 2))
	_input_box.text_changed.connect(_search)
	_input_box.text_submitted.connect(func(_value: String): _input_box.release_focus(); _refresh())
	parent.add_child(_input_box)


func _clear_selection() -> void:
	_picker = false
	_selected = ""
	_page = 0
	_card_page = -1


func _search(text: String) -> void:
	_query = text
	_clear_selection()
	_timer.start(0.18)


func _select_year(year: int) -> void:
	_clear_selection()
	_year = year
	_defer_update()


func _shift_year(delta: int) -> void:
	if _data.get("status", "") != "ready": return
	var target: int = _data.years.find(_year) + delta
	if target >= 0 and target < _data.years.size(): _select_year(_data.years[target])


func _choose() -> void:
	_picker = not _picker
	_defer_update()


func _select(id: String) -> void:
	_selected = id
	_card_page = -1
	_defer_update()


func _turn(products: bool, delta: int) -> void:
	if products:
		_page += delta
		_selected = ""
		_card_page = -1
	else:
		_card_page += delta
	_defer_update()


func _defer_update() -> void:
	if _pending: return
	_pending = true
	_refresh.call_deferred()


func _rescan() -> void:
	_picker = false
	_refresh(true)


func _refresh(rescan := false) -> void:
	_pending = false
	if not visible: return
	_timer.stop()
	var focus_selection := false
	var previous := 0
	if is_instance_valid(_rows):
		var owner := get_viewport().gui_get_focus_owner()
		focus_selection = is_instance_valid(owner) and _rows.is_ancestor_of(owner)
		if _selected != "": previous = _rows.scroll_y()
		_rows.hide()
		_rows.queue_free()
	_data = BackendBridge.shop_release_view(_year, _query, _selected, _page, _card_page, rescan)
	var ready_now: bool = _data.status == "ready"
	_keys.refresh.disabled = _data.status == "loading"
	_keys.all.disabled = not ready_now
	_keys.year.disabled = not ready_now
	_keys.previous.disabled = true
	_keys.next.disabled = true
	_note.text = _text("read_only")
	_totals.text = ""
	if _data.status == "loading":
		_timer.start(0.09)
	if _data.get("skipped", 0):
		_note.text += "   " + _text("skipped", {"count":_data.skipped})
	if _data.get("limited", false): _note.text += "   " + _text("limited")
	if ready_now:
		_year = _data.year
		_page = _data.page
		_selected = _data.detail.get("id", "")
		_card_page = _data.detail.get("page", -1)
		_keys.year.text = str(_year) if _year else _text("all")
		_keys.year.tooltip_text = _text("year_choice")
		_keys.previous.disabled = _data.years.find(_year) <= 0
		_keys.next.disabled = _data.years.find(_year) + 1 >= _data.years.size()
		_totals.text = _text("numbers", {"total":_data.total, "entries":_data.entries, "unique":_data.unique}) + "    "
	_rows = Rows.new()
	_rows.theme = theme
	_main.add_child(_rows)
	_main.move_child(_rows, _note.get_index())
	_rows.setup(_context, _area, _data, _picker and ready_now, previous, focus_selection)
	_rows.select.connect(_select)
	_rows.turn.connect(_turn)
	_rows.year_chosen.connect(_select_year)
