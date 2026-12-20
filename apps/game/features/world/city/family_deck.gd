extends VBoxContainer

## 创作簿的预览都留在本地，只有确认建议或开局才离开本页。
signal advise(argument: String)
signal start_match
signal replay
signal walk(room: String)

const Style := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Portrait := preload("invite_portrait.gd")
const Face := preload("res://generated/egogui/cards/card_face.gd")
var _words: Dictionary
var _family: Dictionary
var _deck: Dictionary
var _pending := ""
var _origin: Button
var _home: VBoxContainer
var _detail: VBoxContainer
var _sent := false

func setup(model: Dictionary) -> void:
	_words = model.text
	_family = model.family
	_deck = _family.deck
	_home = Style.column(self,18)
	var spread := Style.row(_home,22)
	var pose := "proud" if _deck.day else "confident"
	_portrait(spread,pose)
	var body := Style.column(spread,10)
	Style.fill(body)
	body.alignment = BoxContainer.ALIGNMENT_CENTER
	var heading := _t("date") if _deck.day else _t("title")
	_line(body,heading,27,Palette.accent())
	_line(body,_t("anchor"),21,Palette.ink())
	var reply: String = _deck.decision if _deck.day and _deck.advice == "swap" else _deck.advice
	_line(body,_t("result."+reply if _deck.day else "ask"),23,Palette.ink())
	if _deck.day and not _deck.here:
		var life: Dictionary = _family.life
		var title: String = model.district.home.designs.get(life.next_location,{}).get("title","")
		if not title: title = _words["life.where."+life.next_location]
		_line(body,_words["life.location"].format({"room":_words["life.where."+life.location]}),19,Palette.ink())
		_line(body,_words["life.next"].format({"day":life.next_day,"time":life.next_time,"room":title}),19,Palette.muted())
	elif not _deck.day:
		_line(body,_t("choose"),19,Palette.muted())
	var recipes := Style.row(body,14)
	_preview_button(recipes,"ViewOriginal","original")
	if _deck.day:
		_preview_button(recipes,"ViewFinal","final")
	var actions := Style.row(_home,16)
	if _deck.day:
		_button(actions,"ReadDeck","read").pressed.connect(replay.emit)
		var room: String = _family.life.location
		if not _deck.here and room in ["kitchen","lounge","cards"] and model.district.place == "home":
			var title: String = model.district.home.designs.get(room,{}).get("title","")
			if not title: title = _words["flat."+room]
			var go := _button(actions,"FindFamily","team",true)
			go.text = _words["life.find"].format({"room":title})
			go.pressed.connect(walk.emit.bind(room))
		elif _deck.here:
			_preview_button(actions,"FamilyTeam","team",true)
	else:
		for key: String in ["hand","swap","listen"]:
			_preview_button(actions,"Advice_"+key,key)

func _t(key: String) -> String:
	return _words["family_deck."+key].format({
		"name":_family.name, "address":_family.address, "card":_family.first_card.title,
		"day":_deck.day, "incoming":_deck.in_card.name, "out":_deck.out_card.name
	})

func _portrait(parent: Control, pose: String) -> void:
	var portrait := Portrait.new()
	portrait.custom_minimum_size = Vector2(214,248)
	parent.add_child(portrait)
	portrait.setup(load(_family.portraits.get(pose,_family.portrait)),"")

func _line(parent: Control, caption: String, size: int, color: Color) -> Label:
	var label := Style.label(caption,size,color)
	label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	parent.add_child(label)
	return label

func _button(parent: Control, id: String, key: String, primary := false) -> Button:
	var button := Style.button(_t(key),primary)
	button.name = id
	button.custom_minimum_size.y = 54
	Style.fill(button)
	parent.add_child(button)
	return button

func _preview_button(parent: Control, id: String, key: String, primary := false) -> Button:
	var button := _button(parent,id,key,primary)
	button.pressed.connect(_preview.bind(key,button))
	return button

func _preview(key: String, source: Button) -> void:
	if _sent or _pending: return
	_origin = source
	_pending = key
	_home.hide()
	_detail = Style.column(self,15)
	_line(_detail,_t(key),27,Palette.accent())
	var read_only := key in ["original","final"]
	if read_only:
		_recipe(_deck[key])
	elif key == "team":
		_lineup()
	else:
		_conversation(key)
		_line(_detail,_t("save"),19,Palette.muted())
	var footer := Style.row(_detail,18)
	var back := _button(footer,"CancelAdvice","back" if read_only else "cancel")
	back.pressed.connect(cancel)
	if not read_only:
		var team := key == "team"
		_button(footer,"StartFamilyTag" if team else "ConfirmAdvice","start" if team else "confirm."+key,true).pressed.connect(_confirm)
	back.grab_focus.call_deferred()

