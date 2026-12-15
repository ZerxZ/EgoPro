extends RefCounted

const Skylight = preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const INK := Color("07182b")
const PAPER := Color("f3f8ff")
const MUTED := Color("a6c4d9")
const CYAN := Color("66e4ff")
const GOLD := Color("ffce68")
const VIOLET := Color("b8adff")
const WARNING := Color("ff90a3")
const LINE := Color("477694a3")
# 分区、卡种与禁限表的识别色独立于玩家的界面主题。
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
	var glow := Palette.glow()
	var deep := Palette.deep()
	var gold_ink := Palette.on_gold()
	_buttons(theme,"WorkshopButton",deep,PAPER,glow)
	_buttons(theme,"WorkshopTile",deep,PAPER,glow)
	_buttons(theme,"WorkshopQuiet",Color(deep,0.54),MUTED,glow)
	_buttons(theme,"WorkshopActive",glow,INK,INK)
	_buttons(theme,"WorkshopGold",Palette.gold(),gold_ink,gold_ink)
	var rail_colors := {"scroll":Color(Palette.night(),0.76),"grabber":deep.lerp(glow,0.42),
		"grabber_highlight":glow,"grabber_pressed":PAPER}
	for axis in ["VScrollBar","HScrollBar"]:
		for part: String in rail_colors:
			var bar := Skylight.panel(rail_colors[part],3)
			bar.set_content_margin_all(5)
			theme.set_stylebox(part,axis,bar)
	return theme

static func _buttons(theme: Theme, role: StringName, fill: Color, ink: Color, icon: Color) -> void:
	theme.set_type_variation(role,"Button")
	theme.set_font_size("font_size",role,19)
	theme.set_constant("h_separation",role,6)
	theme.set_constant("icon_max_width",role,20)
	var bright := role in [&"WorkshopActive",&"WorkshopGold"]
	var quiet := role==&"WorkshopQuiet"
	# 较高的缩略图保持直边，以免悬停或聚焦时斜边侵入相邻卡位。
	var tile := role==&"WorkshopTile"
	var glow := Palette.glow()
	var night := Palette.night()
	for state in ["normal","hover","pressed","disabled"]:
		var surface := fill
		var edge := fill.darkened(0.23) if bright else Color(glow,0.12 if quiet else 0.4)
		if state=="hover":
			surface = fill.lightened(0.18) if bright else Palette.deep().lerp(glow,0.16)
			edge = PAPER if bright else glow
		elif state=="pressed":
			surface = fill.darkened(0.07) if bright else night
			edge = Palette.gold()
		elif state=="disabled":
			surface = Color(night,0.65)
			edge = Color.TRANSPARENT
		var cap := Skylight.panel(surface,5)
		if not tile: cap.skew.x = -0.10
		cap.border_color = edge
		cap.set_border_width_all(1)
		cap.border_width_bottom = 1 if state in ["disabled","pressed"] else 2
		cap.set_content_margin_all(0)
		var pad := 6 if quiet else 9
		cap.content_margin_left = pad
		cap.content_margin_right = pad
		theme.set_stylebox(state,role,cap)
		if state=="pressed": theme.set_stylebox("hover_pressed",role,cap)
	for state in ["normal","hover","focus","pressed","hover_pressed","disabled"]:
		var tint := ink
		if state=="disabled": tint = Color("7896ae")
		elif state!="normal" and not bright: tint = PAPER
		theme.set_color("font_color" if state=="normal" else "font_"+state+"_color",role,tint)
		theme.set_color("icon_"+state+"_color",role,tint if state=="disabled" else icon)
	var focus := Palette.ring()
	if tile: focus.skew = Vector2.ZERO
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

static func pane(padding := 10, opacity := 0.88) -> StyleBoxFlat:
	var surface := panel(Color(Palette.night(),opacity),padding,Color(Palette.glow(),0.42),14)
	surface.shadow_color = Color(Palette.night().darkened(0.6),0.60)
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
	dress_entry(field)
	Skylight.fill(field)
	parent.add_child(field)
	return field

static func dress_entry(field: LineEdit) -> void:
	field.add_theme_color_override("font_color",PAPER)
	field.add_theme_color_override("font_placeholder_color",MUTED)
	field.add_theme_color_override("caret_color",Palette.gold())
	field.add_theme_color_override("clear_button_color",Palette.glow())
	var style := panel(Color(Palette.night(),0.95),0,Color(Palette.glow(),0.52),6)
	style.content_margin_left = 12
	style.content_margin_right = 8
	field.add_theme_stylebox_override("normal",style)
	var ring := style.duplicate() as StyleBoxFlat
	ring.bg_color = Color.TRANSPARENT
	ring.border_color = Palette.glow()
	ring.set_border_width_all(2)
	field.add_theme_stylebox_override("focus",ring)

static func plate(parent: Control, color: Color, padding := 8) -> PanelContainer:
	var box := PanelContainer.new()
	var bg := panel(color,padding)
	box.add_theme_stylebox_override("panel",bg)
	parent.add_child(box)
	return box
