extends BoxContainer
## 按实际挂牌滚动浏览。柜台只在选中实物后报价，空柜时推荐库存或供货目录。

signal browse(mode: String)
signal request(verb: String, buyer: String)
signal inspect(card: Dictionary)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Style := preload("counter_style.gd")
const Filters := preload("res://generated/egogui/catalog_filters.gd")
const Shelf := preload("single_shelf.gd")
const Counter := preload("cash_desk.gd")

var slot := 0
var suggested := 0
var journal := preload("journal_button.gd").new()
var _buyer := ""
var _words: Dictionary
var _store: Dictionary
var _items: Array = []
var _matches: Array = []
var _source := ""
var _rack := PanelContainer.new()
var _search := Filters.new()
var _grid := Shelf.new()
var _desk := Counter.new()
var _heading: Label
var _totals: Label
var _add: Button
var _clear: Button

func setup(words: Dictionary, portraits: Dictionary) -> void:
	_words = words
	add_theme_constant_override("separation",18)
	add_child(_rack)
	var paper := Skylight.sheet()
	paper.bg_color = Palette.paper().lerp(Palette.primary(),0.12)
	_rack.add_theme_stylebox_override("panel",paper)
	Skylight.fill(_rack)
	Skylight.fill(_rack,true)
	var column := Skylight.column(Skylight.pad(_rack,16,16),12)
	var title := Skylight.row(column,14)
	_heading = Skylight.label("",26,Palette.ink())
	_heading.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Skylight.fill(_heading)
	title.add_child(_heading)
	title.add_child(journal)
	journal.setup(words,get_parent())
	_add = Style.button(title,"DisplayAdd","",_open_catalog)
	_add.custom_minimum_size.x = 185
	Style.paint(_add,false,true)
	column.add_child(_search)
	_search.setup("Display",words["singles.search"],words["counter.available"],
			words["counter.available"],words["singles.total"],{})
	_search.custom_minimum_size.y = 56
	_search.changed.connect(_filter.bind(true))
	_search.submitted.connect(_grid.focus_first)
	column.add_child(_grid)
	_grid.setup(words,true)
	_grid.picked.connect(_pick)
	_clear = Style.button(column,"DisplayReset",words["single_catalog.reset"],_search.reset)
	_clear.size_flags_vertical = SIZE_EXPAND | SIZE_SHRINK_CENTER
	_clear.size_flags_horizontal = SIZE_SHRINK_CENTER
	_totals = Skylight.label("",20,Palette.muted())
	_totals.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	column.add_child(_totals)
	add_child(_desk)
	_desk.setup(words,portraits)
	_desk.request.connect(request.emit)
	_desk.buyer_selected.connect(func(id: String): _buyer = id)
	_desk.inspect.connect(inspect.emit)
	resized.connect(_arrange)
	_arrange()

func _arrange() -> void:
	vertical = size.y > size.x*0.94
	_rack.size_flags_stretch_ratio = 1.08 if vertical else 1.33

func present(store: Dictionary, initial := false, sold := false) -> void:
	_store = store
	journal.update_till(store.till)
	var previous := _source
	_source = ""
	var empty: bool = store.shelf.slots.is_empty()
	var spare: bool = store.rows.any(func(row): return row.mode=="sell" and row.available>0)
	if empty: _source = "list" if spare else "buy"
	_items.clear()
	if not empty:
		for listing: Dictionary in store.shelf.slots:
			_append(listing,listing.slot)
	else:
		for row: Dictionary in store.rows:
			if (_source=="list" and row.mode=="sell" and row.available>0) or (_source=="buy" and row.mode=="buy"):
				var offer := row.duplicate()
				if _source=="list": offer.price = row.market
				_append(offer,row.code)
	_totals.text = _words["counter.totals"].format(store.shelf)
	_heading.text = _words["counter.supply" if _source=="buy" else "counter.stock" if empty else "counter.rack_count"].format(
			{"count":store.shelf.slots.size(),"capacity":store.shelf.capacity})
	_add.text = _words["counter.source" if _source=="buy" else "counter.add"]
	_add.disabled = store.shelf.slots.size() >= store.shelf.capacity
	_search.stock.visible = not empty
	var fresh: bool = initial or previous != _source or store.shelf.listed > 0
	if fresh:
		slot = store.shelf.listed
		_search.search.clear()
		_search.stock.set_pressed_no_signal(false)
	_filter(fresh,sold)

func _append(row: Dictionary, key: int) -> void:
	var item := row.duplicate()
	var guests: Array = []
	for q: Dictionary in _store.get("inquiries",[]):
		if q.get("active",false) and q.code == item.code:
			guests.append(q)
	if not guests.is_empty() and item.has("counter_budget"):
		guests.append({"id":"@counter","buyer":_words["counter.walk_in"],"budget":item.counter_budget})
		item.guests = guests
		_choose_guest(item)
	item.key = str(key)
	item.card = _store.cards[item.code]
	item.name = item.card.name
	item.class_text = item.card.class_text
	_items.append(item)

func _choose_guest(item: Dictionary) -> void:
	var guests: Array = item.get("guests",[])
	if guests.is_empty(): return
	var index := guests.find_custom(func(g): return g.id == _buyer)
	if index < 0: index = guests.find_custom(func(g): return g.id == item.default_buyer)
	item.guest = guests[index] if index >= 0 else guests.back()

func _filter(reset: bool, sold := false) -> void:
	_matches = _search.matching(_items,"can_sell",["name","code","class_text","rarity","key"])
	_clear.visible = _matches.is_empty() and not _items.is_empty()
	_grid.visible = not _clear.visible
	var selected := _matches.find_custom(func(row): return row.key == str(slot))
	var current := {}
	if _source.is_empty() and not _matches.is_empty():
		if selected < 0:
			selected = _matches.find_custom(func(row): return row.slot > slot)
			if selected < 0: selected = _matches.size()-1
		current = _matches[selected]
	slot = current.get("slot",0)
	_grid.populate(_matches,str(slot),reset)
	var delivered: bool = sold and _store.done.get("buyer","") != ""
	_desk.present(current,_source,sold and not delivered)
	if delivered and current.is_empty():
		_desk.thank(_fulfilled_guest())

func _fulfilled_guest() -> Dictionary:
	var buyer_id := str(_store.done.get("buyer_id",""))
	if not buyer_id.is_empty():
		for q: Dictionary in _store.get("inquiries",[]):
			if str(q.id) == buyer_id: return q
	return _store.get("inquiry",{})

func _pick(key: String) -> void:
	if not _source.is_empty():
		suggested = int(key)
		browse.emit(_source)
		return
	slot = int(key)
	var index := _matches.find_custom(func(row): return row.key == key)
	if index < 0: return
	_grid.highlight(key)
	_choose_guest(_matches[index])
	_desk.present(_matches[index],_source,false)

func _open_catalog() -> void:
	suggested = 0
	browse.emit("buy" if _source=="buy" else "list")

func show_slot(key: int, buyer := "") -> void:
	_buyer = buyer
	for item: Dictionary in _items:
		_choose_guest(item)
	slot = key
	_search.reset()
	focus_slot()

func focus_slot() -> void:
	if slot: _grid.reveal.call_deferred(str(slot))
	elif _clear.visible: _clear.grab_focus()
	else: _add.grab_focus()

func place_receipt(note: Label) -> void:
	_desk.place_receipt(note)
