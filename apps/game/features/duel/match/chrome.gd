extends RefCounted

const Style := preload("res://generated/egogui/skin.gd")
const LIGHT := Color("bcf0ff")
const GOLD := Color("ffe292")
const PINK := Color("ffa5b7")
const INK := Color("0a1e35fa")

static func panel(parent: Control, edge := LIGHT, pad := 14) -> void:
	var box := Style.panel(INK,12)
	box.set_content_margin_all(pad)
	box.border_width_top = 3
	box.border_color = edge
	parent.add_theme_stylebox_override("panel",box)

static func button(parent: Control, id: String, caption: String, click: Callable, accent := false, height := 49) -> Button:
	var btn := Style.button(caption,true)
	btn.name = id
	btn.clip_text = true
	btn.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	btn.custom_minimum_size = Vector2(0,height)
	btn.add_theme_font_size_override("font_size",18)
	btn.pressed.connect(click)
	var bg := Style.panel(Color("185787") if accent else Color("153554"),7)
	bg.content_margin_left = 9
	bg.content_margin_right = 9
	bg.corner_radius_bottom_right = 1
	bg.border_width_left = 3
	bg.border_color = GOLD if accent else Color("4c9ac5")
	btn.add_theme_stylebox_override("normal",bg)
	for variant in ["hover","pressed","disabled"]:
		var other := btn.get_theme_stylebox(variant)
		other.content_margin_left = 9
		other.content_margin_right = 9
	parent.add_child(btn)
	return btn

static func scroll(parent: Control) -> VBoxContainer:
	var view := ScrollContainer.new()
	view.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	view.follow_focus = true
	Style.fill(view,true)
	parent.add_child(view)
	var stack := Style.column(view,7)
	Style.fill(stack)
	return stack

static func empty(parent: Node) -> void:
	for child in parent.get_children():
		parent.remove_child(child)
		child.queue_free()
