extends Control
## 横屏对角、竖屏并列。询问和镜头切换均复用原有两个铭板。

signal leave
signal history
signal inspect

const UI := preload("chrome.gd")
const Plate := preload("life_plate.tscn")
const Layout := preload("layout.gd")
const Eye := preload("res://generated/starcity/art/icons/eye.svg")
const Book := preload("res://generated/starcity/art/icons/book-open.svg")
var _sides := {}
var _words: Dictionary
var _inspect: Button
var _history: Button
var _leave: Button
var _tag := false

func setup(words: Dictionary, player: String, opponent: String) -> void:
	_words = words
	_side("b",opponent)
	_side("a",player)
	_inspect = UI.button(self,"Inspect",words["duel.inspect"],inspect.emit)
	_history = UI.button(self,"History",words["duel.log"],history.emit)
	_leave = UI.button(self,"Leave",words["duel.leave"],leave.emit)
	_inspect.icon = Eye
	_history.icon = Book
	_inspect.add_theme_constant_override("icon_max_width",18)
	_history.add_theme_constant_override("icon_max_width",18)

func enable_tag() -> void:
	_tag = true
	for plate in _sides.values(): plate.enable_tag()

func arrange(full: bool) -> void:
	if full:
		var span := 364 if _tag else 316
		Layout.place(_sides.a,Rect2(10,size.y-84,span,76))
		Layout.place(_sides.b,Rect2(size.x-span-10,8,span,76))
		Layout.place(_leave,Rect2(10,10,78,50))
		Layout.place(_inspect,Rect2(230,10,96,50))
		Layout.place(_history,Rect2(size.x-106,size.y-60,96,50))
		return
	var row := Rect2(0,158,size.x,50)
	if size.x > 600:
		var w := (size.x-300)/2
		Layout.place(_sides.a,Rect2(0,0,w,82))
		Layout.place(_sides.b,Rect2(w+9,0,w,82))
		row = Rect2(w*2+18,10,282,62)
	else:
		Layout.place(_sides.b,Rect2(0,0,size.x,71))
		Layout.place(_sides.a,Rect2(0,78,size.x,71))
	var width := (row.size.x-12)/3
	for b in [_inspect,_history,_leave]:
		Layout.place(b,Rect2(row.position,Vector2(width,row.size.y)))
		row.position.x += width+6

func _side(key: String, caption: String) -> void:
	var plate := Plate.instantiate()
	add_child(plate)
	plate.setup(key == "b", caption)
	_sides[key] = plate

func update_board(frame: Dictionary) -> void:
	for key in _sides:
		var side: Dictionary = frame[key]
		_sides[key].present(side.lp, _words["duel.dealt"].format({"n": side.hand}))

func holders(mine: String, other: String, status: String) -> void:
	_sides.a.set_caption(mine,status)
	_sides.b.set_caption(other)

func change_life(team: String, delta: int, depleted := false) -> void:
	_sides[team.to_lower()].change_life(delta,depleted)

func life_focus(team: String) -> Vector2:
	return position+get_global_transform().affine_inverse()*_sides[team.to_lower()].value_center()
