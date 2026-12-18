extends ScrollContainer

## 房间浏览不改变地点或租约。相遇按钮只来自本次地图投影中的真实访客。
signal inspect(unit: Dictionary, host: Dictionary, source: BaseButton)
signal review(operation: String, terms: Dictionary, source: Button)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Board := preload("suite_board.gd")
const Visitor := preload("street_visitor.gd")

var _words: Dictionary
var _housing: Dictionary
var selected_suite := 0
var _residents := {}
var _visitors := {}
var _meet: Callable
var _here: bool
var _layout := BoxContainer.new()
var _detail := VBoxContainer.new()

func setup(words: Dictionary, housing: Dictionary, here: bool, visitors: Array, meet: Callable) -> void:
	name = "ApartmentPanel"
	_words = words
	_housing = housing
	_here = here
	_meet = meet
	for person: Dictionary in housing.residents: _residents[person.id] = person
	for person: Dictionary in visitors: _visitors[person.id] = person
	horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	follow_focus = true
	Skylight.fill(self)
	var center := VBoxContainer.new()
	center.alignment = BoxContainer.ALIGNMENT_CENTER
	Skylight.fill(center)
	Skylight.fill(center,true)
	add_child(center)
	_layout.add_theme_constant_override("separation",12)
	center.add_child(_layout)
	var board := Board.new()
	Skylight.fill(board)
	_layout.add_child(board)
	board.setup(words,housing,_residents)
	board.selected.connect(_select)
	var sheet := PanelContainer.new()
	var style := Skylight.panel(Color(Palette.deep(),0.97),14)
	style.border_width_top = 4
	style.border_color = Palette.gold()
	sheet.add_theme_stylebox_override("panel",style)
	Skylight.fill(sheet)
	sheet.size_flags_stretch_ratio = 1.22
	_layout.add_child(sheet)
	_detail.add_theme_constant_override("separation",12)
	Skylight.pad(sheet,22,16).add_child(_detail)
	resized.connect(_arrange)
	_arrange()
	for room: Dictionary in housing.rooms:
		if room.suite == housing.selected: _select(room)

func _arrange() -> void:
	_layout.vertical = size.x < 1020 or size.y > size.x

func _select(room: Dictionary) -> void:
	selected_suite = room.suite
	for child in _detail.get_children():
		_detail.remove_child(child)
		child.queue_free()
	var header := Skylight.row(_detail,12)
	var title := Skylight.label(_words["housing.room"].format(room),34,Color.WHITE)
	header.add_child(title)
	if room.tenant:
		header.add_child(Skylight.label(_words["housing.left"].format(room),21,Palette.gold() if room.can_renew else Palette.glow()))
	var spacer := Control.new()
	Skylight.fill(spacer)
	header.add_child(spacer)
	var rate := Skylight.label(_words["housing.rate"].format(room),23,Palette.gold())
	header.add_child(rate)
	if room.tenant == "" or (_here and _visitors.has(room.tenant)):
		var peek := Skylight.button(_words["flat.show" if room.tenant == "" else "flat.door"])
		peek.name = "Inspect_"+str(room.suite)
		peek.add_theme_font_size_override("font_size",18)
		peek.custom_minimum_size.y = 48
		peek.pressed.connect(func(): inspect.emit(room,_visitors.get(room.tenant,{}),peek))
		header.add_child(peek)
	if room.tenant == "": _vacancy(room)
	else: _tenant(room,_residents[room.tenant])
	if not _here: _line(_detail,_words["housing.remote"],Palette.glow())

func _vacancy(room: Dictionary) -> void:
	var summary := Skylight.row(_detail,18)
	summary.add_child(Skylight.label(_words["housing.vacancy"].format(room),20,Palette.glow()))
	summary.add_child(Skylight.label(_words["housing.period"].format(room),20,Color.WHITE))
	var list := Skylight.column(_detail,14)
	list.alignment = BoxContainer.ALIGNMENT_CENTER
	Skylight.fill(list,true)
	for person: Dictionary in _housing.residents:
		if person.suite: continue
		var card := PanelContainer.new()
		card.add_theme_stylebox_override("panel",Skylight.panel(Palette.paper(),10))
		list.add_child(card)
		var body := Skylight.row(Skylight.pad(card,16,14),14)
		body.add_child(Board.photo(person.portrait,124))
		var nameplate := Skylight.column(body,1)
		Skylight.fill(nameplate)
		nameplate.alignment = BoxContainer.ALIGNMENT_CENTER
		nameplate.add_child(Skylight.label(person.name,28,Palette.ink()))
		var detail: String = _words.get("housing."+person.id,_words["housing.age"]).format(person)
		_line(nameplate,detail,Palette.accent())
		_line(nameplate,_words["housing.free"].format(person),Palette.muted())
		if _here:
			var offer := _action("invite","Invite_"+person.id,room,person)
			body.add_child(offer)
			offer.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	if not list.get_child_count():
		_line(list,_words["housing.empty"],Color.WHITE)
	elif _here:
		_line(_detail,_words["housing.offer"],Palette.glow())

