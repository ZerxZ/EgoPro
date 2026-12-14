extends Control
## 对方手牌区仅接收公开张数。手牌再多也不挤占两端的触摸范围。

signal switch_view
signal overview
signal phase_menu
signal toggle_actions

const UI := preload("chrome.gd")
const Layers := preload("res://generated/starcity/art/icons/layers.svg")
const Compass := preload("res://generated/starcity/art/icons/compass.svg")
const Layout := preload("layout.gd")
const Menu := preload("res://generated/starcity/art/icons/menu.svg")
var sleeve: Texture2D
var _words: Dictionary
var _backs: Control
var _angle: Button
var _turn: Button
var _overview: Button
var _actions: Button
var _sleeves: Array[TextureRect] = []
var _notice: Label
var _timer: Timer

func setup(words: Dictionary) -> void:
	_words = words
	_angle = UI.button(self,"Angle","",switch_view.emit)
	_angle.custom_minimum_size.x = 126
	_angle.icon = Layers
	_angle.add_theme_constant_override("icon_max_width",19)
	_angle.tooltip_text = words["table.angle_hint"]
	set_view(false)
	_overview = UI.button(self,"Overview",words["table.overview"],overview.emit)
	_overview.icon = Compass
	_overview.add_theme_constant_override("icon_max_width",19)
	_overview.tooltip_text = words["table.overview_hint"]
	_actions = UI.button(self,"Actions",words["table.actions"],toggle_actions.emit)
	_actions.icon = Menu
	_actions.add_theme_constant_override("icon_max_width",19)
	_backs = Control.new()
	_backs.mouse_filter = MOUSE_FILTER_IGNORE
	_backs.clip_contents = true
	_backs.resized.connect(_arrange_hand)
	UI.Style.fill(_backs)
	add_child(_backs)
	_notice = UI.Style.label("",17,UI.GOLD)
	_notice.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_notice.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_notice.max_lines_visible = 2
	_notice.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	_notice.hide()
	_backs.add_child(_notice)
	_notice.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_timer = Timer.new()
	_timer.one_shot = true
	add_child(_timer)
	_timer.timeout.connect(func(): _notice.hide(); _arrange_hand())
	_turn = UI.button(self,"PhaseMenu",words["duel.title"],phase_menu.emit)
	_turn.custom_minimum_size.x = 264
	_turn.tooltip_text = words["table.phases_hint"]
	_turn.add_theme_font_size_override("font_size",19)
	_turn.add_theme_stylebox_override("disabled",_turn.get_theme_stylebox("normal"))
	can_change_phase(false)

func arrange(full: bool) -> void:
	_actions.visible = full
	if full:
		Layout.place(_angle,Rect2(96,10,126,50))
		Layout.place(_overview,Rect2(size.x-316,size.y-60,96,50))
		Layout.place(_actions,Rect2(size.x-212,size.y-60,98,50))
		Layout.place(_turn,Rect2((size.x-374)/2,7,374,48))
		Layout.place(_backs,Rect2((size.x-464)/2,55,464,34))
	else:
		Layout.place(_angle,Rect2(0,0,126,size.y))
		Layout.place(_overview,Rect2(134,0,94,size.y))
		Layout.place(_turn,Rect2(size.x-264,0,264,size.y))
		Layout.place(_backs,Rect2(236,0,size.x-508,size.y))
	_arrange_hand()

func show_commands(open: bool) -> void:
	_actions.text = _words["table.close" if open else "table.actions"]

func can_change_phase(allowed: bool) -> void:
	_turn.disabled = not allowed
	_turn.mouse_default_cursor_shape = CURSOR_POINTING_HAND if allowed else CURSOR_ARROW

func set_view(flat: bool) -> void:
	_angle.text = _words["table.to_angle" if flat else "table.to_flat"]

func update_board(frame: Dictionary, phase: String, activation: String) -> void:
	_hand_count(frame.b.hand)
	if activation:
		_notice.text = activation
		_notice.show()
		_timer.start(2.2)
	_arrange_hand()
	var enemy: bool = frame.team == "B"
	if frame.turn:
		_turn.text = _words["table.turn"].format({"n":frame.turn,"phase":phase,
			"side":_words["duel.enemy" if enemy else "duel.you"]})
		var px := 19
		var font := _turn.get_theme_font("font")
		while px>14 and font.get_string_size(_turn.text,HORIZONTAL_ALIGNMENT_LEFT,-1,px).x>238: px -= 1
		_turn.add_theme_font_size_override("font_size",px)
	_turn.add_theme_color_override("font_color",UI.PINK if enemy else UI.GOLD)
	_turn.add_theme_color_override("font_disabled_color",UI.PINK if enemy else UI.GOLD)

func _hand_count(count: int) -> void:
	var shown := mini(10,count)
	while _sleeves.size() > shown:
		var removed: TextureRect = _sleeves.pop_back()
		removed.hide()
		removed.queue_free()
	while _sleeves.size() < shown:
		var back := TextureRect.new()
		back.texture = sleeve
		back.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		back.mouse_filter = MOUSE_FILTER_IGNORE
		back.size = Vector2(44,61)
		back.pivot_offset = back.size/2
		_backs.add_child(back)
		_sleeves.append(back)

func _arrange_hand() -> void:
	var step := minf(45.0,(_backs.size.x-58)/maxi(1,_sleeves.size()-1))
	for i in _sleeves.size():
		var back := _sleeves[i]
		var offset := i-(_sleeves.size()-1)*0.5
		back.visible = not _notice.visible
		back.rotation = -offset*0.07
		back.position = _backs.size*0.5-back.pivot_offset+Vector2(step*offset,-6-offset*offset*0.7)
