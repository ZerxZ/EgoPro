extends "res://generated/egogui/decks/editor_sheet.gd"
## 选择按卡片记录，独立于滚动中的可见卡位。

signal inspect(code: int)
signal configure

const Preview := preload("limit_preview.gd")
const KINDS := ["","monster","spell","trap"]
const Settings := preload("res://generated/starcity/art/icons/settings.svg")
const GridIcon := preload("res://generated/starcity/art/icons/layers.svg")
const ListIcon := preload("res://generated/starcity/art/icons/menu.svg")

var items := preload("browser_grid.gd").new()
var _results := preload("local_results.gd").new()
var grid_mode := false
var _request: Callable
var _delay := Timer.new()
var _count: Label
var _panes: BoxContainer
var _scroll: ScrollContainer
var _none: Label
var _search: LineEdit
var _toggle: Button
var _tabs: Array[Button] = []
var _kind := ""
var _total := 0
var _right: VBoxContainer
var _preview: Preview
var _add: Button
var _side: Button
var _feedback: Label
var _selected: Dictionary = {}
var _view_revision := 0
var _read_only := false

func setup(text: Dictionary, request: Callable, read_only := false) -> void:
	name = "LocalBrowser"
	_read_only = read_only
	_request = request
	open_sheet(text,"workshop.local_title","CloseLocal")
	_scroll = content.get_parent()
	_scroll.hide()
	var bar := _back.get_parent() as HBoxContainer
	bar.get_child(0).add_theme_color_override("font_color",Ui.CYAN)
	_count = Skylight.label("",19,Ui.MUTED)
	_count.name = "LocalCount"
	bar.add_child(_count)
	bar.move_child(_back,-1)
	if configure.has_connections():
		var manage := Ui.button(bar,"ManageSources",words["library.sources"])
		manage.icon = Settings
		manage.pressed.connect(configure.emit)
		bar.move_child(_back,-1)
	_delay.one_shot = true
	_delay.wait_time = 0.15
	_delay.timeout.connect(_find)
	add_child(_delay)
	var state: Dictionary = _request.call("local_state",0,"","")
	_total = state.total
	if state.client!="file": bar.get_child(0).text = words["workshop.local_"+state.client]
	_build_browser()
	_find()
	if state.skipped>0: _feedback.text = words["workshop.local_skip"].format({"n":state.skipped})

func _caption(parent: Control, key: String, pixels: int, ink: Color) -> Label:
	var label := Skylight.label(words[key],pixels,ink)
	label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	parent.add_child(label)
	return label

func _build_browser() -> void:
	_panes = BoxContainer.new()
	_panes.add_theme_constant_override("separation",18)
	Skylight.fill(_panes,true)
	body.add_child(_panes)
	body.move_child(_panes,-2)
	var left := Skylight.column(_panes,9)
	Skylight.fill(left)
	Skylight.fill(left,true)
	left.size_flags_stretch_ratio = 1.26
	var bar := Skylight.row(left,8)
	_search = Ui.entry(bar,"LocalSearch",words["workshop.local_search"])
	_search.max_length = 128
	_search.text_changed.connect(func(_value: String): _delay.start())
	_search.text_submitted.connect(func(_value: String): _find())
	_toggle = Ui.button(bar,"LocalToggleView",words["workshop.grid"])
	_toggle.icon = GridIcon
	_toggle.pressed.connect(_switch_view)
	var tabs := Skylight.row(left,7)
	for kind: String in KINDS:
		var key := "workshop.reset" if kind.is_empty() else "workshop.stat_"+kind
		var tab := Ui.button(tabs,"Local"+("All" if kind.is_empty() else kind.capitalize()),words[key],false,true)
		tab.pressed.connect(_filter.bind(kind))
		_tabs.append(tab)
	_scroll.reparent(left,false)
	content.hide()
	items.words = words
	items.setup(_scroll)
	items.picked.connect(_pick)
	_scroll.resized.connect(_fit_results)
	_none = _caption(left,"workshop.no_result",22,Ui.MUTED)
	Skylight.fill(_none,true)
	_right = Skylight.column(_panes,10)
	Skylight.fill(_right)
	Skylight.fill(_right,true)
	_preview = Preview.new()
	_right.add_child(_preview)
	Skylight.fill(_preview,true)
	_preview.setup(words)
	_preview.inspect.connect(_inspect)
	var zoom := _preview.find_child("BanInspect",true,false) as Button
	zoom.name = "LocalInspect"
	Ui.select(zoom,false)
	_feedback = Skylight.label("",18,Ui.MUTED)
	_feedback.name = "LocalFeedback"
	_feedback.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	_feedback.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_right.add_child(_feedback)
	if not _read_only:
		var actions := Skylight.row(_right)
		_add = Ui.button(actions,"LocalAdd","",true,true)
		_side = Ui.button(actions,"LocalAddSide",words["workshop.add_side"],false,true)
		_add.custom_minimum_size.y = 51
		_add.pressed.connect(_insert.bind("auto"))
		_side.pressed.connect(_insert.bind("side"))
	_fit_sheet()
	_tabs[0].grab_focus.call_deferred()

