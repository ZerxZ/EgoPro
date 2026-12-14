extends PanelContainer

signal inspect_requested
signal action_requested(action: String)
signal browse(code: int)

const Skylight = preload("res://generated/egogui/skin.gd")
const Ui = preload("editor_style.gd")
const Thumbnail = preload("thumbnail.gd")
const Effect = preload("res://generated/egogui/cards/effect_text.gd")

var _words: Dictionary
var _panel := BoxContainer.new()
var _thumbnail := Thumbnail.new()
var _identity: HBoxContainer
var _controls: VBoxContainer
var _preview: Button
var _title: Label
var _heading: HBoxContainer
var _attribute: Label
var _short_title: Label
var _record: Label
var _class: Label
var _stats: Label
var _code: Label
var _quantity: Label
var _effect := Effect.new()
var _viewed := -1
var _reading: ScrollContainer
var _add: Button
var _side: Button
var _remove: Button
var _switch: Button
var _favorite: Button
var _related: Button
var _back: Button
var _next: Button
var _history: Array[int] = []
var _cursor := -1

func setup(words: Dictionary) -> void:
	_words = words
	var style := Skylight.panel(Color("f8fcff"),8)
	style.set_content_margin_all(12)
	add_theme_stylebox_override("panel",style)
	_panel.add_theme_constant_override("separation",12)
	add_child(_panel)
	_build_identity()
	_build_description()
	_build_actions()

func _build_identity() -> void:
	_heading = Skylight.row(_panel,8)
	_title = Skylight.label("",24)
	_title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Skylight.fill(_title)
	_heading.add_child(_title)
	_attribute = Skylight.label("",18,Skylight.BLUE)
	_heading.add_child(_attribute)
	_identity = Skylight.row(_panel,12)
	_preview = Button.new()
	_preview.name = "Preview"
	_preview.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	_preview.accessibility_name = _words["workshop.inspect"]
	_preview.pressed.connect(inspect_requested.emit)
	for key in ["normal","hover","pressed"]:
		_preview.add_theme_stylebox_override(key,Skylight.panel(Color.TRANSPARENT if key=="normal" else Color("c6e8fa"),4))
	Skylight.fill(_preview)
	_preview.size_flags_stretch_ratio = 1.08
	_identity.add_child(_preview)
	_preview.add_child(_thumbnail)
	_thumbnail.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	var info := Skylight.column(_identity,4)
	Skylight.fill(info)
	info.alignment = BoxContainer.ALIGNMENT_CENTER
	_short_title = Skylight.label("",22)
	_stats = Skylight.label("",20)
	_stats.add_theme_constant_override("line_spacing",4)
	_quantity = Skylight.label("",17)
	_code = Skylight.label("",16,Skylight.DIM)
	_record = Skylight.label("",16,Skylight.DIM)
	for line in [_short_title,_stats,_quantity,_code,_record]:
		line.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		info.add_child(line)
	var history := Skylight.row(info,4)
	_back = Ui.button(history,"PrevInspected",_words["workshop.prev"],false,true)
	_next = Ui.button(history,"NextInspected",_words["workshop.next"],false,true)
	for btn: Button in [_back,_next]:
		btn.add_theme_font_size_override("font_size",16)
		for state in ["normal","hover","pressed","disabled"]:
			var bg := btn.get_theme_stylebox(state)
			bg.content_margin_left = 4
			bg.content_margin_right = 4
	_back.pressed.connect(step.bind(-1))
	_next.pressed.connect(step.bind(1))

func _build_description() -> void:
	_class = Skylight.label("",18,Skylight.BLUE)
	_class.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	var type_style := Skylight.panel(Color.TRANSPARENT,0)
	type_style.border_color = Color("bed6e9")
	type_style.border_width_bottom = 1
	type_style.content_margin_bottom = 8
	_class.add_theme_stylebox_override("normal",type_style)
	_panel.add_child(_class)
	_reading = ScrollContainer.new()
	_reading.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	Skylight.fill(_reading,true)
	_panel.add_child(_reading)
	_reading.add_child(_effect)

