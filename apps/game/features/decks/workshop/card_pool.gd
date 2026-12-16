extends PanelContainer

signal created(slot: Button)
signal filters_requested
signal preference(action: String, code: int, text: String)

const Skylight = preload("res://generated/egogui/skin.gd")
const Ui = preload("res://generated/egogui/decks/editor_style.gd")
const Filter = preload("card_filters.gd")
const LocalPool = preload("local_pool.gd")
const LOCAL := 3
const SORTS := ["rank","id","atk","def","level","name"]

var scroll := ScrollContainer.new()
var search: LineEdit
var filters := {}
var favorites := PackedInt32Array()
var _searches := PackedStringArray()
var _history: VBoxContainer
var _recent: Array[int] = []
var _history_order: Array[int] = []
var _clear_recent: Button
var _panel: VBoxContainer
var _grid := preload("pool_grid.gd").new()
var _cards: Array[Dictionary] = []
var _by_id: Dictionary[int,Dictionary] = {}
var _empty: Label
var _order: Button
var _advanced: Button
var _related: Button
var _card: Dictionary
var _related_ids := PackedInt32Array()
var _before_related := {}
var _words: Dictionary
var _sources: Array[Button] = []
var _tabs: Array[Button] = []
var _source := 0
var _local: LocalPool
var _builtin_query := ""
var _limit := -1
var _sort := 0
var _list_mode := false
var _split := false
var _indexed := {}
var _positions := {}
var _filter_revision := 0
var _touch_rows: Array[Control] = []
var _glide: Tween

func setup(words: Dictionary, model: Dictionary) -> void:
	_words = words
	set_process_input(false)
	add_theme_stylebox_override("panel",Ui.pane())
	var body := Skylight.column(self,9)
	var sources := Skylight.row(body,4)
	for id in ["Catalog","Favorites","SearchHistory"]:
		var tab := Ui.button(sources,id,"",false,true)
		tab.pressed.connect(_switch.bind(_sources.size()))
		_sources.append(tab)
	_panel = Skylight.column(body,8)
	Skylight.fill(_panel,true)
	var entry := Skylight.row(_panel,6)
	search = Ui.entry(entry,"Search",words["workshop.search"])
	search.text_changed.connect(_search_changed)
	search.text_submitted.connect(_submitted)
	_related = Ui.button(entry,"Related",words["workshop.related"])
	_related.pressed.connect(_toggle_related)
	var tools := Skylight.row(_panel,6)
	_advanced = Ui.button(tools,"Filters",words["workshop.filters"],false,true)
	_advanced.pressed.connect(filters_requested.emit)
	_order = Ui.button(tools,"Sort",words["workshop.sort_"+SORTS[_sort]],false,true)
	_order.theme_type_variation = &"WorkshopQuiet"
	_order.pressed.connect(_sort_cards)
	var view := Ui.button(tools,"ToggleList",words["workshop.list"],false,true)
	view.theme_type_variation = &"WorkshopQuiet"
	view.pressed.connect(_toggle_view.bind(view))
	var reset := Ui.button(tools,"ResetSearch",words["workshop.clear"],false,true)
	reset.theme_type_variation = &"WorkshopQuiet"
	reset.pressed.connect(_reset)
	var tabs := Skylight.row(_panel,5)
	var ids := ["All","Forbidden","Limited","SemiLimited"]
	for i in ids.size():
		var tab := Ui.button(tabs,ids[i],words["workshop.reset" if i==0 else "workshop.limit"+str(i-1)],false,true)
		tab.pressed.connect(_filter.bind(i-1))
		_tabs.append(tab)
	_touch_rows = [sources,entry,tools,tabs]
	scroll.name = "PoolScroll"
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	scroll.follow_focus = true
	scroll.scroll_deadzone = 14
	Skylight.fill(scroll,true)
	_panel.add_child(scroll)
	_panel.move_child(tabs,-1)
	_empty = Skylight.label("",20,Ui.MUTED)
	_empty.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_empty.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	Skylight.fill(_empty)
	Skylight.fill(_empty,true)
	scroll.add_child(_empty)
	_grid.created.connect(created.emit)
	_grid.setup(scroll)
	for card: Dictionary in model.pool:
		_cards.append(card)
		_by_id[card.id] = card
		_indexed[card.id] = " ".join([card.name,str(card.id),card.description,card.kind_text,card.class_text,
			card.attribute_text,card.stats,card.pendulum_effect,card.materials," ".join(card.effects)]).to_lower()
	var log_view := ScrollContainer.new()
	log_view.custom_minimum_size.y = 97
	log_view.follow_focus = true
	log_view.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_panel.add_child(log_view)
	_panel.move_child(log_view,scroll.get_index())
	_history = Skylight.column(log_view,7)
	Skylight.fill(_history)
	_clear_recent = Ui.button(_panel,"ClearRecent",words["workshop.clear_recent"])
	_panel.move_child(_clear_recent,scroll.get_index())
	_clear_recent.pressed.connect(_clear_cards)
	scroll.resized.connect(_fit)
	get_window().size_changed.connect(_fit)
	_fit()
	preferences(model)
	_switch(0)

