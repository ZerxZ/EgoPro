extends Control

signal start_match(self_deck: String, opponent_deck: String)
signal back_requested

const Skylight := preload("res://generated/egogui/skin.gd")
const HUD := preload("../match/chrome.gd")
const Formation := preload("../formation/formation.gd")
const Picker := preload("res://features/duel/prep/picker.tscn")
const FreePicker := preload("free_picker.gd")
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
	%Medal.draw.connect(func(): %Medal.draw_texture_rect(Formation.Emblem,Rect2(Vector2.ZERO,%Medal.size),false))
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
	Formation.back(back)
	var title := Skylight.row(%Header, 18)
	Skylight.fill(title)
	var heading := Skylight.label(_words["prep.title"],32,HUD.Palette.ink())
	heading.add_theme_font_override("font",Formation.heavy(self))
	title.add_child(heading)
	_subheading = Skylight.label(_words["prep.bot"],20, HUD.Palette.accent())
	title.add_child(_subheading)
	_swap_decks = Button.new()
	_swap_decks.name = "SwapDecks"
	_swap_decks.text = _words["prep.swap"]
	_swap_decks.icon = SwapIcon
	Formation.paint(_swap_decks)
	_swap_decks.custom_minimum_size.x = 168
	_swap_decks.pressed.connect(_swap)
	%Header.add_child(_swap_decks)
	var formats := ButtonGroup.new()
	for dual: bool in [false,true]:
		var button := HUD.mode_button(_words["arena.tag" if dual else "arena.single"])
		button.name = "PlayTag" if dual else "PlaySingle"
		Formation.paint(button,"tab")
		button.toggle_mode = true
		button.button_group = formats
		button.custom_minimum_size.x = 170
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
	for key in ["font_color","font_pressed_color","font_hover_color","font_hover_pressed_color","font_focus_color"]:
		_talk.add_theme_color_override(key,HUD.Palette.ink())
	_talk.add_theme_icon_override("checked",preload("res://generated/starcity/art/icons/switch_on.svg"))
	_talk.add_theme_icon_override("unchecked",preload("res://generated/starcity/art/icons/switch_off.svg"))
	%Footer.add_child(_talk)
	_note = Skylight.label(_words["prep.note"], 18, HUD.Palette.ink())
	_note.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	Skylight.fill(_note)
	%Footer.add_child(_note)
	_start = Formation.launch(%Footer,"StartMatch",_words["prep.start"],StartIcon,_begin)
	_tag_start = Formation.launch(%Footer,"StartTag",_words["tag_prep.start"],StartIcon,_begin_tag)

func _change_format(dual: bool) -> void:
	if is_instance_valid(_dialog): return
	if %TagLineup.get_child_count()>0 and dual!=%TagLineup.visible:
		if dual:
			%TagLineup.set_leads(_decks[_selected[0]],_speaker.item,_decks[_selected[1]])
		else:
			var seats: Array = %TagLineup.selection()
			_selected = [_index(seats[0].deck.id),_index(seats[2].deck.id)]
			_speaker.select(seats[2].person)
			%OpponentDeck.rename_duelist(_speaker.item.name)
			_display()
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
	if not dual and _model.get("free_duel",false):
		var local := _decks.any(func(deck: Dictionary): return deck.external)
		_note.text = _words["prep.local_hint" if local else "prep.source_hint"]
		if _model.get("roster_issue","")!="": _note.text = _words[_model.roster_issue]
	_note.add_theme_font_size_override("font_size",21 if dual else 18)
	_fit()
	var primary := _tag_start if dual else _start
	primary.grab_focus.call_deferred()
	if not dual:
		Formation.arrive.call_deferred(%SelfDeck)
		Formation.arrive.call_deferred(%OpponentDeck,0.036)
		Formation.arrive.call_deferred(%Medal,0.09)

func _fit() -> void:
	var narrow := size.x < 1050
	var dual: bool = %TagLineup.visible
	var x := roundi(maxf(28.0, (size.x - (1380 if dual else 1240)) / 2.0))
	var height := 876 if dual else 840
	var y := roundi(maxf(16.0 if dual else 28.0, (size.y - (1480 if narrow else height)) / 2.0))
	%Column.add_theme_constant_override("separation",14 if dual else 24)
	%Footer.add_theme_constant_override("separation",16 if narrow else 22)
	for side in ["margin_left", "margin_right"]:
		%Insets.add_theme_constant_override(side, x)
	for side in ["margin_top", "margin_bottom"]:
		%Insets.add_theme_constant_override(side, y + 6)
	_subheading.visible = size.x > 1120
	_speaker.custom_minimum_size = Vector2(285 if narrow else 310, 86)
	_note.visible = dual or not narrow
	_speaker.size_flags_horizontal = SIZE_EXPAND_FILL if narrow else SIZE_FILL
	_start.custom_minimum_size = Vector2(254 if narrow else 364, 88)
	_tag_start.custom_minimum_size = Vector2(254 if narrow else 332, 84)
	_place_medal.call_deferred()

func _place_medal() -> void:
	%Medal.size = Vector2(160,104)
	%Medal.position = %Insets.position + %Column.position + %Versus.position + (%Versus.size - %Medal.size) * 0.5
	%Medal.queue_redraw()

func _display() -> void:
	%SelfDeck.show_deck(_decks[_selected[0]])
	%OpponentDeck.show_deck(_decks[_selected[1]])

func _swap() -> void:
	_selected.reverse()
	_display()

func _pick_seat(seat: String, source: Button, options: Array) -> void:
	if is_instance_valid(_dialog): return
	_editing = source
	if _model.get("free_duel",false) and source.item.has("art"):
		_deck_boxes(_index(source.item.id),seat,true)
		return
	_dialog = PersonPicker.new()
	_open_modal()
	_dialog.closed.connect(close_modal)
	_dialog.setup(_words,seat,source,options)

func _pick(index: int) -> void:
	if is_instance_valid(_dialog): return
	_editing = %SelfDeck if index == 0 else %OpponentDeck
	var seat: String = _words["prep.mine" if index == 0 else "prep.rival"]
	if _model.get("free_duel",false):
		_deck_boxes(_selected[index],seat,false)
		return
	_dialog = Picker.instantiate()
	_open_modal()
	_dialog.cancel.connect(close_modal)
	_dialog.chosen.connect(_assign.bind(index))
	_dialog.setup(_words, _decks, _selected[index], seat)

func _deck_boxes(index: int, seat: String, tag: bool) -> void:
	_dialog = FreePicker.new()
	_open_modal()
	_dialog.cancel.connect(close_modal)
	if tag:
		_dialog.chosen.connect(func(i: int):
			_editing.select(_decks[i])
			close_modal())
	else: _dialog.chosen.connect(_assign.bind(0 if _editing==%SelfDeck else 1))
	_dialog.setup(_words,_decks,index,seat,tag)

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
