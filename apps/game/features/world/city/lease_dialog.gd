extends ColorRect

signal confirm(action: String, payload: Dictionary)
signal dismiss

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")

var source: Button

func setup(words: Dictionary, operation: String, terms: Dictionary, origin: Button) -> void:
	source = origin
	name = "LeaseDialog"
	color = Color(Palette.night(),0.73)
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	var center := CenterContainer.new()
	add_child(center)
	center.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	var sheet := PanelContainer.new()
	sheet.custom_minimum_size.x = 630
	sheet.add_theme_stylebox_override("panel",Skylight.sheet())
	center.add_child(sheet)
	var column := Skylight.column(Skylight.pad(sheet,38,32),22)
	var title := Skylight.label(words["housing.ask_"+operation].format(terms),29,Palette.ink())
	title.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	column.add_child(title)
	var detail := Skylight.label(words["housing.detail_"+operation].format(terms),23,Palette.muted())
	detail.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	column.add_child(detail)
	var buttons := Skylight.row(column,18)
	var cancel := Skylight.button(words["common.cancel"])
	cancel.name = "CancelLease"
	cancel.pressed.connect(dismiss.emit)
	var accept := Skylight.button(words["housing.confirm_"+operation],true)
	accept.name = "ConfirmLease"
	var payload := {"id":terms.id,"suite":terms.suite}
	if operation == "move": payload.target = terms.target
	accept.pressed.connect(confirm.emit.bind("housing_"+operation,payload))
	for button in [cancel,accept]:
		buttons.add_child(button)
		Skylight.fill(button)
	cancel.grab_focus.call_deferred()
