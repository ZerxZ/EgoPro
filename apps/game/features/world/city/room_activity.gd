extends Control

## 室内小景共用阅读层。日记与电视只读今天的公开投影，确认做饭与进货走宿主。
signal closed
signal chosen(verb: String, id: String)
const ReadingBar := preload("../../story/dialogue/reading_bar.gd")
const Actions := preload("../../story/dialogue/reading_actions.gd")
const Style := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
var _words: Dictionary
var _model: Dictionary
var _channels: Array = []
var _channel := 0
var _page := Control.new()
var _photo := TextureRect.new()

func setup(key: String, model: Dictionary) -> void:
	_model = model
	_words = model.text
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	var shade := ColorRect.new()
	shade.color = Color(Palette.night(),.32)
	add_child(shade)
	shade.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_photo.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_photo.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	add_child(_photo)
	_photo.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	add_child(_page)
	_page.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	match key:
		"cook":
			var page := _read(_words["room.cook"],_words["room.cook_intro"],"room.close",closed.emit)
			_option(page,"toast","room.toast","home_do","toast")
			_option(page,"soup","room.soup","home_do","soup")
		"pc":
			var page := _read(_words["room.pc"],_words["room.pc_intro"],"room.close",closed.emit)
			if model.has("pack_name"): _option(page,"Order","room.shop","shop")
			_option(page,"Practice","flat.deck","practice")
		"diary":
			var entries := PackedStringArray()
			for lead: Dictionary in model.activities:
				if lead.done: entries.append(_words["room.done"].format(lead))
				elif lead.found: entries.append(lead.clue)
			var meal: String = model.district.home.meal
			if meal: entries.append(_words["room.meal"].format({"dish":_words["room."+meal]}))
			if entries.is_empty(): entries.append(_words["room.diary_intro"])
			var page := _read(_words["room.today"].format(model),"\n".join(entries),"room.close",closed.emit)
			if model.can_reply:
				_option(page,"Letter",model.mail_key if model.sent else "flat.letter","letter" if model.letter or model.sent else "notes")
		"tv":
			for place: Dictionary in model.district.places:
				if place.id in ["street","shop","apartment"]: _channels.append(place)
			_tune()

func _tune() -> void:
	var place: Dictionary = _channels[_channel]
	_channel = (_channel+1)%_channels.size()
	_photo.texture = load(place.background)
	var text: String = _words["room.tv_"+place.id]
	var names := PackedStringArray()
	if place.id != "apartment":
		for visitor: Dictionary in place.people: names.append(visitor.name)
	if not names.is_empty(): text += "\n"+_words["room.current"].format({"names":"、".join(names)})
	var page := _read(_words["room.channel_"+place.id],text,"room.channel",_tune)
	var off := Button.new()
	off.text = _words["room.tv_close"]
	page.alternative.add_child(off)
	Actions.decorate(off,Actions.Back)
	off.pressed.connect(closed.emit)

func _read(title: String, message: String, primary: String, activate: Callable) -> ReadingBar:
	for child in _page.get_children():
		child.hide()
		child.queue_free()
	var page := ReadingBar.new()
	_page.add_child(page)
	page.setup(title,_words[primary],true)
	page.body.text = message
	page.advance.pressed.connect(activate)
	page.advance.grab_focus.call_deferred()
	return page

func _option(page: ReadingBar, key: String, title: String, verb: String, id := "") -> void:
	var button := Style.button(_words[title])
	button.name = key
	page.alternative.add_child(button)
	Actions.header(button)
	button.pressed.connect(chosen.emit.bind(verb,id))
