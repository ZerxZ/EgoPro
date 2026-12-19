extends "res://generated/egogui/page.gd"

const ReplyPicker := preload("reply_picker.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const BOOK := preload("res://generated/starcity/art/icons/book-open.svg")
const PEN := preload("res://generated/starcity/art/icons/pencil.svg")

var destination := ""
var _sheet: BoxContainer
var _scroll: ScrollContainer
var _picker: ReplyPicker
var _focus: Button

func setup(model: Dictionary) -> void:
	mount(model)
	_scroll = ScrollContainer.new()
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_scroll.follow_focus = true
	canvas.add_child(_scroll)
	_scroll.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	var center := CenterContainer.new()
	_scroll.add_child(center)
	Skylight.fill(center)
	Skylight.fill(center,true)
	_sheet = BoxContainer.new()
	_sheet.add_theme_constant_override("separation",14)
	center.add_child(_sheet)
	if model.letter and not model.has("match_note") and not model.has("posted"):
		_picker = ReplyPicker.new()
		canvas.add_child(_picker)
		_picker.setup(model)
		_picker.deferred.connect(func(): intent.emit("back",{}))
		_picker.submitted.connect(func(id: String): intent.emit("reply",{"id":id}))
		_picker.inspect_notes.connect(_open_notes)
		_scroll.hide()
	adapt()
	var notes := _column(Palette.deep(),Palette.glow())
	_notebook(notes,model)
	if _picker:
		_focus = Skylight.button(words["letter.resume"],true)
		notes.add_child(_focus)
		_focus.pressed.connect(close_modal)
		return
	var letter := _column(Palette.paper(),Palette.primary())
	if model.has("match_note"): _table_note(letter,model.match_note)
	else: _envelope(letter,model)
	_focus.grab_focus.call_deferred()

func adapt() -> void:
	if not _sheet: return
	_sheet.vertical = tall
	_sheet.custom_minimum_size.x = 762 if tall else (860 if _picker else 1336)

func _column(color: Color, accent: Color) -> VBoxContainer:
	var panel := PanelContainer.new()
	var background := Skylight.panel(color,16)
	background.border_width_top = 7
	background.border_color = accent
	background.shadow_size = 12
	background.shadow_color = Color(Palette.night(),0.20)
	panel.add_theme_stylebox_override("panel",background)
	_sheet.add_child(panel)
	Skylight.fill(panel)
	return Skylight.column(Skylight.pad(panel,36,30),18)

func _notebook(notes: VBoxContainer, model: Dictionary) -> void:
	var head := Skylight.row(notes)
	var title := Skylight.label(words["letter.clues"],33,Color.WHITE)
	Skylight.fill(title)
	head.add_child(title)
	head.add_child(Skylight.label("%02d  /  %02d" % [model.clues,model.activities.size()],26,Palette.glow()))
	for i in model.activities.size():
		var lead: Dictionary = model.activities[i]
		var item := PanelContainer.new()
		var bg := Skylight.panel(Palette.deep().lerp(Palette.glow(),0.09),9)
		bg.border_width_left = 4
		bg.border_color = Palette.glow() if lead.found else Palette.gold()
		item.add_theme_stylebox_override("panel",bg)
		notes.add_child(item)
		Skylight.fill(item,true)
		var row := Skylight.row(Skylight.pad(item,20,16),12)
		var info := Skylight.column(row,6)
		Skylight.fill(info)
		info.alignment = BoxContainer.ALIGNMENT_CENTER
		var in_hand: bool = model.has("match_note") and model.match_note.activity==lead.id
		var text: String = lead.evidence if lead.found or in_hand else lead.title
		info.add_child(line(text,23,Color.WHITE))
		if in_hand:
			info.add_child(line(words["letter.already_here"],20,Palette.gold()))
			continue
		info.add_child(line(lead.clue,20,Palette.glow() if lead.found else Color.WHITE))
		if lead.found: continue
		if lead.has("destination") and not lead.here:
			if not lead.destination:
				info.add_child(line(words["flat.elsewhere"],19,Palette.gold()))
				continue
			var target: String = lead.get("destination_name", words["district."+lead.destination])
			if lead.when: target = words["flat.when"].format({"when":lead.when,"location":target})
			var locate := Skylight.button(target,true)
			locate.add_theme_font_size_override("font_size",19)
			locate.size_flags_vertical = Control.SIZE_SHRINK_CENTER
			locate.pressed.connect(func():
				destination = lead.destination
				intent.emit("locate",{})
			)
			row.add_child(locate)
			if not _focus: _focus = locate
			continue
		var label: String = words["letter.investigate"]
		if lead.busy: label = words["district.on_duty"]
		elif not lead.available: label = words["city.insufficient"]
		label += "  " + (words["flat.share"] if lead.gift else "%+d DP" % lead.change)
		var visit := Skylight.button(label,true)
		visit.name = "Investigate_"+lead.id
		visit.size_flags_vertical = Control.SIZE_SHRINK_CENTER
		visit.disabled = not lead.available
		visit.accessibility_name = lead.title+"  "+visit.text
		visit.add_theme_font_size_override("font_size",19)
		visit.pressed.connect(func(): intent.emit("visit",{"activity":lead.id}))
		row.add_child(visit)
		if not _focus and not visit.disabled: _focus = visit
	if not model.letter: notes.add_child(line(words["letter.follow"],20,Palette.glow()))

func _table_note(body: VBoxContainer, note: Dictionary) -> void:
	body.add_child(line(words["letter.scorecard"].format(note),21,Palette.muted()))
	body.add_child(line(note.title,32,Palette.ink()))
	body.add_child(line(note.message,24,Palette.ink()))
	var slip := PanelContainer.new()
	var paper := Skylight.panel(Palette.primary().lerp(Palette.paper(),.76),6)
	paper.border_width_left = 5
	paper.border_color = Palette.accent()
	slip.add_theme_stylebox_override("panel",paper)
	Skylight.pad(slip,24,22).add_child(line(note.evidence,24,Palette.ink()))
	body.add_child(slip)
	var spacer := Control.new()
	Skylight.fill(spacer,true)
	body.add_child(spacer)
	var row := Skylight.row(body)
	Skylight.fill(action(row,"Back","common.back","back"))
	_focus = action(row,"FileNote","letter.file_note","file_note",true)
	Skylight.line_icon(_focus,PEN,25)
	Skylight.fill(_focus)

func _envelope(body: VBoxContainer, model: Dictionary) -> void:
	var posted := model.has("posted")
	body.add_child(line(words["letter.sent_title" if posted else "letter.source"].format(model),30,Palette.accent()))
	var window := TextureRect.new()
	window.texture = load(model.background)
	window.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	window.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	window.custom_minimum_size.y = 145
	Skylight.fill(window,true)
	body.add_child(window)
	if posted:
		body.add_child(line(words["letter.sent_line"].format(model),28,Palette.ink()))
		body.add_child(line(words["letter.sent_note"],22,Palette.muted()))
	else:
		body.add_child(line(words["letter.envelope"],22,Palette.muted()))
		body.add_child(line(words["letter.inscription"],28,Palette.ink()))
		body.add_child(line(words["letter.unsolved"],21,Palette.muted()))
	var back := action(body,"Back","letter.close","back")
	Skylight.line_icon(back,BOOK,28)
	if not _focus: _focus = back

func _open_notes() -> void:
	_picker.hide()
	_scroll.show()
	_focus.grab_focus()

func close_modal() -> bool:
	if not _picker or not _scroll.visible: return false
	_scroll.hide()
	_picker.show()
	_picker.restore_focus()
	return true