func _conversation(key: String) -> void:
	var row := Style.row(_detail,14)
	row.alignment = BoxContainer.ALIGNMENT_CENTER
	if key == "hand":
		for card: Dictionary in _deck.hand: _face(row,card)
		_line(_detail,_t("sample"),20,Palette.ink())
	elif key == "swap":
		_face(row,_deck.out_card)
		var changes := Style.column(row,12)
		Style.fill(changes)
		changes.alignment = BoxContainer.ALIGNMENT_CENTER
		_line(changes,_t("remove"),21,Palette.muted())
		_line(changes,_t("add"),21,Palette.accent())
		_line(changes,_t("decide"),19,Palette.ink())
		_face(row,_deck.in_card)
	else:
		_portrait(row,"flustered")
		Style.fill(_line(row,_t("wait"),23,Palette.ink()))

func _face(parent: Control, card: Dictionary) -> void:
	var face := Face.new()
	face.custom_minimum_size = Vector2(136,190)
	face.style_override = Face.showcase_style(get_tree().root)
	parent.add_child(face)
	face.setup(card)

func _recipe(recipe: Dictionary) -> void:
	var heading: String = _words["family_deck.count"].format(recipe)
	if _pending == "final": heading += "    ·    "+_t("edition."+_deck.decision)
	_line(_detail,heading,21,Palette.ink())
	var list := ScrollContainer.new()
	list.custom_minimum_size.y = 244
	list.scroll_deadzone = 14
	list.follow_focus = true
	list.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_detail.add_child(list)
	var body := Style.column(list,10)
	Style.fill(body)
	for zone: String in ["main","extra"]:
		if recipe[zone].is_empty(): continue
		_line(body,_t(zone),18,Palette.muted())
		for entry: Dictionary in recipe[zone]:
			var favorite: bool = entry.code == _family.first_card.code
			var text: String = _words["family_deck.item"].format(entry)
			var label := _line(body,text,21,Palette.accent() if favorite else Palette.ink())
			label.name = "RecipeCard_"+str(entry.code)
			label.focus_mode = Control.FOCUS_ALL
			label.focus_entered.connect(func(): label.add_theme_color_override("font_color",Palette.accent()))
			label.focus_exited.connect(func(): label.add_theme_color_override("font_color",Palette.accent() if favorite else Palette.ink()))

func _lineup() -> void:
	_line(_detail,_t("invite"),23,Palette.ink())
	var teams := Style.row(_detail,16)
	var partners := [_deck.player,_family.name]
	var recipes := [_deck.mine,_t("edition."+_deck.decision)]
	for side: int in 2:
		var paper := PanelContainer.new()
		paper.add_theme_stylebox_override("panel",Style.panel(Palette.paper().lerp(Palette.primary(),.19 if not side else .07),10))
		Style.fill(paper)
		teams.add_child(paper)
		var list := Style.column(Style.pad(paper,18,14),6)
		_line(list,_t("opponents" if side else "partners"),20,Palette.accent())
		for seat: int in 2:
			var title: String = partners[seat] if not side else _deck.opponents[seat]
			var tag: String = ("B" if side else "A")+str(seat+1)
			_line(list,tag+"    "+title,22,Palette.ink()).name = "FamilySeat"+tag
			var version: String = recipes[seat] if not side else _deck.opponent_decks[seat]
			_line(list,version,19,Palette.accent()).name = "FamilyDeck"+tag
	_line(_detail,_t("rules"),20,Palette.muted())

func cancel(restore_focus := true) -> bool:
	if not _pending or _sent: return false
	_pending = ""
	remove_child(_detail)
	_detail.queue_free()
	_home.show()
	if restore_focus: _origin.grab_focus.call_deferred()
	return true

func _confirm() -> void:
	if _sent or not _pending: return
	var choice := _pending
	_sent = true
	_pending = ""
	if choice == "team":
		start_match.emit()
	else:
		advise.emit("deck_advice|"+choice)
