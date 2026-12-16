extends Control
## 观战默认只接公开投影，启用明牌时按同一播放帧补上手牌。没有选牌、拖牌或回复入口。
const Art := preload("seat_art.gd")
const Team := preload("spectator_team.gd")
const Hand := preload("hidden_hand.gd")
const OpenHand := preload("open_hand.gd")
const Zoom := preload("res://generated/egogui/cards/card_zoom.gd")
const Style := preload("res://generated/egogui/skin.gd")
const UI := preload("../match/chrome.gd")
const Grid := preload("../match/geometry.gd")
const Speech := preload("../speech/rival_strip.gd")
const LINE_SECONDS := 1.45
var _lines := preload("../speech/duel_lines.gd").new()
var _speech := Speech.new()
var _spoken := 0.0
var _mat: TextureRect
var _banner := preload("../match/turn_banner.gd").new()
var _field := preload("../match/field.gd").new()
var _phases := preload("../match/phases.gd").new()
var _teams: Array[Team] = []
var _hands: Array[Hand] = []
var _faces: Array[OpenHand] = []
var _open := false
var _words: Dictionary
var _frame: Dictionary
var _seats: Array[Dictionary] = []
var _visible_cards := {}
var _zoom: Zoom
var _turn := Style.label("",21,UI.FOREGROUND)
var _turn_edge := UI.strip(UI.LIGHT)
var _angle: Button
const Views := preload("../spatial/views.gd")
var mode := Views.Mode.SPATIAL
var _history := preload("../match/live_history.gd").new()
var _info := preload("../cards/inspector.tscn").instantiate()
var _public_card := {}
var navigation: HBoxContainer
var playback: HBoxContainer
var status := Style.label("",19,Color.WHITE)
var sleeve: Texture2D
var sequence := preload("watch_sequence.gd").new()

func _ready() -> void:
	texture_filter = TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	clip_contents = true
	add_child(_field)
	_field.add_child(_banner)
	_field.touched.connect(_inspect)
	_field.reprojected.connect(_fit_phases)
	add_child(_info)
	add_child(_history)
	_info.hide()
	_history.hide()
	_field.inspect.connect(func(card: Dictionary):
		if not card.is_empty() and _info.visible: _info.inspect(card))
	_history.inspect.connect(_read_card)
	_phases.mouse_filter = MOUSE_FILTER_IGNORE
	add_child(_phases)
	for i in 2:
		var fan := Hand.new()
		fan.mouse_filter = MOUSE_FILTER_IGNORE
		add_child(fan)
		_hands.append(fan)
		var faces := OpenHand.new()
		add_child(faces)
		faces.setup(i==1)
		faces.inspect.connect(_read_card)
		_faces.append(faces)
	_turn.add_theme_stylebox_override("normal",_turn_edge)
	_turn.add_theme_font_override("font", get_tree().root.get_meta("card_heading"))
	_turn.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_turn.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	_turn.clip_text = true
	_turn.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	add_child(_turn)
	navigation = Style.row(self,10)
	playback = Style.row(self,10)
	# 登场时压暗牌桌，离场、变速和暂停仍需清晰可用。
	navigation.z_index = 3
	playback.z_index = 3
	status.z_index = 3
	playback.alignment = BoxContainer.ALIGNMENT_END
	status.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	status.add_theme_color_override("font_outline_color",Color("00132b"))
	status.add_theme_constant_override("outline_size",6)
	add_child(status)
	_speech.z_index = 2
	add_child(_speech)
	_speech.visibility_changed.connect(func():
		if is_inside_tree() and _angle: dock_status(sequence.show.visible))
	resized.connect(_fit)

