extends ColorRect

## 只在本层保留频道、阅读面与待确认回复。试牌沿用街区的原邀约。
signal closed
signal submitted(argument: String)
signal practice(id: String)
signal walk(room: String)
signal travel
signal start_match

const Style := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Family := preload("family_thread.gd")
const Portrait := preload("invite_portrait.gd")
const ICONS := "res://generated/starcity/art/icons/"

var _model: Dictionary
var _words: Dictionary
var _sheet := PanelContainer.new()
var _index: VBoxContainer
var _body: VBoxContainer
var _close: Button
var _thread: Family
var _scene: Control
var _keys: Array[String] = []
var _channels: Dictionary = {}
var _tab := ""

func setup(model: Dictionary, channel: String) -> void:
	name = "StarLinkPanel"
	_model = model
	_words = model.text
	color = Color(Palette.night(),.6)
	mouse_filter = Control.MOUSE_FILTER_STOP
	add_child(_sheet)
	_sheet.mouse_filter = Control.MOUSE_FILTER_STOP
	_sheet.add_theme_stylebox_override("panel",Style.sheet())
	var box := Style.row(Style.pad(_sheet,10,10),0)
	var rail := PanelContainer.new()
	rail.custom_minimum_size.x = 274
	rail.add_theme_stylebox_override("panel",Style.panel(Palette.deep(),11))
	box.add_child(rail)
	_index = Style.column(Style.pad(rail,16,25),14)
	var head := Style.row(_index,12)
	var mark := TextureRect.new()
	mark.texture = load(ICONS+"star.svg")
	mark.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	mark.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	mark.custom_minimum_size.x = 32
	mark.modulate = Palette.gold()
	head.add_child(mark)
	head.add_child(Style.label(_words["link.title"],35,Color.WHITE))
	_index.add_child(Style.label(_words["city.day"].format(model)+"    "+model.district.weekday+"    "+model.district.time,20,Palette.glow()))
	_index.add_child(HSeparator.new())
	var family: Dictionary = model.family
	var label: String = _words["link.home"] if family.stage == "off" else family.name
	var subtitle := "link.family"
	if family.stage == "off": subtitle = "link.unopened"
	elif family.due: subtitle = "link.arrive"
	elif family.get("club",{}).get("stage","") == "meeting": subtitle = "club.now"
	elif family.stage == "invitation": subtitle = "link.invited"
	elif family.stage in ["missed","repair"]: subtitle = "life.pending"
	elif family.has("life"): subtitle = "life.where."+family.life.location
	elif family.memory: subtitle = "link.note"
	_add_channel("family",label,_words[subtitle],"heart")
	for row: Dictionary in model.district.invites:
		_channels[row.id] = row
		_add_channel(row.id,row.name,_words.get("invite_panel.status_"+row.status,_words["invite.title"]),"swords")
	var gap := Control.new()
	_index.add_child(gap)
	Style.fill(gap,true)
	_index.add_child(Style.label(_words["link.keys"],18,Palette.glow()))
	var paper := Style.pad(box,32,18)
	Style.fill(paper)
	var column := Style.column(paper,14)
	var bar := Style.row(column)
	var title := Style.label("",32,Palette.ink())
	title.name = "LinkSubject"
	title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Style.fill(title)
	bar.add_child(title)
	_close = Style.button(_words["link.close"])
	_close.name = "CloseStarLink"
	_close.pressed.connect(closed.emit)
	bar.add_child(_close)
	column.add_child(HSeparator.new())
	_body = Style.column(column,8)
	Style.fill(_body,true)
	resized.connect(_arrange)
	_arrange()
	if channel.is_empty() and family.stage == "off" and not _channels.is_empty():
		channel = _keys[1]
	var section := channel if channel in ["week","album","card","deck","club","spread"] else ""
	_select(channel if channel in _keys else "family",section)
	_close.grab_focus.call_deferred()

func _arrange() -> void:
	_sheet.size = Vector2(minf(size.x-88,1180),minf(size.y-64,726))
	_sheet.position = (size-_sheet.size)*.5

func _add_channel(id: String, caption: String, state: String, icon: String) -> void:
	_keys.append(id)
	var tab := Style.button("")
	tab.name = "Channel_"+id
	tab.custom_minimum_size = Vector2(238,94)
	tab.accessibility_name = caption+" · "+state
	tab.toggle_mode = true
	for key in ["normal","hover","pressed","hover_pressed"]:
		var base := Color.WHITE if key == "normal" else Palette.primary()
		var tone := Color(base,.06 if key == "normal" else (.16 if key == "hover" else .28))
		var bg := Style.panel(tone,8)
		if key.contains("pressed"):
			bg.border_width_left = 5
			bg.border_color = Palette.gold()
		tab.add_theme_stylebox_override(key,bg)
	var row := Style.row(tab,12)
	row.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	row.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	row.offset_left = 21
	row.offset_right = -8
	var pic := TextureRect.new()
	pic.custom_minimum_size.x = 32
	pic.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	pic.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	pic.texture = load(ICONS+icon+".svg")
	pic.modulate = Palette.gold() if id == "family" else Palette.glow()
	row.add_child(pic)
	var text := Style.column(row,1)
	Style.fill(text)
	text.alignment = BoxContainer.ALIGNMENT_CENTER
	var label := Style.label(caption,25,Color.WHITE)
	label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	text.add_child(label)
	text.add_child(Style.label(state,18,Palette.glow()))
	_index.add_child(tab)
	tab.pressed.connect(_select.bind(id))

