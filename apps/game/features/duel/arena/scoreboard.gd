extends Control

const Skylight = preload("res://generated/egogui/skin.gd")
const Art = preload("res://features/duel/arena/seat_art.gd")

var result: Dictionary
var _words: Dictionary
var _panel: PanelContainer
var _teams: BoxContainer
var _failure: BoxContainer

signal footer_changed(height: float)

func setup(report: Dictionary, words: Dictionary, waiting: String, replay: Callable, menu: Callable) -> void:
	result = report
	_words = words
	_panel = PanelContainer.new()
	var style := Skylight.panel(Color("edfaff"),15)
	style.set_content_margin_all(24)
	style.shadow_color = Color("03132299")
	style.shadow_size = 24
	style.shadow_offset = Vector2(0,8)
	_panel.add_theme_stylebox_override("panel",style)
	add_child(_panel)
	var body := Skylight.column(_panel,20)
	var buttons: HBoxContainer
	if report.has("winner"):
		_summary(body)
		buttons = Skylight.row(body,16)
	else:
		mouse_filter = Control.MOUSE_FILTER_IGNORE
		_failure = BoxContainer.new()
		_failure.add_theme_constant_override("separation",18)
		body.add_child(_failure)
		var message: String = words.get(report.error,words["error.arena"])
		if not waiting.is_empty():
			var detail := "arena.bot_seat" if report.error=="error.arena_bot" else "arena.timeout_seat"
			message += "\n" + words[detail].format({"seats":waiting,"seconds":report.get("seconds",0)})
		elif report.get("seconds",0)>0:
			message += "  " + words["arena.timeout"].format({"seconds":report.seconds})
		var note := Skylight.label(message,21)
		note.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		Skylight.fill(note)
		_failure.add_child(note)
		buttons = Skylight.row(_failure,16)
	var again := Skylight.button(words["arena.replay"],true)
	again.name = "Replay"
	again.pressed.connect(replay)
	var choose := Skylight.button(words["arena.mode"])
	choose.name = "Modes"
	choose.pressed.connect(menu)
	for button: Button in [again,choose]:
		Skylight.fill(button)
		buttons.add_child(button)
	again.grab_focus.call_deferred()
	resized.connect(_fit)
	_panel.minimum_size_changed.connect(_fit)
	_fit()
	if not get_tree().root.get_meta("reduce_motion",false):
		_panel.modulate.a = 0.45
		_panel.create_tween().tween_property(_panel,"modulate:a",1.0,0.18).set_trans(Tween.TRANS_EXPO).set_ease(Tween.EASE_OUT)

func _summary(body: VBoxContainer) -> void:
	var title: String = _words["arena.outcome." + result.winner]
	var reason: String = _words.get("arena.reason." + result.win_type,"")
	body.add_child(_heading(title if reason.is_empty() else title+"   ·   "+reason,38,Skylight.INK))
	_teams = BoxContainer.new()
	_teams.add_theme_constant_override("separation",18)
	body.add_child(_teams)
	var count: int = result.seats.size() >> 1
	for team: String in ["a","b"]:
		var squad := Skylight.column(_teams,5)
		Skylight.fill(squad)
		var victor: bool = result.winner == "Team"+team.to_upper()
		var plate := PanelContainer.new()
		plate.add_theme_stylebox_override("panel",Skylight.panel(Skylight.SUN if victor else Color("123956"),7))
		squad.add_child(plate)
		var nameplate: String = _words["arena.team_"+team]
		if result.first == team.to_upper():
			nameplate += "   " + _words["arena.first"]
		var key := "arena.shared_lp" if count==2 else "arena.lp"
		nameplate += "      " + _words[key].format({"lp":result[team+"_lp"]})
		plate.custom_minimum_size.y = 56
		plate.add_child(_heading(nameplate,25,Skylight.INK if victor else Color.WHITE))
		for i in count:
			_member(squad,i if team=="a" else i+count)
	var stats := Skylight.row(body,14)
	for key: String in ["rounds","summons","chains","attacks"]:
		var group := Skylight.column(stats,1)
		Skylight.fill(group)
		group.add_child(_heading(_words["arena."+key],20,Skylight.DIM))
		group.add_child(_heading(str(result["turn" if key=="rounds" else key]),30,Skylight.INK))

func _member(squad: Control, index: int) -> void:
	var member: Dictionary = result.seats[index]
	var row := Skylight.row(squad,16)
	var portrait := Control.new()
	portrait.custom_minimum_size = Vector2(94,83)
	var art := Art.texture(member.portrait)
	portrait.draw.connect(func(): Art.portrait(portrait,art,Rect2(Vector2.ZERO,portrait.size),Color("add8e6")))
	row.add_child(portrait)
	var text := Skylight.column(row,1)
	Skylight.fill(text)
	text.alignment = BoxContainer.ALIGNMENT_CENTER
	var caption := Skylight.label(Art.code(index,result.seats.size())+"   "+member.name,24)
	var deck := Skylight.label(member.deck,21,Skylight.DIM)
	for label in [caption,deck]:
		label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		label.tooltip_text = label.text
		text.add_child(label)

func _heading(caption: String, pixels: int, color: Color) -> Label:
	var label := Skylight.label(caption,pixels,color)
	label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	return label

func _fit() -> void:
	var narrow := size.x < 1050
	if _teams:
		_teams.vertical = narrow
	else:
		_failure.vertical = narrow
	var width := minf(size.x,1180) if _teams else size.x
	_panel.size = Vector2(width,_panel.get_combined_minimum_size().y)
	_panel.position = (size-_panel.size)*0.5
	if _failure:
		_panel.position.y = size.y-_panel.size.y
		footer_changed.emit(_panel.size.y+12.0)
