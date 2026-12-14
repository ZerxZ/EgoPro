extends Control

func _ready() -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	resized.connect(queue_redraw)

func _draw() -> void:
	var r := size.x * 0.44
	var c := size * 0.5
	var ink := Color("a6eafa")
	draw_arc(c, r, 0, TAU, 96, ink, 2, true)
	draw_arc(c, r*0.79, 0, PI * 1.2, 60, ink, 1, true)
	for i in 12:
		var axis := Vector2.from_angle(PI*i/6.0)
		draw_line(c+axis*r*0.90,c+axis*r*1.10,ink,2,true)
	for j in 4:
		var axis := Vector2.from_angle(j*PI*0.5+0.32)
		var normal := axis.orthogonal()
		var tint := Color("ffe4a1") if j == 3 else ink
		draw_colored_polygon([c+axis*r*0.97,c+normal*r*0.15,c-normal*r*0.15],tint)