func prepare(words: Dictionary, path: String, backdrop: Control) -> void:
	_mat = preload("../match/astrolabe.gd").new()
	backdrop.add_child(_mat)
	_mat.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_mat.visible = visible
	visibility_changed.connect(func(): _mat.visible = visible)
	_words = words
	sleeve = preload("res://generated/egogui/cards/sleeve.gd").get_texture(path)
	_field.words = words
	_field.sleeve = sleeve
	_phases.setup(words)
	sequence.setup(self,_field,words)
	_info.setup(words)
	_history.setup(sequence.labels())
	_angle = UI.button(navigation,"Angle",words[Views.CAPTIONS[mode]],switch_view)
	_field.switch_view(false,true)
	_angle.custom_minimum_size.x = 126
	_angle.icon = preload("res://generated/starcity/art/icons/layers.svg")
	_angle.add_theme_constant_override("icon_max_width",22)
	_angle.tooltip_text = words["table.angle_hint"]
	for hand in _hands: hand.sleeve = sleeve
	_fit()

func reset(words: Dictionary, seats: Array[Dictionary], lines: Dictionary, open: bool) -> void:
	_mat.modulate = Color.WHITE
	sequence.reset()
	mouse_behavior_recursive = MOUSE_BEHAVIOR_INHERITED
	focus_behavior_recursive = FOCUS_BEHAVIOR_INHERITED
	_banner.clear()
	_speech.finish()
	_lines.setup(lines,seats)
	navigation.show()
	_seats = seats
	_frame = {}
	_history.present([])
	_history.hide()
	_public_card = {}
	_info.clear_card()
	_info.hide()
	_open = open
	_visible_cards.clear()
	_turn.text = words["arena.waiting"]
	_turn.tooltip_text = ""
	_turn_edge.border_color = UI.LIGHT
	_field.hide()
	_field.clear_board()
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
		_faces[i].clear()
	_fit()

func switch_view() -> void:
	if inspecting(): return
	mode = Views.cycle(mode)
	_angle.text = _words[Views.CAPTIONS[mode]]
	_field.switch_view(mode==Views.Mode.FLAT,mode==Views.Mode.SPATIAL)
	_fit()

func review(entries: Array) -> void:
	_history.present(entries)
	if entries.is_empty(): return
	if not _history.visible and navigation.visible and size.y<=size.x*1.05:
		_history.show()
		dock_status(sequence.show.visible)
	var card: Dictionary = entries.back().card
	if not card or card.get("hidden",false) or card==_public_card: return
	_public_card = card
	_info.inspect(card)
	_info.visible = navigation.visible and size.y<=size.x

func _fit_phases() -> void:
	_phases.fit(_field.grid.phases,mode!=Views.Mode.FLAT and size.y<=size.x*1.05)

func present(frame: Dictionary, animated := true, entrance: Control = null) -> bool:
	var handoff: bool = animated and frame.turn != _frame.get("turn",0)
	if not _open and frame.has("hands"):
		frame = frame.duplicate()
		frame.erase("hands")
	_frame = frame
	_visible_cards.clear()
	_field.show()
	var arrival: bool = _field.set_board({"a":_side("A",frame.a),"b":_side("B",frame.b),
		"cues":frame.get("cues",[])},entrance,navigation.visible)
	_phases.show()
	_phases.present(frame,[])
	_mat.turn(frame.team=="B")
	for i in 2:
		var holder := _holder(i)
		var total: int = frame.a.hand if i==0 else frame.b.hand
		_teams[i].show()
		_teams[i].present(frame,_words,holder.get("seat",-1))
		# 交接和重载之间只认一致的手牌快照。缺失时按当前公开张数显示卡背。
		var known: bool = holder.get("seen",false) and holder.hand.size() == total
		# 结束页只在队伍栏保留手牌数，卡背不覆盖阶段栏和场格。
		_hands[i].present(0 if known or not navigation.visible else total)
		_faces[i].present(holder.hand if known else [],_words["scout.unknown"])
	_describe_turn()
	if handoff: _banner.announce(_words,frame,_actor())
	return arrival

func _holder(team: int) -> Dictionary:
	if not _open: return {}
	for item: Dictionary in _frame.get("hands",[]):
		var index: int = item.seat
		if index<0 or index>=_seats.size() or not item.active: continue
		if (index<(_seats.size()>>1))==(team==0): return item
	return {}

