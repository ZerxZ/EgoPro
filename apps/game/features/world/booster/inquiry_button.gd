extends Button

## 只在顾客开口或已有求购便签时出现。按钮不负责交易，具体买卖仍走柜台确认页。
signal remember(buyer: String, code: int)
signal abandon(buyer: String)
signal locate(action: String, code: int, slot: int, buyer: String)
signal dismissed
signal inspect(card: Dictionary)

const PanelView := preload("inquiry_panel.gd")
const Style := preload("counter_style.gd")

var _words: Dictionary
var _root: Control
var _items: Array = []
var _selected := ""
var _reopen := false
var _panel: PanelView

func setup(words: Dictionary, content: Control) -> void:
	name = "OpenInquiry"
	_words = words
	_root = content
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	custom_minimum_size = Vector2(158,58)
	add_theme_font_size_override("font_size",22)
	pressed.connect(open)

func present(store: Dictionary) -> void:
	_items = []
	var source: Array = store.get("inquiries",[])
	if source.is_empty():
		var single: Dictionary = store.get("inquiry",{})
		if not single.is_empty(): source = [single]
	for raw: Dictionary in source:
		var entry := raw.duplicate()
		entry.card = store.cards[entry.code]
		_items.append(entry)
	visible = not _items.is_empty()
	if not visible:
		close()
		return
	var preferred := str(store.get("selected_inquiry",""))
	if not _has_buyer(_selected):
		_selected = preferred if _has_buyer(preferred) else str(store.get("inquiry",{}).get("id",""))
		if not _has_buyer(_selected): _selected = str(_items[0].id)
	var arrivals: Dictionary = store.get("arrivals",{})
	var arrived_count := int(arrivals.get("arrived",0))
	var recorded_count := int(arrivals.get("recorded",0))
	var unrecorded_count := int(arrivals.get("unrecorded",0))
	if arrived_count > 0:
		text = _words["inquiry.arrived_count"].format({"count":arrived_count}) if arrived_count > 1 else _words["inquiry.arrived"]
		Style.paint(self,false,true)
	elif recorded_count > 0:
		text = _words["inquiry.note_count"].format({"count":recorded_count}) if recorded_count > 1 else _words["inquiry.note"]
		Style.paint(self,false,false)
	elif unrecorded_count > 0:
		text = _words["inquiry.new_count"].format({"count":unrecorded_count}) if unrecorded_count > 1 else _words["inquiry.new"]
		Style.paint(self,true,false)
	else:
		text = _words["inquiry.paid"]
		Style.paint(self,false,false)
	var active := _current_item()
	tooltip_text = str(active.buyer) + "   " + str(active.card.name)

func consume_reopen() -> bool:
	var flag := _reopen
	_reopen = false
	return flag

func open(transition := true) -> void:
	if _panel or not visible: return
	# 保留容器布局，直接从街区进来时展柜仍需完成首帧的最小尺寸计算。
	_root.modulate.a = 0.0
	_root.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_DISABLED
	_root.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	_panel = PanelView.new()
	_root.get_parent().add_child(_panel)
	_panel.closed.connect(dismiss)
	_panel.chosen.connect(_choose)
	_panel.abandoned.connect(_abandon)
	_panel.selected_changed.connect(func(buyer: String): _selected = buyer)
	_panel.inspect.connect(inspect.emit)
	_panel.setup({"text":_words,"selected":_selected,"store":{"inquiry":_current_item(),"inquiries":_items}},transition)

func close() -> bool:
	if not _panel: return false
	_panel.hide()
	_panel.queue_free()
	_panel = null
	_root.modulate.a = 1.0
	_root.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_INHERITED
	_root.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_INHERITED
	if visible: grab_focus()
	return true

func dismiss() -> bool:
	_reopen = false
	if not close(): return false
	dismissed.emit()
	return true

func _has_buyer(id: String) -> bool:
	if id.is_empty(): return false
	for entry: Dictionary in _items:
		if str(entry.id) == id: return true
	return false

func _current_item() -> Dictionary:
	for entry: Dictionary in _items:
		if str(entry.id) == _selected: return entry
	return _items[0] if not _items.is_empty() else {}

func _choose(action: String, item: Dictionary) -> void:
	if not close(): return
	if action == "ask":
		_selected = str(item.id)
		_reopen = true
		remember.emit(str(item.id),int(item.code))
	else:
		_reopen = false
		locate.emit(action,int(item.code),int(item.slot),str(item.id))

func _abandon(buyer: String) -> void:
	if not close(): return
	_reopen = true
	abandon.emit(buyer)
