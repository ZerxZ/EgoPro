extends Control
## 同一条目可按不同价格回购，刷新时依交易键恢复选中项，不按卡号合并。

signal inspect(card: Dictionary)
signal order(key: String, count: int)
signal buy_requested
signal list_requested(lines: String)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Filters := preload("res://generated/egogui/catalog_filters.gd")
const Face := preload("res://generated/egogui/cards/card_face.gd")
const Packet := preload("packet.gd")
const Shelf := preload("single_shelf.gd")
const Detail := preload("single_detail.gd")

var _words: Dictionary
var _cards: Dictionary
var _items: Array = []
var _results: Array = []
var _mode := ""
var _grade := ""
var _selected := ""
var _index := 0
var _body := BoxContainer.new()
var _panel: PanelContainer
var _bar := Filters.new()
var _grades: Dictionary[String, Button] = {}
var _shelf := Shelf.new()
var _detail := Detail.new()
var _tray := preload("listing_tray.gd").new()
var _empty := CenterContainer.new()
var _back := CenterContainer.new()
var _message: Label
var _reset: Button
var _buy: Button


func setup(words: Dictionary) -> void:
	_words = words
	Skylight.fill(self)
	Skylight.fill(self,true)
	add_child(_body)
	_body.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_body.add_theme_constant_override("separation",18)
	_panel = _sheet(Palette.paper().lerp(Palette.primary(),0.12),Palette.primary())
	var left := Skylight.column(Skylight.pad(_panel,16,16),12)
	left.add_child(_bar)
	_bar.setup("Single",words["singles.search"],words["single_catalog.only"],
			words["single_catalog.only"],words["singles.total"],{})
	_bar.get_node("SingleCount").name = "SingleResults"
	_bar.changed.connect(_filter.bind(true))
	_bar.submitted.connect(_shelf.focus_first)
	_grade_bar(left)
	left.add_child(_shelf)
	_shelf.setup(words)
	_shelf.picked.connect(_pick)
	left.add_child(_tray)
	_tray.setup(words)
	_tray.changed.connect(_selection_changed)
	_tray.submitted.connect(list_requested.emit)
	var right := Skylight.pad(_sheet(Palette.deep(),Palette.glow()),18,16)
	right.add_child(_detail)
	_detail.setup(words)
	_detail.inspect.connect(inspect.emit)
	_detail.order.connect(_order)
	_detail.adjusted.connect(func(count: int): _tray.set_amount(_results[_index],count))
	_empty_state(left,right)
	resized.connect(_layout)
	_layout()


func _sheet(tone: Color, rim: Color) -> PanelContainer:
	var panel := PanelContainer.new()
	var surface := Skylight.sheet()
	surface.bg_color = tone
	surface.border_color = rim
	panel.add_theme_stylebox_override("panel",surface)
	Skylight.fill(panel)
	Skylight.fill(panel,true)
	_body.add_child(panel)
	return panel


func _layout() -> void:
	_body.vertical = size.x < size.y
	_panel.size_flags_stretch_ratio = 0.93 if _body.vertical else 1.08


func _grade_bar(left: VBoxContainer) -> void:
	var strip := Skylight.row(left,10)
	var group := ButtonGroup.new()
	for grade in ["","N","R","SR","UR"]:
		var button := Skylight.button(_words["singles.all"] if grade=="" else grade)
		button.name = "SingleGrade_"+("all" if grade=="" else grade)
		button.custom_minimum_size.y = 48
		button.clip_text = true
		button.toggle_mode = true
		button.button_group = group
		button.pressed.connect(_set_grade.bind(grade))
		var tint: Color = Packet.COLORS.get(grade,Palette.glow())
		for state in ["pressed","hover_pressed"]:
			var plate := button.get_theme_stylebox(state) as StyleBoxFlat
			plate.bg_color = Palette.night()
			plate.border_color = tint
			plate.border_width_bottom = 4
			button.add_theme_color_override("font_"+state+"_color",tint)
		Skylight.fill(button)
		strip.add_child(button)
		_grades[grade] = button


func _empty_state(left: VBoxContainer, right: MarginContainer) -> void:
	left.add_child(_empty)
	Skylight.fill(_empty,true)
	var actions := Skylight.column(_empty,22)
	_message = Skylight.label("",23,Palette.ink())
	_message.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	actions.add_child(_message)
	_reset = Skylight.button(_words["single_catalog.reset"],true)
	_reset.name = "SingleReset"
	_reset.pressed.connect(_clear)
	actions.add_child(_reset)
	_buy = Skylight.button(_words["single_catalog.go_buy"],true)
	_buy.name = "SingleGoBuy"
	_buy.pressed.connect(buy_requested.emit)
	actions.add_child(_buy)
	right.add_child(_back)
	var cover := Face.new()
	cover.custom_minimum_size = Vector2(180,252)
	cover.modulate.a = 0.42
	_back.add_child(cover)
	cover.setup({})


