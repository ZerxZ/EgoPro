extends Control
## 左侧始终展示当前时段。右侧日期只切换已入账的流水，不触发营业或结算。

signal dismiss
signal toggle
signal configure(options: Dictionary)
signal scheduled(options: Dictionary)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Style := preload("counter_style.gd")
const Automation := preload("shop_automation.gd")
const Portrait := preload("shop_portrait.gd")
const Receipts := preload("shop_receipts.gd")
const Funds := preload("shop_funds.gd")
const Staff := preload("shop_staff.gd")
const Interior := preload("res://generated/starcity/art/scenes/card_shop.png")
const Guests := preload("res://generated/starcity/art/icons/users.svg")
const Book := preload("res://generated/starcity/art/icons/book-open.svg")

var _words: Dictionary
var _journal: Dictionary
var _yesterday := false
var _overview: VBoxContainer
var _settings: Automation
var _staff: Staff
var _header := BoxContainer.new()
var _controls: HBoxContainer
var _edit: Button
var _manage: Button
var _body := BoxContainer.new()
var _left := PanelContainer.new()
var _right := PanelContainer.new()
var _clock: Label
var _status: Label
var _toggle: Button
var _count: Label
var _active: Label
var _visitors := VBoxContainer.new()
var _notes := PanelContainer.new()
var _quiet: Control
var _today: Button
var _previous: Button
var _summary: Label
var _totals: Dictionary
var _rows := Receipts.new()
var _funds := Funds.new()
var _expanded := false
var _blank: Control

func setup(words: Dictionary, journal: Dictionary) -> void:
	_words = words
	mouse_filter = MOUSE_FILTER_STOP
	var shade := ColorRect.new()
	shade.color = Color(Palette.night(),0.86)
	add_child(shade)
	shade.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	var frame := Skylight.pad(self,28,20)
	frame.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_overview = Skylight.column(frame,16)
	var header := PanelContainer.new()
	header.add_theme_stylebox_override("panel",Style.glass(0.99))
	_overview.add_child(header)
	Skylight.pad(header,16,12).add_child(_header)
	_header.add_theme_constant_override("separation",16)
	var bar := Skylight.row(_header,18)
	Skylight.fill(bar)
	var back := Style.button(bar,"JournalClose",words["common.back"],dismiss.emit)
	bar.add_child(Skylight.label(_text("title"),30,Color.WHITE))
	_clock = Skylight.label("",23,Palette.glow())
	bar.add_child(_clock)
	_status = Skylight.label("",23,Palette.gold())
	_status.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	Skylight.fill(_status)
	bar.add_child(_status)
	_controls = Skylight.row(_header,14)
	_manage = Style.button(_controls,"JournalStaff",words["staff.title"],_open_staff)
	_manage.icon = Guests
	_manage.custom_minimum_size.x = 174
	_edit = Style.button(_controls,"JournalAuto",_text("settings"),_open_settings)
	_edit.icon = preload("res://generated/starcity/art/icons/settings.svg")
	_edit.custom_minimum_size.x = 174
	_toggle = Style.button(_controls,"JournalToggle","",toggle.emit)
	_toggle.custom_minimum_size.x = 205
	_overview.add_child(_body)
	Skylight.fill(_body,true)
	_body.add_theme_constant_override("separation",18)
	for panel in [_left,_right]:
		Skylight.fill(panel)
		Skylight.fill(panel,true)
		_body.add_child(panel)
	_build_guests()
	_build_ledger()
	resized.connect(_arrange)
	_arrange()
	present(journal)
	back.grab_focus()

func _text(key: String) -> String:
	return _words["shop_journal."+key]

func _arrange() -> void:
	_body.vertical = size.x < size.y
	_left.size_flags_stretch_ratio = 0.72
	_notes.visible = not _body.vertical
	_header.vertical = size.x < 1380
	for button in [_manage,_edit,_toggle]:
		button.size_flags_horizontal = SIZE_EXPAND_FILL if _header.vertical else SIZE_FILL
	_status.add_theme_font_size_override("font_size",19 if size.x<990 else 23)
	_clock.add_theme_font_size_override("font_size",19 if size.x<990 else 23)

func _open_settings() -> void:
	if _settings or _staff: return
	_overview.hide()
	_settings = Automation.new()
	_overview.get_parent().add_child(_settings)
	_settings.cancelled.connect(close_settings)
	_settings.saved.connect(configure.emit)
	_settings.setup(_words,_journal)

func _open_staff() -> void:
	if _settings or _staff: return
	_overview.hide()
	_staff = Staff.new()
	_overview.get_parent().add_child(_staff)
	_staff.cancelled.connect(close_settings)
	_staff.scheduled.connect(scheduled.emit)
	_staff.setup(_words,_journal)

