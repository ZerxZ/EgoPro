extends Control
## 临时浏览，不修改大厅待选成员、档案或卡组。只创建当前页的卡面。
signal dismissed
const Skylight := preload("res://generated/egogui/skin.gd")
const Keepsake := preload("res://generated/egogui/cards/keepsake/keepsake.gd")
const Styles := preload("res://generated/egogui/cards/card_styles.gd")
const GAP := 26.0
var _entries: Array
var _residents: Array
var _monsters: Array
var _monster := false
var _style := "full"
var _series: Button
var _cycle: Button
var _switch: Button
var _title: Label
var _words: Dictionary
var _first := 0
var _displayed := -1
var _capacity := 0
var _playing := false
var _play: Button
var _back: Button
var _counter: Label
const IDLE := -2
var _pointer := IDLE
var _from: Vector2

func setup(entries: Array, words: Dictionary) -> void:
	_residents = entries
	_entries = entries
	_monsters = entries.filter(func(actor): return actor.has("monster"))
	_words = words
	_style = get_tree().root.get_meta("card_frame", "full")
	_title = Skylight.label(words["album.title"], 36, Color("d3f0ff"))
	_title.clip_text = true
	Skylight.fill(_title)
	$Header.add_child(_title)
	if not _monsters.is_empty():
		_switch = _button($Header, "SwitchPrints", "album.monster", _switch_mode)
		_series = _button($Header, "CardSeries", "design.ego", _next_style.bind(true))
		_series.custom_minimum_size.x = 116
		_series.hide()
	if _monsters.any(func(actor): return actor.monster.has("full_art")):
		_cycle = _button($Header, "ChangePrintStyle", "design.full", _next_style)
		_cycle.hide()
	if _series: _frame_caption()
	var root := get_tree().root
	_playing = root.get_meta("card_foil",true) and not root.get_meta("reduce_motion",false)
	_play = _button($Header, "PausePrints", "album.pause", _toggle)
	_play.visible = _playing
	_back = _button($Header, "LeaveAlbum", "album.return", dismissed.emit)
	_button($Pager, "PreviousPrints", "album.previous", _turn.bind(-1))
	_counter = Skylight.label("", 25, Color.WHITE)
	$Pager.add_child(_counter)
	_button($Pager, "NextPrints", "album.next", _turn.bind(1))
	resized.connect(_arrange)
	get_window().focus_exited.connect(_cancel_drag)
	_arrange()
	_back.grab_focus.call_deferred()


func _button(row: Control, id: String, key: String, action: Callable) -> Button:
	var btn := Skylight.button(_words[key], id=="LeaveAlbum")
	btn.name = id
	btn.pressed.connect(action)
	row.add_child(btn)
	return btn


func _arrange() -> void:
	if _entries.is_empty() or size.x < 160. or size.y < 240.: return
	_cancel_drag()
	var capacity := 1 if size.y > size.x else clampi(int((size.x - 56) / 390.), 1, 3)
	_first -= _first % capacity
	_capacity = capacity
	$Pager.visible = _entries.size() > capacity
	_show_page()
	_title.visible = size.x > 960 or not _monster
	$Header.add_theme_constant_override("separation", 10 if _monster and size.x<=960 else 20)
	$Header.alignment = BoxContainer.ALIGNMENT_CENTER
	var buttons := [_back]
	if _play.visible: buttons.push_front(_play)
	if _cycle and _cycle.visible: buttons.push_front(_cycle)
	if _series and _series.visible: buttons.push_front(_series)
	if _switch: buttons.push_front(_switch)
	if $Pager.visible: buttons.append_array([$Pager/PreviousPrints, $Pager/NextPrints])
	for i in buttons.size():
		var button: Button = buttons[i]
		button.focus_previous = button.get_path_to(buttons[i-1])
		button.focus_next = button.get_path_to(buttons[(i+1) % buttons.size()])
	if not get_viewport().gui_get_focus_owner(): _back.grab_focus.call_deferred()


