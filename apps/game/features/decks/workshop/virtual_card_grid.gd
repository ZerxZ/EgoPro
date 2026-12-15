@abstract
extends Control
## 滚动范围始终是全部命中项。只给可见行和相邻的缓冲行分配按钮与缩图。

const Results := preload("local_results.gd")

var _scroll: ScrollContainer
var _columns := 1
var _cell := Vector2.ZERO
var _gap := Vector2(2,4)
var _list_mode := false
var _first := -1
var _cards: Array[Dictionary] = []
var _results: Results
var _cells: Dictionary[int,Button] = {}
var _spare: Array[Button] = []

@abstract func _create(card: Dictionary) -> Button
@abstract func _bind(button: Button, card: Dictionary) -> void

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
	_results = null
	_cards = cards
	visible = not cards.is_empty()
	_layout()

func display_results(results: Results) -> void:
	_cards = []
	_results = results
	visible = results.total>0
	_layout()

func top_index() -> int:
	return floori(_scroll.scroll_vertical/(_cell.y+_gap.y))*_columns

func row_offset(index: int) -> int:
	return floori(float(index)/_columns)*int(_cell.y+_gap.y)

func _count() -> int:
	return _results.total if _results else _cards.size()

func _layout() -> void:
	if not _cell.x or _scroll.size.x<=16: return
	var lines := ceili(float(_count())/_columns)
	custom_minimum_size.y = maxf(0,lines*(_cell.y+_gap.y)-_gap.y)
	_first = -1
	_render(_scroll.scroll_vertical)

func _render(offset: float) -> void:
	if not _cell.x or _scroll.size.x<=16: return
	var step := _cell+_gap
	var top := clampf(offset,0,maxf(0,custom_minimum_size.y-_scroll.size.y))
	var first := maxi(0,floori(top/step.y)-1)*_columns
	if first==_first: return
	var reflow := _first<0
	_first = first
	var end := mini(_count(),first+(ceili(_scroll.size.y/step.y)+3)*_columns)
	if _results: _results.keep(first,end)
	var shown := {}
	for index in range(first,end):
		var card := _results.at(index) if _results else _cards[index]
		if not card.is_empty(): shown[card.id] = index
	for id: int in _cells.keys():
		if shown.has(id): continue
		var old := _cells[id]
		_cells.erase(id)
		if old.has_focus(): old.release_focus()
		old.hide()
		old.name = "Spare_"+str(old.get_instance_id())
		# 按下时滚出视口的按钮不能在松开时激活另一张卡。
		if old.is_pressed(): old.queue_free()
		else: _spare.append(old)
	for id: int in shown:
		var index: int = shown[id]
		var button: Button = _cells.get(id)
		if not button or reflow:
			var card := _results.at(index) if _results else _cards[index]
			if not button:
				button = _create(card) if _spare.is_empty() else _spare.pop_back()
				_cells[id] = button
			_bind(button,card)
			button.size = _cell
			button.position = Vector2(index%_columns,floori(float(index)/_columns))*step
			button.show()
		if button.get_index()!=index-first: move_child(button,index-first)
