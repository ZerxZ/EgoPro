extends ColorRect

## 只改临时副本。保存交给宿主处理，写入失败时保留编辑器与撤销记录。
signal closed
signal apply_design(data: Dictionary)

const Palette := preload("res://generated/egogui/palette.gd")
const Style := preload("res://generated/egogui/skin.gd")
const Decor := preload("room_decor.gd")
const Shelf := preload("room_shelf.gd")
const MAX_ITEMS := 8
const DEFAULT := {"title":"","layout":"","light":"natural","items":[]}
var _draft: Dictionary
var _history: Array[Dictionary] = []
var _selection := -1
var _words: Dictionary
var _room: String
var _prints: Dictionary
var _memories: Dictionary
var _evening: bool
var _shelf := Shelf.new()
var _undo: Button
var _help: Label
var _piece: Label
var _size := HSlider.new()
var _front: Button
var _previous: Button
var _next: Button
var _controls: HBoxContainer
var _sliding := false
var _typing := false

func setup(model: Dictionary) -> void:
	color = Color(Palette.night(),.91)
	_words = model.text
	_evening = model.district.next.is_empty()
	var home: Dictionary = model.district.home
	_room = home.room
	_prints = home.prints
	_memories = home.get("memories",{})
	_draft = home.designs.get(_room,DEFAULT).duplicate(true)
	var caption := Style.label(_words["decor.edit"]+"    /    "+_words["flat."+_room],31,Color.WHITE)
	caption.add_theme_font_override("font",get_tree().root.get_meta("card_emphasis"))
	Style.fill(caption)
	%Header.add_child(caption)
	_undo = _button(%Header,"decor.undo",_revert)
	_button(%Header,"decor.restore",_clear)
	var cancel := _button(%Header,"common.cancel",closed.emit)
	_button(%Header,"decor.save",_save,true)
	_shelf.setup(%Shelf,_words,_room,home,_change,_add)
	_shelf.title.text_changed.connect(_rename)
	_shelf.title.focus_exited.connect(func(): _typing = false)
	_shelf.title.text_submitted.connect(func(_value: String): _shelf.title.release_focus())
	%Canvas.picked.connect(_pick)
	%Canvas.moving.connect(_remember)
	_build_tools()
	_refresh()
	cancel.grab_focus.call_deferred()

func _button(parent: Control, key: String, action: Callable, strong := false) -> Button:
	var button := Style.button(_words[key],strong)
	button.name = key.get_slice(".",1).capitalize()
	button.pressed.connect(action)
	parent.add_child(button)
	return button

func _build_tools() -> void:
	_help = Style.label("",23,Color.WHITE)
	%Tools.add_child(_help)
	_help.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_help.custom_minimum_size.y = 62
	Style.fill(_help)
	_controls = Style.row(%Tools,12)
	Style.fill(_controls)
	_previous = _button(_controls,"decor.previous",_cycle.bind(-1))
	_piece = Style.label("",23,Color.WHITE)
	_piece.custom_minimum_size.x = 116
	_piece.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_controls.add_child(_piece)
	_next = _button(_controls,"decor.next",_cycle.bind(1))
	_previous.text = "‹"
	_next.text = "›"
	_previous.add_theme_font_size_override("font_size",32)
	_next.add_theme_font_size_override("font_size",32)
	_previous.accessibility_name = _words["decor.previous"]
	_next.accessibility_name = _words["decor.next"]
	_controls.add_child(Style.label(_words["decor.size"],22,Color.WHITE))
	_scale_button("−",-20)
	_size.min_value = 90
	_size.max_value = 400
	_size.step = 5
	_size.custom_minimum_size = Vector2(115,56)
	_size.accessibility_name = _words["decor.size"]
	Style.fill(_size)
	_controls.add_child(_size)
	_scale_button("+",20)
	_size.drag_started.connect(func():
		if not _sliding: _remember()
		_sliding = true)
	_size.drag_ended.connect(func(_changed: bool): _sliding = false)
	_size.value_changed.connect(func(value: float):
		if not _sliding: _remember()
		%Canvas.resize_piece(int(value)))
	_front = _button(_controls,"decor.move",_raise_piece)
	_button(_controls,"decor.remove",_remove)

