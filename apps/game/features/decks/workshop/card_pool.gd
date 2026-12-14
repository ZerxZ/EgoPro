extends PanelContainer

signal created(slot: Button)
signal filters_requested
signal preference(action: String, code: int, text: String)

const Skylight = preload("res://generated/egogui/skin.gd")
const Ui = preload("editor_style.gd")
const Slot = preload("slot.gd")
const Filter = preload("card_filters.gd")
const SORTS := ["rank","id","atk","def","level","name"]

var scroll := ScrollContainer.new()
var search: LineEdit
var filters := {}
var favorites := PackedInt32Array()
var _searches := PackedStringArray()
var _history: VBoxContainer
var _recent: Array[int] = []
var _clear_recent: Button
var _panel: VBoxContainer
var _grid := GridContainer.new()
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
var _limit := -1
var _sort := 0
var _list_mode := false
var _split := false
var _indexed := {}
var _positions := {}
var _filter_revision := 0

func setup(words: Dictionary, model: Dictionary) -> void:
	_words = words
	var style := Skylight.panel(Color("f3fbff"),10)
	style.set_content_margin_all(9)
	add_theme_stylebox_override("panel",style)
	var body := Skylight.column(self,6)
	var tabs := Skylight.row(body,4)
	for id in ["Catalog","Favorites","SearchHistory"]:
		var tab := Ui.button(tabs,id,"",false,true)
		tab.pressed.connect(_switch.bind(_sources.size()))
		_sources.append(tab)
	_panel = Skylight.column(body,6)
	Skylight.fill(_panel,true)
	var entry := Skylight.row(_panel,6)
	search = Ui.entry(entry,"Search",words["workshop.search"])
	search.text_changed.connect(func(_value: String): _reset_positions())
	search.text_submitted.connect(_submitted)
	_related = Ui.button(entry,"Related",words["workshop.related"])
	_related.pressed.connect(_toggle_related)
	var tools := Skylight.row(_panel,6)
	_advanced = Ui.button(tools,"Filters",words["workshop.filters"],false,true)
	_advanced.pressed.connect(filters_requested.emit)
	_order = Ui.button(tools,"Sort",words["workshop.sort_"+SORTS[_sort]],false,true)
	_order.pressed.connect(_sort_cards)
	var view := Ui.button(tools,"ToggleList",words["workshop.list"],false,true)
	view.pressed.connect(_toggle_view.bind(view))
	Ui.button(tools,"ResetSearch",words["workshop.clear"],false,true).pressed.connect(_reset)
	tabs = Skylight.row(_panel,5)
	var ids := ["All","Forbidden","Limited","SemiLimited"]
	for i in ids.size():
		var tab := Ui.button(tabs,ids[i],words["workshop.reset" if i==0 else "workshop.limit"+str(i-1)],false,true)
		tab.pressed.connect(_filter.bind(i-1))
		_tabs.append(tab)
	scroll.name = "PoolScroll"
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	scroll.follow_focus = true
	scroll.scroll_deadzone = 14
	Skylight.fill(scroll,true)
	_panel.add_child(scroll)
	_panel.move_child(tabs,-1)
	_empty = Skylight.label("",20,Skylight.DIM)
	_empty.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_empty.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	Skylight.fill(_empty)
	Skylight.fill(_empty,true)
	scroll.add_child(_empty)
	_grid.add_theme_constant_override("h_separation",2)
	_grid.add_theme_constant_override("v_separation",4)
	scroll.add_child(_grid)
	for card: Dictionary in model.pool:
		var tile := Slot.new()
		tile.setup(card,"pool","Pool_"+str(card.id))
		_grid.add_child(tile)
		created.emit(tile)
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
	_fit()
	preferences(model)
	_switch(0)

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
		var tip := Skylight.label(_words["workshop.empty_history"],19,Skylight.DIM)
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
	if not value.strip_edges().is_empty(): preference.emit("search",0,value.strip_edges())
	_advanced.grab_focus.call_deferred()

func focus_search() -> void:
	if _source==2: _switch(0)
	search.grab_focus()
	search.select_all()

func _switch(source: int) -> void:
	_positions[_key()] = scroll.scroll_vertical
	var reorder := _source==2 or source==2
	_source = source
	_history.get_parent().visible = source==2
	_clear_recent.visible = source==2
	_order.visible = source!=2
	for i in _sources.size(): Ui.select(_sources[i],source==i)
	if reorder: _arrange()
	_apply(_positions.get(_key(),0))

func _clear_cards() -> void:
	_recent.clear()
	_apply()
	_sources[2].grab_focus()

func _key() -> int:
	return _source*5+_limit+(20 if _list_mode else 0)

func _filter(limit: int) -> void:
	_positions[_key()] = scroll.scroll_vertical
	_limit = -1 if _limit==limit else limit
	_apply(_positions.get(_key(),0))

