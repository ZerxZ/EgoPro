extends RefCounted

## 对应玩家实际可用的布景、色温与摆件。图片按钮同时提供文字与无障碍名称。
const Style := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const View := preload("room_view.gd")
const Decor := preload("room_decor.gd")
const Memory := preload("room_memory.gd")
var title := LineEdit.new()
var count: Label
var _lights: Dictionary = {}
var _layouts: Dictionary = {}
var _items: Array[Button] = []
var _collection: GridContainer
var _gallery: VBoxContainer
var _frames: Array[Button] = []
var _tabs: Dictionary = {}
var _prints: Dictionary
var _turn: Button
var _page := 0
var _kind := "items"
var _place: Callable
var _words: Dictionary
var _limit := false

func setup(panel: PanelContainer, words: Dictionary, room: String, home: Dictionary, change: Callable, place: Callable) -> void:
	_prints = home.prints
	_place = place
	_words = words
	var beds: Array = home.bedrooms
	panel.add_theme_stylebox_override("panel",Style.sheet())
	var body := Style.column(Style.pad(panel,22,15),8)
	body.add_child(Style.label(words["decor.name"],22,Palette.ink()))
	title.name = "RoomName"
	title.max_length = 10
	title.clear_button_enabled = true
	title.placeholder_text = words["flat."+room]
	title.accessibility_name = words["decor.name"]
	title.custom_minimum_size.y = 56
	title.add_theme_font_size_override("font_size",24)
	var base := _face(false)
	base.content_margin_left = 14
	base.content_margin_right = 12
	title.add_theme_stylebox_override("normal",base)
	title.add_theme_stylebox_override("focus",Palette.ring())
	title.add_theme_color_override("font_color",Palette.ink())
	title.add_theme_color_override("font_placeholder_color",Palette.muted())
	title.add_theme_color_override("caret_color",Palette.ink())
	title.add_theme_color_override("clear_button_color",Palette.ink())
	body.add_child(title)
	body.add_child(Style.label(words["decor.lighting"],22,Palette.ink()))
	var light_row := Style.row(body,8)
	for id: String in Decor.LIGHTS:
		var action := _choice(light_row,words["decor."+id],50,change.bind("light",id))
		action.text = words["decor."+id]
		_lights[id] = action
	if room in beds:
		body.add_child(Style.label(words["decor.layout"],22,Palette.ink()))
		var grid := _grid(body)
		for id: String in beds:
			var option := _choice(grid,words["decor."+id],76,change.bind("layout",id))
			_picture(option,View.picture(id),true)
			_layouts[id] = option
	var head := Style.row(body,8)
	var memories: Dictionary = home.get("memories",{})
	for id in ["items","prints","memories"]:
		if id == "memories" and memories.is_empty(): continue
		_tabs[id] = _choice(head,words["decor."+id],48,_browse.bind(id))
		_tabs[id].name = "Shelf_"+id
		_tabs[id].text = words["decor."+id]
	_turn = _choice(head,words["decor.page"],48,_next_page)
	_turn.custom_minimum_size.x = 84
	_turn.size_flags_horizontal = Control.SIZE_SHRINK_CENTER
	count = Style.label("",20,Palette.muted())
	head.add_child(count)
	_collection = _grid(body)
	for i in 6:
		var action := _choice(_collection,"",94,_pick.bind(i))
		_picture(action,null,false)
		_items.append(action)
	if not memories.is_empty(): _make_gallery(body,memories)
	body.alignment = BoxContainer.ALIGNMENT_CENTER
	_browse("items")

func _make_gallery(body: Control, memories: Dictionary) -> void:
	_gallery = Style.column(body,7)
	var grid := _grid(_gallery)
	grid.columns = 2
	for id: String in memories:
		var title: String = _words["decor."+id]
		var button := _choice(grid,title,82,_place.bind(id))
		button.name = "Add_"+id.get_slice(".",1)
		button.set_meta("id",id)
		_frames.append(button)
		var row := HBoxContainer.new()
		row.alignment = BoxContainer.ALIGNMENT_CENTER
		row.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
		button.add_child(row)
		row.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
		var preview := Memory.create(memories[id])
		preview.custom_minimum_size = Vector2(56,66)
		row.add_child(preview)
		row.add_child(Style.label(title,18,Palette.ink()))
	var hint := Style.label(_words["decor.revisit"],18,Palette.muted())
	hint.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_gallery.add_child(hint)

