extends PanelContainer

signal inspect_requested
signal action_requested(action: String)
signal browse(code: int)

const Skylight = preload("res://generated/egogui/skin.gd")
const Ui = preload("res://generated/egogui/decks/editor_style.gd")
const Thumbnail = preload("thumbnail.gd")
const Effect = preload("res://generated/egogui/cards/effect_text.gd")

var _words: Dictionary
var _panel := BoxContainer.new()
var _thumbnail := Thumbnail.new()
var _identity: HBoxContainer
var _controls: VBoxContainer
var _preview: Button
var _inspect: Button
var _title: Label
var _heading: PanelContainer
var _banner := TextureRect.new()
var _reveal: Tween
var _attribute: Label
var _short_title: Label
var _class: Label
var _level: Label
var _attack: Label
var _defense: Label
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
	add_theme_stylebox_override("panel",Ui.pane(12,0.95))
	_panel.add_theme_constant_override("separation",10)
	add_child(_panel)
	_build_identity()
	_thumbnail.face.illustration_loaded.connect(func(image: Texture2D): _banner.texture = image)
	_build_description()
	_build_actions()

func _build_identity() -> void:
	_heading = Ui.plate(_panel,Ui.Palette.deep(),1)
	_banner.mouse_filter = MOUSE_FILTER_IGNORE
	_banner.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_banner.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	_banner.self_modulate = Color(1,1,1,0.17)
	_heading.add_child(_banner)
	var row := Skylight.row(Skylight.pad(_heading,10,5),8)
	_title = Skylight.label("",24,Ui.PAPER)
	_title.add_theme_font_override("font",get_tree().root.get_meta("card_heading"))
	_title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Skylight.fill(_title)
	row.add_child(_title)
	_attribute = Skylight.label("",19,Ui.GOLD)
	row.add_child(_attribute)
	_identity = Skylight.row(_panel,12)
	_preview = Button.new()
	_preview.name = "Preview"
	_preview.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	_preview.accessibility_name = _words["workshop.inspect"]
	_preview.pressed.connect(inspect_requested.emit)
	for key in ["normal","hover","pressed"]:
		_preview.add_theme_stylebox_override(key,Skylight.panel(Color.TRANSPARENT if key=="normal" else Ui.Palette.deep(),4))
	Skylight.fill(_preview)
	_preview.size_flags_stretch_ratio = 1.14
	_identity.add_child(_preview)
	_preview.add_child(_thumbnail)
	_thumbnail.face.thumbnail_caption = false
	_thumbnail.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	var info := Skylight.column(_identity,4)
	Skylight.fill(info)
	info.alignment = BoxContainer.ALIGNMENT_CENTER
	_short_title = Skylight.label("",22,Ui.PAPER)
	_level = Skylight.label("",19,Ui.GOLD)
	for line in [_short_title,_level]:
		line.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		info.add_child(line)
	_attack = _value(info,"ATK")
	_defense = _value(info,"DEF")
	_quantity = Skylight.label("",17,Ui.CYAN)
	_quantity.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	info.add_child(_quantity)
	var history := Skylight.row(info,4)
	_back = Ui.button(history,"PrevInspected",_words["workshop.prev"],false,true)
	_next = Ui.button(history,"NextInspected",_words["workshop.next"],false,true)
	for btn: Button in [_back,_next]:
		btn.add_theme_font_size_override("font_size",16)
		btn.theme_type_variation = &"WorkshopQuiet"
	_back.pressed.connect(step.bind(-1))
	_next.pressed.connect(step.bind(1))

func _value(info: VBoxContainer, title: String) -> Label:
	var row := Skylight.row(info,10)
	row.add_child(Skylight.label(title,17,Ui.MUTED))
	var value := Skylight.label("",23,Ui.PAPER)
	value.theme_type_variation = &"WorkshopBadge"
	row.add_child(value)
	return value

func _build_description() -> void:
	_class = Skylight.label("",18,Ui.CYAN)
	_class.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	var type_style := Ui.panel(Ui.Palette.deep(),3,Color.TRANSPARENT,6)
	type_style.content_margin_left = 10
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
	_inspect = Ui.button(row,"Inspect",_words["workshop.inspect"],false,true)
	_inspect.pressed.connect(inspect_requested.emit)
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
	_identity.custom_minimum_size.y = 0 if portrait else 188
	_identity.size_flags_horizontal = SIZE_EXPAND_FILL if portrait else SIZE_FILL
	_controls.size_flags_horizontal = SIZE_EXPAND_FILL if portrait else SIZE_FILL
	for row in _controls.get_children():
		row.size_flags_vertical = SIZE_EXPAND_FILL if portrait else SIZE_FILL
	_identity.size_flags_stretch_ratio = 1.32 if portrait else 1.0
	_heading.visible = not portrait
	_short_title.visible = portrait
	_level.visible = portrait or _attack.get_parent().visible
	_class.visible = not portrait
	_reading.visible = not portrait