func close_settings() -> bool:
	if not _settings and not _staff: return false
	var origin := _manage if _staff else _edit
	var page: Control = _staff
	if not page: page = _settings
	page.hide()
	page.queue_free()
	_staff = null
	_settings = null
	_overview.show()
	origin.grab_focus()
	return true

func _build_guests() -> void:
	var paper := Skylight.sheet()
	paper.bg_color = Palette.paper().lerp(Palette.primary(),0.10)
	_left.add_theme_stylebox_override("panel",paper)
	var body := Skylight.column(Skylight.pad(_left,20,19),14)
	var heading := Skylight.row(body)
	_icon(heading,Guests,Palette.accent())
	_count = Skylight.label("",26,Palette.ink())
	heading.add_child(_count)
	_active = Skylight.label("",22,Palette.accent())
	Skylight.fill(_active)
	_active.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	_active.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	heading.add_child(_active)
	_scroll(body,"JournalVisitors",_visitors)
	_quiet = _empty(body,_text("quiet"),"")
	_notes.add_theme_stylebox_override("panel",Skylight.panel(Palette.paper(),9))
	body.add_child(_notes)
	var help := Skylight.column(Skylight.pad(_notes,16,12),8)
	for key in ["how","rule"]:
		var line := Skylight.label(_text(key),20,Palette.ink() if key=="how" else Palette.muted())
		line.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		help.add_child(line)

func _build_ledger() -> void:
	_right.add_theme_stylebox_override("panel",Style.glass(0.98))
	var body := Skylight.column(Skylight.pad(_right,18,16),14)
	var bar := Skylight.row(body)
	_icon(bar,Book,Palette.glow())
	var title := Skylight.label(_text("history"),26,Color.WHITE)
	bar.add_child(title)
	_summary = Skylight.label("",18,Skylight.FOG)
	_summary.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Skylight.fill(_summary)
	bar.add_child(_summary)
	_today = Style.button(bar,"JournalToday",_text("today"),_show_day.bind(false))
	_previous = Style.button(bar,"JournalYesterday",_text("yesterday"),_show_day.bind(true))
	for tab in [_today,_previous]: tab.custom_minimum_size.x = 98
	var band := PanelContainer.new()
	band.add_theme_stylebox_override("panel",Skylight.panel(Palette.night(),8))
	body.add_child(band)
	var totals := Skylight.row(Skylight.pad(band,12,10),10)
	for key in ["revenue","expense","wages","net"]:
		var column := Skylight.column(totals,2)
		Skylight.fill(column)
		var metric := Skylight.label(_words["staff."+key],19,Palette.glow())
		metric.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		column.add_child(metric)
		var amount := Skylight.label("",24,Palette.gold() if key == "net" else Color.WHITE)
		amount.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		column.add_child(amount)
		_totals[key] = amount
	body.add_child(_funds)
	_funds.setup(_words)
	_funds.expanded.connect(_show_receipts)
	_scroll(body,"JournalRows",_rows)
	_blank = _empty(body,_text("no_rows"),_text("tip"))

func present(journal: Dictionary) -> void:
	close_settings()
	_journal = journal
	_clock.text = _text("clock").format(journal)
	var sale := _text("mode_"+journal.automation.mode) if journal.enabled else _text("unavailable")
	if journal.staff.active and not journal.open: sale = _words["staff.staffed"]
	var stock := _text("restock_on" if journal.automation.restock else "restock_off")
	_status.text = _text("status").format({"sale":sale,"stock":stock})
	_status.add_theme_color_override("font_color",Palette.gold() if journal.open else Palette.glow())
	_toggle.text = _text("disable" if journal.open else "enable")
	_toggle.disabled = not journal.enabled and not journal.open
	Style.paint(_toggle,journal.open,not journal.open)
	var caption: String = _words["staff.visitors"] if journal.visitors.any(func(v): return v.remote) else _text("visitors")
	_count.text = caption.format({"count":journal.visitors.size()})
	_active.text = _words["staff.active"].format(journal.staff) if journal.staff.active else ""
	_active.tooltip_text = _active.text
	_clear(_visitors)
	_quiet.visible = journal.visitors.is_empty()
	_visitors.get_parent().visible = not _quiet.visible
	for person: Dictionary in journal.visitors: _visitor(person)
	_previous.disabled = journal.day <= 1 or (journal.yesterday.funds.is_empty() and journal.yesterday.rows.is_empty() and journal.yesterday.shifts.is_empty())
	_show_day(_yesterday and not _previous.disabled)