func bind_local(request: Callable, label: String) -> void:
	if _local:
		_local.clear_catalog()
		_sources[LOCAL].text = label
		_sources[LOCAL].tooltip_text = label
		_sources[LOCAL].visible = not label.is_empty()
		if is_local(): _switch(0)
		else: _apply(scroll.scroll_vertical)
		_forget_local_position()
		return
	if label.is_empty(): return
	_local = LocalPool.new()
	_panel.add_child(_local)
	_local.setup(search.get_parent(),_advanced.get_parent(),_words,request)
	_local.changed.connect(_change_local)
	# 第四个来源优先显示客户端原名，给原有三个入口保留文字和计数。
	for source in _sources:
		source.icon = null
		source.clip_text = true
		source.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	_sources[0].size_flags_stretch_ratio = 1.35
	_sources[0].add_theme_font_size_override("font_size",17)
	var caption: String = _words["workshop.local_source"] if label.is_empty() else label
	var tab := Ui.button(_sources[0].get_parent(),"LocalPool",caption,false,true)
	tab.size_flags_stretch_ratio = 1.15
	tab.tooltip_text = caption
	tab.pressed.connect(show_local)
	_sources.append(tab)
	_fit()

func show_local() -> void:
	if not _local or not _sources[LOCAL].visible: return
	_switch(LOCAL)
	_sources[LOCAL].grab_focus.call_deferred()

func show_loaded_source() -> void:
	# 后台挂载前输入的查卡条件同样参与完整目录检索，不切页也不抢输入焦点。
	if _combined(): _apply(scroll.scroll_vertical)

func _combined() -> bool:
	return _source==0 and _local!=null and _sources[LOCAL].visible and _related_ids.is_empty()

func is_local() -> bool:
	return _source==LOCAL

func local_card(code: int) -> Dictionary:
	return _grid.card(code) if is_local() or _combined() else {}

func _change_local() -> void:
	if _combined():
		_reset_positions()
		return
	if not is_local(): return
	_forget_local_position()
	_apply()

func _forget_local_position() -> void:
	_positions.erase(_key(false,LOCAL))
	_positions.erase(_key(true,LOCAL))

func _search_changed(value: String) -> void:
	if not is_local() and not _combined():
		_reset_positions()
		return
	# 输入法连续提交时合并查询。旧的命中区域不能响应右键和拖入。
	stop_glide()
	_grid.hide()
	_empty.hide()
	if is_local(): _local.edit(value)
	else: _local.queue_search()

func preferences(model: Dictionary) -> void:
	favorites = model.get("favorites",PackedInt32Array())
	_searches = model.get("searches",PackedStringArray())
	for child in _history.get_children():
		_history.remove_child(child)
		child.queue_free()
	for i in _searches.size():
		var row := Ui.button(_history,"Query_"+str(i),_searches[i],false,true)
		row.alignment = HORIZONTAL_ALIGNMENT_LEFT
		row.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		row.pressed.connect(_restore_query.bind(_searches[i]))
	if _searches.is_empty():
		var tip := Skylight.label(_words["workshop.empty_history"],19,Ui.MUTED)
		tip.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		_history.add_child(tip)
		if _source==2: _sources[2].grab_focus.call_deferred()
	else:
		var clear := Ui.button(_history,"ClearHistory",_words["workshop.clear_history"])
		clear.pressed.connect(preference.emit.bind("search",0,""))
	_apply(scroll.scroll_vertical)

