extends PanelContainer
## 共享 LP 只出现一次，行动席与搭档都按大厅座次标识。
const Art := preload("seat_art.gd")
const Style := preload("res://generated/egogui/skin.gd")
var _side: String
var _members := {}
var _first: Label
var _life: Label
var _cards: Label
var _active := -2
var _ink: StyleBoxFlat
var _accent: Color

func setup(words: Dictionary, seats: Array[Dictionary], side: String) -> void:
	_side = side
	_accent = Color("7cd8ff") if side=="A" else Color("ff9cb2")
	_ink = Style.panel(Color("e5f6fff8"),12)
	_ink.border_width_bottom = 4
	_ink.border_color = _accent
	_ink.corner_radius_bottom_right = 2
	add_theme_stylebox_override("panel",_ink)
	var stack := Style.column(Style.pad(self,8,6),4)
	var line := Style.row(stack,9)
	_life = Style.label("",28)
	_life.add_theme_font_override("font",get_tree().root.get_meta("card_numbers"))
	Style.fill(_life)
	line.add_child(_life)
	_first = Style.label(words["arena.first"],17,Style.BLUE)
	line.add_child(_first)
	_cards = Style.label("",17,Style.DIM)
	line.add_child(_cards)
	var count := seats.size() >> 1
	for i in count:
		var index := (0 if side=="A" else count) + i
		var strip := PanelContainer.new()
		stack.add_child(strip)
		var row := Style.row(strip,9)
		var face := Control.new()
		face.custom_minimum_size = Vector2(49,39)
		var portrait := Art.texture(seats[index].portrait)
		face.draw.connect(func(): Art.portrait(face,portrait,Rect2(Vector2.ZERO,face.size),_accent))
		row.add_child(face)
		var caption := Style.label(Art.code(index,seats.size())+"   "+str(seats[index].name),20)
		caption.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		Style.fill(caption)
		row.add_child(caption)
		_members[index] = strip

func present(frame: Dictionary, words: Dictionary) -> void:
	var team: Dictionary = frame[_side.to_lower()]
	_first.visible = frame.first == _side
	_cards.text = "%s %s" % [words["arena.hand"],team.hand]
	_life.text = "LP  %s" % team.lp
	if _active == frame.seat: return
	_active = frame.seat
	_ink.border_color = Style.SUN if _members.has(_active) else _accent
	for index: int in _members:
		_members[index].add_theme_stylebox_override("panel",Style.panel(
			Style.SUN if index==_active else Color("cce4f2"),5))
