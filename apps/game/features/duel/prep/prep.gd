extends Control

signal start_match(self_deck: String, opponent_deck: String)
signal back_requested

const Skylight := preload("res://generated/egogui/skin.gd")
const Nav := preload("res://generated/egogui/navigation_button.gd")
const Picker := preload("res://features/duel/prep/picker.tscn")
const SwapIcon := preload("res://generated/starcity/art/icons/arrow-left-right.svg")
const StartIcon := preload("res://generated/starcity/art/icons/swords.svg")

var _words: Dictionary
var _decks: Array
var _selected: Array[int]
var _editing: Button
var _dialog: Control
var _start: Button
var _focus: Array[Button]
var _subheading: Label

func setup(model: Dictionary) -> void:
	_words = model.text
	_decks = model.decks
	_selected = [_index(model.deck_id), _index(model.opponent_id)]
	%SelfDeck.setup(_words, model.player_name, false)
	%OpponentDeck.setup(_words, _words["prep.bot"], true)
	%SelfDeck.pressed.connect(_pick.bind(0))
	%OpponentDeck.pressed.connect(_pick.bind(1))
	_display()
	_build_menu()
	%Medal.draw.connect(_versus)
	%Versus.item_rect_changed.connect(_place_medal)
	resized.connect(_fit)
	_fit()
	_start.grab_focus.call_deferred()

func _index(id: String) -> int:
	return maxi(0, _decks.find_custom(func(deck: Dictionary) -> bool: return deck.id == id))

func _build_menu() -> void:
	var back := Skylight.button(_words["common.back"])
	back.name = "Back"
	back.pressed.connect(back_requested.emit)
	%Header.add_child(back)
	var band := PanelContainer.new()
	var navy := Skylight.panel(Color("103555f5"), 10)
	navy.border_width_left = 7
	navy.border_color = Color("64dffe")
	band.add_theme_stylebox_override("panel", navy)
	Skylight.fill(band)
	%Header.add_child(band)
	var title := Skylight.row(Skylight.pad(band, 24, 0), 20)
	title.add_child(Skylight.label(_words["prep.title"], 30, Color.WHITE))
	_subheading = Skylight.label(_words["prep.mode"], 21, Color("bdeeff"))
	title.add_child(_subheading)
	var swap := Nav.new()
	swap.configure("SwapDecks", _words["prep.swap"], SwapIcon, "sky")
	swap.custom_minimum_size.x = 204
	swap.pressed.connect(_swap)
	%Header.add_child(swap)
	var note := Skylight.label(_words["prep.note"], 21, Color("d4f4ff"))
	note.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	note.add_theme_color_override("font_shadow_color", Color("082946"))
	note.add_theme_constant_override("shadow_offset_y", 2)
	Skylight.fill(note)
	%Footer.add_child(note)
	_start = Nav.new()
	_start.configure("StartMatch", _words["prep.start"], StartIcon, "primary")
	_start.pressed.connect(_begin)
	%Footer.add_child(_start)
	_focus = [back, swap, %SelfDeck, %OpponentDeck, _start]
	for i in _focus.size():
		var item := _focus[i]
		item.focus_previous = item.get_path_to(_focus[i - 1])
		item.focus_next = item.get_path_to(_focus[(i + 1) % _focus.size()])

func _fit() -> void:
	var narrow := size.x < 1050
	var x := roundi(maxf(28.0, (size.x - 1240) / 2.0))
	var y := roundi(maxf(28.0, (size.y - (1480 if narrow else 840)) / 2.0))
	for side in ["margin_left", "margin_right"]:
		%Insets.add_theme_constant_override(side, x)
	for side in ["margin_top", "margin_bottom"]:
		%Insets.add_theme_constant_override(side, y + 6)
	_subheading.visible = size.x > 790
	_start.custom_minimum_size = Vector2(332 if narrow else 394, 88)
	_place_medal.call_deferred()

func _place_medal() -> void:
	%Medal.size = Vector2(100, 78)
	%Medal.position = %Insets.position + %Column.position + %Versus.position + (%Versus.size - %Medal.size) * 0.5
	%Medal.queue_redraw()

func _versus() -> void:
	var frame := PackedVector2Array([Vector2(18, 6), Vector2(100, 6), Vector2(82, 72), Vector2(0, 72)])
	%Medal.draw_colored_polygon(frame, Color("103555"))
	frame.append(frame[0])
	%Medal.draw_polyline(frame, Color("add8e6"), 3, true)
	%Medal.draw_string(get_theme_default_font(), Vector2(0, 50), _words["prep.versus"], HORIZONTAL_ALIGNMENT_CENTER, 100, 31, Color.WHITE)

func _display() -> void:
	%SelfDeck.show_deck(_decks[_selected[0]])
	%OpponentDeck.show_deck(_decks[_selected[1]])

func _swap() -> void:
	_selected.reverse()
	_display()

func _pick(index: int) -> void:
	if is_instance_valid(_dialog): return
	_editing = %SelfDeck if index == 0 else %OpponentDeck
	for item in _focus:
		item.focus_mode = Control.FOCUS_NONE
	_dialog = Picker.instantiate()
	add_child(_dialog)
	_dialog.cancel.connect(close_modal)
	_dialog.chosen.connect(_assign.bind(index))
	var seat: String = _words["prep.mine" if index == 0 else "prep.rival"]
	_dialog.setup(_words, _decks, _selected[index], seat)

func _assign(choice: int, index: int) -> void:
	_selected[index] = choice
	close_modal()
	_display()

func close_modal() -> bool:
	if not is_instance_valid(_dialog): return false
	_dialog.hide()
	_dialog.queue_free()
	_dialog = null
	for item in _focus:
		item.focus_mode = Control.FOCUS_ALL
	_editing.grab_focus.call_deferred()
	return true

func _begin() -> void:
	if is_instance_valid(_dialog) or _start.disabled: return
	start_match.emit(_decks[_selected[0]].id, _decks[_selected[1]].id)