func _build_actions() -> void:
	_controls = Skylight.column(_panel,8)
	var row := Skylight.row(_controls,8)
	_add = _button(row,"AddCard","add_main","auto",true)
	_remove = _button(row,"RemoveCard","remove","decrement")
	_remove.tooltip_text = _remove.text
	_remove.accessibility_name = _remove.text
	_remove.text = "−1"
	row = Skylight.row(_controls,8)
	_favorite = _button(row,"ToggleFavorite","favorite","favorite")
	_favorite.custom_minimum_size.x = 44
	_favorite.size_flags_horizontal = SIZE_FILL
	Ui.button(row,"Inspect",_words["workshop.inspect"],false,true).pressed.connect(inspect_requested.emit)
	_related = _button(row,"InspectRelated","related","related")
	row = Skylight.row(_controls,8)
	_side = _button(row,"AddSide","add_side","side")
	_switch = _button(row,"SwitchZone","move_side","switch")

func _button(row: HBoxContainer, id: String, key: String, action: String, primary := false) -> Button:
	var btn := Ui.button(row,id,_words["workshop."+key],primary,true)
	btn.pressed.connect(action_requested.emit.bind(action))
	return btn

func fit(portrait: bool) -> void:
	_panel.vertical = not portrait
	_identity.custom_minimum_size.y = 0 if portrait else 224
	_identity.size_flags_horizontal = SIZE_EXPAND_FILL if portrait else SIZE_FILL
	_controls.size_flags_horizontal = SIZE_EXPAND_FILL if portrait else SIZE_FILL
	for row in _controls.get_children():
		row.size_flags_vertical = SIZE_EXPAND_FILL if portrait else SIZE_FILL
	_identity.size_flags_stretch_ratio = 1.32 if portrait else 1.0
	_heading.visible = not portrait
	_short_title.visible = portrait
	_record.visible = not portrait
	_class.visible = not portrait
	_reading.visible = not portrait

func refresh_style() -> void:
	_thumbnail.face.refresh_style()

func step(direction: int) -> void:
	var target := _cursor+direction
	if target<0 or target>=_history.size(): return
	_cursor = target
	browse.emit(_history[target])

func display(card: Dictionary, copies: int, zone: String, favorite: bool) -> void:
	if _cursor<0 or _history[_cursor]!=card.id:
		_history.resize(_cursor+1)
		_history.append(card.id)
		if _history.size()>64: _history.pop_front()
		_cursor = _history.size()-1
	_back.disabled = _cursor<=0
	_next.disabled = _cursor>=_history.size()-1
	_record.text = _words["workshop.visited"].format({"index":_cursor+1,"total":_history.size()})
	if _viewed!=card.id:
		_viewed = card.id
		_thumbnail.setup(card)
		_effect.display(card,_words,19,false)
		_reading.scroll_vertical = 0
	_title.text = card.name
	_title.tooltip_text = card.name
	_attribute.text = card.attribute_text
	_short_title.text = card.name+"  "+card.attribute_text
	_class.text = card.class_text
	_class.add_theme_color_override("font_color",Ui.KIND_COLORS[card.kind])
	_code.text = "#"+str(card.id)
	if card.frame in ["spell","trap"]:
		_stats.text = card.class_text
	else:
		_stats.text = card.level_text+"\nATK   "+str(card.atk)
		if card.frame!="link": _stats.text += "\nDEF   "+str(card.def)
	_quantity.text = _words["workshop.quantity"].format({
		"limit":_words["workshop.limit"+str(card.limit)],"count":copies,"max":card.limit})
	_quantity.add_theme_color_override("font_color",Color("903448") if card.limit==0 else Skylight.BLUE)
	_add.tooltip_text = _words["workshop.add_extra" if card.extra else "workshop.add_main"]
	_add.accessibility_name = _add.tooltip_text
	_add.text = "+1"
	_add.disabled = copies>=card.limit
	_side.disabled = _add.disabled
	_remove.disabled = copies==0
	_switch.disabled = zone=="pool" or zone.is_empty()
	_related.disabled = card.get("related",[]).is_empty()
	_switch.text = _words["workshop.move_back" if zone=="side" else "workshop.move_side"]
	_favorite.tooltip_text = _words["workshop.favorited" if favorite else "workshop.favorite"]
	_favorite.accessibility_name = _favorite.tooltip_text
	_favorite.text = ""
	Ui.select(_favorite,favorite)
