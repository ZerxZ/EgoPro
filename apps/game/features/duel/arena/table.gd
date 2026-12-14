extends Control
## 观战只接公开投影与点按查卡。对局选择、拖牌和回复均没有连接。
const Art := preload("seat_art.gd")
const Team := preload("spectator_team.gd")
const Hand := preload("hidden_hand.gd")
const Zoom := preload("res://generated/egogui/cards/card_zoom.gd")
const Style := preload("res://generated/egogui/skin.gd")
const Grid := preload("../match/geometry.gd")
var _mat := preload("../match/astrolabe.gd").new()
var _banner := preload("../match/turn_banner.gd").new()
var _field := preload("../match/field.gd").new()
var _phases := preload("../match/phases.gd").new()
var _teams: Array[Team] = []
var _hands: Array[Hand] = []
var _words: Dictionary
var _frame: Dictionary
var _seats: Array[Dictionary] = []
var _visible_cards := {}
var _zoom: Zoom
var _turn := Style.label("",23)
var _angle: Button
var _flat := false
var navigation: HBoxContainer
var playback: HBoxContainer
var status := Style.label("",19,Color.WHITE)
var sleeve: Texture2D

func _ready() -> void:
	texture_filter = TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	clip_contents = true
	add_child(_mat)
	_mat.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	add_child(_field)
	_field.add_child(_banner)
	_field.touched.connect(_inspect)
	_phases.mouse_filter = MOUSE_FILTER_IGNORE
	add_child(_phases)
	for i in 2:
		var fan := Hand.new()
		fan.mouse_filter = MOUSE_FILTER_IGNORE
		add_child(fan)
		_hands.append(fan)
	var strip := Style.panel(Color("edfafff5"),8)
	strip.border_width_bottom = 3
	strip.border_color = Style.SUN
	_turn.add_theme_stylebox_override("normal",strip)
	_turn.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_turn.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	add_child(_turn)
	navigation = Style.row(self,10)
	playback = Style.row(self,10)
	playback.alignment = BoxContainer.ALIGNMENT_END
	status.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	status.add_theme_color_override("font_outline_color",Color("00132b"))
	status.add_theme_constant_override("outline_size",6)
	add_child(status)
	resized.connect(_fit)

func prepare(words: Dictionary, path: String) -> void:
	_words = words
	sleeve = preload("res://generated/egogui/cards/sleeve.gd").get_texture(path)
	_field.words = words
	_field.sleeve = sleeve
	_phases.setup(words)
	_angle = Style.button(words["table.to_flat"],true)
	_angle.icon = preload("res://generated/starcity/art/icons/layers.svg")
	_angle.add_theme_constant_override("icon_max_width",22)
	_angle.name = "Angle"
	_angle.tooltip_text = words["table.angle_hint"]
	_angle.pressed.connect(switch_view)
	navigation.add_child(_angle)
	for hand in _hands: hand.sleeve = sleeve
	_fit()

func reset(words: Dictionary, seats: Array[Dictionary]) -> void:
	_banner.clear()
	navigation.show()
	_seats = seats
	_frame = {}
	_visible_cards.clear()
	_turn.text = words["arena.waiting"]
	_field.hide()
	_phases.hide()
	for team in _teams:
		team.hide()
		team.queue_free()
	_teams.clear()
	for i in 2:
		var panel := Team.new()
		add_child(panel)
		panel.setup(words,seats,"A" if i==0 else "B")
		panel.hide()
		_teams.append(panel)
		_hands[i].present(0)
	_fit()

func switch_view() -> void:
	_flat = not _flat
	_angle.text = _words["table.to_angle" if _flat else "table.to_flat"]
	_field.switch_view(_flat)
	_fit()

func present(frame: Dictionary, animated := true) -> void:
	var handoff: bool = animated and frame.turn != _frame.get("turn",0)
	_frame = frame
	_visible_cards.clear()
	_field.show()
	_field.set_board({"a":_side("A",frame.a),"b":_side("B",frame.b)})
	_phases.show()
	_phases.present(frame,[])
	_mat.turn(frame.team=="B")
	for i in 2:
		_teams[i].show()
		_teams[i].present(frame,_words)
		_hands[i].present(frame.a.hand if i==0 else frame.b.hand)
	var index: int = frame.seat
	var actor := ""
	if index>=0 and index<_seats.size():
		actor = Art.code(index,_seats.size())+"  "+str(_seats[index].name)
	if handoff: _banner.announce(_words,frame,actor)
	_turn.text = "   ·   ".join([_words["arena.turn"].format(frame), _words.get("arena.phase."+frame.phase,""), actor])

func clear_banner() -> void:
	_banner.clear()

func _side(id: String, data: Dictionary) -> Dictionary:
	for row in ["MonsterZone","SpellZone"]:
		for cell: Dictionary in data["monsters" if row=="MonsterZone" else "spells"]:
			if not cell.hidden: _visible_cards[Grid.key(id,row,cell.slot)] = cell.card
	return {"Deck":data.deck, "Extra":data.extra, "Grave":data.grave, "Removed":data.banished,
		"MonsterZone":data.monsters, "SpellZone":data.spells}

func has_frame() -> bool:
	return not _frame.is_empty()

func inspecting() -> bool:
	return is_instance_valid(_zoom)

func _inspect(key: String, _anchor: Vector2) -> void:
	if inspecting() or not _visible_cards.has(key): return
	_banner.clear()
	_zoom = Zoom.new()
	add_child(_zoom)
	_zoom.dismiss.connect(close_card)
	_zoom.show_card(_words,_visible_cards[key])

func close_card() -> void:
	if not inspecting(): return
	_zoom.close()
	_zoom = null

func _fit() -> void:
	if not _angle or not size.x or not size.y: return
	var portrait := size.y > size.x*1.05
	var width := clampf(size.x*0.164,226,344) if not portrait else size.x*0.46
	var mid := size*0.5
	_field.size = Vector2(size.x*(0.99 if portrait else 0.66),minf(size.y*0.776,size.x*0.88))
	_field.position = mid-_field.size/2
	_phases.position = _field.position
	_phases.size = _field.size
	_phases.fit(_field.grid.phases, not _flat and not portrait)
	var turn_width := minf(540,size.x*0.39) if not portrait else size.x-48
	_turn.size = Vector2(turn_width,49)
	_turn.position = Vector2(mid.x-turn_width/2,173 if portrait else 15)
	navigation.position = Vector2(18,18)
	playback.size = Vector2(width,62)
	playback.position = size-playback.size-Vector2(18,18)
	status.size = Vector2(maxf(width,225),112)
	status.position = Vector2(size.x-status.size.x-18,playback.position.y-122)
	status.vertical_alignment = VERTICAL_ALIGNMENT_BOTTOM
	var hand_width := minf(650,size.x*(0.89 if portrait else 0.46))
	for i in 2:
		var hand := _hands[i]
		hand.size = Vector2(hand_width,132)
		hand.pivot_offset = hand.size/2
		hand.rotation = PI if i==1 else 0.0
		var edge := (302.0 if i==1 else 253.0) if portrait else (30.0 if i==1 else 28.0)
		hand.position = Vector2(mid.x,edge if i==1 else size.y-edge)-hand.size/2
		if _teams.size()<=i: continue
		var panel := _teams[i]
		panel.size = Vector2(width,0)
		panel.position = Vector2(16,size.y-panel.size.y-16) if i==0 else Vector2(size.x-width-16,16)
