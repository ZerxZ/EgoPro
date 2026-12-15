extends "virtual_card_grid.gd"

signal created(slot: Button)

const Slot = preload("slot.gd")
var _selected := 0
var _counts := {}
var _favorites := PackedInt32Array()

func _create(card: Dictionary) -> Button:
	var tile := Slot.new()
	tile.setup(card,"pool","Pool_"+str(card.id))
	add_child(tile)
	created.emit(tile)
	return tile

func _bind(button: Button, card: Dictionary) -> void:
	var tile := button as Slot
	if not tile.visible or not is_same(tile.data,card):
		tile.name = "Pool_"+str(card.id)
		tile.show_card(card)
	tile.list_mode(_list_mode)
	_mark(tile)

func card(id: int) -> Dictionary:
	var tile := _cells.get(id) as Slot
	return tile.data if tile and visible else {}

func showing(results: Results) -> bool:
	return _results==results and visible

func focus_visible(code: int) -> bool:
	if not is_visible_in_tree() or not _cell.y: return false
	var previous := _cells.get(code) as Slot
	var top := _scroll.scroll_vertical
	if previous and previous.position.y>=top and previous.position.y+_cell.y<=top+_scroll.size.y:
		previous.grab_focus()
		return true
	return _focus_index(top_index())

func navigate(tile: Button, key: Key) -> bool:
	var index := roundi(tile.position.y/(_cell.y+_gap.y))*_columns+roundi(tile.position.x/(_cell.x+_gap.x))
	match key:
		KEY_LEFT: index -= 1
		KEY_RIGHT: index += 1
		KEY_UP: index -= _columns
		KEY_DOWN:
			index += _columns
			if index-index%_columns<_count(): index = mini(index,_count()-1)
		_: return false
	return _focus_index(index)

func _focus_index(index: int) -> bool:
	if index<0 or index>=_count(): return false
	var row := row_offset(index)
	if row<_scroll.scroll_vertical: _scroll.scroll_vertical = row
	elif row+_cell.y>_scroll.scroll_vertical+_scroll.size.y:
		_scroll.scroll_vertical = ceili(row+_cell.y-_scroll.size.y)
	var entry := _results.at(index) if _results else _cards[index]
	if entry.is_empty() or not _cells.has(entry.id): return false
	_cells[entry.id].grab_focus()
	return true

func refresh_limits() -> void:
	for tile: Slot in _cells.values(): tile.refresh_limit()

func mark(code: int, counts: Dictionary, favorites: PackedInt32Array) -> void:
	_selected = code
	_counts = counts
	_favorites = favorites
	for tile: Slot in _cells.values(): _mark(tile)

func _mark(tile: Slot) -> void:
	var id: int = tile.data.id
	tile.mark(id==_selected,_counts.get(id,0),_favorites.has(id))
