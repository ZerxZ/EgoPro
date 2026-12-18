extends VBoxContainer
## 历史交班单仅展示已经记账的班次。当前接班提示不计入流水金额。

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const CardTexture := preload("res://generated/egogui/cards/card_texture.gd")
const Portrait := preload("shop_portrait.gd")

var _words: Dictionary

func present(words: Dictionary, report: Dictionary, journal: Dictionary, previous: bool) -> void:
	_words = words
	for child in get_children():
		remove_child(child)
		child.queue_free()
	if not previous and not journal.staff.active.is_empty():
		for slot in journal.staff.slots:
			if slot.time != journal.time or slot.status != "pending": continue
			for person in journal.staff.people:
				if person.id == slot.worker:
					_handover({"time":slot.time,"name":person.name,"portrait":person.portrait,"status":"pending"})
	for shift: Dictionary in report.shifts: _handover(shift)
	# 先看实收和补货，再看未成交的到访。组内保留倒序时间，原始流水不变。
	for entry: Dictionary in report.rows:
		if entry.price > 0: _entry(entry)
	if get_child_count() > 0 and report.rows.size() > report.sold:
		add_child(Skylight.label(_text("no_sale"),20,Skylight.FOG))
	for entry: Dictionary in report.rows:
		if entry.price == 0: _entry(entry)

func _text(key: String) -> String:
	return _words["shop_journal."+key]

func _handover(shift: Dictionary) -> void:
	var panel := PanelContainer.new()
	var frame := Skylight.panel(Palette.night(),9)
	frame.border_width_left = 4
	frame.border_color = Palette.gold() if shift.status == "unfunded" else Palette.glow()
	panel.add_theme_stylebox_override("panel",frame)
	add_child(panel)
	var row := Skylight.row(Skylight.pad(panel,12,9),14)
	row.add_child(Skylight.label(shift.time,21,Palette.glow()))
	if shift.portrait: Portrait.add(row,shift.portrait,Vector2(76,74))
	var text := Skylight.column(row,3)
	Skylight.fill(text)
	text.alignment = BoxContainer.ALIGNMENT_CENTER
	var title := "staff.arrive"
	var detail := "staff.pending"
	var payment := ""
	if shift.status == "worked":
		title = "staff.end"
		detail = "staff.shift_sales"
		payment = _words["staff.paid"].format(shift)
	elif shift.status == "unfunded":
		title = "staff.absent"
		detail = "staff.closed_unfunded"
		payment = _words["staff.unpaid"]
	var label := Skylight.label(_words[title].format(shift),22,Color.WHITE)
	label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	text.add_child(label)
	var summary := Skylight.label(_words[detail].format(shift),19,Skylight.FOG)
	summary.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	text.add_child(summary)
	if payment: row.add_child(Skylight.label(payment,21,Palette.gold()))

func _entry(entry: Dictionary) -> void:
	var paid: bool = entry.status in ["manual","auto"]
	var panel := PanelContainer.new()
	panel.add_theme_stylebox_override("panel",Skylight.panel(Palette.paper(),9))
	add_child(panel)
	var row := Skylight.row(Skylight.pad(panel,14,10),14)
	row.add_child(Skylight.label(entry.time,21,Palette.muted()))
	if entry.portrait: Portrait.add(row,entry.portrait,Vector2(85,82))
	if not entry.card.is_empty():
		var art := TextureRect.new()
		art.custom_minimum_size = Vector2(59,82)
		art.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		art.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
		art.texture_filter = TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
		art.texture = CardTexture.read(entry.card.art,true)
		row.add_child(art)
	var copy := Skylight.column(row,3)
	Skylight.fill(copy)
	copy.alignment = BoxContainer.ALIGNMENT_CENTER
	var title := Skylight.label(entry.card.get("name",entry.name),22,Palette.ink())
	title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	title.tooltip_text = title.text
	copy.add_child(title)
	var detail := _text(entry.status)
	if entry.clerk:
		var clerk: String = _words["staff.clerk"].format(entry)
		detail = clerk if paid else clerk+"   ·   "+detail
	if entry.remote: detail = _words["staff.remote"]+"   ·   "+detail
	if not entry.card.is_empty() and entry.name: detail = entry.name+"   ·   "+detail
	var line := Skylight.label(detail,19,Palette.accent() if paid else Palette.muted())
	line.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	copy.add_child(line)
	panel.tooltip_text = title.text+"    "+line.text
	if entry.has("next_visit"):
		var visit: Dictionary = entry.next_visit
		var forecast := _text("in_store") if visit.now else _text("expected").format(visit)
		var next := Skylight.label(forecast,18,Palette.accent())
		next.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		copy.add_child(next)
		panel.tooltip_text += "\n"+forecast
	if not entry.refill.is_empty():
		var refill := Skylight.label(entry.refill,18,Palette.muted())
		refill.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		copy.add_child(refill)
		panel.tooltip_text += "\n"+entry.refill
	var total := "+%d DP" % entry.price if paid else _text("no_sale")
	var money := Skylight.column(row,4)
	money.alignment = BoxContainer.ALIGNMENT_CENTER
	var revenue := Skylight.label(total,23 if paid else 19,Palette.ink() if paid else Palette.muted())
	revenue.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	money.add_child(revenue)
	if entry.cost > 0:
		var expense := Skylight.label(_text("cost").format(entry),18,Palette.muted())
		expense.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
		money.add_child(expense)
