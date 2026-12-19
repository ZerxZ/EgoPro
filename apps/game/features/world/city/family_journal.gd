extends VBoxContainer

## 星讯只展示世界提供的去向、作品和陪伴记录。未打开相册也照常换周。
const Style := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Sketch := preload("family_sketch.gd")
var _words: Dictionary
var _life: Dictionary
var _family: Dictionary
var _rooms: Dictionary
var _model_places: Array

func setup(model: Dictionary, section: String) -> void:
	_words = model.text
	_family = model.family
	_life = _family.life
	_rooms = model.district.home.designs
	_model_places = model.district.places
	add_theme_constant_override("separation",17)
	var spread := Style.row(self,24)
	spread.alignment = BoxContainer.ALIGNMENT_CENTER
	var sheet := Style.column(spread,2)
	sheet.alignment = BoxContainer.ALIGNMENT_CENTER
	var body := Style.column(spread,11)
	Style.fill(body)
	body.alignment = BoxContainer.ALIGNMENT_CENTER
	if section == "week":
		var topic: String = _life.joined if _life.joined else _life.topic
		var sketch := Sketch.new()
		sketch.name = "FamilySketch"
		sketch.custom_minimum_size = Vector2(322,248)
		sheet.add_child(sketch)
		sketch.setup(topic,_life.week,not _life.joined.is_empty())
		_week(body,topic)
	else:
		var portrait := preload("invite_portrait.gd").new()
		portrait.custom_minimum_size = Vector2(253,270)
		sheet.add_child(portrait)
		portrait.setup(load(_family.portrait),"")
		_season(body)

func _room_label(id: String) -> String:
	if id == "shop":
		for place: Dictionary in _model_places:
			if place.id == "shop": return place.name
	var title: String = _rooms.get(id,{}).get("title","")
	if title: return title
	return _words["life.where."+id]

func _week(body: Control, topic: String) -> void:
	var edition := str(Sketch.edition(_life.week))
	var heading: String = _words["life.work."+topic+edition]
	var banner := _line(body,_words["life.week"].format({"week":_life.week,"title":heading}),27,Palette.accent())
	banner.name = "FamilyWeekTitle"
	var key := "life.done." if _life.joined else "life.note."
	_note(body,_words[key+topic+edition].format(_family))
	var where: String = _words["life.here" if _life.here else "life.location"].format({"room":_room_label(_life.location)})
	var location := _line(body,where,21,Palette.ink())
	location.name = "FamilyLocation"
	if not _life.here and _life.next_day:
		var hint: String = _words["life.next"].format({
			"day":_life.next_day, "time":_life.next_time, "room":_room_label(_life.next_location)})
		_line(body,hint,20,Palette.muted()).name = "FamilyNext"
	if not _life.joined and _life.here:
		_line(body,_words["life.choose"],19,Palette.muted())
	elif _life.joined:
		_line(body,_words["life.finished"],19,Palette.muted())

func _season(body: Control) -> void:
	_line(body,_words["life.season"].format(_life),27,Palette.accent())
	_note(body,_words["life.interest."+_life.interest].format(_family))
	var now := _tally(_life.art,_life.play,_life.voice)
	_line(body,now,21,Palette.ink()).name = "SeasonActivities"
	if _life.previous_season:
		var past := PanelContainer.new()
		past.add_theme_stylebox_override("panel",Style.panel(Palette.paper().lerp(Palette.ink(),.06),10))
		add_child(past)
		var entry := Style.row(Style.pad(past,18,14),20)
		entry.add_child(Style.label(_words["life.previous"].format(_life),21,Palette.accent()))
		var record := _tally(_life.previous_art,_life.previous_play,_life.previous_voice)
		var line := _line(entry,record,21,Palette.ink())
		Style.fill(line)
		line.name = "LastSeasonActivities"
	else:
		_line(body,_words["life.first"],19,Palette.muted())

func _tally(art: int, play: int, voice: int) -> String:
	if art+play+voice == 0: return _words["life.independent"]
	return _words["life.tally"].format({"art":art,"play":play,"voice":voice})

func _note(body: Control, text: String) -> void:
	var bubble := PanelContainer.new()
	var bg := Style.panel(Palette.paper().lerp(Palette.primary(),.23),14)
	bg.corner_radius_top_left = 2
	bubble.add_theme_stylebox_override("panel",bg)
	body.add_child(bubble)
	_line(Style.pad(bubble,18,14),text,23,Palette.ink()).name = "FamilyNote"

func _line(parent: Control, text: String, pixels: int, color: Color) -> Label:
	var line := Style.label(text,pixels,color)
	line.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	parent.add_child(line)
	return line
