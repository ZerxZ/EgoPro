extends Control

const Palette := preload("res://generated/egogui/palette.gd")

var _image: Texture2D
var _screen := ""
var _last: Texture2D
var _mix := 1.0
var _transition: Tween

func show_scene(path: String, screen: String) -> void:
	_screen = screen
	var next := load(path) as Texture2D
	if _image != next:
		_last = _image
		_image = next
		if _transition:
			_transition.kill()
		if get_tree().root.get_meta("reduce_motion",false): _last = null
		if _last:
			_transition = create_tween()
			_transition.tween_method(_fade, 0.0, 1.0, 0.23)
			_transition.tween_callback(func(): _last = null)
	queue_redraw()

func _fade(value: float) -> void:
	_mix = value
	queue_redraw()

func _paint(image: Texture2D, opacity: float) -> void:
	var dims := image.get_size()
	var factor := maxf(size.x / dims.x, size.y / dims.y)
	var bias := Vector2(0.69, 0.22) if _screen == "dialogue" else Vector2(0.58, 0.55)
	draw_texture_rect(image, Rect2((size - dims * factor) * bias, dims * factor), false, Color(1, 1, 1, opacity))

func _draw() -> void:
	if not _image: return
	if _last: _paint(_last, 1.0)
	_paint(_image, _mix if _last else 1.0)
	var night := Palette.night()
	var clear := Color(night,0)
	var a := Color(night, 0.87)
	if _screen == "home":
		draw_polygon([Vector2(0,size.y*0.68),Vector2(size.x,size.y*0.68),size,Vector2(0,size.y)],[clear,clear,Color(night,0.56),Color(night,0.56)])
	elif _screen == "singles":
		draw_rect(Rect2(Vector2.ZERO,size),Color(night,0.07))
	elif _screen == "title":
		draw_rect(Rect2(Vector2.ZERO,size),Color(night,0.13))
	elif _screen == "dialogue":
		draw_polygon([Vector2(0,size.y*0.52),Vector2(size.x,size.y*0.52),size,Vector2(0,size.y)],[clear,clear,a,a])
	else:
		draw_rect(Rect2(Vector2.ZERO,size),Color(night,0.30 if _screen == "city" else 0.50))
