extends Control
## ScrollContainer 仍负责滚动、焦点和滚动条。只为可见卡片及上下各一行创建卡位。

signal created(slot: Button)

const Slot = preload("slot.gd")
const GAP := Vector2(2,4)
var _scroll: ScrollContainer
var _cards: Array[Dictionary] = []
var _cells: Dictionary[int,Slot] = {}
var _spare: Array[Slot] = []
var _columns := 1
var _cell := Vector2.ZERO
var _list_mode := false
var _first := -1
var _selected := 0
var _counts := {}
var _favorites := PackedInt32Array()

func setup(scroll: ScrollContainer) -> void:
	_scroll = scroll
	mouse_filter = MOUSE_FILTER_PASS
	size_flags_horizontal = SIZE_EXPAND_FILL
	scroll.add_child(self)
	scroll.get_v_scroll_bar().value_changed.connect(_render)

func fit(columns: int, cell: Vector2, list_mode: bool) -> void:
	_columns = columns
	_cell = cell
	_list_mode = list_mode
	_layout()

func display(cards: Array[Dictionary]) -> void:
	_cards = cards
	visible = not cards.is_empty()
	_layout()

func _layout() -> void:
	if not _cell.x or _scroll.size.x<=16: return
	var lines := ceili(float(_cards.size())/_columns)
	custom_minimum_size.y = maxf(0,lines*(_cell.y+GAP.y)-GAP.y)
	_first = -1
	_render(_scroll.scroll_vertical)

func _render(offset: float) -> void:
	if not _cell.x or _scroll.size.x<=16: return
	var step := _cell+GAP
	var top := clampf(offset,0,maxf(0,custom_minimum_size.y-_scroll.size.y))
	var first := maxi(0,floori(top/step.y)-1)*_columns
	if first==_first: return
	_first = first
	var end := mini(_cards.size(),first+(ceili(_scroll.size.y/step.y)+3)*_columns)
	var shown := {}
	for index in range(first,end): shown[_cards[index].id] = index
	for id: int in _cells.keys():
		if shown.has(id): continue
		var old := _cells[id]
		_cells.erase(id)
		# 复用前释放焦点，防止按键落到刚补入的另一张卡。
		if old.has_focus(): old.release_focus()
		old.hide()
		old.name = "Spare_"+str(old.get_instance_id())
		_spare.append(old)
	for id: int in shown:
		var index: int = shown[id]
		var tile: Slot = _cells.get(id)
		if tile==null:
			if _spare.is_empty():
				tile = Slot.new()
				tile.setup(_cards[index],"pool","Pool_"+str(id))
				add_child(tile)
				created.emit(tile)
			else:
				tile = _spare.pop_back()
				tile.name = "Pool_"+str(id)
				tile.show_card(_cards[index])
			_cells[id] = tile
			_mark(tile)
		elif not is_same(tile.data,_cards[index]):
			# 切表后本地库按页返回新的卡面字典，卡号和焦点仍然不变。
			tile.show_card(_cards[index])
		tile.size = _cell
		tile.position = Vector2(index%_columns,floori(float(index)/_columns))*step
		tile.list_mode(_list_mode)
		tile.show()
		if tile.get_index()!=index-first: move_child(tile,index-first)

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
