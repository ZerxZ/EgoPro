extends "res://generated/egogui/page.gd"

const Palette := preload("res://generated/egogui/palette.gd")

var _sheet: PanelContainer
var _send: Button
var _choice := ""

func setup(model: Dictionary) -> void:
	mount(model)
	_sheet = plate(Palette.paper())
	var paper := _sheet.get_theme_stylebox("panel") as StyleBoxFlat
	paper.border_width_top = 9
	paper.border_color = Palette.primary()
	var body := Skylight.column(Skylight.pad(_sheet, 48, 36), 21)
	body.add_child(Skylight.label(words["letter.address"], 32, Palette.accent()))
	body.add_child(line(words["letter.note"], 28, Palette.ink()))
	body.add_child(line(words["letter.hint"], 21, Palette.muted()))
	var group := ButtonGroup.new()
	for choice: Dictionary in model.choices:
		var b := Skylight.button(choice.title)
		b.name = "Reply_" + choice.id
		b.toggle_mode = true
		b.button_group = group
		b.add_theme_stylebox_override("pressed", Skylight.panel(Palette.paper().lerp(Palette.primary(),0.18), 10))
		b.pressed.connect(func():
			_choice = choice.id
			_send.disabled = false
		)
		body.add_child(b)
		if group.get_buttons().size() == 1: b.grab_focus.call_deferred()
	var row := Skylight.row(body)
	Skylight.fill(action(row, "Back", "common.back", "back"))
	_send = Skylight.button(words["letter.send"],true)
	_send.name = "Send"
	_send.disabled = true
	_send.pressed.connect(func(): intent.emit("reply", {"id":_choice}))
	row.add_child(_send)
	Skylight.fill(_send)
	_sheet.minimum_size_changed.connect(adapt)
	adapt()

func adapt() -> void:
	if not _sheet: return
	_sheet.size = Vector2(770 if tall else 840, _sheet.get_combined_minimum_size().y)
	_sheet.position = (canvas.size-_sheet.size)/2
