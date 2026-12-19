extends ScrollContainer

## 房间浏览不改变地点或租约。相遇按钮只来自本次地图投影中的真实访客。
signal relocate(source: Button, resident: Dictionary)
signal inspect(unit: Dictionary, host: Dictionary, source: BaseButton)
signal review(operation: String, terms: Dictionary, source: Button)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Board := preload("suite_board.gd")
const SuitePreview := preload("suite_preview.gd")
const Visitor := preload("street_visitor.gd")

var _words: Dictionary
var _housing: Dictionary
var selected_suite := 0
var _residents := {}
var _visitors := {}
var _meet: Callable
var _here: bool
var _show_neighbors := false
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

	var left := VBoxContainer.new()
	left.add_theme_constant_override("separation",10)
	Skylight.fill(left)
	_layout.add_child(left)

	var board := Board.new()
	Skylight.fill(board)
	Skylight.fill(board,true)
	left.add_child(board)
	board.setup(words,housing,_residents)
	board.selected.connect(_select)
	left.add_child(_default_bar())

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

func _default_bar() -> PanelContainer:
	var bar := PanelContainer.new()
	var style := Skylight.panel(Color(Palette.deep(),0.97),12)
	style.border_width_left = 4
	style.border_color = Palette.gold()
	bar.add_theme_stylebox_override("panel",style)
	var stack := Skylight.column(Skylight.pad(bar,14,10),6)
	var row := Skylight.row(stack,8)
	row.add_child(Skylight.label(_words["lease.default_label"],18,Palette.glow()))
	var default_rent := int(_housing.get("default_rent",15))
	var rate_text: String = _words["lease.default_free"] if default_rent == 0 \
		else _words["lease.default_rate"].format(_housing)
	var rate_lbl := Skylight.label(rate_text,20,Palette.gold())
	row.add_child(rate_lbl)
	var free_count := int(_housing.get("free_count",0))
	if free_count > 0:
		row.add_child(Skylight.label(_words["lease.free_summary"].format(_housing),17,Color.WHITE))
	var spacer := Control.new()
	Skylight.fill(spacer)
	row.add_child(spacer)
	if _here:
		var expansion: Dictionary = _housing.get("expansion",{})
		if not expansion.is_empty():
			var expand_btn := Skylight.button(_words["expand.button"].format(expansion),true)
			expand_btn.name = "ExpandFloor"
			expand_btn.custom_minimum_size = Vector2(0,46)
			expand_btn.add_theme_font_size_override("font_size",18)
			for state in ["normal","hover","pressed","hover_pressed","disabled"]:
				var face := expand_btn.get_theme_stylebox(state) as StyleBoxFlat
				if face:
					face.content_margin_left = 12
					face.content_margin_right = 12
			expand_btn.pressed.connect(func():
				review.emit("expand",expansion.merged({
					"dp":int(_housing.get("dp",0)),
					"suite":selected_suite if selected_suite else int(_housing.selected)
				}),expand_btn))
			row.add_child(expand_btn)
		var edit := Skylight.button(_words["lease.default_edit"],false)
		edit.name = "DefaultRent"
		edit.custom_minimum_size = Vector2(0,46)
		edit.add_theme_font_size_override("font_size",18)
		for state in ["normal","hover","pressed","hover_pressed","disabled"]:
			var face := edit.get_theme_stylebox(state) as StyleBoxFlat
			if face:
				face.content_margin_left = 12
				face.content_margin_right = 12
		edit.pressed.connect(func():
			var suite := selected_suite if selected_suite else int(_housing.selected)
			review.emit("default",{
				"suite":suite,
				"default_rent":default_rent,
				"default_custom":bool(_housing.get("default_custom",false)),
				"max_rent":int(_housing.get("max_rent",999999))
			},edit))
		row.add_child(edit)
	var free_receipts: Array = _housing.get("free_receipts",[])
	if not free_receipts.is_empty():
		var history := HFlowContainer.new()
		history.add_theme_constant_override("h_separation",12)
		stack.add_child(history)
		history.add_child(Skylight.label(_words["lease.free_yesterday"],17,Palette.glow()))
		for receipt: Dictionary in free_receipts:
			history.add_child(Skylight.label(_words["lease.free_receipt"].format(receipt),17,Color.WHITE))
	return bar