func _browse(tab: String) -> void:
	_kind = tab
	_page = 0
	_mark(_tabs,_kind)
	_collection.visible = tab != "memories"
	if _gallery: _gallery.visible = tab == "memories"
	if tab == "memories":
		_turn.hide()
		return
	_show_page()

func _next_page() -> void:
	_page = (_page+1) % ceili(_prints.size()/6.0)
	_show_page()

func _show_page() -> void:
	var framed := _kind == "prints"
	var ids := _prints.keys() if framed else Decor.PARTS.keys()
	_turn.visible = framed and ids.size()>6
	_turn.text = "%d/%d ›" % [_page+1,ceili(ids.size()/6.0)]
	for i in _items.size():
		var button := _items[i]
		var at := _page*6+i
		var art := button.get_child(0) as TextureRect
		if at >= ids.size():
			art.texture = null
			button.set_meta("id","")
			button.tooltip_text = ""
		else:
			var id: String = ids[at]
			button.set_meta("id",id)
			button.tooltip_text = _prints[id].name if framed else _words["decor."+id]
			art.texture = load(_prints[id].art) if framed else Decor.prop(id)
		button.accessibility_name = button.tooltip_text
		_enable(button)

func _pick(index: int) -> void:
	var id: String = _items[index].get_meta("id")
	if id: _place.call(id)

func _enable(button: Button) -> void:
	button.disabled = _limit or not button.get_meta("id")
	button.modulate.a = .53 if button.disabled else 1.0

func refresh(room: String, data: Dictionary, maximum: int) -> void:
	if title.text != data.title: title.text = data.title
	_mark(_lights,data.light)
	_mark(_layouts,View.layout(room,data))
	count.text = "%d / %d" % [data.items.size(),maximum]
	_limit = data.items.size() >= maximum
	for button in _items: _enable(button)
	for button in _frames: _enable(button)

static func _grid(parent: Control) -> GridContainer:
	var grid := GridContainer.new()
	grid.columns = 3
	grid.add_theme_constant_override("h_separation",10)
	grid.add_theme_constant_override("v_separation",9)
	parent.add_child(grid)
	return grid

static func _face(selected: bool) -> StyleBoxFlat:
	var base := Palette.paper().lerp(Palette.primary(),.15)
	var shape := Style.panel(Palette.gold() if selected else base,8)
	shape.set_border_width_all(4 if selected else 1)
	shape.border_color = Palette.gold() if selected else Palette.primary()
	return shape

static func _choice(parent: Control, hint: String, height: int, choose: Callable) -> Button:
	var button := Button.new()
	button.custom_minimum_size.y = height
	button.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	button.tooltip_text = hint
	button.accessibility_name = hint
	button.add_theme_font_size_override("font_size",21)
	button.pressed.connect(choose)
	parent.add_child(button)
	Style.fill(button)
	button.add_theme_stylebox_override("normal",_face(false))
	button.add_theme_stylebox_override("disabled",_face(false))
	button.add_theme_stylebox_override("hover",Style.panel(Palette.primary(),8))
	button.add_theme_stylebox_override("pressed",_face(true))
	button.add_theme_stylebox_override("focus",Palette.ring())
	button.add_theme_color_override("font_color",Palette.ink())
	button.add_theme_color_override("font_hover_color",Palette.on_primary())
	button.add_theme_color_override("font_pressed_color",Palette.on_gold())
	return button

static func _picture(button: Button, texture: Texture2D, cover: bool) -> void:
	var preview := TextureRect.new()
	preview.texture = texture
	preview.mouse_filter = Control.MOUSE_FILTER_IGNORE
	preview.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	preview.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED if cover else TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	button.add_child(preview)
	preview.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	var pad := 5 if cover else 9
	preview.offset_left = pad
	preview.offset_top = pad
	preview.offset_right = -pad
	preview.offset_bottom = -pad

static func _mark(group: Dictionary, active: String) -> void:
	for key: String in group:
		var button: Button = group[key]
		button.add_theme_stylebox_override("normal",_face(key==active))
		button.add_theme_color_override("font_color",Palette.on_gold() if key==active else Palette.ink())
