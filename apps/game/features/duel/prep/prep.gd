extends Control

signal start_match(self_deck: String, opponent_deck: String)
signal back_requested

const Skylight := preload("res://generated/egogui/skin.gd")
const Nav := preload("res://generated/egogui/navigation_button.gd")
const Picker := preload("res://features/duel/prep/picker.tscn")
const PersonPicker := preload("../arena/seat_picker.gd")
const Choice := preload("../arena/seat_choice.gd")
const SwapIcon := preload("res://generated/starcity/art/icons/arrow-left-right.svg")
const StartIcon := preload("res://generated/starcity/art/icons/swords.svg")

var _words: Dictionary
var _decks: Array
var _selected: Array[int]
var _editing: Button
var _dialog: Control
var _start: Button
var _tag_start: Button
var _swap_decks: Button
var _subheading: Label
var _model: Dictionary
var _speaker := Choice.new()
var _talk := CheckButton.new()
var _note: Label

func setup(model: Dictionary) -> void:
	_model = model
	_words = model.text
	_decks = model.decks
	_selected = [_index(model.deck_id), _index(model.opponent_id)]
	%SelfDeck.setup(_words, model.player_name, false)
	var person: Dictionary = model.get("rival",model.duelists.front())
	%OpponentDeck.setup(_words, person.name, true)
	_speaker.configure(person,"",_words["prep.speaker"])
	%SelfDeck.pressed.connect(_pick.bind(0))
	%OpponentDeck.pressed.connect(_pick.bind(1))
	_display()
	_build_menu()
	%Medal.draw.connect(_versus)
	%Versus.item_rect_changed.connect(_place_medal)
	%TagLineup.pick_requested.connect(_pick_seat)
	%TagLineup.guidance_changed.connect(_note.set_text)
	resized.connect(_fit)
	_change_format(model.get("tag_seats",[]).size() == 4)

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
	_subheading = Skylight.label(_words["prep.bot"], 21, Color("bdeeff"))
	title.add_child(_subheading)
	_swap_decks = Nav.new()
	_swap_decks.configure("SwapDecks", _words["prep.swap"], SwapIcon, "sky")
	_swap_decks.custom_minimum_size.x = 190
	_swap_decks.pressed.connect(_swap)
	%Header.add_child(_swap_decks)
	var formats := ButtonGroup.new()
	for dual: bool in [false,true]:
		var button := Skylight.button(_words["arena.tag" if dual else "arena.single"])
		button.name = "PlayTag" if dual else "PlaySingle"
		button.toggle_mode = true
		button.button_group = formats
		button.custom_minimum_size.x = 170
		for style in ["pressed","hover_pressed"]:
			button.add_theme_stylebox_override(style,Skylight.panel(Skylight.SUN,10))
		button.pressed.connect(_change_format.bind(dual))
		%Header.add_child(button)
	_speaker.name = "Rival"
	_speaker.pressed.connect(_pick_seat.bind(_words["prep.rival"],_speaker,_model.duelists))
	%Footer.add_child(_speaker)
	_talk.name = "RivalLines"
	_talk.text = _words["duel.line.toggle"]
	_talk.button_pressed = _model.get("speak",true)
	_talk.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	_talk.add_theme_font_size_override("font_size",22)
	_talk.add_theme_constant_override("h_separation",12)
	_talk.add_theme_color_override("font_color",Color.WHITE)
	_talk.add_theme_color_override("font_pressed_color",Skylight.SUN)
	%Footer.add_child(_talk)
	_note = Skylight.label(_words["prep.note"], 18, Color("d4f4ff"))
	_note.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_note.add_theme_color_override("font_shadow_color", Color("082946"))
	_note.add_theme_constant_override("shadow_offset_y", 2)
	Skylight.fill(_note)
	%Footer.add_child(_note)
	_start = Nav.new()
	_start.configure("StartMatch", _words["prep.start"], StartIcon, "primary")
	_start.pressed.connect(_begin)
	%Footer.add_child(_start)
	_tag_start = Nav.new()
	_tag_start.configure("StartTag", _words["tag_prep.start"], StartIcon, "primary")
	_tag_start.pressed.connect(_begin_tag)
	%Footer.add_child(_tag_start)

