extends CanvasLayer
## 牌桌上层的阅读视图。单独缩放，避免被左栏裁剪或随牌桌移动。

signal dismiss

const Style := preload("res://generated/egogui/skin.gd")
const Face := preload("card_face.gd")
const LocalPrint := preload("local_print.gd")
const CropEditor := preload("crop_editor.gd")
const Header := preload("zoom_header.gd")

var _sheet: PanelContainer
var _row: BoxContainer
var _gallery: MarginContainer
var _reading: PanelContainer
var _description: VBoxContainer
var _paper := Style.panel(Color("07182b5c"), 12)
var _stage: ShaderMaterial
var _scroll: ScrollContainer
var _back: Button
var _previous: Control
var _original: Button
var _adjust: Button
var _cropping: CropEditor
var _face: Face
var _original_art: Texture2D
var _background: TextureRect
var _art: ColorRect


func show_card(words: Dictionary, card: Dictionary, active := PackedInt32Array()) -> void:
	layer = 50
	_previous = get_viewport().gui_get_focus_owner()
	if card.get("hidden", false) or card.get("id", 0) <= 0:
		hide()
		emit_signal.call_deferred(&"dismiss")
		return
	var veil := ColorRect.new()
	veil.color = Color("07182b")
	add_child(veil)
	veil.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	veil.gui_input.connect(_dismiss_outside)
	_sheet = PanelContainer.new()
	var glass := Style.panel(Color("09192c66"), 16)
	glass.border_color = Color("acddff29")
	glass.set_border_width_all(1)
	_sheet.add_theme_stylebox_override("panel", glass)
	_sheet.oversampling_with_scale = CanvasItem.OVERSAMPLING_WITH_SCALE_ENABLED
	_sheet.mouse_filter = Control.MOUSE_FILTER_STOP
	veil.add_child(_sheet)
	_row = BoxContainer.new()
	_row.add_theme_constant_override("separation",0)
	_sheet.add_child(_row)
	_gallery = Style.pad(_row,24,24)
	Style.fill(_gallery)
	Style.fill(_gallery,true)
	_face = Face.new()
	_face.feature(true)
	_face.setup(card)
	_face.highlight(active)
	_gallery.add_child(_face)
	if _face.illustration(): _backdrop(veil,_face.illustration())
	if _face.loading_art():
		_face.illustration_loaded.connect(_finish_art.bind(veil),CONNECT_ONE_SHOT)
	else: _original_art = LocalPrint.original(_face.illustration())
	_reading = PanelContainer.new()
	_reading.add_theme_stylebox_override("panel",_paper)
	Style.fill(_reading)
	Style.fill(_reading,true)
	_row.add_child(_reading)
	_description = Style.column(_reading,24)
	_describe(_description,words,card,active)
	_actions(_description,words,card)
	get_viewport().size_changed.connect(_layout)
	_layout()


func _finish_art(artwork: Texture2D, veil: Control) -> void:
	if not artwork or is_queued_for_deletion(): return
	_original_art = LocalPrint.original(artwork)
	_original.disabled = false
	if _adjust: _adjust.disabled = false
	_link_actions()
	if _background: _set_background(artwork)
	else: _backdrop(veil,artwork)
	_layout()


func _backdrop(veil: Control, artwork: Texture2D) -> void:
	var image := TextureRect.new()
	_background = image
	image.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	image.texture_filter = CanvasItem.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	image.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_stage = ShaderMaterial.new()
	_stage.shader = preload("zoom_stage.gdshader")
	_set_background(artwork)
	var root := get_tree().root
	if root.get_meta("card_foil", true) and not root.get_meta("reduce_motion", false):
		_stage.set_shader_parameter("motion", 1.0)
	image.material = _stage
	veil.add_child(image)
	veil.move_child(image,0)
	image.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)


func _set_background(artwork: Texture2D) -> void:
	_background.texture = artwork
	var window := Vector4(0,0,1,1)
	if artwork is LocalPrint:
		var uv: Transform2D = artwork.uv
		window = Vector4(uv.origin.x,uv.origin.y,uv.x.x,uv.y.y)
	_stage.set_shader_parameter("art_window",window)


func _describe(parent: Control, words: Dictionary, card: Dictionary, active: PackedInt32Array) -> void:
	_scroll = ScrollContainer.new()
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_scroll.mouse_force_pass_scroll_events = false
	Style.fill(_scroll,true)
	parent.add_child(_scroll)
	var scroll_bar := _scroll.get_v_scroll_bar()
	scroll_bar.add_theme_stylebox_override("scroll", Style.panel(Color("17364b"), 3))
	for key in ["grabber", "grabber_highlight", "grabber_pressed"]:
		var grip := Style.panel(Color("5a9fbe") if key == "grabber" else Header.AQUA, 4)
		grip.set_content_margin_all(5)
		scroll_bar.add_theme_stylebox_override(key, grip)
	var page := Style.column(_scroll,24)
	Style.fill(page)
	Style.fill(page, true)
	var heading := Header.new()
	page.add_child(heading)
	heading.display(card)
	var divider := ColorRect.new()
	divider.color = Color(Header.accent(card), 0.64)
	divider.custom_minimum_size.y = 2
	divider.mouse_filter = Control.MOUSE_FILTER_IGNORE
	page.add_child(divider)
	var rules := preload("effect_text.gd").new()
	page.add_child(rules)
	rules.display(card, words, 24, true, active)


