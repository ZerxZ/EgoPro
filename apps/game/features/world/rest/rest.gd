extends "res://generated/egogui/page.gd"

const Palette := preload("res://generated/egogui/palette.gd")

var _box: PanelContainer

func setup(model: Dictionary) -> void:
	mount(model)
	_box = plate(Palette.paper())
	var column := Skylight.column(Skylight.pad(_box,42,38),22)
	column.add_child(Skylight.label(words["rest.title"],38,Palette.ink()))
	column.add_child(line(words["rest.note"],25,Palette.muted()))
	var choices := Skylight.row(column,14)
	var cancel := action(choices,"Back","common.cancel","back")
	Skylight.fill(cancel)
	Skylight.fill(action(choices,"Confirm","rest.continue","confirm",true))
	cancel.grab_focus.call_deferred()
	adapt()

func adapt() -> void:
	if not _box: return
	_box.size = Vector2(670,290)
	_box.position = (canvas.size-_box.size)/2
