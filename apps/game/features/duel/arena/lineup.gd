extends VBoxContainer

signal pick_requested(seat: String, source: Button, options: Array)

const Skylight = preload("res://generated/egogui/skin.gd")
const Choice = preload("res://features/duel/arena/seat_choice.gd")
const Nav = preload("res://generated/egogui/navigation_button.gd")
const Watch = preload("res://generated/starcity/art/icons/eye.svg")

var tag := false
var _teams: BoxContainer
var _modes: HBoxContainer
var _start: Nav
var _partners: Array[Control] = []
var _people: Array[Choice] = []
var _decks: Array[Choice] = []

func setup(model: Dictionary, start: Callable, header: HBoxContainer) -> void:
	var words: Dictionary = model.text
	_modes = Skylight.row(header,6)
	visibility_changed.connect(func(): _modes.visible = visible)
	var group := ButtonGroup.new()
	for dual: bool in [false,true]:
		var button := Skylight.button(words["arena.tag" if dual else "arena.single"])
		button.name = "Tag" if dual else "Single"
		button.toggle_mode = true
		button.button_group = group
		button.button_pressed = not dual
		button.custom_minimum_size.x = 191
		for style in ["pressed","hover_pressed"]:
			button.add_theme_stylebox_override(style,Skylight.panel(Skylight.SUN,10))
		button.pressed.connect(_switch.bind(dual))
		_modes.add_child(button)
	_build_teams(model)
	_add_watch_footer(words,start)
	_switch(false)

func _build_teams(model: Dictionary, player: Dictionary = {}) -> void:
	var words: Dictionary = model.text
	_teams = BoxContainer.new()
	_teams.add_theme_constant_override("separation",24)
	Skylight.fill(_teams,true)
	add_child(_teams)
	var first: int = model.decks.find_custom(func(d: Dictionary)->bool: return d.id==model.deck_id)
	for team: String in ["a","b"]:
		var squad := Skylight.column(_teams,12)
		Skylight.fill(squad)
		Skylight.fill(squad,true)
		var heading := Skylight.label(words["arena.team_"+team],28,Color.WHITE)
		heading.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		heading.add_theme_color_override("font_shadow_color",Color("061c32"))
		heading.add_theme_constant_override("shadow_offset_y",2)
		squad.add_child(heading)
		for index in 2:
			var seat := team.to_upper() + str(index+1)
			# 切换单双打时，两名首席保留各自的选择。
			var offset := 2*index + (1 if team=="b" else 0)
			var member := Skylight.column(squad,0)
			Skylight.fill(member,true)
			if index == 1: _partners.append(member)
			var fixed := seat == "A1" and not player.is_empty()
			var person := _choice(member,seat,"Person_",[player] if fixed else model.duelists,
					offset,"" if fixed else words["arena.change_person"])
			if fixed:
				person.disabled = true
				person.focus_mode = Control.FOCUS_NONE
				person.mouse_filter = Control.MOUSE_FILTER_IGNORE
			Skylight.fill(person,true)
			_people.append(person)
			var deck := _choice(member,seat,"Deck_",model.decks,maxi(0,first)+offset,words["arena.change_deck"])
			deck.custom_minimum_size.y = 90
			_decks.append(deck)
	resized.connect(_fit)
	_fit()

func _add_watch_footer(words: Dictionary, start: Callable) -> void:
	var footer := Skylight.row(self,20)
	var prompt := Skylight.label(words["arena.prompt"],21,Color("d9f3ff"))
	prompt.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	prompt.add_theme_color_override("font_shadow_color",Color("051a2f"))
	prompt.add_theme_constant_override("shadow_offset_y",2)
	Skylight.fill(prompt)
	footer.add_child(prompt)
	_start = Nav.new()
	_start.configure("Start",words["arena.start"],Watch,"primary")
	_start.custom_minimum_size = Vector2(322,84)
	_start.pressed.connect(start)
	footer.add_child(_start)

func _choice(parent: Control, seat: String, prefix: String, options: Array, index: int, caption: String) -> Choice:
	var button := Choice.new()
	button.name = prefix+seat
	button.configure(options[index % options.size()],seat,caption)
	button.pressed.connect(pick_requested.emit.bind(seat,button,options))
	parent.add_child(button)
	return button

func _fit() -> void:
	_teams.vertical = size.x < 1050

func _switch(dual: bool) -> void:
	tag = dual
	for partner in _partners:
		partner.visible = tag

func seats() -> Array[Dictionary]:
	var selected: Array[Dictionary] = []
	for i in [0,1,2,3] if tag else [0,2]:
		var entry: Dictionary = _people[i].item.duplicate()
		entry.deck_id = _decks[i].item.id
		entry.deck = _decks[i].item.name
		selected.append(entry)
	return selected

func focus_first() -> void:
	_start.grab_focus.call_deferred()
