extends "editor_sheet.gd"

signal inspect(code: int)

const Face = preload("res://generated/egogui/cards/card_face.gd")
var _tabs: Array[Button] = []
var _rows: Array[Dictionary] = []
var _search: LineEdit
var _none: Label
var _limit := -1

func setup(text: Dictionary, cards: Dictionary) -> void:
	open_sheet(text,"workshop.ban_title","CloseBanlist")
	var tabs := Skylight.row(content,7)
	var ids := ["BanAll","BanForbidden","BanLimited","BanSemiLimited"]
	for i in ids.size():
		var tab := Ui.button(tabs,ids[i],words["workshop.reset" if i==0 else "workshop.limit"+str(i-1)],false,true)
		tab.pressed.connect(_filter.bind(i-1))
		_tabs.append(tab)
	_search = Ui.entry(content,"BanSearch",words["workshop.ban_search"])
	_search.text_changed.connect(func(_value: String): _filter(_limit))
	for card: Dictionary in cards.values():
		if card.limit<3: _append(card)
	_none = Skylight.label(words["workshop.no_result"],22,Skylight.DIM)
	_none.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	content.add_child(_none)
	var note := Skylight.label(words["workshop.ban_note"],18,Skylight.DIM)
	note.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	body.add_child(note)
	_filter(-1)

func _append(card: Dictionary) -> void:
	var row := Skylight.row(content)
	var face := Face.new()
	face.custom_minimum_size = Vector2(68,95)
	face.setup(card,true)
	row.add_child(face)
	var info := Skylight.column(row,3)
	Skylight.fill(info)
	var title := Skylight.label(card.name,22)
	title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	info.add_child(title)
	info.add_child(Skylight.label("# "+str(card.id)+"    "+card.class_text,18,Skylight.DIM))
	row.add_child(Skylight.label(words["workshop.limit"+str(card.limit)],18,Color("903448")))
	var view := Ui.button(row,"BanCard_"+str(card.id),words["workshop.inspect"])
	view.pressed.connect(inspect.emit.bind(card.id))
	_rows.append({"item":row,"limit":card.limit,"search":card.name.to_lower()+" "+str(card.id)})

func _filter(limit: int) -> void:
	_limit = limit
	for i in _tabs.size(): Ui.select(_tabs[i],i==limit+1)
	var query := _search.text.strip_edges().to_lower()
	var found := 0
	for row in _rows:
		row.item.visible = (limit<0 or row.limit==limit) and (query.is_empty() or row.search.contains(query))
		if row.item.visible: found += 1
	_none.visible = found==0