func _scale_button(symbol: String, delta: int) -> void:
	var change := Style.button(symbol)
	change.accessibility_name = _words["decor.size"]+" "+symbol
	change.add_theme_font_size_override("font_size",28)
	change.pressed.connect(func(): _size.value += delta)
	_controls.add_child(change)

func _pick(index: int) -> void:
	_selection = index
	%Canvas.select(index)
	_controls.visible = index >= 0
	_help.visible = index < 0
	_help.text = _words["decor.limit" if _draft.items.size() >= MAX_ITEMS else "decor.help"]
	if index < 0: return
	var piece: Dictionary = _draft.items[index]
	_piece.text = _words["decor.framed"] if _prints.has(piece.id) else _words["decor."+piece.id]
	_size.set_value_no_signal(piece["size"])
	_front.disabled = index == _draft.items.size()-1
	_previous.disabled = _draft.items.size() <= 1
	_next.disabled = _previous.disabled

func _refresh() -> void:
	_shelf.refresh(_room,_draft,MAX_ITEMS)
	%Canvas.preview(_room,_draft,_evening)
	_pick(_selection)
	_undo.disabled = _history.is_empty()

func _remember() -> void:
	_typing = false
	if _history.size() >= 32: _history.pop_front()
	_history.append({"design":_draft.duplicate(true),"index":_selection})
	_undo.disabled = false

func _revert() -> void:
	# 无位移的点击和拖条到原值不占一次撤销。
	while not _history.is_empty() and _history.back().design == _draft:
		_history.pop_back()
	if _history.is_empty():
		_undo.disabled = true
		return
	_typing = false
	var record: Dictionary = _history.pop_back()
	_draft = record.design
	_selection = record.index
	_refresh()

func _rename(value: String) -> void:
	if not _typing: _remember()
	_typing = true
	_draft.title = value

func _clear() -> void:
	_remember()
	_selection = -1
	_draft = DEFAULT.duplicate(true)
	_refresh()

func _change(key: String, value: String) -> void:
	if key == "layout" and value == _room: value = ""
	if _draft[key] == value: return
	_remember()
	_draft[key] = value
	_refresh()

func _add(id: String) -> void:
	if _draft.items.size() >= MAX_ITEMS: return
	_remember()
	_selection = _draft.items.size()
	var item := {"id":id,"x":500+(_selection%3-1)*100,"y":655+(_selection%2)*65,"size":Decor.START_SIZE.get(id,265)}
	if _prints.has(id):
		item.art = _prints[id].art
		item.y = 264
	elif _memories.has(id):
		item.memory = _memories[id]
		# 默认沿两侧挂放，给窗景和同室人物留出中间的位置。
		_hang(item)
	_draft.items.append(item)
	_refresh()

func _hang(item: Dictionary) -> void:
	var frame := Vector2(16,9)
	var best: Dictionary
	var least := INF
	for slot in MAX_ITEMS:
		item["size"] = 175 if slot < 4 else 135
		item.x = [355,645,355,645,455,545,455,545][slot]
		item.y = 542 if slot%4 >= 2 else 330
		var rect := Decor.bounds_on(item,frame)
		var overlap := 0.0
		for placed: Dictionary in _draft.items:
			overlap += rect.intersection(Decor.bounds_on(placed,frame)).get_area()
		if overlap == 0: return
		if overlap < least:
			best = item.duplicate()
			least = overlap
	item.merge(best,true)

func _cycle(step: int) -> void:
	_pick(posmod(_selection+step,_draft.items.size()))

func _remove() -> void:
	_remember()
	_draft.items.remove_at(_selection)
	_selection = mini(_selection,_draft.items.size()-1)
	_refresh()

func _raise_piece() -> void:
	_remember()
	_draft.items.append(_draft.items.pop_at(_selection))
	_selection = _draft.items.size()-1
	_refresh()

func _save() -> void:
	var payload := _draft.duplicate(true)
	payload.id = _room
	payload.title = _shelf.title.text
	for item: Dictionary in payload.items:
		item.erase("art")
		item.erase("memory")
	apply_design.emit(payload)
