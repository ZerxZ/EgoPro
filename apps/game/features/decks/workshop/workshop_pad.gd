extends RefCounted
## 肩键跨越可见分栏。只记录卡号和卡位，不能记住会被虚拟列表重新绑定的按钮。

const Slot := preload("slot.gd")
const Keys := preload("editor_keys.gd")
const DIRECTIONS := {
	JOY_BUTTON_DPAD_LEFT: KEY_LEFT, JOY_BUTTON_DPAD_RIGHT: KEY_RIGHT,
	JOY_BUTTON_DPAD_UP: KEY_UP, JOY_BUTTON_DPAD_DOWN: KEY_DOWN,
}

var active := false
var _editor: Control
var _pool: Control
var _board: Control
var _selection: Control
var _header: Control
var _zone := "main"
var _index := 0
var _pool_code := 0

func _init(editor: Control) -> void:
	_editor = editor
	_pool = editor.get_node("%Pool")
	_board = editor.get_node("%Board")
	_selection = editor.get_node("%Selection")
	_header = editor.get_node("%Header")

func update_device(event: InputEvent) -> bool:
	var before := active
	if event is InputEventJoypadMotion:
		if event.axis in [JOY_AXIS_LEFT_X,JOY_AXIS_LEFT_Y] and absf(event.axis_value)>0.55:
			active = true
	elif event.is_pressed():
		active = event is InputEventJoypadButton
	return before!=active

func highlight(slot: Slot) -> void:
	if not active or not slot.is_visible_in_tree() or _editor._blocked(): return
	if slot.zone=="pool":
		_pool_code = slot.data.id
	else:
		_zone = slot.zone
		_index = slot.get_index()
	_editor._select(slot.data.id,slot.zone,false,slot.get_index())

func handle(event: InputEventJoypadButton, focus: Control) -> bool:
	if not event.pressed or focus is LineEdit or focus is TextEdit: return false
	var key := event.button_index
	if key in [JOY_BUTTON_LEFT_SHOULDER,JOY_BUTTON_RIGHT_SHOULDER]:
		return _cross(focus,1 if key==JOY_BUTTON_RIGHT_SHOULDER else -1)
	if key==JOY_BUTTON_Y and focus is not Slot and _editor._code>0:
		_editor._inspect()
		return true
	if focus is not Slot: return false
	if DIRECTIONS.has(key):
		var direction: Key = DIRECTIONS[key]
		if focus.zone=="pool": return _pool.navigate_card(focus,direction)
		return _board.navigate(focus,direction)
	var command := Keys.gamepad(event)
	if command.is_empty(): return false
	if command=="remove" and focus.zone=="pool": command = "decrement"
	if command=="remove":
		_zone = focus.zone
		_index = focus.get_index()
	var before: int = _editor.draft.revision
	_editor._shortcut(command,focus)
	if command=="remove" and before!=_editor.draft.revision:
		# 删除末张时可能连当前分区一起消失。等牌盘重排后再恢复到最近的有效副本。
		_focus_board.call_deferred()
	return true

func _cross(focus: Control, step: int) -> bool:
	var panes: Array[Control] = []
	var index := -1
	for pane: Control in [_selection,_board,_pool,_header]:
		if not pane.is_visible_in_tree(): continue
		if focus and pane.is_ancestor_of(focus): index = panes.size()
		panes.append(pane)
	if panes.is_empty(): return false
	var next := panes[posmod(index+step,panes.size())] if index>=0 else panes[0]
	if next==_board: _focus_board()
	elif next==_pool: _pool.focus_card(_pool_code)
	else:
		var button := next.find_child("Inspect" if next==_selection else "Back",true,false) as Button
		if button and button.is_visible_in_tree(): button.grab_focus()
	return true

func _focus_board() -> void:
	if not active or not _board.is_visible_in_tree() or _editor._blocked(): return
	for zone: String in [_zone,"main","extra","side"]:
		var count: int = _editor.draft[zone].size()
		if count==0: continue
		_board.focus_slot(zone,mini(_index,count-1) if zone==_zone else 0)
		var slot := _editor.get_viewport().gui_get_focus_owner() as Slot
		# 同一按钮可能仍持有焦点，但删除后已显示下一张。
		if slot and (slot.data.id!=_editor._code or slot.get_index()!=_editor._index):
			highlight(slot)
		return
	_board.find_child("SortDeck",true,false).grab_focus()
