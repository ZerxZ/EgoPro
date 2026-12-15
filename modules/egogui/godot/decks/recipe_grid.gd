extends ScrollContainer
## 卡盒的序号始终对应当前筛选结果。节点名可保留原始目录序号，打开时不依赖滚动位置。

const Tile := preload("deck_tile.tscn")
const GAP := 16
const EDGE := 8
const TARGET := Vector2(210,195)

var tiles: Dictionary[int,Button] = {}
## 只替换牌盒外观。滚动复用、封面请求和焦点恢复仍由这里统一处理。
var tile_scene: PackedScene = Tile
var _surface := Control.new()
var _entries: Array = []
var _prefix: String
var _cover: Callable
var _present: Callable
var _columns := 1
var _cell := Vector2.ZERO
var _first := -1
var _pending_focus := -1

func setup(prefix: String, cover: Callable, present: Callable) -> void:
	_prefix = prefix
	_cover = cover
	_present = present
	size_flags_horizontal = SIZE_EXPAND_FILL
	size_flags_vertical = SIZE_EXPAND_FILL
	horizontal_scroll_mode = SCROLL_MODE_DISABLED
	follow_focus = true
	_surface.mouse_filter = MOUSE_FILTER_PASS
	_surface.size_flags_horizontal = SIZE_EXPAND_FILL
	add_child(_surface)
	get_v_scroll_bar().value_changed.connect(_render)
	resized.connect(_layout)
	visibility_changed.connect(_layout)

func display(entries: Array, focus_index := -1) -> void:
	for index: int in tiles.keys(): _discard(index)
	_entries = entries
	_pending_focus = focus_index
	_first = -1
	scroll_vertical = 0
	_layout()

func _layout() -> void:
	if not is_visible_in_tree() or size.x<50 or size.y<50: return
	# 始终预留滚动条宽度，避免增删一行时来回改变列数。
	var width := size.x-2*EDGE-get_v_scroll_bar().get_combined_minimum_size().x
	var lines := maxi(1,roundi((size.y-2*EDGE+GAP)/(TARGET.y+GAP)))
	_columns = maxi(1,floori((width+GAP)/(TARGET.x+GAP)) if size.y>size.x else roundi((width+GAP)/(TARGET.x+GAP)))
	_cell.x = floorf((width+GAP)/_columns)-GAP
	# 容纳整行，包括来源栏、牌盒标题和张数。取整后的余量留在末尾。
	_cell.y = maxf(150,floorf((size.y-2*EDGE+GAP)/lines)-GAP)
	var count := ceili(float(_entries.size())/_columns)
	_surface.custom_minimum_size.y = count*(_cell.y+GAP)
	for index: int in tiles:
		if tiles[index].has_focus(): _pending_focus = index
	_first = -1
	_render(scroll_vertical)
	# 容器完成这一轮排版后，滚动条才知道新目录的可滚动范围。
	if _pending_focus>=0 and not get_tree().process_frame.is_connected(_restore_focus):
		get_tree().process_frame.connect(_restore_focus,CONNECT_ONE_SHOT)

func _restore_focus() -> void:
	if _pending_focus<0 or not is_visible_in_tree(): return
	var index := _pending_focus
	_pending_focus = -1
	focus_entry(index)

func focus_entry(index: int) -> void:
	if index<0 or index>=_entries.size() or not is_visible_in_tree(): return
	var top := _top(index)
	if top<scroll_vertical: scroll_vertical = floori(top)
	elif top+_cell.y>scroll_vertical+size.y: scroll_vertical = ceili(top+_cell.y-size.y)
	# 容器要到下一次布局才会移动内容。此处已按行滚动，立即跟随焦点会按旧坐标再滚一次。
	_render(scroll_vertical)
	if tiles.has(index) and not tiles[index].disabled:
		follow_focus = false
		tiles[index].grab_focus()
		follow_focus = true

func _top(index: int) -> float:
	return floorf(float(index)/_columns)*(_cell.y+GAP)+EDGE

## 只创建当前屏和上下各一行。相邻行供手柄顺着焦点继续滚动。
func _render(offset: float) -> void:
	if not _cell.x or not is_visible_in_tree(): return
	var step := _cell.y+GAP
	var top := clampf(offset,0,maxf(0,_surface.custom_minimum_size.y-size.y))
	var first := maxi(0,floori(top/step)-1)*_columns
	if first==_first: return
	_first = first
	var end := mini(_entries.size(),first+(ceili(size.y/step)+3)*_columns)
	for index: int in tiles.keys():
		if index<first or index>=end: _discard(index)
	for index in range(first,end):
		var tile := tiles.get(index) as Button
		if not tile:
			var entry: Dictionary = _entries[index]
			tile = tile_scene.instantiate() as Button
			tile.name = _prefix+str(entry.get("index",index))
			_surface.add_child(tile)
			tiles[index] = tile
			tile.size = _cell
			_present.call(tile,entry,_cards(entry))
		tile.size = _cell
		tile.position = Vector2(EDGE+index%_columns*(_cell.x+GAP),_top(index))
		if tile.get_index()!=index-first: _surface.move_child(tile,index-first)

func _cards(entry: Dictionary) -> Array:
	if entry.has("covers") or not _cover.is_valid(): return entry.get("covers",[])
	var cards := []
	for code: int in entry.get("cover_ids",[]):
		var data: Dictionary = _cover.call(code)
		if data.is_empty() or data.get("unavailable",false): continue
		cards.append(data)
		if cards.size()==3: break
	return cards

func _discard(index: int) -> void:
	var tile := tiles[index]
	tiles.erase(index)
	_surface.remove_child(tile)
	tile.queue_free()
