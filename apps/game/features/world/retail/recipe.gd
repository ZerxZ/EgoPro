extends VBoxContainer

signal inspect(card: Dictionary)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")

var _grids: Array[GridContainer] = []

func setup(words: Dictionary, item: Dictionary, store: Dictionary) -> void:
	add_theme_constant_override("separation",12)
	var title := Skylight.label(item.name,32,Color.WHITE)
	title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	add_child(title)
	var scroll := ScrollContainer.new()
	scroll.follow_focus = true
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	Skylight.fill(scroll,true)
	add_child(scroll)
	var list := Skylight.column(scroll,12)
	Skylight.fill(list)
	for zone in ["main","extra"]:
		if store[zone].is_empty(): continue
		list.add_child(Skylight.label(words["retail."+zone].format(item),24,Palette.gold()))
		var grid := GridContainer.new()
		list.add_child(grid)
		_grids.append(grid)
		for entry in store[zone]:
			_add_card(grid,entry)
	_grids[0].get_child(0).grab_focus.call_deferred()

func _add_card(grid: GridContainer, entry: Dictionary) -> void:
	var btn := Button.new()
	btn.name = "Card_"+str(grid.get_child_count())
	btn.accessibility_name = entry.card.name
	btn.pressed.connect(inspect.emit.bind(entry.card))
	btn.custom_minimum_size.y = 82
	btn.size_flags_horizontal = SIZE_EXPAND_FILL
	btn.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	for state in ["normal","hover","pressed","focus"]:
		btn.add_theme_stylebox_override(state,Skylight.panel(Palette.night() if state == "normal" else Color("18507b"),6))
	grid.add_child(btn)
	var row := Skylight.row(btn,12)
	row.mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED
	row.set_anchors_and_offsets_preset(PRESET_FULL_RECT,PRESET_MODE_MINSIZE,8)
	var art := TextureRect.new()
	art.custom_minimum_size.x = 62
	art.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	art.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	art.texture = load(entry.card.art)
	row.add_child(art)
	var caption := Skylight.label(entry.card.name,20,Color.WHITE)
	caption.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Skylight.fill(caption)
	row.add_child(caption)
	row.add_child(Skylight.label("×"+str(entry.count),21,Palette.gold()))

func layout(tall: bool) -> void:
	for grid in _grids: grid.columns = 2 if tall else 3