func _change_format(dual: bool) -> void:
	if is_instance_valid(_dialog): return
	%Header.get_node("PlayTag" if dual else "PlaySingle").button_pressed = true
	for control: Control in [%Versus,%Medal,_speaker,_swap_decks,_start]:
		control.visible = not dual
	%TagLineup.visible = dual
	_tag_start.visible = dual
	if dual and %TagLineup.get_child_count() == 0:
		%TagLineup.prepare(_model,_decks[_selected[0]],_speaker.item,_decks[_selected[1]])
	_subheading.text = _words["tag_prep.title" if dual else "prep.bot"]
	_talk.text = _words["tag_prep.lines" if dual else "duel.line.toggle"]
	_note.text = %TagLineup.guidance() if dual else _words["prep.note"]
	_note.add_theme_font_size_override("font_size",21 if dual else 18)
	_fit()
	var primary := _tag_start if dual else _start
	primary.grab_focus.call_deferred()

func _fit() -> void:
	var narrow := size.x < 1050
	var dual: bool = %TagLineup.visible
	var x := roundi(maxf(28.0, (size.x - (1480 if dual else 1240)) / 2.0))
	var height := 876 if dual else 840
	var y := roundi(maxf(16.0 if dual else 28.0, (size.y - (1480 if narrow else height)) / 2.0))
	%Column.add_theme_constant_override("separation",14 if dual else 28)
	for side in ["margin_left", "margin_right"]:
		%Insets.add_theme_constant_override(side, x)
	for side in ["margin_top", "margin_bottom"]:
		%Insets.add_theme_constant_override(side, y + 6)
	_subheading.visible = size.x > 1120
	_speaker.custom_minimum_size = Vector2(308 if narrow else 354, 96)
	_note.visible = dual or not narrow
	_speaker.size_flags_horizontal = SIZE_EXPAND_FILL if narrow else SIZE_FILL
	_start.custom_minimum_size = Vector2(254 if narrow else 364, 88)
	_tag_start.custom_minimum_size = Vector2(254 if narrow else 332, 84)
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

func _pick_seat(seat: String, source: Button, options: Array) -> void:
	if is_instance_valid(_dialog): return
	_editing = source
	_dialog = PersonPicker.new()
	_open_modal()
	_dialog.closed.connect(close_modal)
	_dialog.setup(_words,seat,source,options)

func _pick(index: int) -> void:
	if is_instance_valid(_dialog): return
	_editing = %SelfDeck if index == 0 else %OpponentDeck
	_dialog = Picker.instantiate()
	_open_modal()
	_dialog.cancel.connect(close_modal)
	_dialog.chosen.connect(_assign.bind(index))
	var seat: String = _words["prep.mine" if index == 0 else "prep.rival"]
	_dialog.setup(_words, _decks, _selected[index], seat)

func _open_modal() -> void:
	%Insets.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_DISABLED
	%Insets.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	add_child(_dialog)

func _assign(choice: int, index: int) -> void:
	_selected[index] = choice
	close_modal()
	_display()

func close_modal() -> bool:
	if not is_instance_valid(_dialog): return false
	if _editing == _speaker: %OpponentDeck.rename_duelist(_speaker.item.name)
	_dialog.hide()
	_dialog.queue_free()
	_dialog = null
	%Insets.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_INHERITED
	%Insets.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_INHERITED
	_editing.grab_focus.call_deferred()
	return true

func _begin() -> void:
	if is_instance_valid(_dialog) or _start.disabled or not _start.visible: return
	_start.disabled = true
	_model.tag_seats = []
	_model.rival = _speaker.item
	_model.speak = _talk.button_pressed
	start_match.emit(_decks[_selected[0]].id, _decks[_selected[1]].id)

func _begin_tag() -> void:
	if is_instance_valid(_dialog) or _tag_start.disabled or not _tag_start.visible: return
	_tag_start.disabled = true
	_model.tag_seats = %TagLineup.selection()
	_model.partner_mode = %TagLineup.partner_mode
	_model.rival = _model.tag_seats[2].person
	_model.speak = _talk.button_pressed
	start_match.emit(_model.tag_seats[0].deck.id,_model.tag_seats[2].deck.id)
