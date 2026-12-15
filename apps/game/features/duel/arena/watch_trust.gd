extends ColorRect

signal resolved(allow: bool)

const Style := preload("res://generated/egogui/skin.gd")
const HUD := preload("../match/chrome.gd")

func setup(words: Dictionary, directory: String) -> void:
	color = Color("030e20cc")
	z_index = 8
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	var center := CenterContainer.new()
	add_child(center)
	center.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	var sheet := PanelContainer.new()
	sheet.custom_minimum_size.x = 710
	HUD.panel(sheet,HUD.GOLD,30)
	center.add_child(sheet)
	var body := Style.column(sheet,20)
	body.add_child(Style.label(words["arena.local_trust"],30,HUD.GOLD))
	var path := Style.label(directory,21,HUD.LIGHT)
	path.text_direction = Control.TEXT_DIRECTION_LTR
	path.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	var scroll := ScrollContainer.new()
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	scroll.custom_minimum_size.y = 84
	Style.fill(path)
	scroll.add_child(path)
	body.add_child(scroll)
	var note := Style.label(words["arena.local_explain"],22,HUD.FOREGROUND)
	note.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	body.add_child(note)
	var row := Style.row(body,16)
	var cancel := HUD.button(row,"CancelLocalWatch",words["arena.cancel"],resolved.emit.bind(false),false,62)
	var accept := HUD.button(row,"ConfirmLocalWatch",words["arena.local_accept"],resolved.emit.bind(true),true,62)
	Style.fill(cancel)
	Style.fill(accept)
	cancel.grab_focus.call_deferred()