func _arrange() -> void:
	_layout.vertical = size.x < 1020 or size.y > size.x

func _select(room: Dictionary) -> void:
	selected_suite = room.suite
	for child in _detail.get_children():
		_detail.remove_child(child)
		child.queue_free()
	var is_free := bool(room.get("free",false))
	var next_rent := int(room.get("next_rent",0))
	var header := Skylight.row(_detail,12)
	var title := Skylight.label(_words["housing.room"].format(room),34,Color.WHITE)
	header.add_child(title)
	if room.tenant and not is_free:
		header.add_child(Skylight.label(_words["housing.left"].format(room),21,Palette.gold() if room.can_renew else Palette.glow()))
	var spacer := Control.new()
	Skylight.fill(spacer)
	header.add_child(spacer)
	var rate_text: String = _words["lease.free_rate"] if (is_free or int(room.rent) == 0) \
		else _words["housing.rate"].format(room)
	header.add_child(Skylight.label(rate_text,23,Palette.gold()))
	if room.tenant == "" or (_here and _visitors.has(room.tenant)):
		var peek := Skylight.button(_words["flat.show" if room.tenant == "" else "flat.door"])
		peek.name = "Inspect_"+str(room.suite)
		peek.add_theme_font_size_override("font_size",18)
		peek.custom_minimum_size.y = 48
		peek.pressed.connect(func(): inspect.emit(room,_visitors.get(room.tenant,{}),peek))
		header.add_child(peek)
	var has_locals: bool = _housing.residents.any(func(p): return p.local and not p.suite)
	var has_friends: bool = _housing.residents.any(func(p): return not p.local and not p.suite)
	if not has_friends or not has_locals:
		_show_neighbors = has_locals
	if not room.tenant and has_friends and has_locals:
		var switch := _compact(Skylight.button(_words["neighbor.story" if _show_neighbors else "neighbor.open"]))
		switch.name = "LocalApplicants"
		switch.pressed.connect(func():
			_show_neighbors = not _show_neighbors
			_select(room)
			_detail.find_child("LocalApplicants",true,false).grab_focus())
		header.add_child(switch)
	if room.tenant == "": _vacancy(room)
	else: _tenant(room,_residents[room.tenant],is_free,next_rent)
	if not _here: _line(_detail,_words["housing.remote"],Palette.glow())

