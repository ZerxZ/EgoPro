extends VBoxContainer
## 聘用按人保存，排班只针对今天。页面保留草稿，出勤、发薪与代售由时段结算决定。

signal cancelled
signal scheduled(options: Dictionary)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Style := preload("counter_style.gd")
const Portrait := preload("shop_portrait.gd")

var _words: Dictionary
var _staff: Dictionary
var _people: Dictionary
var _hired: Array = []
var _plan: Array = []
var _body := BoxContainer.new()
var _roster := PanelContainer.new()
var _schedule := PanelContainer.new()
var _headcount: Label
var _candidates: Dictionary
var _shifts: Array[Dictionary] = []
var _estimate: Label
var _funding: Label
var _repeat: Button
var _save: Button

func setup(words: Dictionary, journal: Dictionary) -> void:
	_words = words
	_staff = journal.staff
	for person: Dictionary in _staff.people:
		_people[person.id] = person
		if person.hired: _hired.append(person.id)
	for slot: Dictionary in _staff.slots: _plan.append(slot.worker)
	add_theme_constant_override("separation",16)
	var heading := _bar()
	var title := Skylight.label(_text("title"),30,Color.WHITE)
	Skylight.fill(title)
	heading.add_child(title)
	heading.add_child(Skylight.label(_text("wallet",_staff),23,Palette.gold()))
	heading.add_child(Skylight.label(words["shop_journal.clock"].format(journal),22,Palette.glow()))
	add_child(_body)
	Skylight.fill(_body,true)
	_body.add_theme_constant_override("separation",18)
	for panel in [_roster,_schedule]:
		Skylight.fill(panel)
		Skylight.fill(panel,true)
		_body.add_child(panel)
	_build_roster()
	_build_schedule(journal.time)
	var footer := _bar()
	var cost := Skylight.column(footer,2)
	Skylight.fill(cost)
	_estimate = Skylight.label("",23,Palette.gold())
	cost.add_child(_estimate)
	_funding = Skylight.label("",19,Skylight.FOG)
	_funding.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	cost.add_child(_funding)
	var cancel := Style.button(footer,"StaffCancel",words["shop_journal.cancel"],cancelled.emit)
	cancel.custom_minimum_size.x = 128
	_save = Style.button(footer,"StaffSave",_text("save"),_submit)
	_save.custom_minimum_size.x = 176
	Style.paint(_save,false,true)
	_save.disabled = _staff.people.is_empty()
	resized.connect(_arrange)
	_arrange()
	_refresh()
	if _candidates.is_empty(): cancel.grab_focus()
	else: _candidates[_staff.people.front().id].button.grab_focus()

func _text(key: String, data := {}) -> String:
	return _words["staff."+key].format(data)

func _bar() -> HBoxContainer:
	var panel := PanelContainer.new()
	panel.add_theme_stylebox_override("panel",Style.glass(0.99))
	add_child(panel)
	return Skylight.row(Skylight.pad(panel,22,12),18)

func _arrange() -> void:
	_body.vertical = size.x < 1160
	_roster.size_flags_stretch_ratio = 1.08 if _body.vertical else 0.84

func _scroll(box: VBoxContainer, id: String) -> VBoxContainer:
	var scroll := ScrollContainer.new()
	scroll.name = id
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	scroll.follow_focus = true
	Skylight.fill(scroll,true)
	box.add_child(scroll)
	var column := Skylight.column(scroll)
	Skylight.fill(column)
	Skylight.fill(column,true)
	return column

