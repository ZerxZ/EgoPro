extends Button
## 营业簿为街区和展柜共用的模态窗口，关闭后继续使用原本的筛选和位置。

signal request(verb: String)
signal configured(options: Dictionary)
signal scheduled(options: Dictionary)

const Book := preload("shop_journal.gd")
const Style := preload("counter_style.gd")
const Palette := preload("res://generated/egogui/palette.gd")

var _words: Dictionary
var _root: Control
var _till: Dictionary
var _book: Book

func setup(words: Dictionary, content: Control) -> void:
	name = "OpenJournal"
	_words = words
	_root = content
	icon = preload("res://generated/starcity/art/icons/book-open.svg")
	custom_minimum_size = Vector2(157,58)
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	add_theme_font_size_override("font_size",19)
	add_theme_stylebox_override("focus",Palette.ring())
	pressed.connect(func(): request.emit("shop_journal"))

func update_till(till: Dictionary) -> void:
	_till = till
	text = _words["shop_journal.title"]
	if till.open or till.revenue:
		text += "\n" + _words["shop_journal.auto_amount" if till.open else "shop_journal.amount"].format(till)
	tooltip_text = _words["shop_journal.open" if till.open else "shop_journal.closed"]
	accessibility_name = text+"  "+tooltip_text
	Style.paint(self,till.open)

func present(journal: Dictionary) -> void:
	_till.open = journal.open
	update_till(_till)
	if _book:
		_book.present(journal)
		return
	_root.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_DISABLED
	_root.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	_book = Book.new()
	_root.get_parent().add_child(_book)
	_book.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_book.dismiss.connect(close)
	_book.toggle.connect(func(): request.emit("shop_close" if _till.open else "shop_open"))
	_book.configure.connect(configured.emit)
	_book.scheduled.connect(scheduled.emit)
	_book.setup(_words,journal)

func close() -> bool:
	if not _book: return false
	if _book.close_settings(): return true
	_book.hide()
	_book.queue_free()
	_book = null
	_root.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_INHERITED
	_root.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_INHERITED
	grab_focus()
	return true