func _tenant(room: Dictionary, person: Dictionary) -> void:
	var body := Skylight.row(_detail,20)
	body.custom_minimum_size.y = 280
	Skylight.fill(body,true)
	var portrait := TextureButton.new()
	portrait.texture_normal = load(person.portrait)
	portrait.ignore_texture_size = true
	portrait.stretch_mode = TextureButton.STRETCH_KEEP_ASPECT_CENTERED
	portrait.focus_mode = FOCUS_NONE
	if _here and _visitors.has(person.id):
		portrait.accessibility_name = _words["flat.door"]
		portrait.mouse_default_cursor_shape = CURSOR_POINTING_HAND
		portrait.pressed.connect(func(): inspect.emit(room,_visitors[person.id],portrait))
	else: portrait.mouse_filter = MOUSE_FILTER_IGNORE
	body.add_child(portrait)
	Skylight.fill(portrait)
	var info := Skylight.column(body,4)
	info.alignment = BoxContainer.ALIGNMENT_CENTER
	Skylight.fill(info)
	info.add_child(Skylight.label(person.name,30,Color.WHITE))
	if _visitors.has(person.id):
		_line(info,_words["housing.here"],Palette.glow())
	else:
		var place: String = _words.get("district."+person.place,_words["title.city"])
		var status := "housing.duty" if person.on_duty else "housing.away"
		_line(info,_words[status].format({"place":place}),Palette.glow())
		var return_key := "housing.return" if person.returning else "housing.no_return"
		_line(info,_words[return_key].format(person),Color.WHITE)
	_line(info,_words["housing.since"].format(room),Color.WHITE)
	_line(info,_words["housing.until"].format(room),Color.WHITE)
	if not _here: return
	if _visitors.has(person.id):
		var visitor: Dictionary = _visitors[person.id]
		var talk := Skylight.button(Visitor.activity_text(visitor,_words),true)
		talk.custom_minimum_size.y = 56
		talk.name = "Meet_"+person.id
		talk.disabled = not visitor.available
		talk.add_theme_font_size_override("font_size",19)
		talk.pressed.connect(_meet.bind(person.id))
		info.add_child(talk)
	var actions := Skylight.row(info,12)
	if room.can_renew:
		actions.add_child(_action("renew","RenewLease",room,person))
	actions.add_child(_action("end","EndLease",room,person))
	var targets := HFlowContainer.new()
	targets.add_theme_constant_override("h_separation",10)
	for target: Dictionary in _housing.rooms:
		if target.owner or target.tenant: continue
		var move := _action("move","Move_"+str(target.suite),room,person,target.suite)
		move.custom_minimum_size = Vector2(68,56)
		for state in ["normal","hover","pressed","hover_pressed","disabled"]:
			var face := move.get_theme_stylebox(state)
			face.content_margin_left = 10
			face.content_margin_right = 10
		Skylight.fill(move)
		targets.add_child(move)
	if targets.get_child_count():
		_line(_detail,_words["housing.move_to"],Palette.glow())
		_detail.add_child(targets)
	else:
		targets.free()

func _action(op: String, node_name: String, room: Dictionary, person: Dictionary, target := 0) -> Button:
	var button := Skylight.button(str(target) if target else _words["housing."+op],op in ["invite","renew"])
	button.name = node_name
	button.accessibility_name = _words["housing."+op]+"  "+person.name
	if target: button.accessibility_name += "  "+str(target)
	var terms := room.merged({"id":person.id,"name":person.name,"target":target})
	button.pressed.connect(review.emit.bind(op,terms,button))
	return button

func _line(column: Control, text: String, ink: Color) -> void:
	var caption := Skylight.label(text,20,ink)
	caption.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	column.add_child(caption)