func _actions(parent: Control, words: Dictionary, card: Dictionary) -> void:
	_back = Style.button(words["inspect.close"], true)
	_back.name = "CloseCardZoom"
	_back.pressed.connect(dismiss.emit)
	var actions := Style.row(parent,16)
	_original = Style.button(words["design.original"])
	_original.name = "ShowOriginal"
	_original.disabled = _original_art == null
	_original.pressed.connect(_show_original.bind(words["design.return"]))
	actions.add_child(_original)
	if card.get("external",false) and not card.get("unavailable",false):
		_adjust = Style.button(words["design.crop"])
		_adjust.name = "AdjustArt"
		_adjust.disabled = _original.disabled
		_adjust.pressed.connect(_begin_crop.bind(words,card))
		actions.add_child(_adjust)
	actions.add_child(_back)
	for btn: Button in actions.get_children():
		Style.fill(btn)
		_action_skin(btn, btn == _back)
	_link_actions()
	_back.grab_focus.call_deferred()


func _link_actions() -> void:
	var available: Array[Button] = []
	for btn: Button in _back.get_parent().get_children():
		if not btn.disabled: available.append(btn)
	for i in available.size():
		var btn := available[i]
		btn.focus_previous = btn.get_path_to(available[i-1])
		btn.focus_next = btn.get_path_to(available[(i+1)%available.size()])
		btn.focus_neighbor_left = btn.focus_previous
		btn.focus_neighbor_top = btn.focus_previous
		btn.focus_neighbor_right = btn.focus_next
		btn.focus_neighbor_bottom = btn.focus_next


func _begin_crop(words: Dictionary, card: Dictionary) -> void:
	if not _original_art or _cropping: return
	_description.hide()
	_cropping = CropEditor.new()
	_reading.add_child(_cropping)
	_cropping.closed.connect(_end_crop)
	_cropping.preview.connect(_face.preview_window)
	_cropping.preview.connect(_set_background)
	_cropping.setup(words,card,_original_art,_action_skin)


func _end_crop() -> void:
	_reading.remove_child(_cropping)
	_cropping.queue_free()
	_cropping = null
	_description.show()
	_face.refresh_art_window()
	_set_background(_face.illustration())
	_adjust.grab_focus.call_deferred()


func _action_skin(button: Button, primary: bool) -> void:
	var ink := Color("07182b") if primary else Header.IVORY
	var base := Header.AQUA if primary else Color("102f47")
	for key in ["font_color", "font_hover_color", "font_pressed_color", "font_focus_color"]:
		button.add_theme_color_override(key, ink)
	button.add_theme_color_override("font_disabled_color", Color("8ba3b0"))
	for state in ["normal", "hover", "pressed", "disabled"]:
		var box := Style.panel(base, 4)
		box.corner_radius_top_right = 14
		box.corner_radius_bottom_left = 14
		if state == "hover": box.bg_color = base.lightened(0.18)
		if state == "pressed": box.bg_color = base.darkened(0.18)
		if state == "disabled": box.bg_color = Color("142637")
		box.border_color = Color("6195ad") if state != "hover" else Header.AQUA
		box.set_border_width_all(0 if primary or state == "disabled" else 1)
		button.add_theme_stylebox_override(state, box)
	var ring := Style.panel(Color.TRANSPARENT, 6)
	ring.corner_radius_top_right = 18
	ring.corner_radius_bottom_left = 18
	ring.set_expand_margin_all(4)
	ring.set_border_width_all(2)
	ring.border_color = Header.GOLD
	button.add_theme_stylebox_override("focus", ring)


func _show_original(caption: String) -> void:
	if not _original_art or is_instance_valid(_art): return
	_sheet.hide()
	_art = preload("art_view.gd").new()
	add_child(_art)
	_art.closed.connect(_restore)
	_art.show_art(_original_art,caption)
	var back := _art.get_node_or_null("ReturnToCard") as Button
	if back: _action_skin(back, true)


func _restore() -> void:
	_art.hide()
	_art.queue_free()
	_art = null
	_sheet.show()
	_original.grab_focus.call_deferred()


func _layout() -> void:
	var viewport := get_viewport()
	var safe := viewport.get_visible_rect()
	if OS.has_feature("mobile"):
		var physical := Rect2(DisplayServer.get_display_safe_area())
		if physical.has_area():
			safe = safe.intersection(viewport.get_screen_transform().affine_inverse() * physical)
	_row.vertical = safe.size.y > safe.size.x
	_gallery.size_flags_stretch_ratio = 0.84 if _row.vertical else 0.68
	_paper.set_content_margin_all(24 if _row.vertical else 32)
	if _stage: _stage.set_shader_parameter("portrait", _row.vertical)
	var design := Vector2(820, 1400) if _row.vertical else Vector2(1448, 832)
	var ratio := minf(safe.size.x / (design.x + 48), safe.size.y / (design.y + 48))
	_sheet.size = design
	_sheet.scale = Vector2.ONE * ratio
	_sheet.position = safe.get_center() - design * ratio * 0.5


func _dismiss_outside(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
		get_viewport().set_input_as_handled()
		if _cropping: _end_crop()
		else: dismiss.emit()


func _input(event: InputEvent) -> void:
	if not visible: return
	if event.is_action_pressed("ui_cancel") or (
			event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_RIGHT and event.pressed):
		get_viewport().set_input_as_handled()
		if is_instance_valid(_art): _restore()
		elif _cropping: _end_crop()
		else: dismiss.emit()
		return
	if is_instance_valid(_art) or _cropping: return
	if event.is_action_pressed("ui_up", true) or event.is_action_pressed("ui_down", true):
		_scroll.scroll_vertical += -64 if event.is_action("ui_up") else 64
		get_viewport().set_input_as_handled()


func close() -> void:
	hide()
	queue_free()
	if is_instance_valid(_previous) and _previous.is_visible_in_tree():
		_previous.grab_focus.call_deferred()