func _build_roster() -> void:
	_roster.add_theme_stylebox_override("panel",Skylight.sheet())
	var box := Skylight.column(Skylight.pad(_roster,19,17),14)
	var heading := Skylight.row(box)
	var label := Skylight.label(_text("roster"),26,Palette.ink())
	Skylight.fill(label)
	heading.add_child(label)
	_headcount = Skylight.label("",21,Palette.accent())
	heading.add_child(_headcount)
	var list := _scroll(box,"StaffPeople")
	list.add_theme_constant_override("separation",8)
	if _people.is_empty(): list.add_child(Skylight.label(_text("nobody"),21,Palette.muted()))
	for person: Dictionary in _staff.people:
		var sheet := PanelContainer.new()
		sheet.add_theme_stylebox_override("panel",Style.glass(1.0))
		list.add_child(sheet)
		Skylight.fill(sheet,true)
		var row := Skylight.row(Skylight.pad(sheet,12,5),14)
		Portrait.add(row,person.portrait,Vector2(87,87))
		var desc := Skylight.column(row,1)
		desc.alignment = BoxContainer.ALIGNMENT_CENTER
		Skylight.fill(desc)
		var title := Skylight.label(person.name,24,Color.WHITE)
		title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		title.tooltip_text = person.name
		desc.add_child(title)
		desc.add_child(Skylight.label(_text("wage",person),20,Palette.gold()))
		var times := Skylight.label("",19,Palette.glow())
		times.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		desc.add_child(times)
		var hire := Style.button(row,"StaffHire_"+person.id,"",_hire.bind(person.id))
		hire.custom_minimum_size.x = 106
		hire.size_flags_vertical = SIZE_SHRINK_CENTER
		_candidates[person.id] = {"button":hire,"times":times}
	var rule := Skylight.label(_text("contract"),19,Palette.muted())
	rule.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	box.add_child(rule)

func _build_schedule(time: String) -> void:
	_schedule.add_theme_stylebox_override("panel",Style.glass(0.99))
	var box := Skylight.column(Skylight.pad(_schedule,20,17),14)
	var heading := Skylight.row(box)
	var label := Skylight.label(_text("schedule"),26,Color.WHITE)
	Skylight.fill(label)
	heading.add_child(label)
	heading.add_child(Skylight.label(_text("rule"),20,Palette.glow()))
	_repeat = Style.button(heading,"StaffRepeat",_text("repeat"),_repeat_yesterday)
	_repeat.visible = _staff.slots.any(func(s): return not s.previous.is_empty())
	_repeat.tooltip_text = _text("repeat_hint")
	_repeat.accessibility_description = _repeat.tooltip_text
	var list := _scroll(box,"StaffPlan")
	for i in _staff.slots.size():
		var slot: Dictionary = _staff.slots[i]
		var panel := PanelContainer.new()
		var frame := Skylight.panel(Palette.night(),10)
		frame.border_width_left = 4
		frame.border_color = Palette.gold() if slot.time == time else Color(Palette.glow(),0.42)
		panel.add_theme_stylebox_override("panel",frame)
		Skylight.fill(panel,true)
		list.add_child(panel)
		var body := Skylight.column(Skylight.pad(panel,16,11),8)
		body.alignment = BoxContainer.ALIGNMENT_CENTER
		var head := Skylight.row(body)
		head.add_child(Skylight.label(slot.time,24,Palette.gold() if slot.time == time else Palette.glow()))
		if slot.time == time: head.add_child(Skylight.label(_text("current"),18,Palette.gold()))
		var summary := Skylight.label("",21,Color.WHITE)
		Skylight.fill(summary)
		summary.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
		summary.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		head.add_child(summary)
		var buttons := {}
		var choices := GridContainer.new()
		choices.columns = 3
		choices.add_theme_constant_override("h_separation",10)
		choices.add_theme_constant_override("v_separation",10)
		body.add_child(choices)
		if not slot.locked:
			buttons[""] = Style.button(choices,"StaffEmpty_"+str(i),_text("empty"),_choose.bind(i,""))
			for person: Dictionary in _staff.people:
				if not person.free[i]: continue
				var id := "StaffSlot_%d_%s" % [i,person.id]
				var option := Style.button(choices,id,person.name,_choose.bind(i,person.id))
				option.clip_text = true
				buttons[person.id] = option
			for btn in buttons.values(): Skylight.fill(btn)
		var note := Skylight.label("",19,Skylight.FOG)
		note.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		body.add_child(note)
		_shifts.append({"summary":summary,"choices":choices,"buttons":buttons,"note":note})
	var help := Skylight.label(_text("service"),19,Skylight.FOG)
	help.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	box.add_child(help)

