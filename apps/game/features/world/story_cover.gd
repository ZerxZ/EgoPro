extends TextureRect
## 档案页和练习桌共享异步封面。缺图保留底图，离开页面后不再持有请求。
const CardTexture := preload("res://generated/egogui/cards/card_texture.gd")
const LocalPrint := preload("res://generated/egogui/cards/local_print.gd")
var _request: CardTexture.Request

func attach(parent: Control, card: Dictionary) -> void:
	name = "StoryCover"
	mouse_filter = MOUSE_FILTER_IGNORE
	expand_mode = EXPAND_IGNORE_SIZE
	texture_filter = TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	parent.add_child(self)
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_request = card.read_art.call(false)
	_show_cover(card)
	if _request.pending: _request.finished.connect(_show_cover.bind(card), CONNECT_ONE_SHOT)

func _show_cover(card: Dictionary) -> void:
	if not _request.texture: return
	texture = LocalPrint.illustration(_request.texture,card)
	# 独立竖幅保留完整构图，印刷卡只展示画窗。
	if float(texture.get_width()) / texture.get_height() < 0.8:
		stretch_mode = STRETCH_KEEP_ASPECT_CENTERED
	elif get_parent() is TextureRect:
		stretch_mode = STRETCH_KEEP_ASPECT_COVERED
	else:
		# 城市横幅采用偏上取景，避免居中裁切掉角色的脸。
		get_parent().texture = texture
		get_parent().queue_redraw()
		hide()
