extends HBoxContainer

## 登记与资产管理共用的两行招牌输入，内容由页面交给领域校验。

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
signal changed
var apartment: LineEdit
var shop: LineEdit

func setup(words: Dictionary, estate: Dictionary) -> void:
	add_theme_constant_override("separation",18)
	apartment = _field("ApartmentName",words["estate.apartment"],estate.apartment)
	shop = _field("ShopName",words["estate.shop"],estate.shop)

static func money(number: int) -> String:
	var raw := str(number)
	for i in range(raw.length()-3,0,-3): raw = raw.insert(i,",")
	return raw

func valid() -> bool:
	return not apartment.text.strip_edges().is_empty() and not shop.text.strip_edges().is_empty()

func _field(key: String, caption: String, value: String) -> LineEdit:
	var box := Skylight.column(self,6)
	Skylight.fill(box)
	box.add_child(Skylight.label(caption,21,Palette.muted()))
	var field := LineEdit.new()
	field.name = key
	field.text = value
	field.accessibility_name = caption
	field.select_all_on_focus = true
	field.clear_button_enabled = true
	field.custom_minimum_size.y = 56
	field.add_theme_font_size_override("font_size",24)
	field.add_theme_color_override("font_color",Palette.ink())
	field.add_theme_color_override("caret_color",Palette.accent())
	field.add_theme_color_override("selection_color",Palette.primary())
	field.add_theme_color_override("font_selected_color",Palette.on_primary())
	var background := Skylight.panel(Palette.paper(),8)
	background.border_color = Palette.primary()
	background.set_border_width_all(2)
	background.content_margin_left = 16
	background.content_margin_right = 10
	field.add_theme_stylebox_override("normal",background)
	var outline := Skylight.panel(Color.TRANSPARENT,8)
	outline.border_color = Palette.accent()
	outline.set_border_width_all(3)
	field.add_theme_stylebox_override("focus",outline)
	field.text_changed.connect(func(_value: String): changed.emit())
	box.add_child(field)
	return field