func _restore_query(text: String) -> void:
	_reset()
	_switch(0)
	search.text = text
	_apply()
	search.grab_focus()
	search.caret_column = text.length()

func _submitted(value: String) -> void:
	if is_local():
		_local.submit(value)
		return
	if not value.strip_edges().is_empty(): preference.emit("search",0,value.strip_edges())
	if _combined(): _apply()
	_advanced.grab_focus.call_deferred()

func focus_search() -> void:
	if _source==2: _switch(0)
	search.grab_focus()
	search.select_all()

func focus_card(code: int) -> void:
	stop_glide()
	if not _grid.focus_visible(code): _sources[_source].grab_focus()

func navigate_card(tile: Button, key: Key) -> bool:
	stop_glide()
	return _grid.navigate(tile,key)

func _switch(source: int, restoring := false) -> void:
	if not restoring: _positions[_key()] = scroll.scroll_vertical
	var external := source==LOCAL
	if external!=is_local():
		if external: _builtin_query = search.text
		search.max_length = 128 if external else 0
		search.placeholder_text = _words["workshop.local_search" if external else "workshop.search"]
		search.text = _local.query if external else _builtin_query
		_tabs[0].get_parent().visible = not external
		_related.visible = not external
		_advanced.visible = not external
	_source = source
	if _local: _local.activate(external)
	if source==2 and not restoring: _history_order = _recent.duplicate()
	_history.get_parent().visible = source==2
	_clear_recent.visible = source==2
	_order.visible = source!=2 and not external
	for i in _sources.size(): Ui.select(_sources[i],source==i)
	if _local: _fit()
	_apply(_positions.get(_key(),0))

# 补卡往返只保留查卡条件和位置。所有卡面、库存、图片请求都从新页面取得。
func bookmark() -> Dictionary:
	var positions := _positions.duplicate()
	positions[_key()] = scroll.scroll_vertical
	return {
		"source":_source,"query":_builtin_query if is_local() else search.text,
		"local":_local.bookmark() if _local else {},"positions":positions,
		"filters":filters.duplicate(),"limit":_limit,"sort":_sort,"list":_list_mode,
		"related":_related_ids,"anchor":_related.tooltip_text,"before":_before_related.duplicate(true),
		"recent":_recent.duplicate(),"history":_history_order.duplicate()
	}

func restore(state: Dictionary) -> void:
	_positions = state.positions
	_recent = state.recent
	_history_order = state.history
	_clear_recent.disabled = _recent.is_empty()
	_related_ids = state.related
	_related.tooltip_text = state.anchor
	_before_related = state.before
	_refresh_related()
	filters = state.filters
	_limit = state.limit
	_sort = state.sort
	_arrange()
	_list_mode = state.list
	find_child("ToggleList",true,false).text = _words["workshop.grid" if _list_mode else "workshop.list"]
	search.text = state.query
	if _local and not state.local.is_empty(): _local.restore(state.local)
	var source: int = state.source
	if source == LOCAL and (not _local or not _sources[LOCAL].visible): source = 0
	_fit()
	_switch(source,true)

func _clear_cards() -> void:
	_recent.clear()
	_history_order.clear()
	_apply()
	_sources[2].grab_focus()

func _key(list_view := _list_mode, source := _source) -> int:
	return source*5+(0 if source==LOCAL else _limit)+(20 if list_view else 0)

func _filter(limit: int) -> void:
	_positions[_key()] = scroll.scroll_vertical
	_limit = -1 if _limit==limit else limit
	_apply(_positions.get(_key(),0))

func browse_related() -> void:
	if _source==2 or is_local(): _switch(0)
	if not _related_ids.is_empty() and _before_related.anchor!=_card.id: _toggle_related()
	_toggle_related()

