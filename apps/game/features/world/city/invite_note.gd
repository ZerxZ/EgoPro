extends VBoxContainer

## 台词、地点和可约时段都来自同一份街区快照。
signal slot_selected(id: String)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const SWORDS := preload("res://generated/starcity/art/icons/swords.svg")
const COMPASS := preload("res://generated/starcity/art/icons/compass.svg")
var _words: Dictionary

func setup(invite: Dictionary, words: Dictionary) -> void:
	_words = words
	var status: String = invite.status
	var makeup := bool(invite.get("makeup", false))
	add_theme_constant_override("separation", 14)
	_build_header(invite.name, status, makeup)
	if invite.when:
		_build_appointment(status, invite.when, invite.place, invite.here)
	_build_speech(invite.message)
	if status in ["accepted", "due"]:
		_build_hint(status, invite.here)
	if not invite.options.is_empty():
		_build_options(status, invite.options)

func _build_header(actor_name: String, status: String, makeup: bool) -> void:
	var row := HFlowContainer.new()
	row.add_theme_constant_override("h_separation", 12)
	row.add_theme_constant_override("v_separation", 8)
	add_child(row)

	if not actor_name.is_empty():
		var title := Skylight.label(actor_name, 32, Palette.ink())
		title.name = "ActorName"
		var heading := _font("card_heading")
		if heading:
			title.add_theme_font_override("font", heading)
		row.add_child(title)

	var badge := _status_pill(status, makeup)
	badge.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	row.add_child(badge)

func _status_pill(status: String, makeup: bool) -> PanelContainer:
	var pill := PanelContainer.new()
	pill.name = "StatusPill"
	pill.mouse_filter = Control.MOUSE_FILTER_IGNORE
	var bg := Palette.paper().lerp(Palette.ink(), 0.08)
	var fg := Palette.muted()
	match status:
		"due":
			bg = Palette.gold()
			fg = Palette.on_gold()
		"offer", "accepted":
			bg = Palette.primary()
			fg = Palette.on_primary()
		"tomorrow":
			bg = Palette.paper().lerp(Palette.primary(), 0.22)
			fg = Palette.ink()
		"attended":
			bg = Palette.paper().lerp(Palette.accent(), 0.16)
			fg = Palette.accent()
	var face := Skylight.panel(bg, 6)
	face.skew = Vector2(-0.10, 0.0)
	face.content_margin_left = 14
	face.content_margin_right = 14
	face.content_margin_top = 4
	face.content_margin_bottom = 4
	pill.add_theme_stylebox_override("panel", face)
	var status_key := "invite_panel.status_" + status
	if makeup and status in ["accepted", "due", "tomorrow"]:
		var makeup_key := status_key + "_makeup"
		if _words.has(makeup_key):
			status_key = makeup_key
	var caption := Skylight.label(_t(status_key), 20, fg)
	var em := _font("card_emphasis")
	if em:
		caption.add_theme_font_override("font", em)
	pill.add_child(caption)
	return pill

func _build_appointment(status: String, when: String, place: String, here: bool) -> void:
	var ticket := PanelContainer.new()
	ticket.name = "AppointmentCard"
	var due := status == "due"
	var missed := status == "missed"
	var tone := Palette.gold() if due else (Palette.muted() if missed else Palette.primary())
	var tint := 0.12 if missed else 0.18
	var box := Skylight.panel(Palette.paper().lerp(tone, tint), 9)
	box.border_width_left = 5
	box.border_color = tone
	ticket.add_theme_stylebox_override("panel", box)
	add_child(ticket)
	var row := Skylight.row(Skylight.pad(ticket, 16, 13), 12)
	var icon := TextureRect.new()
	icon.texture = SWORDS if due else COMPASS
	icon.custom_minimum_size = Vector2(26,26)
	icon.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	icon.self_modulate = Palette.muted() if missed else Palette.ink()
	row.add_child(icon)
	var slot_key := "invite_panel.slot_tomorrow" if status == "tomorrow" else "invite_panel.slot"
	var details := Skylight.label(_t(slot_key, {"when": when, "place": place}), 26, Palette.ink())
	details.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	Skylight.fill(details)
	row.add_child(details)
	if status in ["accepted","due"]:
		var site := _t("invite_panel.here" if here else "invite_panel.away")
		row.add_child(Skylight.label(site,19,Palette.accent() if here else Palette.muted()))