func _vacancy(room: Dictionary) -> void:
	var style_id: String = str(room.get("style",""))
	var bonus: int = int(room.get("bonus",0))
	var showcase := PanelContainer.new()
	var card_style := Skylight.panel(Palette.deep().lerp(Palette.glow(),0.1 if not style_id.is_empty() else 0.05),10)
	card_style.border_width_left = 4
	card_style.border_color = Palette.gold() if not style_id.is_empty() else Color(Palette.glow(),0.45)
	showcase.add_theme_stylebox_override("panel",card_style)
	_detail.add_child(showcase)
	var strip := Skylight.row(Skylight.pad(showcase,12,8),12)
	strip.add_child(SuitePreview.build_card(style_id,Vector2(132,74)))
	var meta := Skylight.column(strip,2)
	Skylight.fill(meta)
	meta.alignment = BoxContainer.ALIGNMENT_CENTER
	var style_title: String = SuitePreview.style_name(_words,style_id) if style_id.is_empty() \
		else _words["renovate.badge_bonus"].format({"name":SuitePreview.style_name(_words,style_id),"bonus":bonus})
	meta.add_child(Skylight.label(style_title,19,Palette.gold() if not style_id.is_empty() else Color.WHITE))
	var meta_line := Skylight.row(meta,14)
	meta_line.add_child(Skylight.label(_words["housing.vacancy"].format(room),17,Palette.glow()))
	if int(room.rent) > 0:
		meta_line.add_child(Skylight.label(_words["housing.period"].format(room),17,Color.WHITE))
	else:
		meta_line.add_child(Skylight.label(_words["lease.free_default_note"],17,Palette.gold()))
	if _here and bool(room.get("can_renovate",true)):
		var renovate := Skylight.button(_words["renovate.button" if style_id.is_empty() else "renovate.change"],false)
		renovate.name = "RenovateSuite"
		renovate.custom_minimum_size = Vector2(0,48)
		renovate.size_flags_vertical = Control.SIZE_SHRINK_CENTER
		renovate.add_theme_font_size_override("font_size",18)
		renovate.pressed.connect(func():
			review.emit("renovate",room.merged({
				"styles":_housing.get("styles",[]),
				"dp":int(_housing.get("dp",0)),
				"default_custom":bool(_housing.get("default_custom",false)),
				"default_is_free":bool(_housing.get("default_is_free",false)),
				"building_default":int(_housing.get("default_rent",room.base_rent)),
				"max_rent":int(_housing.get("max_rent",999999))
			}),renovate))
		strip.add_child(renovate)

	var grid := GridContainer.new()
	grid.columns = 1
	grid.add_theme_constant_override("v_separation",6)
	Skylight.fill(grid)
	Skylight.fill(grid,true)
	_detail.add_child(grid)
	for person: Dictionary in _housing.residents:
		if person.suite or person.local != _show_neighbors: continue
		var card := PanelContainer.new()
		card.add_theme_stylebox_override("panel",Skylight.panel(Palette.paper(),10))
		Skylight.fill(card)
		grid.add_child(card)
		var body := Skylight.row(Skylight.pad(card,12,5),12)
		if person.portrait: body.add_child(Board.photo(person.portrait,56))
		var nameplate := Skylight.column(body,1)
		Skylight.fill(nameplate)
		nameplate.alignment = BoxContainer.ALIGNMENT_CENTER
		var name_lbl := Skylight.label(person.name,21,Palette.ink())
		name_lbl.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		nameplate.add_child(name_lbl)
		var detail: String = person.job if person.local else _words.get("housing."+person.id,_words["housing.age"]).format(person)
		var role_lbl := Skylight.label(detail,17,Palette.accent())
		role_lbl.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		nameplate.add_child(role_lbl)
		var free_lbl := Skylight.label(_words["neighbor.home" if person.local else "housing.free"].format(person),17,Palette.muted())
		free_lbl.custom_minimum_size.x = 158
		free_lbl.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		body.add_child(free_lbl)
		if _here:
			var offer := _action("invite","Invite_"+person.id,room,person)
			offer.custom_minimum_size = Vector2(78,48)
			offer.add_theme_font_size_override("font_size",18)
			for state in ["normal","hover","pressed","hover_pressed","disabled"]:
				var face := offer.get_theme_stylebox(state) as StyleBoxFlat
				if face:
					face.content_margin_left = 12
					face.content_margin_right = 12
			body.add_child(offer)
			offer.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	if not grid.get_child_count():
		grid.columns = 1
		_line(grid,_words["housing.empty"],Color.WHITE)
	elif _here:
		_line(_detail,_words["housing.offer"],Palette.glow())

