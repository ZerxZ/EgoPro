extends Control
## 横屏右栏与竖屏顶部使用同一对 LP 板，待答过程中不重建控件。

signal leave
signal history
signal inspect

const UI := preload("chrome.gd")
const Style := UI.Style
const Layout := preload("layout.gd")
const Eye := preload("res://generated/starcity/art/icons/eye.svg")
const Book := preload("res://generated/starcity/art/icons/book-open.svg")
var _sides := {}
var _words: Dictionary
var _inspect: Button
var _history: Button
var _leave: Button

func setup(words: Dictionary, player: String) -> void:
	_words = words
	_side("b",words["prep.bot"],UI.PINK)
	_side("a",player,UI.LIGHT)
	_inspect = UI.button(self,"Inspect",words["duel.inspect"],inspect.emit)
	_history = UI.button(self,"History",words["duel.log"],history.emit)
	_leave = UI.button(self,"Leave",words["duel.leave"],leave.emit)
	_inspect.icon = Eye
	_history.icon = Book
	_inspect.add_theme_constant_override("icon_max_width",18)
	_history.add_theme_constant_override("icon_max_width",18)

func arrange(full: bool) -> void:
	if full:
		Layout.place(_sides.a.node,Rect2(10,size.y-80,294,70))
		Layout.place(_sides.b.node,Rect2(size.x-304,10,294,70))
		Layout.place(_leave,Rect2(10,10,78,50))
		Layout.place(_inspect,Rect2(230,10,96,50))
		Layout.place(_history,Rect2(size.x-106,size.y-60,96,50))
		return
	var row := Rect2(0,158,size.x,50)
	if size.x > 600:
		var w := (size.x-300)/2
		Layout.place(_sides.a.node,Rect2(0,0,w,82))
		Layout.place(_sides.b.node,Rect2(w+9,0,w,82))
		row = Rect2(w*2+18,10,282,62)
	else:
		Layout.place(_sides.b.node,Rect2(0,0,size.x,71))
		Layout.place(_sides.a.node,Rect2(0,78,size.x,71))
	var width := (row.size.x-12)/3
	for b in [_inspect,_history,_leave]:
		Layout.place(b,Rect2(row.position,Vector2(width,row.size.y)))
		row.position.x += width+6

func _side(key: String, caption: String, tint: Color) -> void:
	var plate := PanelContainer.new()
	add_child(plate)
	var style := Style.panel(Color("142e4b") if key == "a" else Color("332b46"),9)
	style.corner_radius_bottom_right = 2
	style.content_margin_left = 12
	style.content_margin_right = 12
	style.border_width_left = 4
	style.border_color = tint
	plate.add_theme_stylebox_override("panel",style)
	var stack := Style.column(plate,0)
	var row := Style.row(stack,8)
	Style.fill(row,true)
	var identity := Style.column(row,0)
	Style.fill(identity)
	var title := Style.label(caption,19,tint)
	title.clip_text = true
	title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	title.tooltip_text = caption
	identity.add_child(title)
	var sub := Style.row(identity,6)
	var hand := Style.label("",16,Color("d4e4f4"))
	sub.add_child(hand)
	var delta := Style.label("",16,UI.GOLD)
	sub.add_child(delta)
	var dismiss := Timer.new()
	dismiss.one_shot = true
	plate.add_child(dismiss)
	dismiss.timeout.connect(delta.hide)
	var value := Style.label("LP  —",31,Color.WHITE)
	value.add_theme_font_override("font",get_tree().root.get_meta("card_numbers"))
	row.add_child(value)
	var life := ProgressBar.new()
	life.show_percentage = false
	life.custom_minimum_size.y = 5
	life.add_theme_stylebox_override("background",Style.panel(Color("071930"),3))
	life.add_theme_stylebox_override("fill",Style.panel(tint,3))
	stack.add_child(life)
	_sides[key] = {"node":plate,"lp":value,"bar":life,"hand":hand,"delta":delta,"dismiss":dismiss}

func update_board(frame: Dictionary) -> void:
	for key in _sides:
		var side: Dictionary = frame[key]
		var panel: Dictionary = _sides[key]
		panel.hand.text = _words["duel.dealt"].format({"n":side.hand})
		panel.lp.text = "LP  "+str(side.lp)
		var bar: ProgressBar = panel.bar
		var previous := bar.value
		bar.max_value = maxf(bar.max_value,side.lp)
		bar.value = side.lp
		if previous > 0 and not is_equal_approx(previous,side.lp):
			var tint := UI.PINK if previous > side.lp else Color("85ffc6")
			panel.delta.text = "%+d" % int(side.lp-previous)
			panel.delta.add_theme_color_override("font_color",tint)
			panel.delta.show()
			panel.dismiss.start(2.0)
			if not get_tree().root.get_meta("reduce_motion",false):
				panel.lp.modulate = tint
				panel.lp.create_tween().tween_property(panel.lp,"modulate",Color.WHITE,0.44)
