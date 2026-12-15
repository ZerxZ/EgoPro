extends "../arena/lineup.gd"

signal guidance_changed(hint: String)

const MODES := ["solo","share","control","guard"]
const ICONS := ["users","eye","swords","shield"]

var partner_mode := 3
var _words: Dictionary
var _player: Dictionary

func prepare(model: Dictionary, mine: Dictionary, rival: Dictionary, opponent: Dictionary) -> void:
	_words = model.text
	_player = {"id":"player", "name":model.player_name, "portrait":""}
	var banner := _player.duplicate()
	banner.portrait = "res://generated/starcity/art/scenes/tide_shrine.png"
	_build_teams(model,banner)
	_switch(true)
	var saved: Array = model.get("tag_seats",[])
	if saved.size() == 4:
		for i in saved.size():
			if i != 0: _people[i].select(saved[i].person)
			_decks[i].select(saved[i].deck)
	else:
		_decks[0].select(mine)
		_decks[2].select(opponent)
		_people[2].select(rival)
		# 默认让三位 NPC 各不相同，之后可自由选择同名角色或相同卡组。
		var first: int = model.duelists.find(rival)
		_people[1].select(model.duelists[(first+1) % model.duelists.size()])
		_people[3].select(model.duelists[(first+2) % model.duelists.size()])
	_build_modes(clampi(model.get("partner_mode",3),0,MODES.size()-1))

func selection() -> Array[Dictionary]:
	var result: Array[Dictionary] = []
	for i in _people.size():
		result.append({"person":_player if i == 0 else _people[i].item, "deck":_decks[i].item})
	return result

func _build_modes(initial: int) -> void:
	add_theme_constant_override("separation",18)
	var bar := Skylight.row(self,10)
	var group := ButtonGroup.new()
	for i in MODES.size():
		var key: String = "tag_prep." + MODES[i]
		var button := Skylight.button(_words[key])
		button.name = "PartnerMode" + str(i)
		button.icon = load("res://generated/starcity/art/icons/" + ICONS[i] + ".svg")
		button.add_theme_constant_override("h_separation",12)
		button.add_theme_constant_override("icon_max_width",26)
		for state in ["icon_normal_color","icon_hover_color","icon_pressed_color","icon_focus_color","icon_hover_pressed_color"]:
			button.add_theme_color_override(state,Skylight.INK)
		var selected: StyleBoxFlat = button.get_theme_stylebox("normal").duplicate()
		selected.bg_color = Skylight.SUN
		selected.border_color = Color("e6ad3b")
		for state in ["pressed","hover_pressed"]:
			button.add_theme_stylebox_override(state,selected)
		button.toggle_mode = true
		button.button_group = group
		button.button_pressed = initial == i
		button.tooltip_text = _words[key + "_hint"]
		button.accessibility_description = button.tooltip_text
		button.pressed.connect(_choose_mode.bind(i))
		Skylight.fill(button)
		bar.add_child(button)
	_choose_mode(initial)

func _choose_mode(index: int) -> void:
	partner_mode = index
	guidance_changed.emit(guidance())

func guidance() -> String:
	return _words["tag_prep." + MODES[partner_mode] + "_hint"]
