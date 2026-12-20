extends RefCounted

## 住宅与街区的信件始终紧邻菜单，按点开后实际发生的事命名。
const Style := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")

static func invitation(model: Dictionary, activate: Callable) -> Button:
	var words: Dictionary = model.text
	var invite: Dictionary = model.district.invite
	var status: String = invite.status
	var options: Array = invite.get("options", [])
	var caption: String = words["invite.title"]
	match status:
		"accepted": caption = words["invite.booked"].format(invite)
		"tomorrow": caption = words["invite.booked_tomorrow"].format(invite)
		"due": caption = words["invite.due_now"]
		"missed": caption = words["invite.makeup_button"] if not options.is_empty() else words["invite.record"]
		"attended", "declined": caption = words["invite.record"]
	var button := Style.button(caption, status == "accepted")
	button.name = "PracticeInvite"
	button.visible = status != "blocked" or model.district.get("invites",[]).any(
		func(row): return row.status != "blocked")
	button.accessibility_name = invite.name + " · " + caption
	var status_key := "invite_panel.status_" + status
	if bool(invite.get("makeup", false)) and status in ["accepted", "due", "tomorrow"]:
		var makeup_key := status_key + "_makeup"
		if words.has(makeup_key):
			status_key = makeup_key
	button.tooltip_text = (invite.name + " · " + str(words.get(status_key, "")) + "  " + invite.when + "  " + invite.place).strip_edges()
	if status == "due":
		for state in ["normal","hover","pressed","hover_pressed","focus"]:
			var key := "font_color" if state == "normal" else "font_"+str(state)+"_color"
			button.add_theme_color_override(key,Palette.on_gold())
			if state != "focus":
				var box := button.get_theme_stylebox(state) as StyleBoxFlat
				box.bg_color = Palette.gold()
	Style.line_icon(button,preload("res://generated/starcity/art/icons/swords.svg"),26)
	button.pressed.connect(activate)
	return button

static func star_link(model: Dictionary, activate: Callable) -> Button:
	var family: Dictionary = model.family
	var pending: bool = family.stage == "invitation" or family.due
	pending = pending or family.get("club",{}).get("stage","") == "meeting"
	var button := Style.button(model.text["link.title"],pending)
	button.name = "StarLink"
	button.tooltip_text = model.text["link.shortcut"]
	button.accessibility_name = model.text["link.title"]
	Style.line_icon(button,preload("res://generated/starcity/art/icons/star.svg"),26)
	button.pressed.connect(activate)
	return button

static func mailbox(model: Dictionary, key: String, activate: Callable) -> Button:
	var words: Dictionary = model.text
	var caption: String = words["flat.mail"]
	if model.sent: caption = words[model.mail_key]
	elif model.letter: caption = words["flat.ready"]
	elif model.has_note: caption = words["flat.new_note"]
	var button := Style.button(caption,model.get("new_mail",false))
	button.name = key
	button.custom_minimum_size.x = 168
	button.accessibility_name = caption
	Style.line_icon(button,preload("res://generated/starcity/art/icons/room_mail.svg"),27)
	button.pressed.connect(activate)
	return button

static func secondary(key: String, caption: String, icon: Texture2D, activate: Callable) -> Button:
	var button := Style.button(caption)
	button.name = key
	button.accessibility_name = caption
	for state: String in ["normal","hover","pressed","hover_pressed","focus"]:
		var color_key := "font_color" if state == "normal" else "font_"+state+"_color"
		button.add_theme_color_override(color_key,Color.WHITE)
		if state == "focus": continue
		var box := button.get_theme_stylebox(state) as StyleBoxFlat
		box.bg_color = Color(Palette.deep() if state != "normal" else Palette.night(),.83)
		box.set_border_width_all(2)
		box.border_color = Color(Palette.glow(),.58 if state == "normal" else 1.0)
		box.content_margin_left = 15
		box.content_margin_right = 15
	Style.line_icon(button,icon,26)
	button.pressed.connect(activate)
	return button
