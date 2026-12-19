extends "res://generated/egogui/page.gd"

const Palette := preload("res://generated/egogui/palette.gd")

func setup(model: Dictionary) -> void:
	if model.get("rest_picture"):
		var backdrop := TextureRect.new()
		backdrop.texture = model.rest_picture
		backdrop.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		backdrop.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
		backdrop.modulate = Color(.48,.52,.62)
		backdrop.mouse_filter = MOUSE_FILTER_IGNORE
		add_child(backdrop)
		backdrop.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
		preload("../city/room_view.gd").decorate(backdrop,model.get("rest_design",{}))
	mount(model)
	var center := CenterContainer.new()
	canvas.add_child(center)
	center.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	var box := PanelContainer.new()
	box.custom_minimum_size = Vector2(670,290)
	box.add_theme_stylebox_override("panel",Skylight.panel(Palette.paper(),18))
	center.add_child(box)
	var column := Skylight.column(Skylight.pad(box,42,38),22)
	column.add_child(Skylight.label(words["rest.title"],38,Palette.ink()))
	column.add_child(line(words["rest.note"],25,Palette.muted()))
	if model.has("family_today"):
		var reminder := line(words["link.rest"].format(model.family_today),23,Palette.accent())
		reminder.name = "FamilyReminder"
		reminder.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		column.add_child(reminder)
	for pending in model.get("pending_invites",[]):
		column.add_child(line(words["invite.rest"].format(pending),23,Palette.accent()))
	if model.unsent:
		var hint := "letter.ready" if model.clues == model.total else "letter.saved"
		column.add_child(line(words[hint].format(model),22,Palette.accent()))
	if model.till.open:
		var tomorrow: String = words["restock.daily" if model.till.daily else "restock.today"]
		column.add_child(line(words["shop_journal.rest"].format(model.till)+tomorrow,22,Palette.ink()))
	if model.till.restock:
		column.add_child(line(words["restock.closing"],21,Palette.ink()))
	if model.till.shifts > 0:
		column.add_child(line(words["district.payroll"].format(model.till),21,Palette.ink()))
	if model.rent.occupied > 0:
		column.add_child(line(words["housing.rest"].format(model.rent),22,Palette.ink()))
		if model.rent.departing != "":
			var notice := "housing.last_many" if model.rent.departure_count > 3 else "housing.last"
			var reminder := line(words[notice].format(model.rent),21,Palette.ink())
			reminder.name = "LeaseExpiry"
			column.add_child(reminder)
	var choices := Skylight.row(column,14)
	var cancel := action(choices,"Back","common.cancel","back")
	Skylight.fill(cancel)
	Skylight.fill(action(choices,"Confirm","rest.continue","confirm",true))
	cancel.grab_focus.call_deferred()
