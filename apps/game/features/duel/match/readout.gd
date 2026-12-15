extends RefCounted
## 战报只用可见快照和确认事件。实战结算独立读取协议报告中的胜因、LP 与统计。

const UI := preload("chrome.gd")
const Style := UI.Style
const Face := preload("res://generated/egogui/cards/card_face.gd")
const Heart := preload("res://generated/starcity/art/icons/heart.svg")
const Effect := preload("res://generated/starcity/art/icons/zap.svg")

static func entry(list: VBoxContainer, event: Dictionary, view: Callable) -> void:
	var turn: bool = event.kind == "phase"
	var tint := UI.PINK if event.team == "B" else UI.LIGHT
	var plate := PanelContainer.new()
	var bg := Style.panel(Color("2c3949") if turn else Color("0d2742"),4)
	bg.set_content_margin_all(7)
	bg.border_width_left = 3
	bg.border_color = UI.GOLD if turn else tint
	plate.add_theme_stylebox_override("panel",bg)
	list.add_child(plate)
	var row := Style.row(plate,7)
	if event.card:
		var face := Face.new()
		face.custom_minimum_size = Vector2(43,60)
		face.size_flags_vertical = Control.SIZE_SHRINK_CENTER
		row.add_child(face)
		face.setup(event.card,true)
		# PanelContainer 将透明按钮叠在图文上，整行可点且不拉伸卡图。
		var button := Button.new()
		if event.kind == "activate": button.name = "ReviewEffect"
		button.accessibility_name = event.caption
		button.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
		button.flat = true
		button.add_theme_stylebox_override("hover",Style.panel(Color("8dddff20"),4))
		button.add_theme_stylebox_override("pressed",Style.panel(Color("ffe19032"),4))
		var focus := Style.panel(Color.TRANSPARENT,4)
		focus.set_border_width_all(2)
		focus.border_color = UI.GOLD
		button.add_theme_stylebox_override("focus",focus)
		button.pressed.connect(view)
		plate.add_child(button)
	elif not turn:
		var icon := TextureRect.new()
		icon.texture = Heart if event.kind in ["lp","damage","cost","recover"] else Effect
		icon.stretch_mode = TextureRect.STRETCH_KEEP_CENTERED
		icon.self_modulate = tint
		row.add_child(icon)
	var line := Style.label(event.caption,16,UI.GOLD if turn else Color.WHITE)
	line.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	Style.fill(line)
	row.add_child(line)

static func result(body: VBoxContainer, words: Dictionary, report: Dictionary) -> void:
	var tint := UI.GOLD if report.winner == "TeamA" else UI.PINK if report.winner == "TeamB" else UI.LIGHT
	var header := Style.row(body,16)
	var outcome := Style.label(words["duel.win."+report.winner],37,tint)
	header.add_child(outcome)
	var reason := Style.label(words["table.result."+report.win_type],19,Color.WHITE)
	header.add_child(reason)
	var sides := Style.row(body,12)
	Style.fill(sides,true)
	for key: String in ["a","b"]:
		if key == "b": sides.add_child(Style.label("VS",20,UI.GOLD))
		var panel := PanelContainer.new()
		Style.fill(panel)
		sides.add_child(panel)
		var team := UI.LIGHT if key=="a" else UI.PINK
		UI.panel(panel,team,9)
		var stack := Style.column(panel,0)
		var name := Style.label(words["duel.you" if key=="a" else "duel.enemy"],18,team)
		var lp := Style.label(words["arena.lp"].format({"lp":report[key+"_lp"]}),30,Color.WHITE)
		for item in [name,lp]:
			item.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
			stack.add_child(item)
			Style.fill(item,true)
		if report.has("partners"):
			for member in report.partners.slice(0 if key=="a" else 2,2 if key=="a" else 4):
				var caption := Style.label(member.person.name,19,team)
				var deck := Style.label(member.deck.name,17,UI.FOREGROUND)
				for item in [caption,deck]:
					item.clip_text = true
					item.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
					item.tooltip_text = item.text
					item.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
					stack.add_child(item)
	var stats := Style.row(body,12)
	for key: String in ["turn","summons","chains","attacks"]:
		var cell := Style.column(stats,0)
		Style.fill(cell)
		var heading := Style.label(words["arena.rounds" if key=="turn" else "arena."+key],17,UI.LIGHT)
		var value := Style.label(str(report[key]),25,Color.WHITE)
		for item in [heading,value]:
			item.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
			cell.add_child(item)