func _select(id: String, section := "") -> void:
	for key in _keys:
		var tab := _index.get_node("Channel_"+key) as Button
		tab.set_pressed_no_signal(key == id)
	if _tab == id: return
	_tab = id
	for node in _body.get_children():
		if node == _thread:
			_thread.cancel(false)
			_thread.hide()
			continue
		_body.remove_child(node)
		node.queue_free()
	var title := _sheet.find_child("LinkSubject",true,false) as Label
	if id == "family":
		title.text = _words["life.title"] if _model.family.has("life") else _words["link.story"]
		if _thread:
			_thread.show()
			return
		_thread = Family.new()
		_body.add_child(_thread)
		Style.fill(_thread,true)
		_thread.submit.connect(submitted.emit)
		_thread.walk.connect(walk.emit)
		_thread.travel.connect(travel.emit)
		_thread.start_match.connect(start_match.emit)
		_thread.replay.connect(read_scene)
		_thread.setup(_model,section)
	else:
		var contact: Dictionary = _channels[id]
		title.text = contact.name+"   /   "+_words["invite.title"]
		_rival(contact)

func _rival(contact: Dictionary) -> void:
	var row := Style.row(_body,24)
	Style.fill(row,true)
	if contact.portrait and ResourceLoader.exists(contact.portrait):
		var face := Portrait.new()
		face.custom_minimum_size.x = 294
		row.add_child(face)
		face.setup(load(contact.portrait),contact.status)
	var content := Style.column(row,22)
	Style.fill(content)
	content.alignment = BoxContainer.ALIGNMENT_CENTER
	var scroll := ScrollContainer.new()
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	scroll.follow_focus = true
	content.add_child(scroll)
	Style.fill(scroll,true)
	var messages := Style.column(scroll,24)
	Style.fill(messages)
	Style.fill(messages,true)
	messages.alignment = BoxContainer.ALIGNMENT_CENTER
	var history := PackedStringArray()
	if contact.lives_with: history.append(_words["link.housemate"])
	if contact.last_chat_day: history.append(_words["link.chat"].format(contact))
	if contact.has("outing"):
		var line_key := "link.saw" if contact.outing.witnessed else "link.heard"
		history.append(_words[line_key].format(contact.outing))
	if contact.has("previous"):
		var key: String = "link.previous."+contact.previous.state
		if _words.has(key): history.append(_words[key].format(contact.previous))
	if not history.is_empty():
		var record := Style.label("\n".join(history),20,Palette.muted())
		record.name = "LinkHistory"
		record.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		messages.add_child(record)
	if contact.when:
		var prefix: String = _words["link.next"] if contact.status == "tomorrow" else ""
		var time := Style.label(prefix+contact.when+"   ·   "+contact.place,24,Palette.accent())
		time.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		messages.add_child(time)
	var bubble := PanelContainer.new()
	bubble.add_theme_stylebox_override("panel",Style.panel(Palette.paper().lerp(Palette.primary(),.23)))
	messages.add_child(bubble)
	var line := Style.label(contact.message,25,Palette.ink())
	line.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	Style.pad(bubble,22,18).add_child(line)
	var note := Style.label(_words["link.practice_note"],20,Palette.muted())
	note.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	messages.add_child(note)
	var open := Style.button(_words["link.practice"],true)
	open.name = "LinkPractice"
	open.pressed.connect(practice.emit.bind(contact.id))
	content.add_child(open)

func read_scene(topic := "", live := false) -> void:
	if _scene: return
	_sheet.hide()
	var scene := preload("family_scene.gd").new()
	_scene = scene
	add_child(scene)
	scene.finished.connect(_end_scene)
	scene.setup(_model,topic,live)

func _end_scene() -> void:
	_scene.hide()
	_scene.queue_free()
	_scene = null
	_sheet.show()
	_close.grab_focus.call_deferred()

func cancel() -> bool:
	if _scene:
		_end_scene()
		return true
	return _tab == "family" and _thread != null and _thread.cancel()

func _unhandled_input(event: InputEvent) -> void:
	var focus := get_viewport().gui_get_focus_owner()
	if _scene or not is_visible_in_tree() or focus is LineEdit or focus is TextEdit: return
	var step := 0
	if event is InputEventKey and event.pressed and not event.echo:
		if event.ctrl_pressed or event.meta_pressed or event.alt_pressed: return
		if event.keycode == KEY_Q: step = -1
		if event.keycode == KEY_E: step = 1
	elif event is InputEventJoypadButton and event.pressed:
		if event.button_index == JOY_BUTTON_LEFT_SHOULDER: step = -1
		if event.button_index == JOY_BUTTON_RIGHT_SHOULDER: step = 1
	if not step: return
	get_viewport().set_input_as_handled()
	_select(_keys[posmod(_keys.find(_tab)+step,_keys.size())])
	_index.get_node("Channel_"+_tab).grab_focus()
