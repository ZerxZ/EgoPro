extends VBoxContainer

## 周六的社团活动由女儿安排，玩家只能回应或旁听。
signal submit(argument: String)
signal walk(room: String)
signal travel
signal replay(topic: String)
const Style := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Issue := preload("paper_issue.gd")
var _words: Dictionary
var _club: Dictionary
var _tokens: Dictionary
var _home: VBoxContainer
var _detail: VBoxContainer
var _origin: Button
var _pending := ""
var _sent := false

func setup(model: Dictionary, inside := false) -> void:
	_words = model.text
	_club = model.family.club
	_tokens = _club.duplicate()
	_tokens["name"] = model.family.name
	_tokens["address"] = model.family.address
	_home = Style.column(self,16)
	var body := _spread(_home)
	_line(body,_t("title."+_club.topic),29,Palette.accent())
	_line(body,_t("by"),19,Palette.muted())
	var buttons := Style.row(_home,16)
	if _club.memory:
		_line(body,_t("memory."+_club.memory),22,Palette.ink())
		_line(body,_t("record"),20,Palette.muted())
		if model.district.home.get("memories",{}).has("memory.cover"):
			_line(body,_t("frame"),19,Palette.accent())
		var open := _button(buttons,"OpenIssue",_t("read"),true)
		open.pressed.connect(_open_issue.bind(open))
		var topic := "club_attend" if _club.memory == "seen" else "club_heard"
		_button(buttons,"ReadClub",_t("again."+_club.memory)).pressed.connect(replay.emit.bind(topic))
		if inside: _open_issue(open)
	elif _club.stage == "meeting":
		_line(body,_t("now"),24,Palette.accent())
		_line(body,_t("where"),21,Palette.ink())
		_line(body,_t("optional"),19,Palette.muted())
		if _club.can_attend:
			_choice(buttons,"AttendClub","attend",true)
		else:
			_button(buttons,"ClubGo",_t("go"),true).pressed.connect(travel.emit)
	else:
		_line(body,_t("pitch."+_club.topic),22,Palette.ink())
		_line(body,_t("where"),20,Palette.accent())
		_line(body,_t("temporary" if _club.original_day else "optional"),19,Palette.muted())
		if _club.can_reply:
			_choice(buttons,"ClubEncourage","encourage",true)
			_choice(buttons,"ClubListen","listen")
		elif not _club.reply:
			var life: Dictionary = model.family.life
			if model.district.place == "home" and life.location in ["lounge","kitchen","cards"]:
				var room: String = model.district.home.designs.get(life.location,{}).get("title","")
				if not room: room = _words["flat."+life.location]
				var find := _button(buttons,"FindFamily",_words["life.find"].format({"room":room}),true)
				find.pressed.connect(walk.emit.bind(life.location))
			else:
				_line(body,_words["life.next"].format({"day":life.next_day,"time":life.next_time,
					"room":_words["life.where."+life.next_location]}),19,Palette.ink())
	if _club.reply:
		_line(body,_t("record."+_club.reply),19,Palette.ink())
		_button(buttons,"ReadClubReply",_t("reread")).pressed.connect(replay.emit.bind("club_reply"))

func _spread(parent: Control, inside := false) -> VBoxContainer:
	var row := Style.row(parent,26)
	var art := Issue.new()
	art.custom_minimum_size = Vector2(249,317)
	art.setup(_words,_club.topic,inside)
	row.add_child(art)
	var body := Style.column(row,11)
	Style.fill(body)
	body.alignment = BoxContainer.ALIGNMENT_CENTER
	return body

func _t(key: String) -> String:
	return _words["club."+key].format(_tokens)

func _line(parent: Control, caption: String, size: int, color: Color) -> void:
	var label := Style.label(caption,size,color)
	label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	parent.add_child(label)

func _button(parent: Control, id: String, caption: String, primary := false) -> Button:
	var button := Style.button(caption,primary)
	button.name = id
	button.custom_minimum_size.y = 54
	Style.fill(button)
	parent.add_child(button)
	return button

func _choice(parent: Control, id: String, action: String, primary := false) -> void:
	var button := _button(parent,id,_t(action),primary)
	button.pressed.connect(_ask.bind(action,button))

func _turn(source: Button) -> void:
	_origin = source
	_home.hide()
	_detail = Style.column(self,18)

func _open_issue(source: Button) -> void:
	_turn(source)
	var body := _spread(_detail,true)
	_line(body,_t("title."+_club.topic),27,Palette.accent())
	_line(body,_t("first"),19,Palette.muted())
	_line(body,_t("mine."+_club.topic),22,Palette.ink())
	_line(body,_t("second"),19,Palette.muted())
	_line(body,_t("theirs."+_club.topic),22,Palette.ink())
	_line(body,_t("margin."+(_club.reply if _club.reply else "both")),19,Palette.accent())
	var back := _button(_detail,"CloseIssue",_t("cover"),true)
	back.pressed.connect(cancel)
	back.grab_focus.call_deferred()

func _ask(action: String, source: Button) -> void:
	if _detail or _sent: return
	_turn(source)
	_pending = "club_attend" if action == "attend" else "club_reply|"+action
	var body := _spread(_detail)
	_line(body,_t(action),26,Palette.accent())
	_line(body,_t("ask."+action),23,Palette.ink())
	_line(body,_t("visit" if action == "attend" else "once"),19,Palette.muted())
	var row := Style.row(_detail,18)
	var back := _button(row,"CancelClub",_words["link.cancel"],true)
	back.pressed.connect(cancel)
	_button(row,"ConfirmClub",_t(action)).pressed.connect(_confirm)
	back.grab_focus.call_deferred()

func _confirm() -> void:
	if _sent or not _pending: return
	var id := _pending
	_sent = true
	_pending = ""
	submit.emit(id)

func cancel(restore_focus := true) -> bool:
	if not _detail or _sent: return false
	_pending = ""
	remove_child(_detail)
	_detail.queue_free()
	_detail = null
	_home.show()
	if restore_focus: _origin.grab_focus.call_deferred()
	return true
