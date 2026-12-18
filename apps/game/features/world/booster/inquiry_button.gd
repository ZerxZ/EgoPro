extends Button

## 只在顾客开口或已有便签时出现。按钮不负责交易，具体买卖仍走柜台确认页。
signal remember(buyer: String, code: int)
signal locate(action: String, code: int, slot: int)
signal dismissed
signal inspect(card: Dictionary)

const PanelView := preload("inquiry_panel.gd")
const Style := preload("counter_style.gd")

var _words: Dictionary
var _root: Control
var _note: Dictionary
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
	_note = store.get("inquiry",{})
	visible = not _note.is_empty()
	if not visible: return
	_note.card = store.cards[_note.code]
	text = _note.label
	tooltip_text = _note.buyer + "   " + _note.card.name
	Style.paint(self,_note.action == "ask")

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
	_panel.inspect.connect(inspect.emit)
	_panel.setup({"text":_words,"store":{"inquiry":_note}},transition)

func close() -> bool:
	if not _panel: return false
	_panel.hide()
	_panel.queue_free()
	_panel = null
	_root.modulate.a = 1.0
	_root.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_INHERITED
	_root.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_INHERITED
	grab_focus()
	return true

func dismiss() -> bool:
	if not close(): return false
	dismissed.emit()
	return true

func _choose(action: String) -> void:
	if not close(): return
	if action == "ask":
		remember.emit(_note.id,_note.code)
	else:
		locate.emit(action,_note.code,_note.slot)
