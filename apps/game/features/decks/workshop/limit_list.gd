extends "res://generated/egogui/decks/editor_sheet.gd"
## 独立于卡池的检索与翻页。规则和投入数由后台按当前草稿一次性给出。

signal inspect(code: int)

const Entry := preload("limit_row.gd")
const Preview := preload("limit_preview.gd")
const PAGE_SIZE := 12
var _read: Callable
var _cards: Dictionary
var _visible_cards := {}
var _rows: Array
var _matches: Array[Dictionary] = []
var _index := 0
var _table := OptionButton.new()
var _prev: Button
var _next: Button
var _tabs: Array[Button] = []
var _search: LineEdit
var _only: Button
var _limit := -1
var _scroll: ScrollContainer
var _none: Label
var _note: Label
var _preview := Preview.new()
var _selected := 0
var _page := 0
var _pager: HBoxContainer
var _page_text: Label
var _before: Button
var _after: Button

func setup(text: Dictionary, cards: Dictionary, read: Callable) -> void:
	name = "LimitList"
	_read = read
	_cards = cards
	open_sheet(text,"workshop.ban_title","CloseBanlist")
	_sources(_back.get_parent())
	_scroll = content.get_parent()
	var panes := Skylight.row(body,18)
	Skylight.fill(panes,true)
	var left := Skylight.column(panes,10)
	Skylight.fill(left)
	left.size_flags_stretch_ratio = 1.36
	_filters(left)
	_scroll.reparent(left,false)
	content.add_theme_constant_override("separation",7)
	_none = Skylight.label("",21,Ui.MUTED)
	_none.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	Skylight.fill(_none,true)
	left.add_child(_none)
	_pages(left)
	panes.add_child(_preview)
	Skylight.fill(_preview)
	_preview.setup(words)
	_preview.inspect.connect(inspect.emit)
	_note = Skylight.label("",18,Ui.MUTED)
	_note.name = "BanNote"
	_note.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	body.add_child(_note)
	_refresh("limits")

func _sources(bar: HBoxContainer) -> void:
	var heading := bar.get_child(0) as Label
	heading.size_flags_horizontal = SIZE_SHRINK_BEGIN
	heading.add_theme_color_override("font_color",Ui.CYAN)
	_prev = Ui.button(bar,"BanPrevTable","‹")
	_table.name = "BanTable"
	_table.fit_to_longest_item = false
	_table.clip_text = true
	_table.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	_table.custom_minimum_size.y = 48
	_table.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	_table.add_theme_font_size_override("font_size",21)
	_table.add_theme_color_override("font_color",Ui.PAPER)
	_table.add_theme_color_override("font_disabled_color",Ui.PAPER)
	_table.item_selected.connect(_choose)
	Skylight.fill(_table)
	bar.add_child(_table)
	_next = Ui.button(bar,"BanNextTable","›")
	for button: Button in [_prev,_next]:
		button.hide()
		button.custom_minimum_size.x = 52
		button.add_theme_font_size_override("font_size",29)
		button.tooltip_text = words["workshop.ban_previous" if button==_prev else "workshop.ban_next"]
		button.accessibility_name = button.tooltip_text
	_prev.pressed.connect(_step.bind(-1))
	_next.pressed.connect(_step.bind(1))
	for state in ["normal","disabled","focus","hover","pressed"]:
		_table.add_theme_stylebox_override(state,_next.get_theme_stylebox(state))
	var popup := _table.get_popup()
	popup.add_theme_stylebox_override("panel",Ui.pane(10,1.0))
	popup.add_theme_stylebox_override("hover",Ui.panel(Ui.Palette.deep(),6,Ui.Palette.glow()))
	popup.add_theme_font_size_override("font_size",20)
	popup.add_theme_constant_override("v_separation",16)
	Ui.button(bar,"BanPaste",words["workshop.ban_paste"]).pressed.connect(
		func(): import_text(DisplayServer.clipboard_get()))
	bar.move_child(_back,-1)
	_back.custom_minimum_size.x = 88

func _filters(left: Control) -> void:
	var field := Skylight.row(left,10)
	_search = Ui.entry(field,"BanSearch",words["workshop.ban_search"])
	_search.text_changed.connect(func(_value: String): _filter(_limit))
	_only = Ui.button(field,"BanInDeck",words["workshop.ban_deck"])
	_only.custom_minimum_size.x = 132
	_only.toggle_mode = true
	_only.toggled.connect(func(active: bool):
		Ui.select(_only,active)
		_only.text = ("✓  " if active else "")+words["workshop.ban_deck"]
		_filter(_limit))
	var tabs := Skylight.row(left,7)
	var ids := ["BanAll","BanForbidden","BanLimited","BanSemiLimited"]
	for i in ids.size():
		var tab := Ui.button(tabs,ids[i],"",false,true)
		tab.pressed.connect(_filter.bind(i-1))
		_tabs.append(tab)

