extends PanelContainer
## 共享 LP 只出现一次，行动席与搭档都按大厅座次标识。
const Art := preload("seat_art.gd")
const UI := preload("../match/chrome.gd")
const Style := UI.Style
const LifePlate := preload("../match/life_plate.tscn")
var _side: String
var _members := {}
var _life := LifePlate.instantiate()
var _active := -2
var _holder := -1
var _accent: Color

func setup(words: Dictionary, seats: Array[Dictionary], side: String) -> void:
	_side = side
	_accent = UI.LIGHT if side == "A" else UI.PINK
	var shell := Style.panel(Color("020e20cd"), 4)
	shell.content_margin_bottom = 4
	shell.shadow_color = Color("0208148c")
	shell.shadow_offset = Vector2(0, 4)
	shell.shadow_size = 8
	add_theme_stylebox_override("panel", shell)
	var stack := Style.column(self, 3)
	stack.add_child(_life)
	_life.setup(side == "B", words["arena.first"], true)
	var count := seats.size() >> 1
	for i in count:
		var index := (0 if side == "A" else count) + i
		var strip := PanelContainer.new()
		stack.add_child(strip)
		var row := Style.row(strip, 9)
		var face := Control.new()
		face.custom_minimum_size = Vector2(47, 37)
		var portrait := Art.texture(seats[index].portrait)
		face.draw.connect(func(): Art.portrait(face, portrait, Rect2(Vector2.ZERO, face.size), _accent))
		row.add_child(face)
		var code := Style.label(Art.code(index, seats.size()), 21, _accent)
		code.add_theme_font_override("font", get_tree().root.get_meta("card_numbers"))
		row.add_child(code)
		var caption := Style.label(str(seats[index].name), 18, UI.FOREGROUND)
		caption.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		caption.tooltip_text = caption.text
		Style.fill(caption)
		row.add_child(caption)
		var eye := TextureRect.new()
		eye.texture = preload("res://generated/starcity/art/icons/eye.svg")
		eye.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		eye.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		eye.custom_minimum_size.x = 22
		eye.tooltip_text = words["scout.holder"]
		eye.hide()
		row.add_child(eye)
		_members[index] = {"panel":strip, "caption":caption, "code":code, "eye":eye}

func present(frame: Dictionary, words: Dictionary, holder: int) -> void:
	var team: Dictionary = frame[_side.to_lower()]
	_life.present(team.lp, words["duel.dealt"].format({"n":team.hand}), frame.first == _side)
	if _active == frame.seat and _holder == holder: return
	_active = frame.seat
	_holder = holder
	for index: int in _members:
		var member: Dictionary = _members[index]
		var current := index == _active
		var box := Style.panel(UI.GOLD if current else Color("102b43ed"), 2)
		box.border_width_left = 4
		box.border_color = Color.WHITE if current else _accent
		box.content_margin_right = 8
		member.panel.add_theme_stylebox_override("panel", box)
		member.caption.add_theme_color_override("font_color", UI.INK if current else UI.FOREGROUND)
		member.code.add_theme_color_override("font_color", UI.INK if current else _accent)
		member.eye.visible = index==_holder
		member.eye.self_modulate = UI.INK if current else _accent
