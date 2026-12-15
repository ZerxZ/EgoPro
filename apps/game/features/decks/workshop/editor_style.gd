extends RefCounted

const Skylight = preload("res://generated/egogui/skin.gd")
const INK := Color("07182b")
const PAPER := Color("f3f8ff")
const MUTED := Color("a6c4d9")
const CYAN := Color("66e4ff")
const GOLD := Color("ffce68")
const VIOLET := Color("b8adff")
const WARNING := Color("ff90a3")
const LINE := Color("477694a3")
const PANEL := Color("081929df")
const GLASS := Color("102f47d4")
const KIND_COLORS := {
	"monster":Color("ffad75"),"spell":Color("55e4ba"),"trap":Color("ff8ec0"),
	"extra":VIOLET,"side":GOLD
}
const ICONS := {
	"Recipes":"folder-open","Save":"save","Banlist":"book-open","TryHand":"layers","WorkshopDuel":"swords",
	"SortDeck":"square-stack","Shuffle":"refresh-cw","Catalog":"layers","Favorites":"star",
	"SearchHistory":"book-open","ToggleFavorite":"star","Related":"compass","SwitchZone":"arrow-left-right",
	"InspectRelated":"compass","Inspect":"eye","Filters":"settings","ToggleList":"menu",
	"View_split":"arrow-left-right"
}

## 所有变体只在工坊及其浮层内生效。缩略图与试手页保留各自的主题。
static func make_theme(font: Font, figures: Font) -> Theme:
	var theme := Theme.new()
	theme.default_font = font
	theme.set_type_variation("WorkshopBadge","Label")
	theme.set_font("font","WorkshopBadge",figures)
	_buttons(theme,"WorkshopButton",Color("153c54dc"),PAPER,CYAN)
	_buttons(theme,"WorkshopQuiet",Color("0b223474"),MUTED,CYAN)
	_buttons(theme,"WorkshopActive",CYAN,INK,INK)
	_buttons(theme,"WorkshopGold",GOLD,INK,INK)
	for axis in ["VScrollBar","HScrollBar"]:
		for part in ["scroll","grabber","grabber_highlight","grabber_pressed"]:
			var color: Color = {"scroll":Color("061624aa"),"grabber":Color("4a809e"),
				"grabber_highlight":CYAN,"grabber_pressed":PAPER}[part]
			var bar := Skylight.panel(color,3)
			bar.set_content_margin_all(5)
			theme.set_stylebox(part,axis,bar)
	return theme

static func _buttons(theme: Theme, role: StringName, fill: Color, ink: Color, icon: Color) -> void:
	theme.set_type_variation(role,"Button")
	theme.set_font_size("font_size",role,19)
	theme.set_constant("h_separation",role,6)
	theme.set_constant("icon_max_width",role,20)
	var bright := ink==INK
	var quiet := role==&"WorkshopQuiet"
	for state in ["normal","hover","pressed","disabled"]:
		var surface := fill
		var edge := Color.TRANSPARENT if bright or quiet else LINE
		if state=="hover":
			surface = fill.lightened(0.27) if bright else Color("235371")
			edge = PAPER if bright else CYAN
		elif state=="pressed":
			surface = fill.darkened(0.09) if bright else Color("23415c")
			edge = GOLD
		elif state=="disabled":
			surface = Color("14293a8c")
			edge = Color.TRANSPARENT
		var cap := panel(surface,0,edge,7)
		var pad := 6 if quiet else 9
		cap.content_margin_left = pad
		cap.content_margin_right = pad
		theme.set_stylebox(state,role,cap)
	for state in ["normal","hover","focus","pressed","hover_pressed","disabled"]:
		var tint := ink
		if state=="disabled": tint = Color("7896ae")
		elif state!="normal" and not bright: tint = PAPER
		theme.set_color("font_color" if state=="normal" else "font_"+state+"_color",role,tint)
		theme.set_color("icon_"+state+"_color",role,tint if state=="disabled" else icon)
	var focus := panel(Color.TRANSPARENT,0,GOLD,8)
	focus.set_expand_margin_all(2)
	focus.set_border_width_all(2)
	theme.set_stylebox("focus",role,focus)

static func panel(color: Color, padding: int, edge := LINE, cut := 10) -> StyleBoxFlat:
	var shape := Skylight.panel(color,0)
	shape.corner_detail = 1
	shape.corner_radius_top_left = cut
	shape.corner_radius_bottom_right = cut
	shape.set_border_width_all(1)
	shape.border_color = edge
	shape.set_content_margin_all(padding)
	return shape

static func pane(color := PANEL, padding := 10) -> StyleBoxFlat:
	var surface := panel(color,padding,Color("79bdd581"),14)
	surface.shadow_color = Color("00081599")
	surface.shadow_size = 9
	surface.shadow_offset = Vector2(0,4)
	return surface

static func icons(page: Control, root: String) -> void:
	for id: String in ICONS:
		var btn := page.find_child(id,true,false) as Button
		if not btn: continue
		btn.icon = load(root+ICONS[id]+".svg")

static func button(parent: Control, id: String, caption: String, primary := false, fill := false) -> Button:
	var btn := Button.new()
	btn.text = caption
	btn.name = id
	btn.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	btn.custom_minimum_size = Vector2(0,43)
	btn.theme_type_variation = &"WorkshopActive" if primary else &"WorkshopButton"
	if fill: Skylight.fill(btn)
	parent.add_child(btn)
	return btn

static func select(btn: Button, active: bool) -> void:
	btn.theme_type_variation = &"WorkshopActive" if active else &"WorkshopButton"

static func entry(parent: Control, id: String, hint: String) -> LineEdit:
	var field := LineEdit.new()
	field.name = id
	field.placeholder_text = hint
	field.clear_button_enabled = true
	field.custom_minimum_size.y = 49
	field.add_theme_font_size_override("font_size",20)
	field.add_theme_color_override("font_color",PAPER)
	field.add_theme_color_override("font_placeholder_color",MUTED)
	field.add_theme_color_override("caret_color",GOLD)
	field.add_theme_color_override("clear_button_color",CYAN)
	var style := panel(Color("03121fe0"),0,Color("54819c"),6)
	style.content_margin_left = 12
	style.content_margin_right = 8
	field.add_theme_stylebox_override("normal",style)
	var ring := style.duplicate() as StyleBoxFlat
	ring.bg_color = Color.TRANSPARENT
	ring.border_color = CYAN
	ring.set_border_width_all(2)
	field.add_theme_stylebox_override("focus",ring)
	Skylight.fill(field)
	parent.add_child(field)
	return field

static func plate(parent: Control, color: Color, padding := 8) -> PanelContainer:
	var box := PanelContainer.new()
	var bg := panel(color,padding)
	box.add_theme_stylebox_override("panel",bg)
	parent.add_child(box)
	return box
