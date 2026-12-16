extends HBoxContainer

## 宽屏在三栏和双栏间切换。竖屏保留总览，也可放大任一栏。
const Ui = preload("res://generated/egogui/decks/editor_style.gd")

var split := false
var _page := ""
var _tall := false
var _selection: Control
var _board: Control
var _pool: Control
var _tabs := {}
var _words: Dictionary

func setup(words: Dictionary, selection: Control, board: Control, pool: Control) -> void:
	_words = words
	_selection = selection
	_board = board
	_pool = pool
	add_theme_constant_override("separation",5)
	for key: String in ["split","deck","pool"]:
		var button := Ui.button(self,"View_"+key,words["workshop.view_"+key])
		button.custom_minimum_size.x = 75
		button.pressed.connect(_switch.bind(key))
		_tabs[key] = button

func _switch(key: String) -> void:
	_page = key if _page!=key else ""
	fit(_tall)

func fit(portrait: bool) -> void:
	if portrait!=_tall: _page = ""
	_tall = portrait
	split = _page=="split"
	_tabs.split.visible = not portrait
	_tabs.split.text = _words["workshop.view_full" if split else "workshop.view_split"]
	for key in ["deck","pool"]:
		_tabs[key].visible = portrait
		Ui.select(_tabs[key],_page==key)
	_selection.visible = not split
	_board.visible = _page!="pool"
	_pool.visible = _page!="deck"
	_pool.fit(split)
	_selection.fit(portrait)
	_board.fit(portrait or split)
	_selection.size_flags_stretch_ratio = (0.47 if _page.is_empty() else 0.22) if portrait else 0.86
	_board.size_flags_stretch_ratio = 1.16 if portrait else 1.55
	_pool.size_flags_stretch_ratio = 1.0 if portrait or split else 1.05

func show_pool() -> void:
	if _page=="deck": _switch("pool")

func current_page() -> String:
	return _page

func restore_page(page: String) -> void:
	if page in (["deck","pool"] if _tall else ["split"]):
		_page = page
		fit(_tall)

func show_search() -> void:
	show_pool()
	_pool.focus_search()