func browse_related() -> void:
	if _source==2: _switch(0)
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
	Ui.select(_related,not _related_ids.is_empty())
	_related.text = _words["workshop.related" if _related_ids.is_empty() else "workshop.unrelate"]
	_related.disabled = _related_ids.is_empty() and _card.get("related",[]).is_empty()

func _reset() -> void:
	if not _related_ids.is_empty(): _toggle_related()
	filters = {}
	search.clear()
	_limit = -1
	_sort = SORTS.size()-1
	_sort_cards()

func apply_filters(options: Dictionary) -> void:
	filters = options
	_reset_positions()

func _reset_positions() -> void:
	_positions.clear()
	_apply()

func _apply(position := 0) -> void:
	_filter_revision += 1
	var pending := _filter_revision
	var needle := search.text.strip_edges().to_lower()
	var found := 0
	for tile in _grid.get_children():
		var card: Dictionary = tile.data
		tile.visible = (_source!=1 or favorites.has(card.id)) and (_source!=2 or _recent.has(card.id)) \
			and (_limit<0 or card.limit==_limit) \
			and (_related_ids.is_empty() or _related_ids.has(card.id)) and Filter.matches(card,filters) \
			and (needle.is_empty() or _indexed[card.id].contains(needle))
		if tile.visible: found += 1
	for i in _tabs.size(): Ui.select(_tabs[i],i==_limit+1)
	Ui.select(_advanced,not filters.is_empty())
	_sources[0].text = _words["workshop.count"].format({"n":found if _source==0 else _indexed.size()})
	_sources[1].text = _words["workshop.favorites"].format({"n":found if _source==1 else favorites.size()})
	_sources[2].text = _words["workshop.history"].format({"n":_recent.size()})
	_clear_recent.disabled = _recent.is_empty()
	_empty.text = _words["workshop.empty_favorites" if _source==1 and favorites.is_empty() else "workshop.no_result"]
	if _source==2 and _recent.is_empty(): _empty.text = _words["workshop.empty_recent"]
	_empty.visible = found==0
	_grid.visible = found>0
	await get_tree().process_frame
	if pending==_filter_revision: scroll.set_deferred("scroll_vertical",position)

func _sort_cards() -> void:
	_sort = (_sort+1)%SORTS.size()
	_arrange()
	_reset_positions()

func _arrange() -> void:
	if _source==2:
		for i in _recent.size(): _grid.move_child(_grid.get_node("Pool_"+str(_recent[i])),i)
		return
	var key: String = SORTS[_sort]
	_order.text = _words["workshop.sort_"+key]
	var tiles := _grid.get_children()
	tiles.sort_custom(func(a: Slot,b: Slot) -> bool:
		if key=="rank": return a.data.sort_rank < b.data.sort_rank
		if key=="id" or a.data[key]==b.data[key]: return a.data.id < b.data.id
		if key=="name": return a.data.name<b.data.name
		return a.data[key]>b.data[key])
	for i in tiles.size(): _grid.move_child(tiles[i],i)

func fit(split: bool) -> void:
	_split = split
	_fit()

func _fit() -> void:
	var available := maxf(scroll.size.x-18,1)
	_grid.columns = 1 if _list_mode else clampi(floori(available/65),5,9)
	if _split and not _list_mode: _grid.columns = 5
	var width := maxf(1,floorf(available/_grid.columns)-2)
	for tile in _grid.get_children(): tile.custom_minimum_size = Vector2(width,120 if _list_mode else floorf(width*1.4)+20)

func _toggle_view(view: Button) -> void:
	_positions[_key()] = scroll.scroll_vertical
	_list_mode = not _list_mode
	view.text = _words["workshop.grid" if _list_mode else "workshop.list"]
	for tile in _grid.get_children(): tile.list_mode(_list_mode)
	_fit()
	_apply(_positions.get(_key(),0))

func mark(card: Dictionary, counts: Dictionary) -> void:
	# 浏览历史时保留当前位置，切回此页才重新按最近浏览顺序排列。
	if _card.get("id")!=card.id:
		_recent.erase(card.id)
		_recent.push_front(card.id)
		if _recent.size()>64: _recent.pop_back()
		_sources[2].text = _words["workshop.history"].format({"n":_recent.size()})
		_clear_recent.disabled = false
		if _source==2: _apply(scroll.scroll_vertical)
	_card = card
	_related.disabled = _related_ids.is_empty() and card.get("related",[]).is_empty()
	for tile in _grid.get_children():
		tile.mark(tile.data.id==card.id,counts.get(tile.data.id,0),favorites.has(tile.data.id))

func over(point: Vector2) -> bool:
	return is_visible_in_tree() and Rect2(Vector2.ZERO,size).has_point(get_global_transform_with_canvas().affine_inverse()*point)
