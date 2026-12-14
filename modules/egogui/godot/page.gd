extends Control

signal intent(action: String, payload: Dictionary)
const Skylight = preload("res://generated/egogui/skin.gd")
var words: Dictionary
var canvas: Control
var tall := false

func mount(model: Dictionary) -> void:
	words = model.text
	canvas = get_node_or_null("Workspace")
	if not canvas:
		canvas = Control.new()
		add_child(canvas)
	resized.connect(_resize)
	_resize()

func _resize() -> void:
	if size.x < 1 or size.y < 1: return
	tall = size.y > size.x * 1.05
	var design := Vector2(860, 1440) if tall else Vector2(1440, 840)
	var zoom := minf(size.x / design.x, size.y / design.y)
	canvas.scale = Vector2.ONE * zoom
	canvas.size = size / zoom
	adapt()

func adapt() -> void:
	pass

func action(to: Control, id: String, key: String, verb: String, primary := false, payload := {}) -> Button:
	var btn := Skylight.button(words[key], primary)
	btn.name = id
	btn.pressed.connect(func(): intent.emit(verb, payload))
	to.add_child(btn)
	return btn

func plate(color: Color, radius: int = 18) -> PanelContainer:
	var node := PanelContainer.new()
	var bg := Skylight.panel(color, radius)
	bg.shadow_color = Color("06264244")
	bg.shadow_size = 14
	bg.shadow_offset = Vector2(0, 6)
	node.add_theme_stylebox_override("panel", bg)
	canvas.add_child(node)
	return node

func line(caption: String, pixels: int, color: Color) -> Label:
	var item := Skylight.label(caption, pixels, color)
	item.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	return item
