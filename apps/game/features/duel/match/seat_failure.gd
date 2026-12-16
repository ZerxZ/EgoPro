extends Control
## 故障页独占输入，场地只显示最后公开快照，不携带询问、手牌或回放入口。

signal restart
signal leave

const UI := preload("chrome.gd")
const Layout := preload("layout.gd")
const Art := preload("../arena/seat_art.gd")
const Retry := preload("res://generated/starcity/art/icons/refresh-cw.svg")
var result: Dictionary
var _replay: Button
var _modes: Button

func setup(model: Dictionary, report: Dictionary, sleeve: Texture2D, flat: bool) -> void:
	result = report
	var words: Dictionary = model.text
	var frame: Dictionary = report.get("last",{})
	for item in [$Field,$Mine,$Other,$Turn]:
		item.visible = not frame.is_empty()
	if frame:
		$Field.sleeve = sleeve
		$Field.words = words
		$Field.switch_view(flat)
		$Field.set_board(frame,null,false)
		%Dial.turn(frame.team=="B")
		var seats: Array = model.get("tag_seats",[])
		_plate($Mine,false,model.player_name,frame.a,frame.local_seat,seats,words)
		_plate($Other,true,model.rival.name,frame.b,frame.opponent_seat,seats,words)
		$Turn.add_theme_stylebox_override("normal",UI.strip(UI.LIGHT))
		$Turn.add_theme_color_override("font_color",UI.LIGHT)
		$Turn.text = words["arena.turn"].format(frame)
		var phase: String = words.get("arena.phase."+frame.phase,"")
		if phase: $Turn.text += "   ·   "+phase
		$Turn.visible = frame.turn>0
	UI.panel($Notice,UI.GOLD,22)
	$Notice/Body/Message/Title.text = words["duel.stopped"]
	$Notice/Body/Message/Title.add_theme_color_override("font_color",UI.GOLD)
	$Notice/Body/Message/Reason.text = words.get(report.error,words["duel.interrupted"])
	$Notice/Body/Message/Reason.add_theme_color_override("font_color",UI.FOREGROUND)
	var actions := $Notice/Body/Actions
	_replay = UI.button(actions,"Replay",words["duel.again"],restart.emit,true,58)
	_replay.icon = Retry
	_replay.add_theme_constant_override("icon_max_width",22)
	var local: bool = model.get("local_trial",false)
	_replay.visible = not local
	var destination := "workshop.return" if local else "duel.prep"
	if model.get("borrowed",false): destination = "challenge.return"
	_modes = UI.button(actions,"Modes",words[destination],leave.emit,false,58)
	for button in [_replay,_modes]:
		button.custom_minimum_size.x = 188
		UI.Style.fill(button)
	resized.connect(_fit)
	$Notice.minimum_size_changed.connect(_fit)
	_fit()
	(_modes if local else _replay).grab_focus.call_deferred()

func _plate(plate: Control, enemy: bool, caption: String, data: Dictionary, index: int,
		seats: Array, words: Dictionary) -> void:
	var tag := index>=0 and index<seats.size()
	if tag:
		caption = Art.code(index,4)+"  "+seats[index].person.name
	plate.setup(enemy,caption)
	if tag: plate.enable_tag()
	plate.present(data.lp,words["duel.dealt"].format({"n":data.hand}))

func _fit() -> void:
	var narrow := size.x<1180
	$Notice/Body.vertical = narrow
	var width := minf(1140,size.x-48)
	$Notice.size = Vector2(width,0)
	var top := 164.0 if narrow else 94.0
	var bottom: float = size.y-$Notice.size.y-22
	if not $Field.visible: bottom = (size.y-$Notice.size.y)*0.5
	$Notice.position = Vector2((size.x-width)*0.5,bottom)
	var w := minf(362,size.x*0.5-30)
	Layout.place($Mine,Rect2(18,12,w,76))
	Layout.place($Other,Rect2(size.x-18-w,12,w,76))
	Layout.place($Turn,Rect2((size.x-348)*0.5,102 if narrow else 24,348,52))
	var height := maxf(0,bottom-top-14)
	var field_width := minf(size.x-48,height*1.38)
	Layout.place($Field,Rect2((size.x-field_width)*0.5,top,field_width,height))

func close_modal() -> bool:
	_modes.grab_focus()
	return true
