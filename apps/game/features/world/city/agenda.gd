extends PanelContainer

const Palette := preload("res://generated/egogui/palette.gd")

signal intent(action: String, payload: Dictionary)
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
	var first: Button
	var done := 0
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
		var text := Skylight.label(a.title,25,Palette.muted() if b.disabled else Palette.ink())
		Skylight.fill(text)
		row.add_child(text)
		var amount := "%+d DP" % a.change
		if a.done:
			done += 1
			amount = words["city.done"]
		elif not a.available: amount = words["city.insufficient"]
		row.add_child(Skylight.label(amount,21, Palette.muted() if b.disabled else Palette.accent()))
		var desc := Skylight.label(a.description,20,Palette.muted())
		desc.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		copy.add_child(desc)
		if not b.disabled and not first: first = b
	top.add_child(Skylight.label("%02d    /    %02d" % [done,model.activities.size()],21,Palette.accent()))
	var bottom := Skylight.row(box)
	if model.can_reply:
		var key := "letter.reread" if model.sent else "letter.title"
		var reply := Skylight.button(words[key], model.letter)
		reply.name = "Letter"
		reply.pressed.connect(func(): intent.emit("letter",{}))
		bottom.add_child(reply)
		Skylight.fill(reply)
		reply.disabled = not model.letter
		if reply.disabled:
			reply.text = words["letter.locked"].format({"n":model.clues,"total":model.activities.size()})
		elif not model.sent: first = reply
	var rest := Skylight.button(words["city.rest"], not model.letter)
	rest.name = "Rest"
	rest.pressed.connect(func(): intent.emit("rest",{}))
	bottom.add_child(rest)
	Skylight.fill(rest)
	if not first: first = rest
	first.grab_focus.call_deferred()
