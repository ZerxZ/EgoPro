extends ColorRect

signal cancel
signal chosen(index: int)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Choice := preload("res://features/duel/prep/choice.gd")

var _decks: Array
var _items: Array[Choice] = []
var _selected: int
var _count_text: String
var _count: Label
var _hint: Label
var _confirm: Button

func setup(words: Dictionary, decks: Array, selected: int, role: String) -> void:
	_decks = decks
	_count_text = words["draft.count"]
	var paper := Skylight.sheet()
	paper.set_content_margin_all(24)
	%Sheet.add_theme_stylebox_override("panel",paper)
	var title := Skylight.label(words["prep.picker"].format({"side":role}),29,Palette.ink())
	Skylight.fill(title)
	%Header.add_child(title)
	var back := Skylight.button(words["common.back"])
	back.name = "CancelDeck"
	back.pressed.connect(cancel.emit)
	%Header.add_child(back)
	for i in decks.size():
		var tile := Choice.new()
		tile.name = "Choice_%d" % i
		Skylight.fill(tile)
		Skylight.fill(tile, true)
		%Choices.add_child(tile)
		tile.setup(decks[i])
		tile.pressed.connect(_pick.bind(i))
		_items.append(tile)
	_count = Skylight.label("",20,Palette.accent())
	%Details.add_child(_count)
	_hint = Skylight.label("",20,Palette.ink())
	_hint.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	%Details.add_child(_hint)
	_confirm = Skylight.button(words["prep.accept"],true)
	_confirm.name = "ConfirmDeck"
	_confirm.custom_minimum_size = Vector2(214,70)
	_confirm.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	_confirm.pressed.connect(func(): chosen.emit(_selected))
	%Summary.add_child(_confirm)
	var order: Array = [back] + _items + [_confirm]
	for i in order.size():
		var button := order[i] as Button
		button.focus_previous = button.get_path_to(order[i-1])
		button.focus_next = button.get_path_to(order[(i+1)%order.size()])
	resized.connect(_fit)
	_fit()
	_pick(selected)
	_items[_selected].grab_focus.call_deferred()

func _fit() -> void:
	var narrow := size.x < 1050
	var bounds := Vector2(minf(size.x - 42,1200), minf(size.y - 48,1220 if narrow else 780))
	%Sheet.size = bounds
	%Sheet.position = (size-bounds)/2
	%Choices.columns = 2 if narrow else 3
	%Summary.vertical = narrow
	for item in _items:
		item.custom_minimum_size.y = 242 if narrow else 218

func _pick(index: int) -> void:
	_selected = index
	var deck: Dictionary = _decks[index]
	_count.text = _count_text.format({"main":deck.main_count,"extra":deck.extra_count})
	_hint.text = deck.description
	for i in _items.size():
		_items[i].mark(i == index)

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed:
		if event.button_index == MOUSE_BUTTON_LEFT and not %Sheet.get_rect().has_point(event.position):
			accept_event()
			cancel.emit()