## 结束后留下只读盘面。先撤走所有手牌与阅读层，再投影最后的公开帧。
func finish(last: Dictionary) -> void:
	_mat.modulate = Color("ffffff55")
	sequence.reset()
	mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED
	focus_behavior_recursive = FOCUS_BEHAVIOR_DISABLED
	_field.cancel_drag()
	navigation.hide()
	status.text = ""
	_banner.clear()
	_speech.finish()
	_open = false
	for fan in _faces: fan.clear()
	close_card()
	if not last.is_empty(): present(last,false)
	elif has_frame(): present(_frame,false)
	_fit()

func _actor() -> String:
	var index := acting_seat()
	if index<0 or index>=_seats.size(): return ""
	return Art.code(index,_seats.size())+"  "+str(_seats[index].name)

func _describe_turn() -> void:
	if not has_frame(): return
	var frame := _frame
	var separate := _open and size.y<=size.x*1.05
	_turn_edge.border_color = UI.PINK if frame.team == "B" else UI.LIGHT
	_turn.text = _words["arena.turn"].format(frame)+"   ·   "+_words.get("arena.phase."+frame.phase,"")
	_turn.text += ("\n" if separate else "   ·   ")+_actor()
	_turn.tooltip_text = _turn.text

func clear_banner() -> void:
	_banner.clear()

func life_focus(side: String) -> Vector2:
	return get_global_transform().affine_inverse()*_teams[0 if side=="A" else 1].life_center()

func change_life(side: String, delta: int, depleted := false) -> void:
	_teams[0 if side=="A" else 1].change_life(delta,depleted)

func stop_speaking() -> void:
	_speech.finish()

func voice_cue(frame: Dictionary) -> void:
	if not frame.voices: return
	var moment: Dictionary = frame.voices.front()
	if moment.kind not in ["activate","chain"]: return
	for cue: Dictionary in frame.cues:
		if cue.kind!="activate": continue
		var line := _lines.line(moment.seat,moment.kind)
		if line:
			line.name += "    ·    "+Art.code(moment.seat,_seats.size())
			cue["speech"] = line
		return

func speak(voices: Array) -> void:
	if not voices or get_tree().root.get_meta("reduce_motion",false): return
	# C# 在每条确认发言后切帧，单帧至多一个席位。发动者不一定是回合方。
	var moment: Dictionary = voices.front()
	var speaker: int = moment.seat
	var line := _lines.line(speaker,moment.kind)
	if not line: return
	var seat := Art.code(speaker,_seats.size())
	_spoken = 0.0
	_speech.begin(line,Speech.Stage.WATCH,seat,seat.begins_with("B"))

func speaking(delta: float) -> bool:
	if not _speech.visible: return false
	_spoken += delta
	if _spoken<LINE_SECONDS:
		_speech.animate(_spoken/LINE_SECONDS)
		return true
	_speech.finish()
	return false

func _side(id: String, data: Dictionary) -> Dictionary:
	for row in ["MonsterZone","SpellZone"]:
		for cell: Dictionary in data["monsters" if row=="MonsterZone" else "spells"]:
			if not cell.hidden: _visible_cards[Grid.key(id,row,cell.slot)] = cell.card
	return {"Deck":data.deck, "Extra":data.extra, "Grave":data.grave, "Removed":data.banished,
		"MonsterZone":data.monsters, "SpellZone":data.spells}

func has_frame() -> bool:
	return not _frame.is_empty()

func acting_seat() -> int:
	return _frame.get("seat",0)

func inspecting() -> bool:
	return is_instance_valid(_zoom) or _info.has_modal()

func _inspect(key: String, _anchor: Vector2) -> void:
	if not _visible_cards.has(key): return
	_read_card(_visible_cards[key])

func _read_card(card: Dictionary) -> void:
	if not navigation.visible or inspecting() or card.is_empty(): return
	_banner.clear()
	_zoom = Zoom.new()
	add_child(_zoom)
	_zoom.dismiss.connect(close_card)
	_zoom.show_card(_words,card)

