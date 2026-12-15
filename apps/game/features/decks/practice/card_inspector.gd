extends HBoxContainer

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Face := preload("res://generated/egogui/cards/card_face.gd")
const Zoom := preload("res://generated/egogui/cards/card_zoom.gd")

var _words: Dictionary
var _card: Dictionary
var _portrait := false
var _zoom: Zoom
var _face := Face.new()
var _preview := Button.new()
var _hint := Skylight.label("", 20, Palette.glow())
var _details := PanelContainer.new()
var _scroll := ScrollContainer.new()
var _name_label := Skylight.label("", 30, Color.WHITE)
var _number := Skylight.label("", 19, Color("b4cee3"))
var _stats := Skylight.label("", 22, Palette.gold())
var _description := preload("res://generated/egogui/cards/effect_text.gd").new()


func setup(words: Dictionary) -> void:
	_words = words.duplicate()
	_words["inspect.close"] = words["practice.close"]
	_build_preview()
	_build_details()


func _build_preview() -> void:
	_preview.name = "ZoomCard"
	_preview.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	_preview.accessibility_name = _words["inspect.zoom"]
	Skylight.fill(_preview)
	Skylight.fill(_preview, true)
	for state in ["normal", "hover", "pressed"]:
		var glass := Skylight.panel(Palette.night() if state == "normal" else Palette.deep(), 12)
		_preview.add_theme_stylebox_override(state, glass)
	var ring := Skylight.panel(Color.TRANSPARENT,16)
	ring.border_color = Palette.gold()
	ring.set_border_width_all(3)
	_preview.add_theme_stylebox_override("focus", ring)
	_preview.pressed.connect(_open)
	add_child(_preview)
	var column := VBoxContainer.new()
	column.mouse_filter = MOUSE_FILTER_IGNORE
	column.add_theme_constant_override("separation", 10)
	_preview.add_child(column)
	column.set_anchors_and_offsets_preset(PRESET_FULL_RECT, PRESET_MODE_MINSIZE, 16)
	_face.feature(true)
	Skylight.fill(_face, true)
	column.add_child(_face)
	_hint.text = _words["inspect.zoom"]
	_hint.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	column.add_child(_hint)


func _build_details() -> void:
	var paper := Skylight.panel(Color(Palette.night(),0.97), 12)
	paper.set_content_margin_all(16)
	paper.border_color = Palette.glow()
	paper.border_width_left = 6
	_details.add_theme_stylebox_override("panel", paper)
	Skylight.fill(_details)
	Skylight.fill(_details, true)
	add_child(_details)
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_scroll.focus_mode = FOCUS_ALL
	_details.add_child(_scroll)
	var text := Skylight.column(_scroll, 5)
	Skylight.fill(text)
	var heading := Skylight.row(text,12)
	_name_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	Skylight.fill(_name_label)
	heading.add_child(_name_label)
	heading.add_child(_number)
	var root := get_tree().root
	if root.has_meta("card_heading"):
		_name_label.add_theme_font_override("font", root.get_meta("card_heading"))
	_stats.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	text.add_child(_stats)
	text.add_child(_description)


func set_layout(tall: bool, shelf: Container) -> void:
	var host: Container = self if tall else shelf
	if _details.get_parent() != host:
		_details.reparent(host, false)
	_preview.size_flags_stretch_ratio = 0.62 if tall else 1.0
	_portrait = tall
	_display_stats()


func show_card(card: Dictionary) -> void:
	_card = card
	_face.setup(card)
	_preview.disabled = card.get("missing",false)
	_hint.visible = not _preview.disabled
	_preview.accessibility_name = card.description if _preview.disabled else _words["inspect.zoom"]
	_name_label.text = card.name
	_number.text = _words["inspect.id"].format(card)
	_display_stats()
	_description.display(card,_words,21,true)
	_scroll.scroll_vertical = 0


func _display_stats() -> void:
	if _card.is_empty(): return
	_number.visible = not _portrait and not _card.get("missing",false)
	if _card.get("missing",false):
		_stats.text = ""
		_stats.hide()
		return
	var separator := "\n" if _portrait else "　　"
	var details: String = _card.get("class_text","")
	_stats.text = details if _card.frame in ["spell","trap"] else (_card.stats + separator + details).strip_edges()
	_stats.visible = not _stats.text.is_empty()


func refresh_style() -> void:
	_face.refresh_style()


func _open() -> void:
	if is_instance_valid(_zoom) or _card.is_empty() or _preview.disabled: return
	_face.feature(false)
	_zoom = Zoom.new()
	add_child(_zoom)
	_zoom.dismiss.connect(close_modal)
	_zoom.show_card(_words, _card)


func close_modal() -> bool:
	if not is_instance_valid(_zoom): return false
	_face.feature(true)
	_zoom.close()
	_zoom = null
	return true
