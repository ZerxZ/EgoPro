extends VBoxContainer

signal pick_requested(seat: String, source: Button, options: Array)

const Skylight = preload("res://generated/egogui/skin.gd")
const HUD := preload("../match/chrome.gd")
const Choice = preload("res://features/duel/arena/seat_choice.gd")
const Formation := preload("../formation/formation.gd")
const Watch = preload("res://generated/starcity/art/icons/eye.svg")

var tag := false
var _teams: BoxContainer
var _modes: HBoxContainer
var _start: Button
var _medal: TextureRect
var _partners: Array[Control] = []
var _people: Array[Choice] = []
var _decks: Array[Choice] = []
var _pool: Array = []
var _original: Array
var _saved: Array[Dictionary] = []

func setup(model: Dictionary, start: Callable, header: HBoxContainer, source: Control = null) -> void:
	var words: Dictionary = model.text
	_modes = Skylight.row(header,6)
	visibility_changed.connect(func(): _modes.visible = visible)
	var group := ButtonGroup.new()
	for dual: bool in [false,true]:
		var button := HUD.mode_button(words["arena.tag" if dual else "arena.single"])
		button.name = "Tag" if dual else "Single"
		Formation.paint(button,"tab")
		button.toggle_mode = true
		button.button_group = group
		button.button_pressed = not dual
		button.custom_minimum_size.x = 171
		button.pressed.connect(_switch.bind(dual))
		_modes.add_child(button)
	_build_teams(model)
	_add_watch_footer(words,start,source)
	_switch(false)

func _build_teams(model: Dictionary, player: Dictionary = {}) -> void:
	var words: Dictionary = model.text
	_original = model.decks
	_pool.assign(_original)
	var stage := Control.new()
	Skylight.fill(stage,true)
	add_child(stage)
	_teams = BoxContainer.new()
	_teams.add_theme_constant_override("separation",32)
	stage.add_child(_teams)
	_teams.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	# 默认只选可直接入座的配方，首次进入不替玩家选择外部脚本来源。
	var defaults: Array = model.decks.filter(func(d: Dictionary): return not d.has("issue") and not d.get("external",false))
	var first: int = defaults.find_custom(func(d: Dictionary)->bool: return d.id==model.deck_id)
	for team: String in ["a","b"]:
		var squad := Skylight.column(_teams,14)
		Skylight.fill(squad)
		Skylight.fill(squad,true)
		squad.accessibility_name = words["arena.team_"+team]
		for index in 2:
			var seat := team.to_upper() + str(index+1)
			# 切换单双打时，两名首席保留各自的选择。
			var offset := 2*index + (1 if team=="b" else 0)
			var member := Skylight.column(squad,0)
			member.visibility_changed.connect(func():
				if member.is_visible_in_tree(): Formation.arrive.call_deferred(member))
			Formation.arrive.call_deferred(member,offset*0.035)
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
			var deck := _choice(member,seat,"Deck_",_pool,_pool.find(defaults[(maxi(0,first)+offset)%defaults.size()]),words["arena.change_deck"])
			deck.custom_minimum_size.y = 90
			_decks.append(deck)
	_medal = TextureRect.new()
	_medal.texture = Formation.Emblem
	_medal.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_medal.mouse_filter = MOUSE_FILTER_IGNORE
	stage.add_child(_medal)
	_medal.set_anchors_preset(Control.PRESET_TOP_LEFT)
	_teams.resized.connect(_place_medal)
	_teams.item_rect_changed.connect(_place_medal)
	Formation.arrive.call_deferred(_medal,0.07)
	resized.connect(_fit)
	_fit()

func _add_watch_footer(words: Dictionary, start: Callable, source: Control) -> void:
	var footer := Skylight.row(self,20)
	footer.custom_minimum_size.y = 82
	if source:
		Skylight.fill(source)
		footer.add_child(source)
	else:
		var prompt := Skylight.label(words["arena.prompt"],21,HUD.Palette.ink())
		prompt.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		Skylight.fill(prompt)
		footer.add_child(prompt)
	_start = Formation.launch(footer,"Start",words["arena.start"],Watch,start)
	_start.custom_minimum_size = Vector2(322,84)

func change_pool(local: bool, choices: Array, placeholder: Dictionary) -> void:
	# 选牌按钮已绑定此数组。原位替换目录，四席同时更新，人物与单双打选择不动。
	if local and _saved.is_empty():
		for deck in _decks: _saved.append(deck.item)
	_pool.assign(choices if local else _original)
	_start.disabled = _pool.is_empty()
	_start.modulate = Color("ffffff77") if _start.disabled else Color.WHITE
	var order := [0,2,1,3]
	for i in _decks.size():
		_decks[i].disabled = _start.disabled
		if _start.disabled: _decks[i].select(placeholder)
		elif local: _decks[i].select(_pool[order[i]%_pool.size()])
		else: _decks[i].select(_saved[i])
	if not local: _saved.clear()

func _choice(parent: Control, seat: String, prefix: String, options: Array, index: int, caption: String) -> Choice:
	var button := Choice.new()
	button.name = prefix+seat
	button.configure(options[index % options.size()],seat,caption)
	button.pressed.connect(pick_requested.emit.bind(seat,button,options))
	parent.add_child(button)
	return button

func _place_medal() -> void:
	_medal.size = Vector2(134,88) if not _teams.vertical else Vector2(110,72)
	_medal.position = _teams.position+(_teams.size-_medal.size)*0.5

func _fit() -> void:
	_teams.vertical = size.x < 1050
	_place_medal()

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
