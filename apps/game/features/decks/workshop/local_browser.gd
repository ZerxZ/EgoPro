extends "editor_sheet.gd"
## 卡库由宿主只读载入。页面只保留当前页，查卡和翻页不改变工坊的选中卡或搜索记录。

signal inspect(code: int)

const Entry := preload("local_card_row.gd")
const Preview := preload("limit_preview.gd")
const KINDS := ["","monster","spell","trap"]
const Folder := preload("res://generated/starcity/art/icons/folder-open.svg")
const GridIcon := preload("res://generated/starcity/art/icons/layers.svg")
const ListIcon := preload("res://generated/starcity/art/icons/menu.svg")

var items: GridContainer
var grid_mode := false
var _request: Callable
var _poll := Timer.new()
var _delay := Timer.new()
var _prompt: VBoxContainer
var _state: Label
var _choose: Button
var _cancel: Button
var _count: Label
var _panes: BoxContainer
var _scroll: ScrollContainer
var _none: Label
var _search: LineEdit
var _toggle: Button
var _tabs: Array[Button] = []
var _kind := ""
var _page := 0
var _total := 0
var _before: Button
var _after: Button
var _page_text: Label
var _right: VBoxContainer
var _preview: Preview
var _add: Button
var _side: Button
var _feedback: Label
var _selected: Entry

func setup(text: Dictionary, request: Callable) -> void:
	name = "LocalBrowser"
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
	_prompt = Skylight.column(body,14)
	_prompt.alignment = BoxContainer.ALIGNMENT_CENTER
	Skylight.fill(_prompt,true)
	_state = _caption(_prompt,"workshop.local_hint",22,Ui.PAPER)
	_state.name = "LocalState"
	_choose = Ui.button(_prompt,"LocalChoose",words["workshop.local_choose"],true)
	_choose.icon = Folder
	_choose.custom_minimum_size = Vector2(260,56)
	_choose.size_flags_horizontal = SIZE_SHRINK_CENTER
	_choose.pressed.connect(_pick_file)
	_cancel = Ui.button(_prompt,"LocalCancel",words["common.cancel"])
	_cancel.custom_minimum_size = Vector2(160,50)
	_cancel.size_flags_horizontal = SIZE_SHRINK_CENTER
	_cancel.pressed.connect(func(): _load_state(_request.call("local_cancel",0,"","")))
	_caption(_prompt,"workshop.local_pics",18,Ui.MUTED)
	_caption(body,"error.external_export",17,Ui.MUTED)
	_poll.wait_time = 0.1
	_poll.timeout.connect(_refresh_state)
	add_child(_poll)
	_delay.one_shot = true
	_delay.wait_time = 0.15
	_delay.timeout.connect(_find)
	add_child(_delay)
	_refresh_state()

func _caption(parent: Control, key: String, pixels: int, ink: Color) -> Label:
	var label := Skylight.label(words[key],pixels,ink)
	label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	parent.add_child(label)
	return label

func _pick_file() -> void:
	var picker := FileDialog.new()
	picker.title = words["workshop.local_choose"]
	picker.access = FileDialog.ACCESS_FILESYSTEM
	picker.file_mode = FileDialog.FILE_MODE_OPEN_FILE
	picker.use_native_dialog = true
	picker.add_filter("*.cdb",words["workshop.local_title"])
	picker.file_selected.connect(select_file)
	picker.file_selected.connect(picker.queue_free.unbind(1))
	picker.canceled.connect(picker.queue_free)
	add_child(picker)
	picker.popup_centered_ratio(0.8)

func select_file(path: String) -> void:
	if not _panes and _poll.is_stopped():
		_load_state(_request.call("local_mount",0,"",path))

func _refresh_state() -> void:
	_load_state(_request.call("local_state",0,"",""))

func _load_state(result: Dictionary) -> void:
	var status: String = result.get("state","error")
	if status=="loading" and not _poll.is_stopped(): return
	_poll.stop()
	if status=="ready":
		_total = result.total
		_prompt.hide()
		_build_browser()
		_find()
		if result.skipped>0:
			_feedback.text = words["workshop.local_skip"].format({"n":result.skipped})
		return
	var pending := status=="loading"
	_choose.visible = not pending
	_cancel.visible = pending
	var key := "workshop.local_loading" if pending else "workshop.local_hint"
	if status=="error": key = result.get("error","workshop.local_invalid")
	_state.text = words.get(key,words["workshop.local_invalid"])
	_state.add_theme_color_override("font_color",Ui.WARNING if status=="error" else Ui.PAPER)
	if pending:
		_poll.start()
		_cancel.grab_focus.call_deferred()
	else: _choose.grab_focus.call_deferred()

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
	items = GridContainer.new()
	items.name = "LocalResults"
	items.add_theme_constant_override("h_separation",6)
	items.add_theme_constant_override("v_separation",5)
	content.add_child(items)
	_scroll.resized.connect(_fit_results)
	_none = _caption(left,"workshop.no_result",22,Ui.MUTED)
	Skylight.fill(_none,true)
	var pager := Skylight.row(left)
	_before = Ui.button(pager,"LocalPrev",words["workshop.ban_page_before"])
	_before.pressed.connect(_turn.bind(-1))
	_page_text = Skylight.label("",19,Ui.PAPER)
	_page_text.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	Skylight.fill(_page_text)
	pager.add_child(_page_text)
	_after = Ui.button(pager,"LocalNext",words["workshop.ban_page_after"])
	_after.pressed.connect(_turn.bind(1))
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
	var actions := Skylight.row(_right)
	_add = Ui.button(actions,"LocalAdd","",true,true)
	_side = Ui.button(actions,"LocalAddSide",words["workshop.add_side"],false,true)
	_add.custom_minimum_size.y = 51
	_add.pressed.connect(_insert.bind("auto"))
	_side.pressed.connect(_insert.bind("side"))
	_fit_sheet()
	_tabs[0].grab_focus.call_deferred()

