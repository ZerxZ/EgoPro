extends "virtual_card_grid.gd"
## 选中状态按卡号记录。行滚出并被复用时，右侧预览仍对应原先选中的卡。

signal picked(card: Dictionary)

const Entry := preload("local_card_row.gd")
var words: Dictionary
var _selected := 0

func _init() -> void:
	name = "LocalResults"
	_gap = Vector2(6,5)

func arrange(grid: bool) -> void:
	var available := maxf(_scroll.size.x-16,1)
	var columns := 1
	if grid: columns = 6 if available>=600 else (4 if available>=372 else 3)
	var width := floorf((available-_gap.x*(columns-1))/columns)
	fit(columns,Vector2(width,Entry.height_for(grid,width)),not grid)

func _create(_card: Dictionary) -> Button:
	var entry := Entry.new()
	add_child(entry)
	entry.build()
	entry.pressed.connect(func(): picked.emit(entry.card))
	return entry

func _bind(button: Button, card: Dictionary) -> void:
	var entry := button as Entry
	if not entry.visible or not is_same(entry.card,card): entry.display(words,card)
	entry.arrange(not _list_mode,_cell.x)
	entry.select(_selected==card.id)

func select(code: int) -> void:
	var old := _cells.get(_selected) as Entry
	if old: old.select(false)
	_selected = code
	var active := _cells.get(code) as Entry
	if active: active.select(true)
