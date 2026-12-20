extends VBoxContainer

## 星讯切页只改变视图，所有家庭行动都要单独确认。
signal submit(argument: String)
signal replay(topic: String)
signal walk(room: String)
signal travel
signal start_match
const Style := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Paper := preload("family_postcard.gd")
const Portrait := preload("invite_portrait.gd")
const Journal := preload("family_journal.gd")
const DeckPage := preload("family_deck.gd")
var _deck: DeckPage
const ClubPage := preload("family_club.gd")
var _club: ClubPage
var _words: Dictionary
var _family: Dictionary
var _model: Dictionary
var _sections: Dictionary = {}
var _section := ""
var _layout: VBoxContainer
var _scroll: ScrollContainer
var _actions: Array[String] = []
var _messages: VBoxContainer
var _controls: VBoxContainer
var _name_field: LineEdit
var _address_field: LineEdit
var _flip: Button
var _replay: Button
var _pending := ""
var _back := false
var _sent := false

func setup(model: Dictionary, section := "") -> void:
	_model = model
	_words = model.text
	_family = model.family
	add_theme_constant_override("separation",16)
	if _family.has("life"):
		var tabs := Style.row(self,12)
		var pending: bool = _family.stage in ["missed","repair"]
		for key: String in ["week","card","deck","club","season","album"]:
			if key == "card" and not _family.has("first_card"): continue
			if key == "deck" and not _family.has("deck"): continue
			if key == "club" and not _family.has("club"): continue
			var label := "pending" if pending and key == "album" else key
			var tab := _button(tabs,"FamilyPage_"+key,_words["life.tab."+label])
			tab.toggle_mode = true
			tab.custom_minimum_size.y = 50
			# 切页时保持页签尺寸，给最晚开放的六个栏目留足间距。
			for state in ["normal","hover","pressed","hover_pressed"]:
				var surface := tab.get_theme_stylebox(state) as StyleBoxFlat
				surface.content_margin_left = 14
				surface.content_margin_right = 14
			var selected := tab.get_theme_stylebox("pressed") as StyleBoxFlat
			selected.bg_color = Palette.paper().lerp(Palette.primary(),.36)
			selected.border_width_bottom = 4
			selected.border_color = Palette.accent()
			tab.add_theme_stylebox_override("pressed",selected)
			tab.add_theme_stylebox_override("hover_pressed",selected)
			Style.fill(tab)
			tab.pressed.connect(_show_page.bind(key))
			_sections[key] = tab
		if section.is_empty():
			section = "album" if pending else "week"
			if _family.get("club",{}).get("stage","") == "meeting": section = "club"
	else:
		section = "album"
	_scroll = ScrollContainer.new()
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_scroll.follow_focus = true
	_scroll.scroll_deadzone = 14
	Style.fill(_scroll,true)
	add_child(_scroll)
	# 为斜边、焦点框和底部投影保留滚动裁切边距。
	var gutter := Style.pad(_scroll,10,9)
	Style.fill(gutter)
	Style.fill(gutter,true)
	_layout = Style.column(gutter,16)
	_layout.alignment = BoxContainer.ALIGNMENT_CENTER
	_show_page("club" if section == "spread" else section,section == "spread")

func _show_page(section: String, inside := false) -> void:
	for key: String in _sections:
		_sections[key].set_pressed_no_signal(section == key)
	if _section == section: return
	_section = section
	_pending = ""
	_back = false
	_flip = null
	_replay = null
	_deck = null
	_club = null
	_clear(_layout)
	_scroll.scroll_vertical = 0
	_actions.clear()
	if section == "club":
		_club = ClubPage.new()
		_layout.add_child(_club)
		_club.submit.connect(submit.emit)
		_club.walk.connect(walk.emit)
		_club.travel.connect(travel.emit)
		_club.replay.connect(replay.emit)
		_club.setup(_model,inside)
		return
	if section == "deck" and (_family.deck.day or _family.deck.here):
		_deck = DeckPage.new()
		_layout.add_child(_deck)
		_deck.advise.connect(submit.emit)
		_deck.replay.connect(replay.emit.bind("deck_advice"))
		_deck.start_match.connect(start_match.emit)
		_deck.setup(_model)
		_deck.walk.connect(walk.emit)
		return
	for id: String in _family.actions:
		if section == "week" and id.begins_with("join_"): _actions.append(id)
		elif section == "album" and not id.begins_with("join_"): _actions.append(id)
	if section == "album":
		_album()
	else:
		var journal := Journal.new()
		_layout.add_child(journal)
		journal.setup(_model,section)
		if section == "season": return
		if section == "card" and _family.first_card.can_share:
			_actions.assign(["first_art","first_play","first_voice"])
	_controls = Style.column(_layout,10)
	_options()
	if section == "week" and _family.life.joined:
		_replay = _button(_layout,"ReadProject",_words["life.reread"])
		_replay.pressed.connect(replay.emit.bind(_family.life.joined))
	elif section == "card" and _family.first_card.day:
		_replay = _button(_layout,"ReadFirstCard",_words["first_card.reread"])
		_replay.pressed.connect(replay.emit.bind("first_card"))
	elif section in ["week","card","deck"] and not _family.life.here and _model.district.place == "home" and _family.life.location in ["kitchen","lounge","cards"]:
		var room: String = _family.life.location
		var title: String = _model.district.home.designs.get(room,{}).get("title","")
		if not title: title = _words["flat."+room]
		var go := _button(_layout,"FindFamily",_words["life.find"].format({"room":title}),true)
		go.pressed.connect(walk.emit.bind(room))
	elif section == "album" and (_family.memory or _family.stage == "attended"):
		_replay = _button(_layout,"ReadKeepsake",_t("replay"))
		_replay.pressed.connect(replay.emit.bind(""))

