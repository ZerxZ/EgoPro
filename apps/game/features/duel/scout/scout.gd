extends Control
## 只读一份已授权的席位快照。窗口打开期间由牌桌暂停读帧和关停战场快捷键。
signal closed

const UI := preload("../match/chrome.gd")
const Style := UI.Style
const Zoom := preload("res://generated/egogui/cards/card_zoom.gd")
const CardGrid := preload("scout_grid.gd")
const ZONES := ["hand","main","extra"]
const Stack := preload("res://generated/starcity/art/icons/layers.svg")
const Eye := preload("res://generated/starcity/art/icons/eye.svg")

var _sheet := PanelContainer.new()
var _deck := Style.label("",28,UI.FOREGROUND)
var _remaining := Style.label("",21,UI.LIGHT)
var _cards: CardGrid
var _team: GridContainer
var _members: Array[Button] = []
var _tabs: Array[Button] = []
var _words: Dictionary
var _seats: Array
var _index := 0
var _zone := 0
var _preferred_zone := 0
var _back: Button
var _zoom: Zoom
var _before: WeakRef

func setup(words: Dictionary, seats: Array, selected: int = 0) -> void:
	name = "Scout"
	_words = words
	_seats = seats
	var invoker := get_viewport().gui_get_focus_owner()
	if invoker: _before = weakref(invoker)
	z_index = 12
	mouse_force_pass_scroll_events = false
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	var dim := ColorRect.new()
	dim.color = Color("020e20bf")
	dim.mouse_filter = MOUSE_FILTER_IGNORE
	add_child(dim)
	dim.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	add_child(_sheet)
	_sheet.mouse_filter = MOUSE_FILTER_STOP
	UI.panel(_sheet,UI.LIGHT,24)
	var body := Style.column(_sheet,16)
	_header(body)
	if seats.is_empty():
		_deck.text = words["scout.no_seat"]
		_remaining.hide()
	else:
		if seats.size()>1: _seat_picker(body)
		var zones := Style.row(body,12)
		for i in ZONES.size():
			var tab := UI.button(zones,"Scout"+ZONES[i].capitalize(),"",_pick_zone.bind(i),false,54)
			if i>0: tab.tooltip_text = words["scout.recipe"]
			_tabs.append(tab)
			Style.fill(tab)
		var surface := PanelContainer.new()
		surface.add_theme_stylebox_override("panel",Style.panel(Color("0e2943"),6))
		Style.fill(surface,true)
		body.add_child(surface)
		_cards = CardGrid.new()
		surface.add_child(_cards)
		_cards.inspect.connect(_inspect)
		var found := seats.find_custom(func(person: Dictionary): return person.seat==selected)
		_select(found if found>=0 else clampi(selected,0,seats.size()-1))
	resized.connect(_fit)
	_fit()
	get_viewport().gui_focus_changed.connect(_guard_focus)
	_focus_tab.call_deferred()

func _header(body: Control) -> void:
	var row := Style.row(body,16)
	var icon := TextureRect.new()
	icon.texture = Stack
	icon.self_modulate = UI.LIGHT
	icon.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	icon.custom_minimum_size.x = 34
	row.add_child(icon)
	var titles := Style.column(row,0)
	titles.size_flags_vertical = SIZE_SHRINK_CENTER
	Style.fill(titles)
	if _seats.size()==1:
		var item: Dictionary = _seats.front()
		var title: String = item.label+"   "+item.name
		if item.active: title += "   ·   "+_words["scout.holder"]
		var person := Style.label(title,18,UI.LIGHT)
		person.name = "ScoutSeat_"+str(item.seat)
		person.clip_text = true
		person.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		person.tooltip_text = title
		person.mouse_filter = MOUSE_FILTER_STOP
		titles.add_child(person)
	_deck.add_theme_font_override("font",get_tree().root.get_meta("card_heading",get_theme_default_font()))
	_deck.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	_deck.clip_text = true
	_deck.mouse_filter = MOUSE_FILTER_STOP
	titles.add_child(_deck)
	_remaining.add_theme_font_override("font",get_tree().root.get_meta("card_emphasis",get_theme_default_font()))
	_remaining.add_theme_stylebox_override("normal",UI.strip(UI.LIGHT))
	row.add_child(_remaining)
	_back = UI.button(row,"CloseScout",_words["table.close"],close_modal,false,54)
	_back.custom_minimum_size.x = 118

func _seat_picker(parent: Control) -> void:
	_team = GridContainer.new()
	_team.columns = _seats.size()
	_team.add_theme_constant_override("h_separation",12)
	_team.add_theme_constant_override("v_separation",10)
	parent.add_child(_team)
	for i in _seats.size():
		var item: Dictionary = _seats[i]
		var title: String = item.label+"   "+item.name
		var seat := UI.button(_team,"ScoutSeat_"+str(item.seat),title,_select.bind(i),false,55)
		if item.active:
			seat.icon = Eye
			seat.icon_alignment = HORIZONTAL_ALIGNMENT_RIGHT
			seat.add_theme_constant_override("icon_max_width",21)
			title += "   ·   "+_words["scout.holder"]
		seat.accessibility_name = title
		seat.tooltip_text = title
		Style.fill(seat)
		_members.append(seat)