func _toggle_related() -> void:
	if _related_ids.is_empty():
		# 关联浏览独立于原搜索。原卡名很可能不出现在搭档卡名里。
		_before_related = {"query":search.text,"source":_source,"limit":_limit,"anchor":_card.id,"sort":_sort,
			"filters":filters,"positions":_positions.duplicate(),"scroll":scroll.scroll_vertical}
		_related_ids = _card.get("related",PackedInt32Array())
		_related.tooltip_text = _card.name
		filters = {}
		_limit = -1
		search.text = ""
		_switch(0)
		_reset_positions()
	else:
		_related_ids = PackedInt32Array()
		_related.tooltip_text = ""
		search.text = _before_related.query
		filters = _before_related.filters
		_limit = _before_related.limit
		_sort = _before_related.sort
		_arrange()
		_switch(_before_related.source)
		_positions = _before_related.positions
		_apply(_before_related.scroll)
		_before_related = {}
	_refresh_related()

func _refresh_related() -> void:
	Ui.select(_related,not _related_ids.is_empty())
	_related.text = _words["workshop.related" if _related_ids.is_empty() else "workshop.unrelate"]
	_related.disabled = _related_ids.is_empty() and _card.get("related",[]).is_empty()

func _reset() -> void:
	if is_local():
		search.text = ""
		_local.reset()
		return
	if not _related_ids.is_empty(): _toggle_related()
	filters = {}
	search.clear()
	_limit = -1
	_sort = SORTS.size()-1
	_sort_cards()

func apply_filters(options: Dictionary) -> void:
	filters = options
	_reset_positions()

func refresh_limits() -> void:
	_grid.refresh_limits()
	if _local: _local.invalidate()
	# 不重建卡池，保留输入法、关联浏览和各分组的滚动位置。
	if is_local() or _combined() or _limit>=0: _apply(scroll.scroll_vertical)

func _reset_positions() -> void:
	# 本地页有独立的关键词与卡种，主卡池的筛选不重置它的浏览位置。
	for key: int in _positions.keys():
		if key!=_key(false,LOCAL) and key!=_key(true,LOCAL): _positions.erase(key)
	_apply()

func _apply(position := 0) -> void:
	stop_glide()
	_filter_revision += 1
	var pending := _filter_revision
	if _combined() or is_local():
		var matches := _local.results
		var changed_query := true
		if is_local():
			if not _local.refresh(): return
		else:
			changed_query = _local.refresh_catalog(search.text,filters,SORTS[_sort],_limit,_cards.size())
			matches = _local.catalog
			_update_counts(matches.total)
		_empty.text = _words[matches.error]
		_empty.visible = matches.total==0
		if changed_query or not _grid.showing(matches): _grid.display_results(matches)
	else: _apply_builtin()
	await get_tree().process_frame
	if pending==_filter_revision: scroll.set_deferred("scroll_vertical",position)

func _apply_builtin() -> void:
	var needle := search.text.strip_edges().to_lower()
	var matches: Array[Dictionary] = []
	var recent: Array[Dictionary] = []
	if _source==2:
		for id in _history_order: recent.append(_by_id[id])
	var starred := {}
	if _source==1:
		for id in favorites: starred[id] = true
	var related := {}
	for id in _related_ids: related[id] = true
	for card in (recent if _source==2 else _cards):
		if _source==1 and not starred.has(card.id): continue
		if _limit>=0 and card.limit!=_limit: continue
		if not related.is_empty() and not related.has(card.id): continue
		if not needle.is_empty() and not _indexed[card.id].contains(needle): continue
		if not filters.is_empty() and not Filter.matches(card,filters): continue
		matches.append(card)
	var found := matches.size()
	_update_counts(found)
	_empty.text = _words["workshop.empty_favorites" if _source==1 and favorites.is_empty() else "workshop.no_result"]
	if _source==2 and _recent.is_empty(): _empty.text = _words["workshop.empty_recent"]
	_empty.visible = found==0
	_grid.display(matches)

func _update_counts(found: int) -> void:
	for i in _tabs.size(): Ui.select(_tabs[i],i==_limit+1)
	Ui.select(_advanced,not filters.is_empty())
	var total := found if _source==0 else _indexed.size()
	if _local and _sources[LOCAL].visible: total = _local.catalog_size(_cards.size())
	_sources[0].text = _words["workshop.count"].format({"n":total})
	_sources[0].tooltip_text = _sources[0].text
	_sources[1].text = _words["workshop.favorites"].format({"n":found if _source==1 else favorites.size()})
	_sources[2].text = _words["workshop.history"].format({"n":_recent.size()})
	_clear_recent.disabled = _recent.is_empty()

