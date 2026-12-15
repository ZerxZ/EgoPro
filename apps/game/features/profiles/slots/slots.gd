extends "res://generated/egogui/page.gd"

const Palette := preload("res://generated/egogui/palette.gd")

var _panel: PanelContainer

func setup(model: Dictionary) -> void:
	mount(model)
	_panel = plate(Palette.paper())
	var box := Skylight.column(Skylight.pad(_panel,34,32),22)
	var header := Skylight.row(box,20)
	action(header,"Back","common.back","back")
	header.add_child(Skylight.label(words["title.profiles"],34,Palette.ink()))
	var scroll := ScrollContainer.new()
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	scroll.follow_focus = true
	Skylight.fill(scroll,true)
	box.add_child(scroll)
	var list := Skylight.column(scroll,14)
	Skylight.fill(list)
	var index := 0
	for p: Dictionary in model.profiles:
		var b := action(list,"Slot_%d" % index,"title.continue","resume",false,{"id":p.id})
		b.text = "%02d     %s      /      %s     ·    %d DP\n        %s" % [index+1,p.name, words["city.day"].format(p),p.dp,p.deck]
		b.alignment = HORIZONTAL_ALIGNMENT_LEFT
		b.custom_minimum_size.y = 105
		if index == 0: b.grab_focus.call_deferred()
		index += 1
	if index == 0: header.get_child(0).grab_focus.call_deferred()
	adapt()

func adapt() -> void:
	if not _panel: return
	_panel.size = Vector2(780, minf(1100,canvas.size.y-128))
	_panel.position = (canvas.size-_panel.size)/2
