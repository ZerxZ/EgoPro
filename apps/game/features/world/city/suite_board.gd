extends PanelContainer

## 统一读取当日房态和昨夜实收。选中房号只切换本地预览。
signal selected(room: Dictionary)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const HOME := preload("res://generated/starcity/art/icons/home.svg")

var _grid := GridContainer.new()
var _group := ButtonGroup.new()
var _floor_group := ButtonGroup.new()
var _words: Dictionary
var _housing: Dictionary
var _residents: Dictionary
var _active_floor := 2

func setup(words: Dictionary, housing: Dictionary, residents: Dictionary) -> void:
	name = "SuiteBoard"
	_words = words
	_housing = housing
	_residents = residents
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
	var place := Skylight.label(housing.building_name,30,Color.WHITE)
	place.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	place.tooltip_text = place.text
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
		amount.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		amount.tooltip_text = amount.text
		number.add_child(amount)
	_active_floor = _floor_of_selected(housing)
	var floors: Array = housing.get("floors",[])
	if floors.size() > 1:
		var floor_bar := Skylight.row(column,8)
		for item: Dictionary in floors:
			var floor_num: int = int(item.floor)
			var tab := Skylight.button(words["housing.floor_range"].format(item),false)
			tab.name = "Floor_"+str(floor_num)
			tab.toggle_mode = true
			tab.button_group = _floor_group
			tab.custom_minimum_size = Vector2(0,44)
			tab.add_theme_font_size_override("font_size",18)
			for state in ["pressed","hover_pressed"]:
				var active := Skylight.panel(Palette.deep().lerp(Palette.primary(),0.28),8)
				active.border_width_bottom = 3
				active.border_color = Palette.gold()
				tab.add_theme_stylebox_override(state,active)
				tab.add_theme_color_override("font_"+state+"_color",Color.WHITE)
			tab.set_pressed_no_signal(floor_num == _active_floor)
			tab.pressed.connect(_switch_floor.bind(floor_num))
			Skylight.fill(tab)
			floor_bar.add_child(tab)
	_grid.add_theme_constant_override("h_separation",10)
	_grid.add_theme_constant_override("v_separation",10)
	Skylight.fill(_grid,true)
	column.add_child(_grid)
	_render_floor(_active_floor,int(housing.selected))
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
			var short_paid: bool = receipt.paid < receipt.rent
			var entry: String = words["housing.receipt"].format(receipt)
			if short_paid:
				entry = words["rent_accounts.short"].format(receipt.merged({
					"expiry":words["housing.expired"] if receipt.expired else ""}))
			elif receipt.expired:
				entry += words["housing.expired"]
			history.add_child(Skylight.label(entry,18,Palette.gold() if short_paid or receipt.expired else Color.WHITE))

func _floor_of_selected(housing: Dictionary) -> int:
	var sel: int = int(housing.get("selected",0))
	for room: Dictionary in housing.rooms:
		if int(room.suite) == sel:
			return int(room.get("floor",floori(float(sel) / 100.0)))
	return 2

func _switch_floor(floor_num: int) -> void:
	if floor_num == _active_floor: return
	_active_floor = floor_num
	var first_room := {}
	for room: Dictionary in _housing.rooms:
		if int(room.get("floor",floori(float(room.suite) / 100.0))) == floor_num and not room.owner:
			first_room = room
			break
	var target_suite: int = int(first_room.get("suite",0))
	_render_floor(floor_num,target_suite)
	_arrange()
	if not first_room.is_empty():
		selected.emit(first_room)

func _render_floor(floor_num: int, chosen_suite: int) -> void:
	for child in _grid.get_children():
		_grid.remove_child(child)
		child.queue_free()
	var multi_floor: bool = _housing.get("floors",[]).size() > 1
	for room: Dictionary in _housing.rooms:
		if multi_floor and int(room.get("floor",floori(float(room.suite) / 100.0))) != floor_num:
			continue
		var person: Dictionary = _residents.get(room.tenant,{})
		var button := _tile(_words,room,person)
		_grid.add_child(button)
		button.button_pressed = int(room.suite) == chosen_suite
		button.pressed.connect(selected.emit.bind(room))

func _arrange() -> void:
	_grid.columns = 4 if size.x >= 375 else 2
	for image: TextureRect in _grid.find_children("TenantPhoto","TextureRect",true,false):
		image.visible = size.x / _grid.columns >= 160

func _tile(words: Dictionary, room: Dictionary, person: Dictionary) -> Button:
	var button := Button.new()
	button.name = "Suite_"+str(room.suite)
	button.toggle_mode = true
	button.button_group = _group
	button.disabled = room.owner
	button.custom_minimum_size.y = 91
	button.mouse_default_cursor_shape = CURSOR_ARROW if room.owner else CURSOR_POINTING_HAND
	Skylight.fill(button)
	Skylight.fill(button,true)
	var occupied := not person.is_empty()
	var bonus: int = int(room.get("bonus",0))
	var styled: bool = not str(room.get("style","")).is_empty()
	var tone := Palette.gold() if (room.can_renew or (styled and not occupied)) else Palette.glow()
	var content := Skylight.pad(button,10,4)
	content.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	content.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	var row := Skylight.row(content,4)
	var info := Skylight.column(row,0)
	info.alignment = BoxContainer.ALIGNMENT_CENTER
	Skylight.fill(info)
	var heading := Skylight.row(info,6)
	var number := Skylight.label(str(room.suite),26,Color.WHITE)
	number.add_theme_font_override("font",get_tree().root.get_meta("card_emphasis"))
	heading.add_child(number)
	if styled and bonus > 0:
		var tag := Skylight.label(words["renovate.tile_tag"].format({"bonus":bonus}),15,Palette.gold())
		tag.size_flags_vertical = Control.SIZE_SHRINK_CENTER
		heading.add_child(tag)
	var caption: String = words["housing.owner" if room.owner else "housing.vacant"]
	if occupied:
		caption = person.name
		if room.can_renew: caption += words["housing.soon"].format(room)
		if person.portrait:
			var face := photo(person.portrait,54)
			face.name = "TenantPhoto"
			row.add_child(face)
	elif styled:
		caption = words.get("renovate."+str(room.style)+"_name",caption)
	var status := Skylight.label(caption,18,tone)
	status.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	info.add_child(status)
	button.accessibility_name = words["housing.room"].format(room)+"  "+caption
	button.tooltip_text = button.accessibility_name
	for state in ["normal","hover","pressed","hover_pressed","disabled"]:
		var selected_now: bool = state.contains("pressed")
		var color := Palette.deep().lerp(Palette.glow(),0.14 if occupied else (0.11 if styled else 0.065))
		if selected_now: color = Palette.deep().lerp(Palette.primary(),0.25)
		if state == "disabled": color = Color(Palette.night(),0.50)
		var face := Skylight.panel(color,8)
		face.border_color = Palette.gold() if selected_now else Color(tone,0.8 if state == "hover" else (0.5 if styled else 0.25))
		face.set_border_width_all(3 if selected_now else 1)
		if occupied: face.border_width_left = 5
		elif styled and not selected_now: face.border_width_top = 3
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