func _show_page() -> void:
	var count := mini(_entries.size() - _first, _capacity)
	if _displayed != _first or $Prints.get_child_count() != count:
		for child in $Prints.get_children():
			$Prints.remove_child(child)
			child.queue_free()
		for i in count:
			var print_card := Keepsake.new()
			print_card.oversampling_with_scale = CanvasItem.OVERSAMPLING_WITH_SCALE_ENABLED
			$Prints.add_child(print_card)
			print_card.setup(_entries[_first+i], _words, _playing, _monster, _style if _monster else "framed")
		_displayed = _first
	var available := size.y - 112. - (116. if $Pager.visible else 34.)
	var w := minf(available / 1.4, (size.x - 80. - GAP*(_capacity-1))/_capacity)
	var x := (size.x - count*w - (count-1)*GAP)*.5
	for i in count:
		var frame := $Prints.get_child(i) as Control
		frame.scale = Vector2.ONE * (w / 500.)
		frame.position = Vector2(x+i*(w+GAP),112.+(available-w*1.4)*.5)
	_counter.text = _words["album.count"].format({
		"index": int(_first/float(_capacity))+1, "total": ceili(_entries.size()/float(_capacity))})


func _switch_mode() -> void:
	var actor: Dictionary = _entries[_first]
	_monster = not _monster
	_series.visible = _monster
	if _cycle: _cycle.visible = _monster
	_entries = _monsters if _monster else _residents
	_first = maxi(_entries.find(actor), 0)
	_displayed = -1
	_title.text = _words["album.monsters" if _monster else "album.title"]
	_switch.text = _words["cast.album" if _monster else "album.monster"]
	_arrange()


func _frame_caption() -> void:
	_series.text = Styles.series_caption(_style, _words)
	_series.tooltip_text = Styles.series_hint(_style, _words)
	_series.accessibility_name = _series.tooltip_text
	if _cycle:
		var name_key := "design." + Styles.base(Styles.next(_style))
		_cycle.text = _words["album.switch"].format({"style": _words[name_key]})


func _next_style(change_series := false) -> void:
	_style = Styles.other(_style) if change_series else Styles.next(_style)
	_frame_caption()
	_displayed = -1
	_show_page()


func _toggle() -> void:
	_playing = not _playing
	_play.text = _words["album.pause" if _playing else "album.resume"]
	for c in $Prints.get_children(): c.set_process(_playing)


func _turn(step: int) -> void:
	if not $Pager.visible: return
	var pages := ceili(_entries.size()/float(_capacity))
	_first = posmod(_first+step*_capacity, pages*_capacity)
	_show_page()


func _input(event: InputEvent) -> void:
	if not is_visible_in_tree(): return
	var horizontal := event.is_action_pressed("ui_left") or event.is_action_pressed("ui_right")
	if event.is_action_pressed("ui_cancel"):
		get_viewport().set_input_as_handled()
		dismissed.emit()
	elif $Pager.visible and horizontal:
		get_viewport().set_input_as_handled()
		_turn(-1 if event.is_action_pressed("ui_left") else 1)
	elif horizontal or event.is_action_pressed("ui_up") or event.is_action_pressed("ui_down"):
		get_viewport().set_input_as_handled()
		var focus := get_viewport().gui_get_focus_owner()
		var backwards := event.is_action_pressed("ui_up") or event.is_action_pressed("ui_left")
		if not focus or not is_ancestor_of(focus): _back.grab_focus()
		else: focus.get_node(focus.focus_previous if backwards else focus.focus_next).grab_focus()


func _gui_input(event: InputEvent) -> void:
	if not $Pager.visible: return
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		_swipe(-1, event.pressed, event.position, event.canceled)
	elif event is InputEventScreenTouch:
		_swipe(event.index, event.pressed, event.position, event.canceled)


func _cancel_drag() -> void:
	_pointer = IDLE


func _swipe(id: int, down: bool, pos: Vector2, cancelled: bool) -> void:
	if down and _pointer == IDLE:
		_pointer = id
		_from = pos
	elif not down and _pointer == id:
		_pointer = IDLE
		var distance := pos-_from
		if not cancelled and absf(distance.x) > maxf(45.,absf(distance.y)):
			_turn(-1 if distance.x>0 else 1)