func _switch_view() -> void:
	# 原位重排，不重新发起查询或重建卡面。右侧卡文保留当前的阅读位置。
	grid_mode = not grid_mode
	_toggle.text = words["workshop.list" if grid_mode else "workshop.grid"]
	_toggle.icon = ListIcon if grid_mode else GridIcon
	_fit_results()
	await get_tree().process_frame
	if is_visible_in_tree() and is_instance_valid(_selected):
		_scroll.ensure_control_visible(_selected)

func _fit_results() -> void:
	if not items.is_inside_tree(): return
	var available := maxf(_scroll.size.x-12,1)
	var columns := 1
	if grid_mode: columns = 6 if available>=600 else (4 if available>=372 else 3)
	items.columns = columns
	var width := floorf((available-6*(columns-1))/columns)
	for entry: Entry in items.get_children():
		entry.arrange(grid_mode,width)

func _filter(kind: String) -> void:
	_kind = kind
	_find()

func _turn(step: int) -> void:
	_find(_page+step if _delay.is_stopped() else 0)
	if _before.disabled and _after.disabled: _tabs[KINDS.find(_kind)].grab_focus()
	elif step<0 and _before.disabled: _after.grab_focus()
	elif step>0 and _after.disabled: _before.grab_focus()

func _find(page := 0) -> void:
	_delay.stop()
	var result: Dictionary = _request.call("local_search",page,_kind,_search.text.strip_edges())
	var focus := get_viewport().gui_get_focus_owner()
	if focus and (content.is_ancestor_of(focus) or _right.is_ancestor_of(focus)):
		_tabs[KINDS.find(_kind)].grab_focus()
	_selected = null
	_scroll.scroll_vertical = 0
	for i in _tabs.size(): Ui.select(_tabs[i],KINDS[i]==_kind)
	_page = result.get("page",0)
	var hits: Array = result.get("cards",[])
	_scroll.visible = not hits.is_empty()
	_none.visible = hits.is_empty()
	_none.text = words[result.get("error","workshop.no_result")]
	_right.visible = not hits.is_empty()
	_count.text = words["workshop.local_count"].format({"matches":result.get("total",0),"total":_total})
	_before.disabled = _page<=0
	_after.disabled = _page+1>=result.get("pages",0)
	_page_text.text = "" if hits.is_empty() else "%d  /  %d" % [_page+1,result.pages]
	# 翻页时保留仍需的卡位，换名后再绑定，避免同一张卡在新旧页的位置冲突。
	for entry: Entry in items.get_children():
		if entry.get_index()>=hits.size() or entry.is_pressed():
			items.remove_child(entry)
			entry.queue_free()
		else: entry.name = "Slot"+str(entry.get_index())
	for i in hits.size():
		var entry: Entry
		if i<items.get_child_count(): entry = items.get_child(i)
		else:
			entry = Entry.new()
			items.add_child(entry)
			entry.build()
			entry.pressed.connect(_pick.bind(entry))
		entry.display(words,hits[i])
		if not _selected: _pick(entry)
	_fit_results()

func _pick(entry: Entry) -> void:
	if _selected: _selected.select(false)
	_selected = entry
	entry.select(true)
	var card := entry.card
	_preview.display(words,card)
	_add.text = words["workshop.add_extra" if card.extra else "workshop.add_main"]
	_feedback.text = ""
	_feedback.add_theme_color_override("font_color",Ui.MUTED)
	_availability()

func _availability() -> void:
	var card := _selected.card
	var was_focused := _add.has_focus() or _side.has_focus()
	_add.disabled = not card.add_error.is_empty()
	_side.disabled = not card.side_error.is_empty()
	_add.tooltip_text = words.get(card.add_error,"")
	_side.tooltip_text = words.get(card.side_error,"")
	if _add.disabled and _side.disabled:
		_feedback.text = _add.tooltip_text
		if was_focused: _selected.grab_focus()

func _inspect(code: int) -> void:
	if not _delay.is_stopped():
		_find()
		return
	if _selected and _selected.card.id==code: inspect.emit(code)

func _insert(zone: String) -> void:
	if not _delay.is_stopped():
		_find()
		return
	var card := _selected.card
	var result: Dictionary = _request.call("local_add",card.id,zone,"")
	if result.has("error"):
		_feedback.text = words[result.error]
		_feedback.add_theme_color_override("font_color",Ui.WARNING)
		return
	# 同名异画、附加卡名和分区上限可能同时影响其它行，只更新当前页的额度。
	var current: Dictionary = _request.call("local_search",_page,_kind,_search.text.strip_edges())
	if current.has("error"): return
	for item: Dictionary in current.cards:
		var row := items.get_node_or_null("LocalPick_"+str(item.id)) as Entry
		if row:
			row.card.add_error = item.add_error
			row.card.side_error = item.side_error
			row.set_copies(words,item.copies)
	_availability()
	if zone=="auto": zone = "extra" if card.extra else "main"
	_feedback.text = words["workshop.added"].format({"name":card.name,"zone":words["workshop."+zone]})
	_feedback.add_theme_color_override("font_color",Ui.GOLD)

func _fit_sheet() -> void:
	var extent := Vector2(780,334)
	if _panes:
		_panes.vertical = size.x<1170
		extent = Vector2(1280,1360 if _panes.vertical else 980)
	_panel.custom_minimum_size = extent.min(size-Vector2(54,60))

func close() -> void:
	if not _poll.is_stopped():
		_poll.stop()
		_request.call("local_cancel",0,"","")
	_delay.stop()
	super.close()
