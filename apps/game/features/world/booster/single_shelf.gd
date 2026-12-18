extends ScrollContainer
## 只为可见行和上下各一行创建商品。卡号可重复，选择始终按交易条目键。

signal picked(key: String)

const Tile := preload("single_tile.gd")
const Stand := preload("display_stand.gd")
const EDGE := 6
const GAP := 12

var _words: Dictionary
var _items: Array = []
var _selected := ""
var _surface := Control.new()
var _cells: Dictionary = {}
var _display := false
var _first: Dictionary[int,int] = {}
var _columns := 2
var _cell := Vector2.ZERO
var _dragging := false
var _focus_pending := false


func setup(words: Dictionary, display := false) -> void:
	_words = words
	_display = display
	size_flags_horizontal = SIZE_EXPAND_FILL
	size_flags_vertical = SIZE_EXPAND_FILL
	horizontal_scroll_mode = SCROLL_MODE_DISABLED
	follow_focus = true
	scroll_deadzone = 14
	_surface.mouse_filter = MOUSE_FILTER_PASS
	_surface.size_flags_horizontal = SIZE_EXPAND_FILL
	add_child(_surface)
	resized.connect(_layout)
	visibility_changed.connect(_layout)
	get_v_scroll_bar().value_changed.connect(func(_value): _refresh())
	scroll_started.connect(func(): _dragging = true)
	scroll_ended.connect(func(): set_deferred("_dragging",false))


func populate(items: Array, selected_key: String, reset: bool) -> void:
	var focused := ""
	for tile in _cells.values():
		if tile.has_focus(): focused = tile.key
		_surface.remove_child(tile)
		tile.queue_free()
	_cells.clear()
	_items = items
	_selected = selected_key
	_focus_pending = false
	_first.clear()
	for i in items.size():
		var code: int = items[i].code
		if not _first.has(code): _first[code] = i
	if reset: scroll_vertical = 0
	_layout()
	if not reset and not focused.is_empty():
		for tile in _cells.values():
			if tile.key == focused:
				# 刷新报价时保留拖到一半的可视范围，不因恢复焦点而吸附到整行。
				follow_focus = false
				tile.grab_focus()
				follow_focus = true
				break


func highlight(key: String) -> void:
	if _selected == key: return
	for tile in _cells.values():
		if tile.key == _selected or tile.key == key: tile.highlight(tile.key == key)
	_selected = key


func focus_first() -> void:
	if _items.is_empty(): return
	_focus_pending = true
	scroll_vertical = 0
	_layout()


func reveal(key: String) -> void:
	var index := _items.find_custom(func(row): return row.key == key)
	if index < 0: return
	_layout()
	var top := floori(float(index)/_columns)*(_cell.y+GAP)
	if top < scroll_vertical: scroll_vertical = int(top)
	elif top+_cell.y+GAP > scroll_vertical+size.y: scroll_vertical = ceili(top+_cell.y+GAP-size.y)
	_refresh()
	if _cells.has(index): _cells[index].grab_focus()


func update_quantities() -> void:
	for index in _cells:
		_cells[index].quantity(_items[index].picked)


func _layout() -> void:
	if not is_visible_in_tree() or size.x < 80 or size.y < 80: return
	var width := size.x - get_v_scroll_bar().get_combined_minimum_size().x - EDGE*2
	_columns = maxi(1,floori((width+GAP)/145)) if _display else (2 if width >= 564 else 1)
	var rows := maxi(1,roundi(size.y/134.0))
	_cell.x = floorf((width+GAP)/_columns)-GAP
	_cell.y = clampf(_cell.x*1.40+32,215,265) if _display else clampf(floorf(size.y/rows)-GAP,114,142)
	_surface.custom_minimum_size.y = ceili(float(_items.size())/_columns)*(_cell.y+GAP)
	for index in _cells: _place(_cells[index],index)
	_refresh()
	if _focus_pending and _cells.has(0):
		_focus_pending = false
		_cells[0].grab_focus()


func _place(tile: Button, index: int) -> void:
	var at := Vector2(index%_columns,floori(float(index)/_columns))
	tile.position = Vector2.ONE*EDGE + at*(_cell + Vector2.ONE*GAP)
	tile.size = _cell


func _refresh() -> void:
	if not is_visible_in_tree() or _cell.y <= 0: return
	var stride := _cell.y+GAP
	var first := maxi(0,floori(scroll_vertical/stride)-1)*_columns
	var end := mini(_items.size(),(ceili((scroll_vertical+size.y)/stride)+1)*_columns)
	for index in _cells.keys():
		if index >= first and index < end: continue
		var old: Button = _cells[index]
		_surface.remove_child(old)
		old.queue_free()
		_cells.erase(index)
	for index in range(first,end):
		if _cells.has(index): continue
		var item: Dictionary = _items[index]
		var tile: Button = Stand.new() if _display else Tile.new()
		tile.name = "SingleItem_"+str(item.code)+("" if _first[item.code] == index else "_"+str(index))
		_surface.add_child(tile)
		_cells[index] = tile
		_place(tile,index)
		tile.setup(item,_words,item.key == _selected)
		tile.pressed.connect(_pick.bind(tile.key))


func _pick(key: String) -> void:
	if not _dragging: picked.emit(key)
