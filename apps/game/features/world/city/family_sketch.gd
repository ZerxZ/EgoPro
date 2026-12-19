extends Control

## 画页和点读镜头共用同一份手绘稿。三个系列按纸船、星光和晚霞轮换。
const INK := Color("244268")
const PAPER := Color("fffae9")
const HONEY := Color("ffcd60")
const CORAL := Color("ef6658")
const SKY := [Color("8fdced"),Color("516099"),Color("ffb690")]
const SEA := [Color("388eba"),Color("363e78"),Color("b45f79")]
var _subject: String
var _edition: int
var _step := 0

static func edition(week: int) -> int:
	return floori(float(week-2)/3.0)%3

func setup(subject: String, week: int, finished: bool) -> void:
	_subject = subject
	_edition = edition(week)
	_step = 2 if finished else 0
	mouse_filter = MOUSE_FILTER_IGNORE
	resized.connect(queue_redraw)
	queue_redraw()

func illustrate(line: int) -> void:
	_step = line
	queue_redraw()

func _draw() -> void:
	var scale_factor := minf(size.x/360.0,size.y/276.0)
	if scale_factor <= 0.0 or not _subject: return
	draw_set_transform(size*.5,-.05,Vector2.ONE*scale_factor)
	draw_rect(Rect2(-160,-105,334,238),Color("1b38542a"))
	draw_rect(Rect2(-167,-116,334,239),PAPER)
	var sunset := _subject == "art" and _edition == 2
	var sky: Color = SKY[_edition]
	if sunset and _step == 0: sky = HONEY
	draw_rect(Rect2(-154,-100,308,187),sky)
	_disc(91,-53,33,PAPER if _edition == 1 else HONEY)
	if _edition == 1: _disc(81,-61,29,SKY[1])
	for i in 12:
		var x := -136+(53*i)%274
		var y := -80+(23*i)%70
		_star(Vector2(x,y),3+i%3,PAPER)
	for i in 4:
		var height := 9+4*i
		_poly([-154,22,-154,3,-129,-height,-90,2,-51,-9,36,16,101,-height,154,-9,154,22],Color(SEA[_edition],.27))
	draw_rect(Rect2(-154,12,308,75),SEA[_edition])
	for i in 21:
		var p := Vector2(-146+(19*i)%267,20+(17*i)%59)
		draw_line(p,p+Vector2(7+i%5*3,0),Color(PAPER,.48),1.9,true)
	match _subject:
		"art": _boat()
		"play": _cards()
		"voice": _radio()
	for i in 3:
		_disc(-135+i*14,105,4,SEA[_edition] if i == _edition else Color("d9d3bb"))
	draw_dashed_line(Vector2(-82,105),Vector2(91,105),Color("ccb992"),1.8,5)
	_star(Vector2(126,104),13 if _step == 2 else 8,CORAL if _step == 2 else HONEY)
	draw_rect(Rect2(-49,-128,98,26),Color("ffdc87dd"))
	for i in 9: draw_line(Vector2(-47+i*11,-103),Vector2(-39+i*11,-127),Color("fff2c2"),3,true)

func _boat() -> void:
	if _edition == 2 and _step < 2:
		draw_rect(Rect2(-154,-100,145 if _step == 0 else 308,187),Color(CORAL,.36))
		return
	if _edition == 1:
		for i in _step*4:
			var start := Vector2(76+(i*29)%40,18+9*i)
			draw_line(start,start+Vector2(12+(i*11)%19,0),PAPER,3,true)
	if _step == 2:
		_poly([-109,51,51,51,27,62,-88,59],Color(INK,.53))
	_poly([-115,3,-27,-60,7,-4,102,4,59,48,-70,48],INK)
	_poly([-102,5,-27,-55,-1,-1],PAPER)
	_poly([-27,-55,19,18,-28,25],HONEY)
	_poly([-107,7,-28,25,-67,44],CORAL)
	_poly([-66,44,-28,25,95,7,56,44],PAPER)
	_poly([-28,25,95,7,44,3],Color("c9d6d9"))
	_star(Vector2(22,31),11,CORAL)
	if _step > 0:
		draw_polyline(PackedVector2Array([Vector2(-139,58),Vector2(-85,49),Vector2(-62,51),Vector2(63,49)]),PAPER,3,true)
	if _step == 2:
		for i in 3:
			draw_line(Vector2(-113+i*18,61+6*i),Vector2(48-i*20,61+6*i),Color(PAPER,.78-i*.17),3,true)

func _cards() -> void:
	var highlight := 0 if _edition == 1 and _step == 0 else 1
	for i in 3:
		var origin := Vector2((i-1)*65,6 if i == 1 else 18)
		var tilt := (i-1)*.27
		if _edition == 2 and i == 1 and _step > 0: tilt = PI*.5
		if _edition == 0 and i == 1 and _step > 0: origin.y -= 14
		var points := PackedVector2Array()
		for p in [Vector2(-38,-60),Vector2(38,-60),Vector2(38,52),Vector2(-38,52)]:
			points.append(origin+p.rotated(tilt))
		draw_colored_polygon(points,INK)
		for j in 4: points[j] = points[j].lerp(origin,.09)
		draw_colored_polygon(points,PAPER)
		for j in 4: points[j] = points[j].lerp(origin,.1)
		draw_colored_polygon(points,CORAL if i == highlight else SEA[_edition])
		draw_arc(origin,24,0,TAU,36,PAPER,2,true)
		_star(origin,19,HONEY if i == highlight else PAPER)
	if _step == 2:
		for i in 3: _star(Vector2(-14+14*i,-79-5*(i%2)),7,HONEY)

func _radio() -> void:
	for i in 15:
		var x := (i-7)*18
		var active := i < 5+_step*5
		var h := 7+absf(sin(i*1.65+_step))*24 if active else 2.0
		if _edition == 1 and i > 9: h = 2.0
		draw_line(Vector2(x,7-h),Vector2(x,7+h),HONEY if active and i > 8 else PAPER,5,true)
	draw_line(Vector2(0,30),Vector2(0,67),INK,9,true)
	draw_line(Vector2(-32,66),Vector2(32,66),INK,8,true)
	draw_arc(Vector2(0,0),44,0,PI,40,INK,7,true)
	for x in [-44,44]:
		draw_line(Vector2(x,1),Vector2(x,-23),INK,7,true)
		_disc(x,-23,6,HONEY)
	for r in [34,29]:
		var color := INK if r == 34 else CORAL
		_disc(0,-37,r,color)
		_disc(0,-2,r,color)
		draw_rect(Rect2(-r,-38,r*2,36),color)
	for y in [-46,-35,-24]:
		draw_line(Vector2(-15,y),Vector2(15,y),PAPER,4,true)
	_star(Vector2(0,3),13,HONEY)

func _poly(coords: Array, color: Color) -> void:
	var points := PackedVector2Array()
	for i in range(0,coords.size(),2):
		points.append(Vector2(coords[i],coords[i+1]))
	draw_colored_polygon(points,color)

func _disc(x: int, y: int, radius: float, color: Color) -> void:
	draw_circle(Vector2(x,y),radius,color,true,-1,true)

func _star(at: Vector2, radius: float, color: Color) -> void:
	var points := PackedVector2Array()
	for i in 8:
		points.append(at+Vector2.from_angle(PI*i/4)*(radius if i%2 == 0 else radius*.38))
	draw_colored_polygon(points,color)
