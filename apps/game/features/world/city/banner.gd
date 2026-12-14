extends Control

var texture: Texture2D

func _draw() -> void:
	if not texture or not size.x: return
	var original := texture.get_size()
	var scale_factor := maxf(size.x / original.x, size.y / original.y)
	var visible_part := size / scale_factor
	var crop := Rect2((original-visible_part)*Vector2(0.5, 0.21),visible_part)
	draw_texture_rect_region(texture,Rect2(Vector2.ZERO,size),crop)