func _pages(left: Control) -> void:
	_pager = Skylight.row(left)
	_before = Ui.button(_pager,"BanPrevPage",words["workshop.ban_page_before"])
	_before.pressed.connect(_turn.bind(-1))
	_page_text = Skylight.label("",19,Ui.PAPER)
	_page_text.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	Skylight.fill(_page_text)
	_pager.add_child(_page_text)
	_after = Ui.button(_pager,"BanNextPage",words["workshop.ban_page_after"])
	_after.pressed.connect(_turn.bind(1))
	_pager.hide()

func _step(delta: int) -> void:
	_choose(posmod(_index+delta,_table.item_count))

func _choose(index: int) -> void:
	if index!=_index: _refresh("limit_select",index)

func import_text(text: String) -> void:
	_refresh("limit_import",0,text)

func _refresh(action: String, index := 0, text := "") -> void:
	var result: Dictionary = _read.call(action,index,text)
	if result.has("error"):
		if _table.item_count: _table.select(_index)
		_note.text = words[result.error]
		_note.add_theme_color_override("font_color",Ui.WARNING)
		return
	_rows = result.rows
	_index = result.selected
	_table.clear()
	for i in result.tables.size():
		var title: String = result.tables[i]
		if i>0: title = words["workshop.ban_external"].format({"name":title})
		_table.add_item(title.left(24)+"…" if title.length()>24 else title)
		_table.set_item_tooltip(_table.item_count-1,title)
	_table.select(_index)
	_table.tooltip_text = _table.get_item_tooltip(_index)
	_table.accessibility_name = _table.tooltip_text
	_table.disabled = _table.item_count<2
	_prev.visible = not _table.disabled
	_next.visible = not _table.disabled
	_note.text = words["workshop.ban_whitelist" if result.whitelist else "workshop.ban_note"]
	if result.file_error: _note.text = words["workshop.ban_file"]+"  "+_note.text
	_note.add_theme_color_override("font_color",Ui.WARNING if result.file_error else Ui.MUTED)
	_search.text = ""
	_filter(-1)

func _filter(limit: int) -> void:
	_limit = limit
	_matches.clear()
	var query := _search.text.strip_edges().to_lower()
	var counts := [0,0,0,0]
	for row: Dictionary in _rows:
		if _only.button_pressed and row.copies==0: continue
		if query and not str(row.id).contains(query):
			var card: Dictionary = _cards.get(row.id,{})
			if not card.get("name",row.get("name","")).to_lower().contains(query): continue
		counts[0] += 1
		counts[row.limit+1] += 1
		if limit<0 or row.limit==limit: _matches.append(row)
	for i in _tabs.size():
		var label: String = words["workshop.reset" if i==0 else "workshop.limit"+str(i-1)]
		_tabs[i].text = words["workshop.ban_group"].format({"label":label,"count":counts[i]})
		Ui.select(_tabs[i],i==limit+1)
	_page = 0
	_render()

func _turn(step: int) -> void:
	_page += step
	_render()
	if step<0 and _before.disabled: _after.grab_focus()
	elif step>0 and _after.disabled: _before.grab_focus()

func _render() -> void:
	for child in content.get_children():
		content.remove_child(child)
		child.queue_free()
	_scroll.scroll_vertical = 0
	_scroll.visible = not _matches.is_empty()
	_none.visible = _matches.is_empty()
	_none.text = words["workshop.ban_empty" if _only.button_pressed else "workshop.no_result"]
	_pager.visible = _matches.size()>PAGE_SIZE
	_before.disabled = _page==0
	_after.disabled = (_page+1)*PAGE_SIZE>=_matches.size()
	_page_text.text = "%d  /  %d" % [_page+1,ceili(float(_matches.size())/PAGE_SIZE)]
	_selected = 0
	_visible_cards.clear()
	for i in range(_page*PAGE_SIZE,mini((_page+1)*PAGE_SIZE,_matches.size())):
		var item := _matches[i]
		var card: Dictionary = _cards.get(item.id,{})
		if card.is_empty() and item.has("name"): card = _read.call("local_card",item.id,"")
		_visible_cards[item.id] = card
		var entry := Entry.new()
		content.add_child(entry)
		entry.setup(words,item,card)
		entry.chosen.connect(_pick)
		entry.inspect.connect(inspect.emit)
		if _selected==0 and not card.is_empty(): _selected = item.id
	_update_preview()

func _pick(code: int) -> void:
	if not _preview.visible:
		inspect.emit(code)
		return
	_selected = code
	_update_preview()

func _update_preview() -> void:
	var focus := get_viewport().gui_get_focus_owner()
	var had_focus := focus!=null and _preview.is_ancestor_of(focus)
	_preview.visible = _selected!=0 and size.x>=1170
	if _preview.visible: _preview.display(words,_visible_cards[_selected])
	elif had_focus: focus_back()
	for entry: Entry in content.get_children(): entry.select(_preview.visible and entry.code==_selected)

func _fit_sheet() -> void:
	_panel.custom_minimum_size = Vector2(minf(size.x-54.0,1280.0),minf(size.y-60.0,1120.0))
	if _preview.is_inside_tree(): _update_preview()
