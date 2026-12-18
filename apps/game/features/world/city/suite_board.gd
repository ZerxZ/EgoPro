extends PanelContainer

## 统一读取当日房态和昨夜实收。选中房号只切换本地预览。
signal selected(room: Dictionary)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const HOME := preload("res://generated/starcity/art/icons/home.svg")

var _grid := GridContainer.new()
var _group := ButtonGroup.new()

func setup(words: Dictionary, housing: Dictionary, residents: Dictionary) -> void:
	name = "SuiteBoard"
	var style := Skylight.panel(Color(Palette.deep(),0.97),14)
	style.border_width_top = 4
	style.border_color = Palette.glow()
	add_theme_stylebox_override("panel",style)
	var column := Skylight.column(Skylight.pad(self,18,14),10)
	var title := Skylight.row(column,10)
	var icon := TextureRect.new()
	icon.texture = HOME
	icon.modulate = Palette.glow()
	icon.stretch_mode = TextureRect.STRETCH_KEEP_CENTERED
	title.add_child(icon)
	var place := Skylight.label(words["district.apartment"],30,Color.WHITE)
	Skylight.fill(place)
	title.add_child(place)
	title.add_child(Skylight.label(words["housing.occupied"].format(housing),21,Palette.glow()))
	var income := Skylight.row(column,10)
	for key in ["tonight","yesterday","collected"]:
		var number := Skylight.column(income,0)
		Skylight.fill(number)
		number.add_child(Skylight.label(words["housing."+key],18,Palette.glow()))
		var amount := Skylight.label(str(housing[key]),30,Palette.gold() if key == "tonight" else Color.WHITE)
		amount.add_theme_font_override("font",get_tree().root.get_meta("card_emphasis"))
		number.add_child(amount)
	_grid.add_theme_constant_override("h_separation",10)
	_grid.add_theme_constant_override("v_separation",10)
	Skylight.fill(_grid,true)
	column.add_child(_grid)
	for room: Dictionary in housing.rooms:
		var person: Dictionary = residents.get(room.tenant,{})
		var button := _tile(words,room,person)
		_grid.add_child(button)
		button.button_pressed = room.suite == housing.selected
		button.pressed.connect(selected.emit.bind(room))
	resized.connect(_arrange)
	_arrange()
	var note := "housing.expiring" if housing.expiring else "housing.stay"
	column.add_child(Skylight.label(words[note].format(housing),19,Palette.gold() if housing.expiring else Palette.glow()))
	if not housing.receipts.is_empty():
		var history := HFlowContainer.new()
		history.add_theme_constant_override("h_separation",12)
		column.add_child(history)
		history.add_child(Skylight.label(words["housing.receipts"],18,Palette.glow()))
		for receipt: Dictionary in housing.receipts:
			var entry: String = words["housing.receipt"].format(receipt)
			if receipt.expired: entry += words["housing.expired"]
			history.add_child(Skylight.label(entry,18,Palette.gold() if receipt.expired else Color.WHITE))

func _arrange() -> void:
	_grid.columns = 4 if size.x >= 750 else 2

func _tile(words: Dictionary, room: Dictionary, person: Dictionary) -> Button:
	var button := Button.new()
	button.name = "Suite_"+str(room.suite)
	button.toggle_mode = true
	button.button_group = _group
	button.disabled = room.owner
	button.custom_minimum_size.y = 76
	button.mouse_default_cursor_shape = CURSOR_ARROW if room.owner else CURSOR_POINTING_HAND
	Skylight.fill(button)
	Skylight.fill(button,true)
	var occupied := not person.is_empty()
	var tone := Palette.gold() if room.can_renew else Palette.glow()
	var content := Skylight.pad(button,10,4)
	content.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	content.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	var row := Skylight.row(content,4)
	var info := Skylight.column(row,0)
	info.alignment = BoxContainer.ALIGNMENT_CENTER
	Skylight.fill(info)
	var number := Skylight.label(str(room.suite),26,Color.WHITE)
	number.add_theme_font_override("font",get_tree().root.get_meta("card_emphasis"))
	info.add_child(number)
	var caption: String = words["housing.owner" if room.owner else "housing.vacant"]
	if occupied:
		caption = person.name
		if room.can_renew: caption += words["housing.soon"].format(room)
		row.add_child(photo(person.portrait,54))
	var status := Skylight.label(caption,18,tone)
	status.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	info.add_child(status)
	button.accessibility_name = words["housing.room"].format(room)+"  "+caption
	button.tooltip_text = button.accessibility_name
	for state in ["normal","hover","pressed","hover_pressed","disabled"]:
		var selected_now: bool = state.contains("pressed")
		var color := Palette.deep().lerp(Palette.glow(),0.14 if occupied else 0.065)
		if selected_now: color = Palette.deep().lerp(Palette.primary(),0.25)
		if state == "disabled": color = Color(Palette.night(),0.50)
		var face := Skylight.panel(color,8)
		face.border_color = Palette.gold() if selected_now else Color(tone,0.8 if state == "hover" else 0.25)
		face.set_border_width_all(3 if selected_now else 1)
		if occupied: face.border_width_left = 5
		button.add_theme_stylebox_override(state,face)
	var ring := Palette.ring()
	ring.skew = Vector2.ZERO
	ring.border_color = Palette.glow()
	button.add_theme_stylebox_override("focus",ring)
	return button

static func photo(path: String, side: int) -> TextureRect:
	var tile := TextureRect.new()
	var crop := AtlasTexture.new()
	crop.atlas = load(path)
	var dimensions := crop.atlas.get_size()
	var span := minf(dimensions.x,dimensions.y*0.42)
	crop.region = Rect2((dimensions.x-span)*0.5,0,span,span)
	tile.texture = crop
	tile.custom_minimum_size = Vector2(side,side)
	tile.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	tile.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	tile.mouse_filter = Control.MOUSE_FILTER_IGNORE
	return tile