func _sort_cards() -> void:
	_sort = (_sort+1)%SORTS.size()
	_arrange()
	_reset_positions()

func _arrange() -> void:
	var key: String = SORTS[_sort]
	_order.text = _words["workshop.sort_"+key]
	_cards.sort_custom(func(a: Dictionary,b: Dictionary) -> bool:
		if key=="rank": return a.sort_rank < b.sort_rank
		if key=="id" or a[key]==b[key]: return a.id < b.id
		if key=="name": return a.name<b.name
		return a[key]>b[key])

func fit(split: bool) -> void:
	_split = split
	_fit()

func _fit() -> void:
	var available := maxf(scroll.size.x-16,1)
	var window := get_window().size
	var compact := window.x>window.y and (DisplayServer.is_touchscreen_available() or window.y<=720)
	# 横屏给拇指留出更大的点击区。竖屏总览仍给下方卡池预留一行完整卡片。
	for row in _touch_rows: row.custom_minimum_size.y = 56 if compact else 0
	var columns := clampi(floori(available/92),4,6) if compact else clampi(floori(available/74),5,9)
	if _list_mode: columns = 1
	elif is_local(): columns = 6 if available>=540 else 4
	elif _split: columns = 5
	var width := maxf(1,floorf(available/columns)-2)
	var height := 120.0 if _list_mode else floorf(width*1.4)+20
	_grid.fit(columns,Vector2(width,height),_list_mode)

func _toggle_view(view: Button) -> void:
	var anchor := _grid.top_index()
	_positions[_key()] = scroll.scroll_vertical
	_list_mode = not _list_mode
	view.text = _words["workshop.grid" if _list_mode else "workshop.list"]
	_fit()
	_apply(_grid.row_offset(anchor) if is_local() or _combined() else _positions.get(_key(),0))

func mark(card: Dictionary, counts: Dictionary) -> void:
	# 浏览历史时保留当前位置，切回此页才重新按最近浏览顺序排列。
	if _card.get("id")!=card.id and not card.get("external",false):
		_recent.erase(card.id)
		_recent.push_front(card.id)
		if _recent.size()>64: _recent.pop_back()
		_sources[2].text = _words["workshop.history"].format({"n":_recent.size()})
		_clear_recent.disabled = false
		if _source==2 and not _history_order.has(card.id):
			_history_order = _recent.duplicate()
			_apply(scroll.scroll_vertical)
	_card = card
	_related.disabled = _related_ids.is_empty() and card.get("related",[]).is_empty()
	_grid.mark(card.id,counts,favorites)

func over(point: Vector2) -> bool:
	return is_visible_in_tree() and Rect2(Vector2.ZERO,size).has_point(get_global_transform_with_canvas().affine_inverse()*point)

## 仅在触屏快速松手时续滚。停住后抬指、鼠标滚轮和减少动态效果均保持精确定位。
func glide(speed: float) -> void:
	if absf(speed)<300 or get_tree().root.get_meta("reduce_motion",false): return
	var bar := scroll.get_v_scroll_bar()
	var start := float(scroll.scroll_vertical)
	var distance := clampf(speed*0.16,-scroll.size.y,scroll.size.y)
	var target := clampf(start+distance,0.0,maxf(0,bar.max_value-bar.page))
	if absf(target-start)<1: return
	var duration := 2.0*absf((target-start)/speed)
	_glide = create_tween().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
	_glide.tween_property(scroll,"scroll_vertical",roundi(target),duration)
	_glide.finished.connect(func(): set_process_input(false))
	set_process_input(true)

func stop_glide() -> void:
	if _glide and _glide.is_valid(): _glide.kill()
	_glide = null
	set_process_input(false)

func _input(event: InputEvent) -> void:
	if not event.is_pressed() or event.device==InputEvent.DEVICE_ID_EMULATION: return
	stop_glide()
	# 第一次按下只负责停住正在滑行的卡池，不能选中手指下刚换位的牌。
	if event is InputEventScreenTouch and scroll.get_global_rect().has_point(event.position):
		get_viewport().set_input_as_handled()
