extends PanelContainer
## Inert sample of the lobby. Recolour the existing controls during a picker drag.
const Style := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")

var _wash := ColorRect.new()
var _title: Label
var _new_game := PanelContainer.new()
var _deck := PanelContainer.new()
var _files := PanelContainer.new()


func setup(words: Dictionary) -> void:
	custom_minimum_size.y = 230
	mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED
	add_theme_stylebox_override("panel", StyleBoxEmpty.new())
	var panorama := TextureRect.new()
	panorama.texture = preload("res://generated/starcity/art/scenes/academy.jpg")
	panorama.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	panorama.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	add_child(panorama)
	add_child(_wash)

	var layout := Style.column(Style.pad(self, 24, 18))
	_title = Style.label("", 21)
	_title.size_flags_horizontal = SIZE_SHRINK_BEGIN
	_title.clip_text = true
	_title.custom_minimum_size.x = 226
	_title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	layout.add_child(_title)
	layout.add_spacer(false)
	var menu := Style.row(layout, 14)
	menu.add_child(_deck)
	menu.add_child(_files)
	menu.add_spacer(false)
	menu.add_child(_new_game)
	_action(_deck, preload("res://generated/starcity/art/icons/layers.svg"), words["home.deck"])
	_action(_files, preload("res://generated/starcity/art/icons/folder-open.svg"), words["home.files"])
	_action(_new_game, preload("res://generated/starcity/art/icons/compass.svg"), words["home.new"], words["home.chapter"])


func _action(surface: PanelContainer, icon: Texture2D, caption: String, hint := "") -> void:
	surface.size_flags_vertical = SIZE_SHRINK_END
	surface.custom_minimum_size.y = 58 if hint.is_empty() else 92
	var row := Style.row(Style.pad(surface, 19, 8), 10)
	_icon(row, icon, 25 if hint.is_empty() else 38)
	var labels := Style.column(row, 0)
	labels.size_flags_vertical = SIZE_SHRINK_CENTER
	labels.add_child(Style.label(caption, 21 if hint.is_empty() else 28, Color.WHITE))
	if not hint.is_empty():
		labels.add_child(Style.label(hint, 17, Color.WHITE))
		_icon(row, preload("res://generated/starcity/art/icons/chevron-right.svg"), 26)


func _icon(row: Control, texture: Texture2D, width: int) -> void:
	var image := TextureRect.new()
	image.texture = texture
	image.custom_minimum_size = Vector2(width, width)
	image.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	image.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	row.add_child(image)


func update_sample(caption: String, colors: PackedColorArray) -> void:
	var scheme := Palette.preview(colors[0], colors[1], colors[2])
	_wash.color = Color(scheme.deep, 0.18)
	_title.text = caption
	var banner := _plate(scheme.paper)
	banner.set_content_margin_all(7)
	banner.content_margin_left = 20
	banner.border_width_left = 7
	banner.border_color = scheme.accent
	_title.add_theme_stylebox_override("normal", banner)
	_title.add_theme_color_override("font_color", scheme.ink)
	_tint(_deck, scheme.paper, scheme.ink)
	_tint(_files, scheme.gold, scheme.on_gold)
	_tint(_new_game, scheme.primary, scheme.on_primary)


func _tint(surface: PanelContainer, fill: Color, ink: Color) -> void:
	surface.add_theme_stylebox_override("panel", _plate(fill))
	surface.get_child(0).modulate = ink


func _plate(fill: Color) -> StyleBoxFlat:
	var box := StyleBoxFlat.new()
	box.bg_color = fill
	box.skew = Vector2(-0.09, 0)
	box.set_corner_radius_all(7)
	box.corner_radius_bottom_right = 2
	box.shadow_color = Color("0824434d")
	box.shadow_size = 5
	box.shadow_offset = Vector2(0, 3)
	return box
