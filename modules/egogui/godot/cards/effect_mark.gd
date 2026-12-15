extends Control

var _number: int
var _used: bool

func configure(number: int, used: bool, diameter: int) -> void:
	mouse_filter = MOUSE_FILTER_IGNORE
	size_flags_vertical = SIZE_SHRINK_BEGIN
	custom_minimum_size = Vector2.ONE*diameter
	_number = number
	_used = used
	queue_redraw()

func _draw() -> void:
	var r := size.x * 0.48
	var mid := Vector2(size.x/2.0,size.y/2.0)
	var ink := Color("092138")
	draw_circle(mid,r,Color("ffcf56") if _used else Color("9bdefb"),true,-1,true)
	if _used:
		draw_polyline([mid+Vector2(-0.54,0)*r,mid+Vector2(-0.14,0.42)*r,
			mid+Vector2(0.55,-0.41)*r],ink,r*0.21,true)
		return
	var font: Font = get_tree().root.get_meta("card_emphasis",get_theme_default_font())
	var px := roundi(r*1.52)
	var y := mid.y+(font.get_ascent(px)-font.get_descent(px))*0.5
	draw_string(font,Vector2(0,y),str(_number),HORIZONTAL_ALIGNMENT_CENTER,size.x,px,ink)