func _album() -> void:
	var split := Style.row(_layout,24)
	var keepsake := Style.column(split,8)
	keepsake.alignment = BoxContainer.ALIGNMENT_CENTER
	if _family.stage in ["off","waiting","breakfast","preparing"]:
		var portrait := Portrait.new()
		portrait.custom_minimum_size = Vector2(252,254)
		keepsake.add_child(portrait)
		portrait.setup(load(_family.portrait),"")
		portrait.name = "FamilyPortrait"
		var tag := Style.label(_t("spirit"),19,Palette.muted())
		tag.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		keepsake.add_child(tag)
	else:
		_postcard(keepsake)
	_messages = Style.column(split,13)
	Style.fill(_messages)
	_messages.alignment = BoxContainer.ALIGNMENT_CENTER
	_read()
	if "start" in _actions:
		var fields := Style.row(_layout,24)
		_name_field = _field(fields,"FamilyName","name","default_name")
		_address_field = _field(fields,"FamilyAddress","address","default_address")

func _postcard(keepsake: Control) -> void:
	var card := Paper.new()
	card.choice = _family.choice
	card.together = _family.outcome in ["witnessed","spectate","repaired"]
	keepsake.add_child(card)
	if _family.memory:
		_flip = _button(keepsake,"TurnCard",_t("flip"))
		_flip.pressed.connect(func():
			_back = not _back
			card.reverse = _back
			_flip.text = _t("front" if _back else "flip")
			_read())
	else:
		var caption := Style.label(_t("paper"),19,Palette.muted())
		caption.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		keepsake.add_child(caption)

func _t(key: String) -> String:
	return str(_words["link."+key]).format(_family)

func _clear(node: Control) -> void:
	for child in node.get_children():
		node.remove_child(child)
		child.queue_free()

func _line(parent: Control, caption: String, pixels: int, color: Color) -> Label:
	var label := Style.label(caption,pixels,color)
	label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	parent.add_child(label)
	return label

func _read() -> void:
	_clear(_messages)
	var stage: String = _family.stage
	var title: String = _t("opening") if stage == "off" else _family.name
	if _back: title = _t("reverse")
	_line(_messages,title,27,Palette.accent())
	var note := PanelContainer.new()
	var bg := Style.panel(Palette.paper().lerp(Palette.primary(),.22),15)
	bg.corner_radius_top_left = 2
	note.add_theme_stylebox_override("panel",bg)
	_messages.add_child(note)
	var key := "story."+stage
	if stage == "preparing" and _family.choice: key = "choice."+_family.choice
	if stage == "attended" and _family.outcome == "spectate": key = "story.spectate"
	if stage == "booked" and _family.reply == "reschedule": key = "story.rebooked"
	if stage == "memory" and _family.outcome == "ignored": key = "story.ignored"
	if _back: key = "memory."+_family.memory
	var line := _line(Style.pad(note,20,16),_t(key),24,Palette.ink())
	line.name = "FamilyLine"
	if _back:
		if _family.stage == "repaired":
			_line(_messages,_t("written"),19,Palette.muted())
			_line(_messages,_t("memory.repaired"),23,Palette.ink()).name = "AddedLine"
		var first: Dictionary = _family.get("first_card",{})
		if first.get("day",0):
			var caption: String = _words["first_card.inside"].format(first)
			var open := _button(_messages,"OpenFirstCard",caption)
			open.pressed.connect(func():
				_show_page("card")
				_sections.card.grab_focus.call_deferred())
		return
	if _family.meeting and stage in ["booked","repair"]:
		_line(_messages,_t("date"),23,Palette.accent())
	var hint := "hint."+stage
	if "start" in _family.actions: hint = "hint.start"
	elif "draw" in _family.actions: hint = "hint.choose"
	elif "attend" in _family.actions or "repair" in _family.actions: hint = "hint.seat"
	elif _family.due: hint = "hint.repair_due" if stage == "repair" else "hint.due"
	elif stage == "attended" and _family.memory: hint = "hint.saturday"
	if _words.has("link."+hint): _line(_messages,_t(hint),20,Palette.muted())
	if _family.memory and not _family.has("life") and stage in ["memory","repaired","attended"]:
		_line(_messages,_words["life.next_week"],20,Palette.accent())

