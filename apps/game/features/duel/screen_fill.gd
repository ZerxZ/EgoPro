extends ColorRect
## 只承载画面。牌桌、交互和文字仍按父级的安全区布局。

func _ready() -> void:
	mouse_filter = MOUSE_FILTER_IGNORE
	set_notify_transform(true)
	get_parent_control().resized.connect(_fit)
	get_viewport().size_changed.connect(_fit)
	_fit()

func _notification(what: int) -> void:
	# 横屏掉头时安全区可能只改变位置，Workspace 也可能只改变缩放。
	if what == NOTIFICATION_TRANSFORM_CHANGED and is_node_ready():
		_fit()

func _fit() -> void:
	var parent := get_parent_control()
	if not parent.size.x or not parent.size.y: return
	var bounds := parent.get_global_transform_with_canvas().affine_inverse() * get_viewport_rect()
	if not position.is_equal_approx(bounds.position): position = bounds.position
	if not size.is_equal_approx(bounds.size): size = bounds.size
	if material is ShaderMaterial:
		var offset := bounds.position / parent.size
		var span := bounds.size / parent.size
		material.set_shader_parameter("stage_uv",Vector4(offset.x,offset.y,span.x,span.y))
