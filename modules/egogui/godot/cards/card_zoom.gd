extends CanvasLayer
## 牌桌上层的阅读视图。单独缩放，避免被左栏裁剪或随牌桌移动。

signal dismiss

const Style := preload("res://generated/egogui/skin.gd")
const Face := preload("card_face.gd")

var _sheet := PanelContainer.new()
var _row := BoxContainer.new()
var _gallery: MarginContainer
var _reading := PanelContainer.new()
var _paper := Style.panel(Color("f6fbff"),12)
var _scroll := ScrollContainer.new()
var _back: Button
var _previous: Control
var _original: Button
var _art: ColorRect


func show_card(words: Dictionary, card: Dictionary, active := PackedInt32Array()) -> void:
	layer = 50
	_previous = get_viewport().gui_get_focus_owner()
	var veil := ColorRect.new()
	veil.color = Color("020e1bdf")
	add_child(veil)
	veil.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	veil.gui_input.connect(_dismiss_outside)

	_sheet.add_theme_stylebox_override("panel",Style.panel(Color("0b2036"),12))
	_sheet.oversampling_with_scale = CanvasItem.OVERSAMPLING_WITH_SCALE_ENABLED
	_sheet.mouse_filter = Control.MOUSE_FILTER_STOP
	veil.add_child(_sheet)
	_row.add_theme_constant_override("separation",0)
	_sheet.add_child(_row)
	_gallery = Style.pad(_row,24,24)
	Style.fill(_gallery)
	Style.fill(_gallery,true)
	var face := Face.new()
	face.feature(true)
	face.setup(card)
	face.highlight(active)
	_gallery.add_child(face)
	_paper.set_content_margin_all(32)
	_paper.corner_radius_top_left = 0
	_reading.add_theme_stylebox_override("panel",_paper)
	Style.fill(_reading)
	Style.fill(_reading,true)
	_row.add_child(_reading)
	var text := Style.column(_reading,24)
	_describe(text,words,card,active)
	_actions(text,words,card)
	get_viewport().size_changed.connect(_layout)
	_layout()


func _describe(parent: Control, words: Dictionary, card: Dictionary, active: PackedInt32Array) -> void:
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	Style.fill(_scroll,true)
	parent.add_child(_scroll)
	var page := Style.column(_scroll,24)
	Style.fill(page)
	var heading := Style.column(page,8)
	_add_label(heading,words["inspect.id"].format(card) + "     " + card.get("print",""),18,Style.DIM)
	_add_label(heading,card.name,36,Style.INK)
	var traits: String = card.get("class_text","")
	if card.frame not in ["spell","trap"] and card.get("attribute_text",""):
		traits = card.attribute_text + "　" + traits
	if traits: _add_label(heading,traits,22,Style.BLUE)
	if card.frame not in ["spell","trap"]: _add_label(heading,card.stats,26,Style.INK)
	var divider := ColorRect.new()
	divider.color = Color("b4cee0")
	divider.custom_minimum_size.y = 1
	divider.mouse_filter = Control.MOUSE_FILTER_IGNORE
	page.add_child(divider)
	var rules := preload("effect_text.gd").new()
	page.add_child(rules)
	rules.display(card,words,24,false,active)
	if card.get("credit",""): _add_label(page,card.credit,18,Style.DIM)


func _actions(parent: Control, words: Dictionary, card: Dictionary) -> void:
	_back = Style.button(words["inspect.close"], true)
	_back.name = "CloseCardZoom"
	_back.pressed.connect(dismiss.emit)
	var actions := Style.row(parent,16)
	_original = Style.button(words["design.original"])
	_original.name = "ShowOriginal"
	_original.disabled = not ResourceLoader.exists(card.art)
	_original.pressed.connect(_show_original.bind(card.art, words["design.return"]))
	actions.add_child(_original)
	actions.add_child(_back)
	for btn in [_original, _back]:
		Style.fill(btn)
		var other: Button = _back if btn == _original else _original
		for direction in ["top", "bottom", "left", "right"]:
			btn.set("focus_neighbor_" + direction, btn.get_path_to(other))
		btn.focus_next = btn.get_path_to(other)
		btn.focus_previous = btn.focus_next
	_back.grab_focus.call_deferred()


func _show_original(path: String, caption: String) -> void:
	if is_instance_valid(_art): return
	_sheet.hide()
	_art = preload("art_view.gd").new()
	add_child(_art)
	_art.closed.connect(_restore)
	_art.show_art(load(path),caption)


func _restore() -> void:
	_art.hide()
	_art.queue_free()
	_art = null
	_sheet.show()
	_original.grab_focus.call_deferred()


func _add_label(parent: Control, caption: String, pixels: int, ink: Color) -> void:
	var line := Style.label(caption, pixels, ink)
	var font_key := "card_heading" if pixels >= 26 else "card_body"
	if get_tree().root.has_meta(font_key):
		line.add_theme_font_override("font", get_tree().root.get_meta(font_key))
	line.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	line.add_theme_constant_override("line_spacing", 4)
	Style.fill(line)
	parent.add_child(line)


func _layout() -> void:
	var viewport := get_viewport()
	var safe := viewport.get_visible_rect()
	if OS.has_feature("mobile"):
		var physical := Rect2(DisplayServer.get_display_safe_area())
		if physical.has_area():
			safe = safe.intersection(viewport.get_screen_transform().affine_inverse() * physical)
	_row.vertical = safe.size.y > safe.size.x
	_gallery.size_flags_stretch_ratio = 0.96 if _row.vertical else 0.734
	_paper.corner_radius_top_right = 0 if _row.vertical else 12
	_paper.corner_radius_bottom_left = 12 if _row.vertical else 0
	var design := Vector2(820,1352) if _row.vertical else Vector2(1448,832)
	var ratio := minf(safe.size.x / (design.x + 48), safe.size.y / (design.y + 48))
	_sheet.size = design
	_sheet.scale = Vector2.ONE * ratio
	_sheet.position = safe.get_center() - design * ratio * 0.5


func _dismiss_outside(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
		get_viewport().set_input_as_handled()
		dismiss.emit()


func _input(event: InputEvent) -> void:
	if not visible: return
	if event.is_action_pressed("ui_cancel") or (
			event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_RIGHT and event.pressed):
		get_viewport().set_input_as_handled()
		if is_instance_valid(_art): _restore()
		else: dismiss.emit()
		return
	if is_instance_valid(_art): return
	if event.is_action_pressed("ui_up", true) or event.is_action_pressed("ui_down", true):
		_scroll.scroll_vertical += -64 if event.is_action("ui_up") else 64
		get_viewport().set_input_as_handled()


func close() -> void:
	hide()
	queue_free()
	if is_instance_valid(_previous) and _previous.is_visible_in_tree():
		_previous.grab_focus.call_deferred()