func _switch_view() -> void:
	var anchor := items.top_index()
	_view_revision += 1
	var pending := _view_revision
	grid_mode = not grid_mode
	_toggle.text = words["workshop.list" if grid_mode else "workshop.grid"]
	_toggle.icon = ListIcon if grid_mode else GridIcon
	_fit_results()
	# 网格换回单列后内容高度会变大，等滚动条收到新上限再恢复位置。
	await get_tree().process_frame
	if pending==_view_revision and is_visible_in_tree():
		_scroll.set_deferred("scroll_vertical",items.row_offset(anchor))

func _fit_results() -> void:
	if items.is_inside_tree(): items.arrange(grid_mode)

func _filter(kind: String) -> void:
	_kind = kind
	_find()

func _find() -> void:
	_delay.stop()
	_view_revision += 1
	var focus := get_viewport().gui_get_focus_owner()
	if focus and (items.is_ancestor_of(focus) or _right.is_ancestor_of(focus)):
		_tabs[KINDS.find(_kind)].grab_focus()
	_scroll.scroll_vertical = 0
	_results.search(_request,_kind,_search.text)
	for i in _tabs.size(): Ui.select(_tabs[i],KINDS[i]==_kind)
	_scroll.visible = _results.total>0
	_none.visible = _results.total==0
	_none.text = words[_results.error]
	_right.visible = _results.total>0
	_count.text = words["workshop.local_count"].format({"matches":_results.total,"total":_total})
	items.display_results(_results)
	if _results.total>0: _pick(_results.at(0))
	else:
		_selected = {}
		items.select(0)

func _pick(card: Dictionary) -> void:
	if not _delay.is_stopped():
		_find()
		return
	_selected = card
	items.select(card.id)
	_preview.display(words,card)
	if _read_only: return
	_add.text = words["workshop.add_extra" if card.extra else "workshop.add_main"]
	_feedback.text = ""
	_feedback.add_theme_color_override("font_color",Ui.MUTED)
	_availability()

func _availability() -> void:
	var card := _selected
	var was_focused := _add.has_focus() or _side.has_focus()
	_add.disabled = not card.add_error.is_empty()
	_side.disabled = not card.side_error.is_empty()
	_add.tooltip_text = words.get(card.add_error,"")
	_side.tooltip_text = words.get(card.side_error,"")
	if _add.disabled and _side.disabled:
		_feedback.text = _add.tooltip_text
		if was_focused:
			var row := items._cells.get(card.id) as Button
			if row: row.grab_focus()
			else: _tabs[KINDS.find(_kind)].grab_focus()

func _inspect(code: int) -> void:
	if not _delay.is_stopped():
		_find()
		return
	if _selected.get("id")==code: inspect.emit(code)

func _insert(zone: String) -> void:
	if not _delay.is_stopped():
		_find()
		return
	var card := _selected
	var result: Dictionary = _request.call("local_add",card.id,zone,"")
	if result.has("error"):
		_feedback.text = words[result.error]
		_feedback.add_theme_color_override("font_color",Ui.WARNING)
		return
	# 同名卡可能影响多行。按编号单独复验选中项，其余行在进入视口时读取新额度。
	_results.invalidate()
	items.display_results(_results)
	var current: Dictionary = _request.call("local_card",card.id,"","")
	if current.has("error"): return
	_selected = current
	_availability()
	if zone=="auto": zone = "extra" if card.extra else "main"
	_feedback.text = words["workshop.added"].format({"name":card.name,"zone":words["workshop."+zone]})
	_feedback.add_theme_color_override("font_color",Ui.GOLD)

func _fit_sheet() -> void:
	var extent := Vector2(968,574)
	if _panes:
		_panes.vertical = size.x<1170
		extent = Vector2(1280,1360 if _panes.vertical else 980)
	_panel.custom_minimum_size = extent.min(size-Vector2(54,60))

func close() -> void:
	_delay.stop()
	super.close()
