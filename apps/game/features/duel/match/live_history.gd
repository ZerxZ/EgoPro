extends Control
## 真人和观战共用的近期战报。只接收已经演到的 Journal 快照。
signal inspect(card: Dictionary)

const UI := preload("chrome.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Row := preload("live_history_row.gd")
const LIMIT := 36

var _words: Dictionary
var _scroll := ScrollContainer.new()
var _rows: VBoxContainer
var _latest := Button.new()
var _waiting: Label
var _events: Array = []
var _following := true

func setup(words: Dictionary) -> void:
	_words = words
	clip_contents = true
	var panel := PanelContainer.new()
	add_child(panel)
	panel.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	var frame := UI.Style.panel(Color(Palette.night(),0.93),8)
	frame.border_color = Color(Palette.glow(),0.45)
	frame.set_border_width_all(1)
	frame.set_content_margin_all(3)
	panel.add_theme_stylebox_override("panel",frame)
	var stack := UI.Style.column(panel,3)
	_header(stack)
	_waiting = UI.Style.label(words["duel.wait_turn"],16,Color("abc6dc"))
	_waiting.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	UI.Style.fill(_waiting,true)
	stack.add_child(_waiting)
	_scroll.name = "HistoryScroll"
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_scroll.follow_focus = true
	_scroll.scroll_deadzone = 7
	UI.Style.fill(_scroll,true)
	stack.add_child(_scroll)
	_rows = UI.Style.column(_scroll,2)
	UI.Style.fill(_rows)
	var bar := _scroll.get_v_scroll_bar()
	var track := UI.Style.panel(Palette.deep(),3)
	track.set_content_margin_all(4)
	bar.add_theme_stylebox_override("scroll",track)
	for state in ["grabber","grabber_highlight","grabber_pressed"]:
		var thumb := UI.Style.panel(Color(Palette.glow(),0.68) if state=="grabber" else Palette.gold(),4)
		thumb.set_content_margin_all(4)
		bar.add_theme_stylebox_override(state,thumb)
	bar.changed.connect(_range_changed)
	bar.value_changed.connect(_scrolled)
	_scroll.hide()

func _header(parent: Control) -> void:
	var panel := PanelContainer.new()
	var surface := UI.Style.panel(Palette.deep(),5)
	surface.border_color = Palette.glow()
	surface.border_width_top = 2
	surface.content_margin_left = 10
	panel.add_theme_stylebox_override("panel",surface)
	parent.add_child(panel)
	var bar := UI.Style.row(panel,9)
	Row.icon(bar,preload("res://generated/starcity/art/icons/book-open.svg"),Palette.glow(),20)
	var title := UI.Style.label(_words["duel.history"],18,UI.FOREGROUND)
	title.add_theme_font_override("font",get_tree().root.get_meta("card_heading"))
	title.clip_text = true
	UI.Style.fill(title)
	bar.add_child(title)
	_latest.name = "HistoryLatest"
	_latest.custom_minimum_size = Vector2(48,40)
	_latest.tooltip_text = _words["duel.live_latest"]
	_latest.accessibility_name = _latest.tooltip_text
	_latest.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	_latest.flat = true
	_latest.add_theme_stylebox_override("hover",UI.Style.panel(Color(Palette.glow(),0.20),5))
	_latest.add_theme_stylebox_override("pressed",UI.Style.panel(Color(Palette.gold(),0.20),5))
	_latest.add_theme_stylebox_override("focus",Palette.ring())
	bar.add_child(_latest)
	var arrow := Row.icon(_latest,preload("res://generated/starcity/art/icons/chevron-right.svg"),Color.WHITE,24)
	arrow.size = Vector2(24,24)
	arrow.set_anchors_and_offsets_preset(PRESET_CENTER,PRESET_MODE_KEEP_SIZE)
	arrow.pivot_offset = Vector2(12,12)
	arrow.rotation_degrees = 90
	_latest.pressed.connect(_jump)
	_latest.disabled = true
	_latest.modulate = Color("87a9c2")

func has_events() -> bool:
	return not _events.is_empty()

func present(entries: Array) -> void:
	var start := maxi(0,entries.size()-LIMIT)
	var count := entries.size()-start
	if _unchanged(entries,start): return
	if not count or not _events: _following = true
	_waiting.visible = count==0
	_scroll.visible = count>0
	# 旧事件前移时保留同一批按钮、焦点和异步缩图。重复卡名不能作为事件标识。
	var trim := 0
	if count and start>0:
		while trim<_events.size() and not is_same(_events[trim],entries[start]): trim += 1
		if trim==_events.size(): trim = maxi(0,_events.find(entries[start]))
	var dropped := 0
	for i in trim:
		var old := _rows.get_child(0) as Control
		dropped += roundi(old.size.y)+_rows.get_theme_constant("separation")
		_remove(old)
	var keep := 0
	while keep<count and trim+keep<_events.size() and _events[trim+keep]==entries[start+keep]:
		keep += 1
	while _rows.get_child_count()>keep: _remove(_rows.get_child(-1))
	_events = entries.slice(start)
	for i in range(keep,count):
		var row := Row.new()
		_rows.add_child(row)
		row.setup(_events[i],_words,inspect.emit)
	if not _following and dropped: _scroll.scroll_vertical = maxi(0,_scroll.scroll_vertical-dropped)
	if _following: _jump()

func _unchanged(entries: Array, start: int) -> bool:
	if _events.size()!=entries.size()-start: return false
	# 正式战报与临时演出会共享部分记录，也可能在中段补进阶段或换成新字典。
	for i in _events.size():
		if not is_same(_events[i],entries[start+i]) and _events[i]!=entries[start+i]: return false
	return true

func _remove(row: Node) -> void:
	_rows.remove_child(row)
	row.queue_free()

func _range_changed() -> void:
	if _following: _jump()

func _jump() -> void:
	_following = true
	var bar := _scroll.get_v_scroll_bar()
	bar.value = maxf(0,bar.max_value-bar.page)
	_scrolled(bar.value)

func _scrolled(value: float) -> void:
	var bar := _scroll.get_v_scroll_bar()
	_following = value>=bar.max_value-bar.page-2.0
	_latest.disabled = _following
	_latest.modulate = Color("87a9c2") if _following else Palette.gold()