func _show_day(previous: bool) -> void:
	var changed := _yesterday != previous
	_yesterday = previous
	Style.paint(_today,not previous)
	Style.paint(_previous,previous)
	var report: Dictionary = _journal.yesterday if previous else _journal.today
	_summary.text = _words["staff.summary"].format({"date":_words["city.day"].format(report),
		"sold":report.sold,"refilled":report.refilled})
	_summary.tooltip_text = _summary.text
	for key in _totals:
		var amount: Label = _totals[key]
		amount.text = _words["staff.amount"].format({"amount":report[key]})
		amount.add_theme_font_size_override("font_size",19 if amount.text.length()>11 else 24)
	_rows.present(_words,report,_journal,previous)
	_funds.present(report.funds)
	_show_receipts(_expanded)
	if changed: _rows.get_parent().scroll_vertical = 0

func _show_receipts(expanded: bool) -> void:
	_expanded = expanded
	_blank.visible = not expanded and _rows.get_child_count() == 0
	_rows.get_parent().visible = not expanded and not _blank.visible

func _visitor(person: Dictionary) -> void:
	var panel := PanelContainer.new()
	panel.add_theme_stylebox_override("panel",Style.glass(1.0))
	_visitors.add_child(panel)
	var single: bool = _journal.visitors.size()==1
	var row := BoxContainer.new()
	row.vertical = single
	row.add_theme_constant_override("separation",14)
	Skylight.pad(panel,10,10).add_child(row)
	if single: Skylight.fill(panel,true)
	Portrait.add(row,person.portrait,Vector2(0,156) if single else Vector2(145,142),single)
	var text := Skylight.column(row,6)
	Skylight.fill(text)
	text.alignment = BoxContainer.ALIGNMENT_CENTER
	var identity := Skylight.row(text,8)
	var nameplate := Skylight.label(person.name,24,Color.WHITE)
	nameplate.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Skylight.fill(nameplate)
	identity.add_child(nameplate)
	if person.remote: identity.add_child(Skylight.label(_words["staff.remote"],19,Palette.gold()))
	var taste := _text("deck") if person.preference=="deck" else _text("pref").format(person)
	text.add_child(Skylight.label(taste,19,Palette.glow()))
	var caption := _text("watching").format(person) if person.choice else _text(person.status)
	var choice := Skylight.label(caption,19,Color.WHITE)
	choice.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	choice.tooltip_text = caption
	text.add_child(choice)
	var money := Skylight.row(text,6)
	var remaining := Skylight.label(_text("remaining").format(person),22,Palette.gold())
	Skylight.fill(remaining)
	money.add_child(remaining)
	money.add_child(Skylight.label(_text("allowance").format(person),17,Color.WHITE))
	var meter := ProgressBar.new()
	meter.custom_minimum_size.y = 8
	meter.show_percentage = false
	meter.max_value = maxi(person.budget,1)
	meter.value = person.remaining
	meter.add_theme_stylebox_override("background",Skylight.panel(Palette.night(),3))
	meter.add_theme_stylebox_override("fill",Skylight.panel(Palette.gold(),3))
	text.add_child(meter)

func _scroll(column: Control, id: String, list: VBoxContainer) -> void:
	var scroll := ScrollContainer.new()
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	scroll.focus_mode = FOCUS_ALL
	Skylight.fill(scroll,true)
	column.add_child(scroll)
	scroll.add_child(list)
	list.add_theme_constant_override("separation",12)
	list.name = id
	Skylight.fill(list)
	Skylight.fill(list,true)

func _empty(column: Control, title: String, hint: String) -> Control:
	var scene := TextureRect.new()
	scene.texture = Interior
	scene.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	scene.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	scene.self_modulate = Color("495e79")
	Skylight.fill(scene,true)
	column.add_child(scene)
	var band := PanelContainer.new()
	band.add_theme_stylebox_override("panel",Skylight.panel(Color(Palette.night(),0.86),0))
	scene.add_child(band)
	band.anchor_right = 1.0
	band.anchor_top = 0.5
	band.anchor_bottom = 0.5
	band.offset_top = -56
	band.offset_bottom = 56
	var message := Skylight.column(band,7)
	message.alignment = BoxContainer.ALIGNMENT_CENTER
	for text in [title,hint]:
		if not text: continue
		var line := Skylight.label(text,24 if text==title else 19,Color.WHITE if text==title else Palette.glow())
		line.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		message.add_child(line)
	return scene

func _icon(parent: Control, texture: Texture2D, color: Color) -> void:
	var icon := TextureRect.new()
	icon.texture = texture
	icon.modulate = color
	icon.stretch_mode = TextureRect.STRETCH_KEEP_CENTERED
	parent.add_child(icon)

func _clear(list: Control) -> void:
	for item in list.get_children():
		list.remove_child(item)
		item.queue_free()