func _tenant(room: Dictionary, person: Dictionary, is_free: bool, next_rent: int) -> void:
	var body := Skylight.row(_detail,20)
	body.custom_minimum_size.y = 248
	Skylight.fill(body,true)
	var portrait := TextureButton.new()
	portrait.visible = not person.local
	if person.portrait: portrait.texture_normal = load(person.portrait)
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
	portrait.size_flags_stretch_ratio = 0.62
	var info := Skylight.column(body,4)
	info.alignment = BoxContainer.ALIGNMENT_CENTER
	Skylight.fill(info)
	info.add_child(Skylight.label(person.name,30,Color.WHITE))
	var present := bool(person.present) and not bool(person.get("on_duty",false))
	if person.local: _line(info,person.job,Palette.glow())
	if present:
		_line(info,_words["housing.here"],Palette.glow())
	else:
		var place: String = _words["neighbor.offsite"] if person.local else _words.get("district."+person.place,_words["title.city"])
		var status := "housing.duty" if person.on_duty else "housing.away"
		_line(info,_words[status].format({"place":place}),Palette.glow())
		var return_key := "housing.return" if person.returning else "housing.no_return"
		if not person.time: return_key = "housing.no_forecast"
		_line(info,_words[return_key].format(person),Color.WHITE)
	_line(info,_words["housing.since"].format(room),Color.WHITE)
	if is_free:
		_line(info,_words["lease.free_terms"],Palette.glow())
	else:
		var until_text: String = _words["housing.until"].format(room)
		if next_rent > 0:
			until_text += "  ·  " + _words["lease.next_rate"].format(room)
		_line(info,until_text,Palette.gold() if next_rent > 0 else Color.WHITE)
	var style_id: String = str(room.get("style",""))
	if not style_id.is_empty():
		_line(info,_words["renovate.occupied_badge"].format({
			"name":SuitePreview.style_name(_words,style_id),
			"bonus":int(room.get("bonus",0))
		}),Palette.gold())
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
	var actions := HFlowContainer.new()
	actions.add_theme_constant_override("h_separation",10)
	actions.add_theme_constant_override("v_separation",8)
	info.add_child(actions)
	if room.can_renew:
		actions.add_child(_compact(_action("renew","RenewLease",room,person)))
	if is_free:
		var resume := _compact(_lease_button("resume","ResumeRent",room,person,present))
		if not present:
			resume.disabled = true
			resume.text = _words["lease.resume_away"]
			resume.tooltip_text = _words["lease.resume_away_tip"].format(person)
		actions.add_child(resume)
	else:
		actions.add_child(_compact(_lease_button("rate","AdjustRent",room,person,false)))
	if _housing.buildings.size() > 1:
		var relocate_btn := _compact(Skylight.button(_words["buildings_panel.move"]))
		relocate_btn.name = "OpenRelocation"
		relocate_btn.pressed.connect(relocate.emit.bind(relocate_btn,{
			"id":person.id,"name":person.name,"suite":room.suite,"rent":room.rent,"free":is_free
		}))
		actions.add_child(relocate_btn)
	actions.add_child(_compact(_action("end","EndLease",room,person)))
	var targets := HFlowContainer.new()
	targets.add_theme_constant_override("h_separation",8)
	targets.add_theme_constant_override("v_separation",6)
	var vacant_targets: Array = _housing.rooms.filter(func(t): return not t.owner and not t.tenant)
	var compact_move: bool = vacant_targets.size() > 7
	for target: Dictionary in vacant_targets:
		var move := _action("move","Move_"+str(target.suite),room,person,target.suite)
		move.custom_minimum_size = Vector2(64,48) if compact_move else Vector2(68,56)
		if compact_move:
			move.add_theme_font_size_override("font_size",18)
		for state in ["normal","hover","pressed","hover_pressed","disabled"]:
			var face := move.get_theme_stylebox(state)
			face.content_margin_left = 10
			face.content_margin_right = 10
		Skylight.fill(move)
		targets.add_child(move)
	if targets.get_child_count():
		_line(_detail,_words["lease.move_to_free" if is_free else "housing.move_to"],Palette.glow())
		_detail.add_child(targets)
	else:
		targets.free()

func _terms(room: Dictionary, person: Dictionary, target := 0) -> Dictionary:
	return room.merged({
		"id":person.id,
		"name":person.name,
		"portrait":person.portrait,
		"target":target,
		"today":int(_housing.get("day",1)),
		"max_rent":int(_housing.get("max_rent",999999))
	})

func _action(op: String, node_name: String, room: Dictionary, person: Dictionary, target := 0) -> Button:
	var button := Skylight.button(str(target) if target else _words["housing."+op],op in ["invite","renew"])
	button.name = node_name
	button.accessibility_name = _words["housing."+op]+"  "+person.name
	if target: button.accessibility_name += "  "+str(target)
	button.pressed.connect(review.emit.bind(op,_terms(room,person,target),button))
	return button

func _lease_button(op: String, node_name: String, room: Dictionary, person: Dictionary, primary: bool) -> Button:
	var label_key := "lease.resume" if op == "resume" else "lease.adjust"
	var button := Skylight.button(_words[label_key],primary)
	button.name = node_name
	button.accessibility_name = _words[label_key]+"  "+person.name
	button.pressed.connect(review.emit.bind(op,_terms(room,person),button))
	return button

func _compact(button: Button) -> Button:
	button.custom_minimum_size.y = 54
	button.add_theme_font_size_override("font_size",19)
	for state in ["normal","hover","pressed","hover_pressed","disabled"]:
		var face := button.get_theme_stylebox(state) as StyleBoxFlat
		if face:
			face.content_margin_left = 14
			face.content_margin_right = 14
	return button

func _line(column: Control, text: String, ink: Color) -> void:
	var caption := Skylight.label(text,20,ink)
	caption.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	column.add_child(caption)