func present(mode: String, store: Dictionary, reset: bool) -> void:
	if store.has("cards"): _cards = store.cards
	_mode = mode
	_tray.visible = mode=="list"
	if reset:
		_tray.start(store.shelf.capacity-store.shelf.slots.size())
		_selected = ""
		_grade = ""
		_grades[_grade].button_pressed = true
		_bar.search.clear()
		_bar.stock.set_pressed_no_signal(false)
	var source := "sell" if mode=="list" else mode
	var caption: String = _words[{"buy":"singles.owned","sell":"singles.spare","buyback":"singles.ticket"}[source]]
	_items.clear()
	for row in store.rows:
		if row.mode != source: continue
		var item: Dictionary = row.duplicate()
		var card: Dictionary = _cards[row.code]
		item.name = card.name
		item.class_text = card.class_text
		item.art = card.art
		item.caption = caption.format(row)
		if mode=="list":
			item.mode = mode
			item.price = row.market
			item.limit = row.available
			item.disabled = item.limit == 0
		if mode=="buy" and row.code==store.get("target",0):
			_items.push_front(item)
		else:
			_items.append(item)
	_filter(reset)


func _clear() -> void:
	_grade = ""
	_grades[_grade].button_pressed = true
	_bar.reset()


func focus_selection() -> void:
	if not is_visible_in_tree(): return
	if not _results.is_empty(): _shelf.focus_first()
	elif _buy.visible: _buy.grab_focus()
	else: _bar.search.grab_focus()


func _set_grade(grade: String) -> void:
	_grade = grade
	_filter(true)


func _filter(reset: bool) -> void:
	var rows := _items if _grade.is_empty() else _items.filter(func(row): return row.rarity == _grade)
	_results = _bar.matching(rows,"limit",["name","code","class_text","rarity"])
	if _mode=="list":
		_sync_counts()
		_tray.show_results(_results)
	var empty := _results.is_empty()
	_shelf.visible = not empty
	_detail.visible = not empty
	_empty.visible = empty
	_back.visible = empty
	if empty:
		_selected = ""
		_index = 0
		_shelf.populate([],"",true)
		_message.text = _words["singles.empty"]
		if _items.is_empty():
			_message.text = _words["single_catalog.no_list" if _mode=="list" else "singles.no_"+_mode]
		_reset.visible = not _items.is_empty()
		_buy.visible = _items.is_empty() and _mode in ["list","sell"]
		return
	var index := 0 if reset else _index_for(_selected)
	if index < 0: index = mini(_index,_results.size()-1)
	var item: Dictionary = _results[index]
	_shelf.populate(_results,item.key,reset)
	_select(index,1 if reset or item.key!=_selected else _detail.count)


func _index_for(key: String) -> int:
	return _results.find_custom(func(row): return row.key == key)


func _pick(key: String) -> void:
	var index := _index_for(key)
	if index < 0: return
	if key!=_selected:
		_shelf.highlight(key)
		_select(index,1)
	if _mode=="list": _order(1)


func _order(amount: int) -> void:
	if _mode=="list":
		_tray.set_amount(_results[_index],0 if _tray.counts.has(_selected) else amount)
	else: order.emit(_selected,amount)


func _selection_changed() -> void:
	_sync_counts()
	_shelf.update_quantities()
	if not _results.is_empty(): _mark()


func _sync_counts() -> void:
	# 清空会影响当前搜索范围外的卡，重新筛选时也从清单读取数量。
	for row: Dictionary in _results:
		row.picked = _tray.counts.get(row.key,0)


func _mark() -> void:
	var picked: int = _tray.counts.get(_selected,0)
	_detail.mark_listed(picked,mini(_results[_index].available,_tray.remaining+picked))


func show_code(code: int) -> void:
	var key := str(code)
	if _index_for(key) < 0: _clear()
	var index := _index_for(key)
	if index < 0: return
	_shelf.highlight(key)
	_select(index,1)
	if _mode == "list" and not _tray.counts.has(key): _tray.set_amount(_results[index],1)
	_shelf.reveal(key)


func _select(index: int, amount: int) -> void:
	_index = index
	var item: Dictionary = _results[index]
	_selected = item.key
	_detail.present(item,_cards[item.code],amount)
	if _mode=="list": _mark()
