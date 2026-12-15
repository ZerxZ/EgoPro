extends AspectRatioContainer

## 卡位、拖动影像和左侧检视器使用同一静态卡面。空隙属于命中区，不拉伸卡图。
const CardFace = preload("res://generated/egogui/cards/card_face.gd")
const Sheet = preload("res://generated/egogui/cards/card_sheet.gd")

var face := CardFace.new()

func _init() -> void:
	mouse_filter = MOUSE_FILTER_IGNORE
	ratio = Sheet.SIZE.x/Sheet.SIZE.y
	stretch_mode = STRETCH_FIT
	face.compact_border = 4.5
	face.min_caption_width = 90
	add_child(face)

func setup(card: Dictionary) -> void:
	face.setup(card,true)

func image_rect() -> Rect2:
	return Rect2(position+face.position,face.size)
