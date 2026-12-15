extends ColorRect

signal closed

const Skylight = preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Choice = preload("res://features/duel/arena/seat_choice.gd")

var _grid: GridContainer
var _scroll: ScrollContainer
var _sheet: PanelContainer
var _source: Choice

func setup(words: Dictionary, seat: String, source: Choice, options: Array) -> void:
	_source = source
	color = Color(Palette.night(),0.84)
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_sheet = PanelContainer.new()
	_sheet.add_theme_stylebox_override("panel", Skylight.sheet())
	add_child(_sheet)
	var body := Skylight.column(Skylight.pad(_sheet,22,22),18)
	var row := Skylight.row(body)
	var title: String = words["arena.pick_deck" if source.item.has("art") else "arena.pick_person"]
	var heading := Skylight.label(title.format({"seat":seat}),29,Palette.ink())
	Skylight.fill(heading)
	row.add_child(heading)
	var cancel := Skylight.button(words["arena.cancel"])
	cancel.name = "CancelPick"
	cancel.pressed.connect(closed.emit)
	row.add_child(cancel)
	_scroll = ScrollContainer.new()
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_scroll.follow_focus = true
	Skylight.fill(_scroll,true)
	body.add_child(_scroll)
	_grid = GridContainer.new()
	_grid.add_theme_constant_override("h_separation",12)
	_grid.add_theme_constant_override("v_separation",12)
	Skylight.fill(_grid)
	_scroll.add_child(_grid)
	for item: Dictionary in options:
		var pick := Choice.new()
		pick.name = ("Pick_" + str(item.id)).validate_node_name()
		var selected: bool = item.id == source.item.id
		pick.configure(item,"",words["arena.selected"] if selected else "",selected)
		pick.pressed.connect(_choose.bind(item))
		Skylight.fill(pick)
		_grid.add_child(pick)
		if selected:
			pick.grab_focus.call_deferred()
	resized.connect(_fit)
	_fit()

func _fit() -> void:
	var narrow := size.x < 1050
	_sheet.size = Vector2(minf(size.x - 56,1340),minf(size.y - 60,1170 if narrow else 755))
	_sheet.position = (size-_sheet.size)*0.5
	_grid.columns = 2 if narrow else 3
	for child: Button in _grid.get_children():
		child.custom_minimum_size.y = 236 if narrow else 199

func _choose(item: Dictionary) -> void:
	_source.select(item)
	closed.emit()

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
		if not _sheet.get_rect().has_point(event.position):
			accept_event()
			closed.emit()