func _build_speech(message: String) -> void:
	var body := Skylight.label(message, 25, Palette.ink())
	body.name = "InviteMessage"
	body.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	body.add_theme_constant_override("line_spacing", 7)
	add_child(body)

func _build_hint(status: String, here: bool) -> void:
	var key: String
	if status == "accepted":
		key = "invite_panel.hint_accepted_here" if here else "invite_panel.hint_accepted"
	else:
		key = "invite_panel.hint_due_here" if here else "invite_panel.hint_due_away"
	var hint := Skylight.label(_t(key),20,Palette.muted())
	hint.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	add_child(hint)

func _build_options(status: String, options: Array) -> void:
	var today_slots: Array[Dictionary] = []
	var tomorrow_slots: Array[Dictionary] = []
	for item: Dictionary in options:
		if bool(item.get("tomorrow", false)):
			tomorrow_slots.append(item)
		else:
			today_slots.append(item)

	var section := Skylight.column(self, 12)
	section.name = "SlotOptions"
	var primary_slot := status in ["offer", "missed"]
	if not today_slots.is_empty():
		var today_heading := "invite_panel.pick_slot"
		if status in ["accepted", "due"]:
			today_heading = "invite_panel.reschedule_today" if not tomorrow_slots.is_empty() else "invite_panel.reschedule"
		var today_a11y := "invite_panel.a11y_book" if primary_slot else "invite_panel.a11y_reschedule"
		_add_option_group(section, "TodayOptions", today_heading, today_slots, primary_slot, today_a11y, Palette.muted())

	if not today_slots.is_empty() and not tomorrow_slots.is_empty():
		var divider := ColorRect.new()
		divider.custom_minimum_size = Vector2(0, 1)
		divider.color = Color(Palette.muted(), 0.22)
		divider.mouse_filter = Control.MOUSE_FILTER_IGNORE
		section.add_child(divider)

	if not tomorrow_slots.is_empty():
		var tomorrow_heading := "invite_panel.reschedule_tomorrow"
		var tomorrow_a11y := "invite_panel.a11y_reschedule_tomorrow"
		match status:
			"missed":
				tomorrow_heading = "invite_panel.makeup_tomorrow"
				tomorrow_a11y = "invite_panel.a11y_makeup_tomorrow"
			"tomorrow":
				tomorrow_heading = "invite_panel.reschedule_tomorrow_other"
		var heading_color := Palette.accent() if status in ["accepted", "due"] else Palette.muted()
		_add_option_group(section, "TomorrowOptions", tomorrow_heading, tomorrow_slots, primary_slot, tomorrow_a11y, heading_color)

func _add_option_group(parent: Control, group_name: String, heading_key: String, slots: Array[Dictionary],
		primary_slot: bool, a11y_key: String, heading_color: Color) -> void:
	var group := Skylight.column(parent, 8)
	group.name = group_name
	var caption := Skylight.label(_t(heading_key), 19, heading_color)
	var em := _font("card_emphasis")
	if em:
		caption.add_theme_font_override("font", em)
	group.add_child(caption)

	var flow := HFlowContainer.new()
	flow.add_theme_constant_override("h_separation", 10)
	flow.add_theme_constant_override("v_separation", 8)
	group.add_child(flow)

	for item: Dictionary in slots:
		var slot_id := str(item.id)
		var slot_text := _t("invite_panel.slot", item)
		var btn := Skylight.button(slot_text, primary_slot)
		btn.name = "InviteSlot_" + slot_id
		btn.custom_minimum_size = Vector2(194 if primary_slot else 184, 60 if primary_slot else 50)
		btn.add_theme_font_size_override("font_size", 22 if primary_slot else 20)
		if primary_slot and em:
			btn.add_theme_font_override("font", em)
		btn.accessibility_name = _t(a11y_key, item)
		btn.pressed.connect(slot_selected.emit.bind(slot_id))
		flow.add_child(btn)

func _t(key: String, params: Dictionary = {}) -> String:
	var raw := str(_words.get(key, ""))
	if raw.is_empty() or params.is_empty():
		return raw
	return raw.format(params)

func _font(meta_key: String) -> Font:
	var tree := get_tree()
	if tree and tree.root and tree.root.has_meta(meta_key):
		return tree.root.get_meta(meta_key) as Font
	return null
