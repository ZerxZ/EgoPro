extends VBoxContainer

signal inspect(card: Dictionary)

const Skylight := preload("res://generated/egogui/skin.gd")
const Packet := preload("packet.gd")
var _grid: GridContainer
var _scroll: ScrollContainer
var _cells: Array[Dictionary] = []
var _inventory := false

func setup(words: Dictionary, store: Dictionary, owned_only: bool) -> void:
	add_theme_constant_override("separation",18)
	_inventory = owned_only
	if _inventory:
		var title := Skylight.row(self,18)
		var label := Skylight.label(words["booster.collection"].format(store),28,Color.WHITE)
		Skylight.fill(label)
		title.add_child(label)
		var distinct := 0
		for entry in store.cards:
			if entry.owned > 0: distinct += 1
		var progress := {"distinct":distinct,"available":store.cards.size()}
		title.add_child(Skylight.label(words["booster.progress"].format(progress),23,Skylight.SUN))
		var track := ProgressBar.new()
		track.max_value = store.cards.size()
		track.value = distinct
		track.show_percentage = false
		track.custom_minimum_size.y = 5
		track.add_theme_stylebox_override("background",Skylight.panel(Color("21405a"),2))
		track.add_theme_stylebox_override("fill",Skylight.panel(Skylight.SUN,2))
		add_child(track)
	else:
		var row := Skylight.row(self,18)
		var heading := Skylight.column(row,3)
		Skylight.fill(heading)
		heading.add_child(Skylight.label(words["booster.odds"],23,Color.WHITE))
		for key in ["booster.normal","booster.last"]:
			heading.add_child(Skylight.label(words[key],19,Skylight.FOG))
		for chance in store.odds:
			var col := Skylight.column(row,3)
			col.custom_minimum_size.x = 94
			for value in [chance.rarity,str(chance.regular)+"%",str(chance.last)+"%"]:
				var tag := Skylight.label(value,21,Packet.COLORS[chance.rarity])
				tag.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
				col.add_child(tag)
	_scroll = ScrollContainer.new()
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_scroll.follow_focus = true
	Skylight.fill(_scroll,true)
	add_child(_scroll)
	_grid = GridContainer.new()
	for gap in ["h_separation","v_separation"]: _grid.add_theme_constant_override(gap,16)
	Skylight.fill(_grid)
	_scroll.add_child(_grid)
	_grid.resized.connect(_refresh)
	_scroll.get_v_scroll_bar().value_changed.connect(func(_value): _refresh())
	for entry in store.cards:
		if owned_only and entry.owned == 0: continue
		var cell := tile(entry,true,_inventory)
		cell.name = "Stock_"+str(_cells.size())
		cell.pressed.connect(inspect.emit.bind(entry.card))
		_grid.add_child(cell)
		_cells.append(entry)
	_refresh.call_deferred()

func layout(tall: bool) -> void:
	if _inventory: _grid.columns = 3 if tall else 5
	else: _grid.columns = 4 if tall else 7

func focus_first() -> void:
	if _grid.get_child_count(): _grid.get_child(0).grab_focus()

func _refresh() -> void:
	# 格子保留焦点和滚动位置，纹理只持有可见行和相邻行。
	for i in _cells.size():
		var tile_button: Control = _grid.get_child(i)
		var art: TextureRect = tile_button.get_node("Art")
		var y := tile_button.position.y - _scroll.scroll_vertical
		if y < -tile_button.size.y*2 or y > _scroll.size.y+tile_button.size.y:
			art.texture = null
		elif not art.texture:
			art.texture = load(_cells[i].card.art)

static func tile(entry: Dictionary, catalog := false, large := false) -> Button:
	var accent: Color = Packet.COLORS[entry.rarity]
	var btn := Button.new()
	btn.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	btn.tooltip_text = entry.card.name
	btn.accessibility_name = entry.card.name + " " + entry.rarity
	btn.custom_minimum_size = Vector2(124,202 if catalog else 168)
	if large: btn.custom_minimum_size.y = 330
	Skylight.fill(btn)
	for state in ["normal","focus","hover","pressed"]:
		var panel := Skylight.panel(Color("0a1f34"),8)
		panel.set_border_width_all(2 if state == "normal" else 4)
		panel.border_color = accent if state == "normal" else Color.WHITE
		btn.add_theme_stylebox_override(state,panel)
	var art := TextureRect.new()
	art.name = "Art"
	art.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	art.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	art.texture_filter = TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	art.mouse_filter = MOUSE_FILTER_IGNORE
	if not catalog: art.texture = load(entry.card.art)
	btn.add_child(art)
	art.set_anchors_and_offsets_preset(PRESET_FULL_RECT,PRESET_MODE_MINSIZE,5)
	if catalog:
		art.offset_bottom = -74 if large else -37
		var caption := Skylight.label(entry.card.name,21 if large else 17,Color.WHITE)
		caption.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		if large:
			caption.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
			caption.max_lines_visible = 2
		caption.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		btn.add_child(caption)
		caption.set_anchors_and_offsets_preset(PRESET_BOTTOM_WIDE,PRESET_MODE_MINSIZE,7)
		if large: caption.offset_top = -74
	var badge := Skylight.label(entry.rarity,18,Skylight.INK)
	var ink := Skylight.panel(accent,3)
	ink.content_margin_left = 9
	ink.content_margin_right = 9
	badge.add_theme_stylebox_override("normal",ink)
	btn.add_child(badge)
	badge.position = Vector2(4,4)
	if entry.owned > 0:
		var count := Skylight.label("×"+str(entry.owned),24 if large else 19,Color.WHITE)
		var bg := Skylight.panel(Color("041931e8"),4)
		bg.set_content_margin_all(6)
		count.add_theme_stylebox_override("normal",bg)
		var corner := Skylight.row(art)
		corner.mouse_filter = MOUSE_FILTER_IGNORE
		corner.alignment = BoxContainer.ALIGNMENT_END
		corner.set_anchors_and_offsets_preset(PRESET_FULL_RECT,PRESET_MODE_MINSIZE,4)
		count.size_flags_vertical = SIZE_SHRINK_END
		corner.add_child(count)
	return btn