func _hire(id: String) -> void:
	if id in _hired:
		_hired.erase(id)
		for i in _plan.size():
			if _plan[i] == id and not _staff.slots[i].locked: _plan[i] = ""
	else:
		_hired.append(id)
	_refresh()

func _choose(index: int, id: String) -> void:
	_plan[index] = id
	_refresh()

func _repeatable(i: int) -> bool:
	var slot: Dictionary = _staff.slots[i]
	var worker: String = slot.previous
	return not slot.locked and _plan[i] == "" and _hired.has(worker) and not _plan.has(worker) and _people[worker].free[i]

func _repeat_yesterday() -> void:
	# 只填草稿的空位，保留玩家今天的改班。保存时仍由世界逐班核对。
	for i in _plan.size():
		if _repeatable(i): _plan[i] = _staff.slots[i].previous
	_refresh()
	_save.grab_focus()

func _refresh() -> void:
	_repeat.disabled = not range(_plan.size()).any(_repeatable)
	_headcount.text = _text("hired",{"count":_hired.size()})
	for person: Dictionary in _staff.people:
		var card: Dictionary = _candidates[person.id]
		var hired := _hired.has(person.id)
		card.button.text = _text("dismiss" if hired else "hire")
		card.button.accessibility_name = card.button.text+"  "+person.name
		Style.paint(card.button,not hired)
		var slot := _plan.find(person.id)
		if slot >= 0:
			card.times.text = _text("past" if _staff.slots[slot].locked else "assigned",_staff.slots[slot])
		else:
			var times := []
			for i in _plan.size():
				if not _staff.slots[i].locked and person.free[i]: times.append(_staff.slots[i].time)
			card.times.text = _text("busy") if times.is_empty() else _text("free",{"times":" / ".join(times)})
	var wages := 0
	for i in _plan.size():
		_refresh_shift(i)
		if not _staff.slots[i].locked and _plan[i] != "": wages += _wage(i)
	_estimate.text = _text("estimate",{"wages":wages})
	_funding.text = _text("low" if wages > _staff.dp else "payday")
	_funding.add_theme_color_override("font_color",Palette.gold() if wages > _staff.dp else Skylight.FOG)

func _wage(i: int) -> int:
	# 已确认的同人同班沿用当时工资，内容包调价只影响新班次。
	var slot: Dictionary = _staff.slots[i]
	return slot.wage if _plan[i] == slot.worker else _people[_plan[i]].wage

func _refresh_shift(i: int) -> void:
	var slot: Dictionary = _staff.slots[i]
	var ui: Dictionary = _shifts[i]
	var who: String = _plan[i]
	ui.summary.text = _text("assigned_cost",{"name":_people[who].name,"wage":_wage(i)}) if who else _text("empty")
	if slot.locked:
		ui.choices.hide()
		ui.summary.text = _people[who].name if who else _text("empty")
		ui.note.text = _text("closed_"+slot.status)
		return
	var count := 0
	var available := []
	for id in ui.buttons:
		var option: Button = ui.buttons[id]
		if id and not _hired.has(id) and not _plan.has(id): available.append(_people[id].name)
		option.visible = id == "" or (id in _hired and (id == who or not _plan.has(id)))
		if not option.visible: continue
		count += 1
		Style.paint(option,id == who)
		option.accessibility_name = slot.time+"  "+option.text
		option.tooltip_text = option.accessibility_name
	ui.choices.columns = mini(count,3)
	ui.choices.visible = count > 1
	ui.note.visible = count == 1
	if not available.is_empty():
		ui.note.text = _text("prospects",{"names":"、".join(available)})
	else:
		ui.note.text = _text("unavailable" if ui.buttons.size() > 1 else "busy_shift")

func _submit() -> void:
	scheduled.emit({"hired":_hired.duplicate(),"slots":_plan.duplicate()})
