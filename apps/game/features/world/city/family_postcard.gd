extends Control

## 相册里的小纸片。以固定画纸坐标绘制，房间缩放时始终保留两把椅子和折痕。
const PAPER := Color("fff7db")
const LINE := Color("315575")
const HONEY := Color("ffc464")
const CORAL := Color("ef7557")
var together := false
var miniature := false
var choice := ""
var reverse := false:
	set(value):
		reverse = value
		queue_redraw()

func _ready() -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	if not miniature: custom_minimum_size = Vector2(322,238)
	resized.connect(queue_redraw)

func _draw() -> void:
	var zoom := minf(size.x/360.0,size.y/262.0)
	if zoom <= 0.0: return
	draw_set_transform(size*.5,-.043,Vector2.ONE*zoom)
	draw_rect(Rect2(-162,-104,332,226),Color("17344c2d"))
	draw_rect(Rect2(-166,-112,332,226),PAPER)
	if reverse:
		_postmark()
		return
	draw_rect(Rect2(-153,-99,306,184),Color("9edbf5"))
	draw_circle(Vector2(84,-38),37,HONEY,true,-1,true)
	draw_arc(Vector2(84,-38),43,0,TAU,48,PAPER,2,true)
	for dot in [Vector2(-123,-57),Vector2(-100,-64),Vector2(-80,-56),Vector2(12,-70),Vector2(31,-66)]:
		draw_circle(dot,13,PAPER,true,-1,true)
	for spot in [Vector2(-55,-81),Vector2(132,-62),Vector2(35,-32),Vector2(-7,-12)]:
		_star(spot,7)
	# 岸线、小灯塔和折纸帆船。
	draw_colored_polygon(PackedVector2Array([Vector2(-153,-17),Vector2(-90,-32),Vector2(-54,-25),
		Vector2(-17,4),Vector2(-153,4)]),Color("6299a1"))
	draw_colored_polygon(PackedVector2Array([Vector2(-99,-30),Vector2(-93,-70),Vector2(-79,-70),
		Vector2(-74,-28)]),PAPER)
	draw_rect(Rect2(-95,-56,18,8),CORAL)
	draw_rect(Rect2(-98,-74,24,7),LINE)
	draw_colored_polygon(PackedVector2Array([Vector2(-101,-76),Vector2(-86,-89),Vector2(-71,-76)]),CORAL)
	draw_rect(Rect2(-153,0,306,85),Color("379bc0"))
	for i in 12:
		var point := Vector2(-146+(i*71)%257,7+(i*17)%48)
		draw_line(point,point+Vector2(22,0),Color("b1edf0"),2,true)
	for i in 4:
		var p := Vector2(63+i*3,5+i*6)
		draw_line(p,p+Vector2(42-i*7,0),PAPER,3,true)
	draw_colored_polygon(PackedVector2Array([Vector2(-135,21),Vector2(-112,-7),Vector2(-90,21)]),PAPER)
	draw_colored_polygon(PackedVector2Array([Vector2(-145,16),Vector2(-112,24),Vector2(-77,16),
		Vector2(-91,33),Vector2(-129,33)]),CORAL)
	draw_line(Vector2(-112,24),Vector2(-112,-7),LINE,1.8,true)
	draw_rect(Rect2(-153,57,306,28),Color("e7aa74"))
	for i in 8:
		draw_line(Vector2(-149+42*i,58),Vector2(-153+42*i,85),Color("cd8252"),1.7)
	_chair(-36,HONEY)
	_chair(29,CORAL)
	if choice == "draw":
		draw_arc(Vector2(-97,7),37,-.98,.93,24,PAPER,2.4,true)
		draw_polyline(PackedVector2Array([Vector2(-74,27),Vector2(-75,38),Vector2(-63,36)]),PAPER,2.4,true)
	elif choice == "demo":
		for i in 3:
			draw_rect(Rect2(73+20*i,44,17,26),LINE)
			draw_rect(Rect2(75+20*i,46,13,22),CORAL if i == 1 else HONEY)
			_star(Vector2(81+20*i,57),6)
	elif choice == "listen":
		for x in [-36,29]:
			draw_arc(Vector2(x,9),9,.12*PI,.88*PI,18,LINE,2,true)
	if together: _star(Vector2(-5,-28),13)
	for i in 3: _star(Vector2(-134+19*i,99),6)
	draw_dashed_line(Vector2(-69,100),Vector2(144,100),Color("d9b786"),2,6)
	draw_rect(Rect2(-48,-124,96,24),Color("ffdc87dd"))
	for i in 8: draw_line(Vector2(-43+i*12,-102),Vector2(-35+i*12,-122),Color("ffffff90"),3)

func _postmark() -> void:
	var ink := Color("628ca2")
	draw_dashed_line(Vector2(-5,-87),Vector2(-5,91),Color("d9b786"),2,6)
	for i in 5:
		var y := 8+18*i
		draw_line(Vector2(15,y),Vector2(145,y),Color("ceb896"),1.8,true)
	for i in 4:
		draw_rect(Rect2(-144+24*i,-85,16,19),CORAL,false,1.8,true)
	draw_rect(Rect2(93,-94,52,61),Color("93d4e4"))
	draw_rect(Rect2(98,-89,42,51),PAPER,false,2,true)
	_star(Vector2(119,-64),16)
	for radius in [27,33]:
		draw_arc(Vector2(79,-53),radius,0,TAU,48,ink,1.6,true)
	for i in 3:
		var y := -58+7*i
		for x in 6:
			draw_line(Vector2(18+x*12,y+sin(x*1.6)*2.8),Vector2(30+x*12,y+sin((x+1)*1.6)*2.8),ink,1.5,true)
	_chair(-118,HONEY)
	_chair(-51,CORAL)
	if together:
		draw_circle(Vector2(-84,-27),17,CORAL,true,-1,true)
		_star(Vector2(-84,-27),13)
	else:
		draw_arc(Vector2(-84,-27),16,0,TAU,32,CORAL,2,true)

func _chair(x: float, color: Color) -> void:
	for offset in [-17,16]:
		draw_line(Vector2(x+offset,-3),Vector2(x+offset,69),LINE,4,true)
	draw_rect(Rect2(x-21,0,42,28),LINE)
	draw_rect(Rect2(x-18,3,36,22),color)
	draw_rect(Rect2(x-23,42,46,8),LINE)
	draw_rect(Rect2(x-21,41,42,5),color)

func _star(at: Vector2, radius: float) -> void:
	var points := PackedVector2Array()
	for i in 8:
		points.append(at+Vector2.from_angle(PI*i/4)*(radius if i%2 == 0 else radius*.36))
	draw_colored_polygon(points,PAPER if at.y < 90 else CORAL)