func _select(index: int) -> void:
	_index = index
	var current: Dictionary = _seats[index]
	_deck.text = current.deck_name
	_deck.tooltip_text = _deck.text
	_remaining.visible = current.remaining>=0
	var remaining := "scout.remaining" if current.active else "scout.last_remaining"
	_remaining.text = _words[remaining].format({"count":current.remaining})
	for i in _members.size():
		var color := UI.PINK if _seats[i].label.begins_with("B") else UI.LIGHT
		_mark(_members[i],i==index,color)
	for i in _tabs.size():
		var cards: Array = current[ZONES[i]]
		_tabs[i].text = _words["scout."+ZONES[i]].format({"count":cards.size()})
	# 未轮到该席时没有授权手牌。换下场后只能展示最近一次持牌时的快照。
	_tabs[0].disabled = not current.seen
	_tabs[0].tooltip_text = ""
	if not current.seen:
		_tabs[0].text = _words["scout.pending"]
		_tabs[0].tooltip_text = _words["scout.unavailable"]
	elif not current.active:
		_tabs[0].text = _words["scout.last_hand"].format({"count":current.hand.size()})
	# 临时改看主卡组后，切回持过牌的席位时恢复用户选择的页签。
	_show_zone(1 if _preferred_zone==0 and not current.seen else _preferred_zone)

func _pick_zone(index: int) -> void:
	_preferred_zone = index
	if index==_zone:
		_tabs[index].set_pressed_no_signal(true)
		return
	_show_zone(index)

func _show_zone(index: int) -> void:
	_zone = index
	for i in _tabs.size(): _mark(_tabs[i],i==index,UI.GOLD)
	var current: Dictionary = _seats[_index]
	var empty := "scout.empty_deck"
	if index==0: empty = "scout.empty_hand" if current.active else "scout.last_empty"
	_cards.present(current[ZONES[index]],index==0,_words[empty],_words["scout.unknown"])
	_tabs.back().focus_next = NodePath()
	var tail := _cards.last_button()
	if not tail: tail = _tabs.back()
	tail.focus_next = tail.get_path_to(_back)
	_back.focus_previous = _back.get_path_to(tail)

func _mark(button: Button, active: bool, tint: Color) -> void:
	UI.dress(button,active)
	button.toggle_mode = true
	button.set_pressed_no_signal(active)
	if active:
		var selected := UI.strip(tint)
		selected.skew.x = 0.075
		selected.bg_color = tint
		selected.border_color = tint.lightened(0.4)
		button.add_theme_stylebox_override("pressed",selected)
		button.add_theme_stylebox_override("hover_pressed",selected)
	else:
		button.remove_theme_stylebox_override("hover_pressed")
		button.add_theme_color_override("font_color",tint if tint!=UI.GOLD else UI.FOREGROUND)
		if button.icon: button.add_theme_color_override("icon_normal_color",tint)

func _fit() -> void:
	var portrait := size.y>size.x
	var bounds := Vector2(940,1220) if portrait else Vector2(1320,784)
	_sheet.size = bounds.min((size-Vector2(48,64)).max(Vector2.ZERO))
	var compact := _sheet.size.x<880
	if _team: _team.columns = 2 if compact else _seats.size()
	_deck.add_theme_font_size_override("font_size",22 if compact else 28)
	_remaining.add_theme_font_size_override("font_size",18 if compact else 21)
	_sheet.position = (size-_sheet.size)*0.5

func _inspect(card: Dictionary) -> void:
	if is_instance_valid(_zoom): return
	_zoom = Zoom.new()
	add_child(_zoom)
	_zoom.dismiss.connect(close_modal)
	_zoom.show_card(_words,card)

func _focus_tab() -> void:
	if is_visible_in_tree() and not is_instance_valid(_zoom):
		var focus := _back if _tabs.is_empty() else _tabs[_zone]
		focus.grab_focus()

func _guard_focus(control: Control) -> void:
	if is_visible_in_tree() and not is_ancestor_of(control): _focus_tab()

func _input(event: InputEvent) -> void:
	if not is_visible_in_tree() or is_instance_valid(_zoom): return
	if event.is_action_pressed("ui_cancel") or (
			event is InputEventMouseButton and event.pressed and event.button_index==MOUSE_BUTTON_RIGHT):
		get_viewport().set_input_as_handled()
		close_modal()

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed and event.button_index==MOUSE_BUTTON_LEFT:
		if _sheet.get_rect().has_point(event.position): return
		accept_event()
		close_modal()

func close_modal() -> bool:
	if is_instance_valid(_zoom):
		_zoom.close()
		_zoom = null
		return true
	if not visible: return false
	hide()
	var previous: Control = _before.get_ref() if _before else null
	closed.emit()
	if is_instance_valid(previous) and previous.is_visible_in_tree(): previous.grab_focus.call_deferred()
	return true