func refresh_style() -> void:
	_thumbnail.face.refresh_style()

func forget_external(remaining: Dictionary) -> void:
	for index in range(_history.size()-1,-1,-1):
		if remaining.has(_history[index]): continue
		_history.remove_at(index)
		if index<=_cursor: _cursor -= 1
	_viewed = -1

func _art(card: Dictionary) -> void:
	_thumbnail.setup(card)
	_banner.texture = _thumbnail.face.illustration()
	var tint: Color = Ui.KIND_COLORS[card.kind]
	var style := _heading.get_theme_stylebox("panel") as StyleBoxFlat
	style.bg_color = Ui.INK.lerp(tint,0.22)
	style.border_color = Color(tint,0.58)
	_class.add_theme_color_override("font_color",tint)
	if _reveal: _reveal.kill()
	_thumbnail.modulate = Color.WHITE
	if get_tree().root.get_meta("reduce_motion",false): return
	_reveal = create_tween().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
	_reveal.tween_property(_thumbnail,"modulate",Color.WHITE,0.18).from(Color(1.48,1.35,1.14,0.7))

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
	var history: String = _words["workshop.visited"].format({"index":_cursor+1,"total":_history.size()})
	for button: Button in [_back,_next]:
		button.tooltip_text = history
		button.accessibility_description = history
	if _viewed!=card.id:
		_viewed = card.id
		_art(card)
		_effect.display(card,_words,19,true)
		_reading.scroll_vertical = 0
	_title.text = card.name
	_title.tooltip_text = card.name
	_attribute.text = card.attribute_text
	_short_title.text = card.name+"  "+card.attribute_text
	_class.text = card.class_text
	_preview.tooltip_text = card.name+"  #"+str(card.id)
	var unavailable: bool = card.get("unavailable",false)
	var monster: bool = card.kind=="monster" and not unavailable
	_level.visible = monster or not _panel.vertical
	_level.text = card.level_text if monster else card.class_text
	_attack.get_parent().visible = monster
	_defense.get_parent().visible = monster and card.frame!="link"
	if monster:
		_attack.text = "?" if card.atk<0 else str(card.atk)
		if card.frame!="link": _defense.text = "?" if card.def<0 else str(card.def)
	_quantity.text = _words["workshop.quantity"].format({
		"limit":_words["workshop.limit"+str(card.limit)],"count":copies,"max":card.limit})
	_quantity.add_theme_color_override("font_color",Ui.WARNING if card.limit==0 or copies>card.limit else Ui.CYAN)
	if card.has("owned"):
		var key := "personal.local_quantity" if card.get("external",false) else "personal.quantity"
		_quantity.text = _words[key].format({"count":copies,"owned":card.owned,"max":card.limit})
		if copies>card.owned: _quantity.add_theme_color_override("font_color",Ui.WARNING)
	_preview.disabled = unavailable
	_inspect.text = _words["workshop.local_cards" if unavailable else "workshop.inspect"]
	if unavailable:
		_level.text = ""
		_quantity.text = _words["trial.unavailable_short"].format({"count":1})
		_quantity.add_theme_color_override("font_color",Ui.WARNING)
	_add.tooltip_text = _words["workshop.add_extra" if card.extra else "workshop.add_main"]
	_add.accessibility_name = _add.tooltip_text
	_add.text = "+1"
	_add.disabled = unavailable or copies>=card.limit or card.get("blocked",false)
	_side.disabled = _add.disabled
	_remove.disabled = copies==0
	_switch.disabled = unavailable or zone=="pool" or zone.is_empty()
	_related.disabled = card.get("related",[]).is_empty()
	_switch.text = _words["workshop.move_back" if zone=="side" else "workshop.move_side"]
	_favorite.visible = not card.get("external",false)
	_favorite.tooltip_text = _words["workshop.favorited" if favorite else "workshop.favorite"]
	_favorite.accessibility_name = _favorite.tooltip_text
	_favorite.text = ""
	Ui.select(_favorite,favorite)
