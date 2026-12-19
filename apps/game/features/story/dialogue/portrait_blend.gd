extends RefCounted

## 两张独立绘制的整幅立绘，衣摆和手的位置可能不同。交叠时先淡入新图，
## 随后淡出旧图，避免旧轮廓留到最后一帧，也不让身体中间大面积透出背景。
static func opacity(progress: float) -> float:
	return clampf(progress / .72, 0.0, 1.0)

static func show(actor: TextureRect, previous: Texture2D) -> Tween:
	var last := actor.get_node_or_null("PreviousPortrait")
	if last:
		actor.remove_child(last)
		last.queue_free()
	actor.self_modulate.a = 1.0
	if not previous or actor.texture == previous or actor.get_tree().root.get_meta("reduce_motion", false):
		return null
	var overlay := TextureRect.new()
	overlay.name = "PreviousPortrait"
	overlay.texture = previous
	overlay.expand_mode = actor.expand_mode
	overlay.stretch_mode = actor.stretch_mode
	overlay.mouse_filter = Control.MOUSE_FILTER_IGNORE
	actor.add_child(overlay)
	overlay.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	actor.self_modulate.a = 0.0
	var tween := overlay.create_tween().set_trans(Tween.TRANS_SINE).set_ease(Tween.EASE_IN_OUT)
	tween.tween_method(func(t: float) -> void:
		actor.self_modulate.a = opacity(t)
		overlay.self_modulate.a = opacity(1.0 - t)
	, 0.0, 1.0, .16)
	tween.tween_callback(overlay.queue_free)
	return tween
