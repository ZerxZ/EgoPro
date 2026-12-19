extends PanelContainer

const Palette := preload("res://generated/egogui/palette.gd")

signal intent(action: String, payload: Dictionary)
signal review_rent
const Skylight = preload("res://generated/egogui/skin.gd")

func setup(model: Dictionary) -> void:
	var words: Dictionary = model.text
	var paper := Skylight.sheet()
	paper.shadow_color = Color("06264244")
	paper.shadow_size = 14
	add_theme_stylebox_override("panel",paper)
	var box := Skylight.column(%Inset,14)
	var top := Skylight.row(box)
	var title := Skylight.label(words["city.heading"],33,Palette.ink())
	Skylight.fill(title)
	top.add_child(title)
	if model.has("district") and (model.district.housing.all_yesterday > 0 or model.district.housing.all_expiring > 0):
		var book: Dictionary = model.district.housing
		var message: String = words["housing.statement"].format({"yesterday":book.all_yesterday})
		if book.all_expiring: message += words["housing.warning"].format({"expiring":book.all_expiring})
		var receipt := Skylight.button(message,book.all_expiring > 0)
		receipt.name = "RentStatement"
		Skylight.line_icon(receipt,preload("res://generated/starcity/art/icons/home.svg"),27)
		receipt.pressed.connect(review_rent.emit)
		box.add_child(receipt)
	var first: Button
	var done := 0
	var next_lead: Button
	var scroll := ScrollContainer.new()
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	scroll.follow_focus = true
	Skylight.fill(scroll,true)
	box.add_child(scroll)
	var list := Skylight.column(scroll,12)
	Skylight.fill(list)
	for a: Dictionary in model.activities:
		var b := Skylight.button("")
		b.name = "Visit_" + a.id
		b.custom_minimum_size.y = 119
		b.disabled = a.done or not a.available
		b.pressed.connect(func(): intent.emit("visit",{"activity":a.id}))
		list.add_child(b)
		var inset := Skylight.pad(b,22,10)
		inset.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
		inset.mouse_filter = MOUSE_FILTER_IGNORE
		var copy := Skylight.column(inset,5)
		copy.mouse_filter = MOUSE_FILTER_IGNORE
		copy.alignment = BoxContainer.ALIGNMENT_CENTER
		var row := Skylight.row(copy)
		row.mouse_filter = MOUSE_FILTER_IGNORE
		var fresh: bool = model.can_reply and not a.found
		if fresh:
			var badge := PanelContainer.new()
			badge.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
			badge.size_flags_vertical = Control.SIZE_SHRINK_CENTER
			badge.add_theme_stylebox_override("panel",Skylight.panel(Palette.primary(),5))
			Skylight.pad(badge,9,2).add_child(Skylight.label(words["letter.new"],18,Palette.on_primary()))
			row.add_child(badge)
			if not b.disabled and not next_lead: next_lead = b
		var text := Skylight.label(a.title,25,Palette.muted() if b.disabled else Palette.ink())
		text.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		Skylight.fill(text)
		row.add_child(text)
		var amount := "%+d DP" % a.change
		if a.done:
			done += 1
			amount = words["city.done"]
		elif a.busy: amount = words["district.on_duty"]
		elif not a.available: amount = words["city.insufficient"]
		row.add_child(Skylight.label(amount,21, Palette.muted() if b.disabled else Palette.accent()))
		var description: String = a.clue if a.done and model.can_reply and not model.sent else a.description
		var desc := Skylight.label(description,20,Palette.muted())
		desc.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		copy.add_child(desc)
		if not b.disabled and not first: first = b
		b.accessibility_name = a.title+"  "+description+"  "+amount
	if next_lead: first = next_lead
	top.add_child(Skylight.label("%02d    /    %02d" % [done,model.activities.size()],21,Palette.accent()))
	var bottom := Skylight.row(box)
	if model.can_reply:
		var key: String = model.mail_key if model.sent else "letter.title"
		var reply := Skylight.button(words[key], model.letter)
		reply.name = "Letter"
		Skylight.line_icon(reply,preload("res://generated/starcity/art/icons/book-open.svg"),27)
		reply.pressed.connect(func(): intent.emit("letter" if model.letter else "notes",{}))
		bottom.add_child(reply)
		Skylight.fill(reply)
		if not model.letter:
			reply.text = words["letter.notes"].format({"n":model.clues,"total":model.activities.size()})
		elif not model.sent: first = reply
	var rest := Skylight.button(words["city.rest"],not first and not model.letter)
	rest.name = "Rest"
	rest.pressed.connect(func(): intent.emit("rest",{}))
	bottom.add_child(rest)
	Skylight.fill(rest)
	if not first: first = rest
	first.grab_focus.call_deferred()
