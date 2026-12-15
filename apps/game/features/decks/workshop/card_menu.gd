extends "res://generated/egogui/decks/editor_sheet.gd"

signal chosen(action: String)
signal inspect

const Selection = preload("selection.gd")

func setup(text: Dictionary, card: Dictionary, count: int, zone: String, favorite: bool) -> void:
	open_sheet(text,"workshop.card_options","CloseCardMenu")
	_panel.custom_minimum_size = Vector2(510,736)
	var selection := Selection.new()
	content.add_child(selection)
	selection.custom_minimum_size.y = 610
	selection.setup(text)
	selection.fit(false)
	selection.display(card,count,zone,favorite)
	selection.action_requested.connect(chosen.emit)
	selection.inspect_requested.connect(inspect.emit)
