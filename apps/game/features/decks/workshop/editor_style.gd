extends RefCounted

const Skylight = preload("res://generated/egogui/skin.gd")
const KIND_COLORS := {
	"monster":Color("91450f"),"spell":Color("006752"),"trap":Color("992255"),
	"extra":Color("2c3352"),"side":Color("57320c")
}
const ICONS := {
	"Recipes":"folder-open","Save":"save","Banlist":"book-open","TryHand":"layers","WorkshopDuel":"swords",
	"SortDeck":"square-stack","Shuffle":"refresh-cw","Catalog":"layers","Favorites":"star",
	"SearchHistory":"book-open","ToggleFavorite":"star","Related":"compass","SwitchZone":"arrow-left-right",
	"InspectRelated":"compass","Inspect":"eye"
}

static func icons(page: Control, root: String) -> void:
	for id: String in ICONS:
		var btn := page.find_child(id,true,false) as Button
		if not btn: continue
		btn.icon = load(root+ICONS[id]+".svg")
		btn.add_theme_constant_override("icon_max_width",19)
		btn.add_theme_constant_override("h_separation",5)
		_tint(btn,id=="TryHand" or id=="Catalog")

static func _tint(btn: Button, active: bool) -> void:
	for state in ["icon_normal_color","icon_hover_color","icon_focus_color","icon_pressed_color","icon_hover_pressed_color"]:
		btn.add_theme_color_override(state, Color.WHITE if active else Skylight.BLUE)
	btn.add_theme_color_override("icon_disabled_color",Skylight.DIM)

static func button(parent: Control, id: String, caption: String, primary := false, fill := false) -> Button:
	var btn := Skylight.button(caption,primary)
	btn.name = id
	btn.custom_minimum_size = Vector2(0,43)
	btn.add_theme_font_size_override("font_size",19)
	for state in ["normal","hover","pressed","disabled"]:
		var panel := btn.get_theme_stylebox(state) as StyleBoxFlat
		panel.set_corner_radius_all(7)
		panel.corner_radius_bottom_right = 2
		panel.content_margin_left = 10
		panel.content_margin_right = 10
	if fill: Skylight.fill(btn)
	parent.add_child(btn)
	return btn

static func select(btn: Button, active: bool) -> void:
	if btn.icon: _tint(btn,active)
	var normal := btn.get_theme_stylebox("normal") as StyleBoxFlat
	var hover := btn.get_theme_stylebox("hover") as StyleBoxFlat
	normal.bg_color = Skylight.BLUE if active else Color("deeff9")
	hover.bg_color = Color("147cb7") if active else Color("c2e6fb")
	for state in ["font_color","font_focus_color","font_hover_color"]:
		btn.add_theme_color_override(state, Color.WHITE if active else Skylight.INK)

static func entry(parent: Control, id: String, hint: String) -> LineEdit:
	var field := LineEdit.new()
	field.name = id
	field.placeholder_text = hint
	field.clear_button_enabled = true
	field.custom_minimum_size.y = 49
	field.add_theme_font_size_override("font_size",20)
	field.add_theme_color_override("font_color",Skylight.INK)
	field.add_theme_color_override("font_placeholder_color",Skylight.DIM)
	field.add_theme_color_override("caret_color",Skylight.INK)
	field.add_theme_color_override("clear_button_color",Skylight.BLUE)
	var style := Skylight.panel(Color.WHITE,7)
	style.border_color = Color("7dacca")
	style.set_border_width_all(2)
	style.content_margin_left = 10
	field.add_theme_stylebox_override("normal",style)
	var ring := style.duplicate() as StyleBoxFlat
	ring.bg_color = Color.TRANSPARENT
	ring.border_color = Skylight.BLUE
	field.add_theme_stylebox_override("focus",ring)
	Skylight.fill(field)
	parent.add_child(field)
	return field

static func plate(parent: Control, color: Color, padding := 8) -> PanelContainer:
	var box := PanelContainer.new()
	var bg := Skylight.panel(color,8)
	bg.set_content_margin_all(padding)
	box.add_theme_stylebox_override("panel",bg)
	parent.add_child(box)
	return box
