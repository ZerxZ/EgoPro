extends VBoxContainer

signal picked(id: String)
signal box_picked(id: String)
signal manage
signal trade
signal inventory(source: Button)
signal added(key: String)

const Tile := preload("product_tile.gd")
const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const GAP := 14
const STRIDE := 260

var _bar := preload("res://generated/egogui/catalog_filters.gd").new()
var _scroll := ScrollContainer.new()
var _shelf := Control.new()
var _body := BoxContainer.new()
var _rail := BoxContainer.new()
var _empty: VBoxContainer
var _store: Dictionary
var _words: Dictionary
var _tabs: Array[Button] = []
var _categories: Array[Button] = []
var _filtered: Array
var _cells := {}
var _columns := 3
var _decks := false
var _section := 0
var _offset := 0
var _memory := {}
var _tall := false
var _counts := {}

func setup(words: Dictionary, store: Dictionary, state: Dictionary) -> void:
	_words = words
	_store = store
	update_cart(store.cart)
	_decks = state.get("decks",false) and not store.boxes.is_empty()
	_memory = state.get("memory",{})
	add_theme_constant_override("separation",24)
	var tabs := Skylight.row(self,18)
	for key in ["StorePacks","StoreDecks","StoreSingles","StoreInventory","StoreRetail"]:
		var tab := _tab(tabs,key,words["booster."+key.to_snake_case()])
		_tabs.append(tab)
	_tabs[0].pressed.connect(_switch.bind(false))
	_tabs[1].pressed.connect(_switch.bind(true))
	_tabs[1].disabled = store.boxes.is_empty()
	_tabs[2].pressed.connect(trade.emit)
	_tabs[2].visible = store.singles
	_tabs[3].pressed.connect(inventory.emit.bind(_tabs[3]))
	_tabs[3].disabled = not store.total
	_tabs[4].pressed.connect(manage.emit)
	_tabs[4].disabled = not store.retail
	add_child(_body)
	_body.add_theme_constant_override("separation",24)
	Skylight.fill(_body,true)
	_body.add_child(_rail)
	_rail.add_theme_constant_override("separation",14)
	for i in 3:
		var button := _tab(_rail,"Section_"+str(i),"")
		button.pressed.connect(_choose.bind(i))
		_categories.append(button)
	var results := Skylight.column(_body,12)
	Skylight.fill(results)
	Skylight.fill(results,true)
	results.add_child(_bar)
	_bar.setup("Pack",words["booster.search"],words["retail.in_stock"],words["retail.in_stock"],words["retail.count"],{})
	_bar.changed.connect(_filter.bind(0))
	_bar.submitted.connect(_focus_first)
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_scroll.follow_focus = true
	_scroll.scroll_deadzone = 14
	Skylight.fill(_scroll,true)
	results.add_child(_scroll)
	Skylight.fill(_shelf)
	_scroll.add_child(_shelf)
	_empty = Skylight.column(results,18)
	_empty.alignment = BoxContainer.ALIGNMENT_CENTER
	Skylight.fill(_empty,true)
	var caption := Skylight.label(words["booster.empty"],26,Color.WHITE)
	caption.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_empty.add_child(caption)
	var reset := Skylight.button(words["retail.reset"])
	reset.name = "PackReset"
	reset.size_flags_horizontal = SIZE_SHRINK_CENTER
	reset.pressed.connect(_bar.reset)
	_empty.add_child(reset)
	_scroll.resized.connect(_layout)
	_scroll.get_v_scroll_bar().value_changed.connect(func(value):
		_offset = int(value)
		_refresh())
	_restore()
	focus_tab.call_deferred()

func update_cart(cart: Dictionary) -> void:
	_counts.clear()
	for item in cart.lines: _counts[item.key] = item.count
	for tile in _cells.values(): tile.show_count(_counts,cart.max,_words)

func _tab(parent: Control, id: String, caption: String) -> Button:
	var btn := Skylight.button(caption)
	btn.name = id
	btn.clip_text = true
	btn.custom_minimum_size.y = 56
	Skylight.fill(btn)
	parent.add_child(btn)
	_active(btn,false)
	return btn

func _active(btn: Button, active: bool) -> void:
	for mode in ["normal","hover","focus","pressed","disabled"]:
		var lit: bool = mode in ["hover","pressed","focus"]
		var bg := Palette.glow() if active else Palette.deep()
		var tint := Palette.night() if active else Color.WHITE
		if mode=="disabled": tint = Palette.muted()
		var style := Skylight.panel(bg.lerp(Palette.gold() if active else Palette.glow(),0.20 if lit else 0.0),4)
		style.skew = Vector2(-0.09,0)
		style.border_width_bottom = 4
		style.border_color = Palette.gold() if active or lit else Color(Palette.glow(),0.64)
		if lit:
			style.shadow_color = Color(Palette.glow(),0.34)
			style.shadow_size = 8
		btn.add_theme_stylebox_override(mode,style)
		btn.add_theme_color_override("font_color" if mode=="normal" else "font_"+mode+"_color",tint)