func close_card() -> void:
	if _info.close_modal(): return
	if not is_instance_valid(_zoom): return
	_zoom.close()
	_zoom = null

func fit_playback() -> void:
	playback.size = Vector2(maxf(230,playback.get_combined_minimum_size().x),52)
	playback.position = size-playback.size-Vector2(18,18)
	sequence.show.layout_changed(size,playback.get_rect())
	if size.y>size.x:
		sequence.show.strip.position.y = playback.position.y-14-sequence.show.strip.size.y

func dock_status(staged: bool) -> void:
	var edge := sequence.show.strip.position.y if staged else playback.position.y
	status.position = Vector2(size.x-status.size.x-18,edge-status.size.y-10)
	if _history.visible:
		var bottom := edge-90.0
		if _speech.visible:
			var width := _history.size.x
			var height := minf(198.0,width*.71)
			_speech.dock_watch(Rect2(_history.position.x,bottom-height,width,height))
			bottom -= height+8
		_history.size.y = maxf(120.0,bottom-_history.position.y)

func _fit() -> void:
	if not _angle or not size.x or not size.y: return
	var portrait := size.y > size.x*1.05
	var width := clampf(size.x*0.19,272,354) if not portrait else size.x*0.46
	var mid := size*0.5
	var height := minf(size.y*0.776,size.x*0.88)
	if _open: height = minf(height,maxf(200.0,size.y-(760 if portrait else 248)))
	elif portrait: height = minf(height,maxf(200.0,size.y-670.0))
	if not portrait and not _open and mode==Views.Mode.SPATIAL: height = size.y-154
	_field.size = Vector2(size.x*.99 if portrait else size.x-2*(width+26),height)
	_field.position = mid-_field.size/2
	_phases.position = _field.position
	_phases.size = _field.size
	_fit_phases()
	var active := navigation.visible and not portrait
	# 存档录像只取一个指定快照，不能显示实时战报或保留跳转前的记录。
	_history.visible = active and _history.has_events()
	_info.visible = active and not _public_card.is_empty()
	if active:
		var margin := 176 if _seats.size()==4 else 136
		_history.position = Vector2(size.x-width-16,margin)
		_history.size.x = width
		_info.position = Vector2(16,168 if _open else 86)
		_info.size = Vector2(width,size.y-margin-_info.position.y)
	var turn_width := minf(540,size.x*0.39) if not portrait else size.x-48
	_turn.size = Vector2(turn_width,49)
	_turn.position = Vector2(mid.x-turn_width/2,173 if portrait else 15)
	if _open and not portrait:
		_turn.size = Vector2(maxf(width,264),74)
		_turn.position = Vector2(18,84)
	_describe_turn()
	navigation.position = Vector2(18,18)
	fit_playback()
	status.size = Vector2(maxf(width,225),112)
	dock_status(sequence.show.visible)
	status.vertical_alignment = VERTICAL_ALIGNMENT_BOTTOM
	var hand_width := minf(650,size.x*(0.89 if portrait else 0.46))
	for i in 2:
		var hand := _hands[i]
		hand.size = Vector2(hand_width,82 if portrait else 132)
		hand.pivot_offset = hand.size/2
		hand.rotation = PI if i==1 else 0.0
		var edge := _field.position.y-54.0 if portrait else (30.0 if i==1 else 28.0)
		hand.position = Vector2(mid.x,edge if i==1 else size.y-edge)-hand.size/2
		if _open:
			var high := 150 if portrait else 124
			var top := _field.position.y-high
			_faces[i].size = Vector2(hand_width,high)
			_faces[i].position = Vector2(mid.x-hand_width*0.5,top if i==1 else size.y-top-high)
		if _teams.size()<=i: continue
		var panel := _teams[i]
		panel.size = Vector2(width,0)
		panel.position = Vector2(16,size.y-panel.size.y-16) if i==0 else Vector2(size.x-width-16,16)
