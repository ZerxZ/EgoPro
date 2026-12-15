extends PanelContainer

signal inspected(card: Dictionary)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const CardTile := preload("res://features/decks/practice/card_tile.gd")
const SECTIONS := ["hand", "main", "extra"]

@onready var _tabs: HBoxContainer = $Stack/Tabs
@onready var _scroll: ScrollContainer = $Stack/Scroll
@onready var _grid: GridContainer = $Stack/Scroll/Cards
var _catalog: Dictionary
var _section := ""
var _tall := false
var _selection: Dictionary = {}
var _positions: Dictionary = {}


func setup(model: Dictionary) -> void:
	var surface := Skylight.panel(Color(Palette.night(),0.93), 12)
	surface.set_content_margin_all(18)
	add_theme_stylebox_override("panel", surface)
	_catalog = model
	for key in SECTIONS:
		var label: String = model.text["practice." + key]
		var tab := Skylight.button(label.format({"count": model[key].size()}))
		tab.name = key.capitalize() + "Tab"
		tab.disabled = model[key].is_empty()
		tab.pressed.connect(_open.bind(key))
		Skylight.fill(tab)
		_tabs.add_child(tab)
	_scroll.resized.connect(_resize_tiles)
	for key in SECTIONS:
		if not model[key].is_empty():
			_open(key)
			_grid.get_child(0).grab_focus.call_deferred()
			break


func set_portrait(tall: bool) -> void:
	_tall = tall
	_resize_tiles()


func refresh_story_cards(model: Dictionary) -> void:
	var previous: Array = _catalog[_section]
	_catalog = model
	var selected: int = _selection.get(_section,0)
	for i in previous.size():
		if not previous[i].get("missing",false) or model[_section][i].get("missing",false): continue
		_grid.get_child(i).restore_card(model[_section][i])
		if i==selected: inspected.emit(model[_section][i])


func refresh_style() -> void:
	for tile in _grid.get_children():
		tile.refresh_style()


func _open(section: String) -> void:
	if section == _section or _catalog[section].is_empty(): return
	if not _section.is_empty():
		_positions[_section] = _scroll.scroll_vertical
	_section = section
	_tint_tabs()
	for previous in _grid.get_children():
		_grid.remove_child(previous)
		previous.queue_free()
	var cards: Array = _catalog[section]
	for index in cards.size():
		var tile := CardTile.new()
		tile.name = "Card_%d" % index
		_grid.add_child(tile)
		tile.setup(cards[index], section == "main")
		tile.pressed.connect(_inspect.bind(index))
	_resize_tiles()
	_inspect(_selection.get(section, 0))
	# 新页签的卡片会改变滚动范围，等容器排完版再恢复位置。
	await get_tree().process_frame
	if section == _section:
		_scroll.scroll_vertical = _positions.get(section, 0)


func _inspect(index: int) -> void:
	var old: int = _selection.get(_section, 0)
	_grid.get_child(old).set_selected(false)
	_selection[_section] = index
	_grid.get_child(index).set_selected(true)
	inspected.emit(_catalog[_section][index])


func _resize_tiles() -> void:
	var count := _grid.get_child_count()
	if count == 0: return
	var columns := mini(count, 3 if _tall else 5)
	var gap := _grid.get_theme_constant("v_separation")
	var height: float
	if _section == "main" or count > 5:
		columns = clampi(floori(_scroll.size.x / 142.0), 4, 8)
		var width := (_scroll.size.x - 16 - gap * (columns - 1)) / columns
		height = floorf(width / 0.72)
	else:
		if _tall and count == 4: columns = 2
		var rows := ceili(float(count) / columns)
		height = floorf((_scroll.size.y - gap * (rows - 1) - 3) / rows)
	_grid.columns = columns
	for tile in _grid.get_children():
		tile.custom_minimum_size = Vector2(0, maxf(120, height))


func _tint_tabs() -> void:
	for i in SECTIONS.size():
		var selected: bool = SECTIONS[i] == _section
		var button := _tabs.get_child(i) as Button
		var base := Skylight.panel(Palette.glow() if selected else Palette.deep(), 5)
		base.skew.x = -0.10
		base.border_width_bottom = 2
		base.border_color = base.bg_color.darkened(0.23) if selected else Color(Palette.glow(),0.42)
		button.add_theme_stylebox_override("normal", base)
		var hover: StyleBoxFlat = base.duplicate()
		hover.bg_color = hover.bg_color.lightened(0.10)
		button.add_theme_stylebox_override("hover", hover)
		button.add_theme_stylebox_override("pressed", base)
		button.add_theme_stylebox_override("hover_pressed", hover)
		var fg := Palette.night() if selected else Color.WHITE
		for key in ["font_color", "font_focus_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color"]:
			button.add_theme_color_override(key, fg)