func _field(row: Control, key: String, label: String, initial: String) -> LineEdit:
	var field := Style.column(row,6)
	Style.fill(field)
	_line(field,_t(label),20,Palette.muted())
	var box := LineEdit.new()
	box.name = key
	box.text = _t(initial)
	box.select_all_on_focus = true
	box.accessibility_name = _t(label)
	box.max_length = 12
	box.custom_minimum_size.y = 56
	box.add_theme_font_size_override("font_size",24)
	var base := Style.panel(Palette.paper().lerp(Palette.ink(),.06),8)
	base.content_margin_left = 16
	box.add_theme_stylebox_override("normal",base)
	box.add_theme_stylebox_override("focus",Palette.ring())
	box.add_theme_color_override("font_color",Palette.ink())
	box.add_theme_color_override("caret_color",Palette.accent())
	field.add_child(box)
	return box

func _button(parent: Control, id: String, text: String, primary := false) -> Button:
	var button := Style.button(text,primary)
	button.name = id
	button.custom_minimum_size.y = 58
	parent.add_child(button)
	return button

func _options() -> void:
	_clear(_controls)
	if _flip: _flip.disabled = false
	if _replay: _replay.disabled = false
	if _name_field:
		_name_field.editable = true
		_address_field.editable = true
	var options: Control = _controls
	if _section == "card" and not _actions.is_empty():
		options = Style.row(_controls,12)
	elif _actions.size() > 3 or (_section == "week" and _actions.size() > 1):
		var grid := GridContainer.new()
		grid.columns = 2
		grid.add_theme_constant_override("h_separation",16)
		grid.add_theme_constant_override("v_separation",12)
		_controls.add_child(grid)
		options = grid
	for id: String in _actions:
		var primary: bool = _actions.size() == 1 or id in ["attend","spectate"] or (_section == "week" and id == "join_"+_family.life.topic)
		var button := _button(options,"Family_"+id,_t("act."+id),primary)
		Style.fill(button)
		button.pressed.connect(_ask.bind(id))

func _ask(id: String) -> void:
	if _pending or _sent: return
	_pending = id
	if id == "start":
		var who := _name_field.text.strip_edges()
		var address := _address_field.text.strip_edges()
		if not who or not address or "|" in who or "|" in address:
			_pending = ""
			if not _controls.has_node("InvalidEntry"):
				_line(_controls,_t("invalid"),20,Palette.accent()).name = "InvalidEntry"
			return
		_name_field.editable = false
		_address_field.editable = false
	if _flip: _flip.disabled = true
	if _replay: _replay.disabled = true
	_clear(_controls)
	_line(_controls,_t("check."+id),23,Palette.ink())
	var row := Style.row(_controls,16)
	var keep := _button(row,"CancelFamily",_t("cancel"))
	Style.fill(keep)
	keep.pressed.connect(cancel)
	var confirm := _button(row,"ConfirmFamily",_t("confirm."+id),true)
	Style.fill(confirm)
	confirm.pressed.connect(_confirm)
	keep.grab_focus.call_deferred()

func cancel(restore_focus := true) -> bool:
	if _deck: return _deck.cancel(restore_focus)
	if _club: return _club.cancel(restore_focus)
	if not _pending: return false
	var id := _pending
	_pending = ""
	_options()
	if restore_focus: _controls.find_child("Family_"+id,true,false).grab_focus.call_deferred()
	return true

func _confirm() -> void:
	if not _pending or _sent: return
	_sent = true
	var argument := _pending
	if argument == "start":
		argument += "|"+_name_field.text.strip_edges()+"|"+_address_field.text.strip_edges()
	elif _section == "card":
		argument = "first_card|"+str(_family.first_card.code)+"|"+argument.trim_prefix("first_")
	_pending = ""
	submit.emit(argument)