func layout(tall: bool) -> void:
	_tall = tall
	_body.vertical = tall
	_rail.vertical = not tall
	_rail.custom_minimum_size.x = 0 if tall else 226
	_rail.size_flags_horizontal = SIZE_EXPAND_FILL if tall else SIZE_FILL
	for button in _tabs: button.add_theme_font_size_override("font_size",20 if tall else 24)

func focus_tab() -> void:
	if is_visible_in_tree(): _tabs[int(_decks)].grab_focus()

func catalog_state() -> Dictionary:
	_remember()
	return {"decks":_decks,"memory":_memory}

func _remember() -> void:
	var state := _bar.state()
	state["offset"] = _scroll.scroll_vertical
	state["section"] = _section
	_memory[_decks] = state

func _switch(decks: bool) -> void:
	if _decks == decks: return
	_remember()
	_decks = decks
	_restore()

func _restore() -> void:
	var state: Dictionary = _memory.get(_decks,{})
	_bar.search.text = state.get("query","")
	_bar.stock.set_pressed_no_signal(state.get("stock",false))
	_section = state.get("section",0)
	_active(_tabs[0],not _decks)
	_active(_tabs[1],_decks)
	_filter(state.get("offset",0))

func _choose(index: int) -> void:
	_section = index
	_filter(0)

func _filter(offset: int) -> void:
	var groups := ["all","starter","additional"] if _decks else ["all","standard","theme"]
	var items: Array = _store.boxes if _decks else _store.products
	var scope: Array = []
	for i in groups.size():
		var group: Array = items if i==0 else items.filter(func(item): return item.category==groups[i])
		_categories[i].text = _words["booster."+groups[i]]+"   "+str(group.size())
		_categories[i].disabled = group.is_empty()
		_active(_categories[i],i==_section)
		if i==_section: scope = group
	_filtered = _bar.matching(scope,"quantity",["id","name","keywords"])
	_scroll.visible = not _filtered.is_empty()
	_empty.visible = _filtered.is_empty()
	_offset = offset
	_layout()

func _layout() -> void:
	for cell in _cells.values():
		_shelf.remove_child(cell)
		cell.queue_free()
	_cells.clear()
	if _filtered.is_empty() or _scroll.size.x < 10: return
	_columns = 2 if _tall else clampi(floori(_scroll.size.x/342),3,5)
	_shelf.custom_minimum_size.y = ceili(float(_filtered.size())/_columns)*STRIDE
	_refresh()
	_scroll.set_deferred("scroll_vertical",_offset)

# 每次只为可见行和上下各一行创建横幅。条目滚出后释放节点，卡图共用缩图缓存。
func _refresh() -> void:
	if _filtered.is_empty() or _scroll.size.x < 10: return
	var begin := maxi(0,floori(float(_scroll.scroll_vertical)/STRIDE)-1)*_columns
	var end := mini(_filtered.size(),(ceili((_scroll.scroll_vertical+_scroll.size.y)/STRIDE)+1)*_columns)
	for index: int in _cells.keys():
		if index >= begin and index < end: continue
		var cell: Button = _cells[index]
		_shelf.remove_child(cell)
		cell.queue_free()
		_cells.erase(index)
	var width := floorf((_scroll.size.x-18)/_columns)
	for index in range(begin,end):
		if _cells.has(index): continue
		var item: Dictionary = _filtered[index].duplicate()
		item.label = _words["booster."+item.category]
		item.summary = _words["booster.deck_label" if _decks else "booster.pack_label"].format(item)
		var tile := Tile.new()
		tile.name = ("Box_" if _decks else "Pack_")+item.id
		_shelf.add_child(tile)
		tile.setup(item,_words,Vector2(width-GAP,STRIDE-GAP))
		tile.show_count(_counts,_store.cart.max,_words)
		tile.added.connect(added.emit.bind(item.key))
		tile.position = Vector2((index%_columns)*width+GAP/2.0,floori(float(index)/_columns)*STRIDE+GAP/2.0)
		tile.pressed.connect(_pick.bind(item.id))
		_cells[index] = tile

func _focus_first() -> void:
	if _filtered.is_empty(): return
	_scroll.scroll_vertical = 0
	_refresh()
	if _cells.has(0): _cells[0].grab_focus()

func _pick(id: String) -> void:
	if _decks: box_picked.emit(id)
	else: picked.emit(id)
