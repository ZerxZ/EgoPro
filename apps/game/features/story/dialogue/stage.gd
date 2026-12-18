extends Control

## 一页持有一条演出轨。换拍时提交旧轨的目标背景，重置瞬时偏移。
var _scenery := Control.new()
var _focus := ShaderMaterial.new()
var _background: Texture2D
var _previous: Texture2D
var _actor: Texture2D
var _opacity := 1.0
var _transition := "cut"
const Backdrop := preload("res://features/story/dialogue/stage_backdrop.gd")
var _animation: Tween
var _portrait_fade: Tween
var _cast := preload("res://features/story/dialogue/stage_cast.gd").new()
var _pending: Array = []
var _camera := Vector2(0.5, 1.0)
var _from_camera := _camera
var offset := Vector2.ZERO

func setup(model: Dictionary) -> void:
	mouse_filter = MOUSE_FILTER_IGNORE
	_scenery.name = "Scenery"
	_scenery.show_behind_parent = true
	_scenery.mouse_filter = MOUSE_FILTER_IGNORE
	add_child(_scenery)
	_scenery.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_scenery.draw.connect(_paint_scene)
	_scenery.resized.connect(_scenery.queue_redraw)
	_focus.shader = preload("portrait_focus.gdshader")
	_scenery.material = _focus if model.has("portrait") else null
	resized.connect(func() -> void: _move(offset))
	_cast.speaker = model.get("speaker_id", "")
	if model.has("camera"): _camera = _shot(model.camera)
	if model.has("stage_cast"):
		_cast.arrange(model.stage_cast)
		_cast.advance(INF)
		_scenery.material = null if _cast.members.is_empty() else _focus
	if model.has("stage_actor"): _actor = load(model.stage_actor)
	if model.has("stage_background"): _set_scene(model.stage_background, 0.0)

func suspend(paused: bool) -> void:
	for tween: Tween in [_animation,_portrait_fade]:
		if not tween or not tween.is_valid(): continue
		if paused: tween.pause()
		else: tween.play()

func blend_portrait(actor: TextureRect, previous: Texture2D) -> void:
	if get_tree().root.get_meta("reduce_motion", false): return
	var overlay := TextureRect.new()
	overlay.texture = previous
	overlay.expand_mode = actor.expand_mode
	overlay.stretch_mode = actor.stretch_mode
	overlay.mouse_filter = MOUSE_FILTER_IGNORE
	actor.add_child(overlay)
	overlay.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_portrait_fade = create_tween().set_trans(Tween.TRANS_SINE).set_ease(Tween.EASE_IN_OUT)
	_portrait_fade.tween_property(overlay,"modulate:a",0.0,0.16)
	_portrait_fade.tween_callback(overlay.queue_free)

func present(groups: Array) -> void:
	if _animation and _animation.is_valid(): _animation.kill()
	# 快速翻页也要落到本拍目标，不能把未完成的动作留到下一拍。
	for group: Dictionary in _pending: _finish(group)
	_pending = []
	_move(Vector2.ZERO)
	if groups.is_empty(): return
	if get_tree().root.get_meta("reduce_motion", false):
		for group: Dictionary in groups: _finish(group)
		return
	_pending = groups.duplicate()
	_animation = create_tween()
	for group: Dictionary in groups:
		var duration := maxf(group.get("fade", 0.0), group.get("seconds", 0.0))
		if group.has("camera"): duration = maxf(duration, group.camera.seconds)
		for actor: Dictionary in group.get("cast", []):
			duration = maxf(duration, maxf(actor.seconds, actor.get("blend", 0.0)))
		if duration > 0.0:
			_animation.tween_callback(_begin.bind(group))
			_animation.tween_method(_sample.bind(group), 0.0, duration, duration)
		else:
			_animation.tween_callback(_finish.bind(group))
		_animation.tween_callback(_completed)

func _completed() -> void:
	_pending.pop_front()
	_move(Vector2.ZERO)

func _begin(group: Dictionary) -> void:
	_from_camera = _camera
	if group.has("background"): _set_scene(group.background, group.fade, group.get("transition", "fade"))
	if group.has("cast"):
		_cast.arrange(group.cast)
		_scenery.material = null if _cast.members.is_empty() else _focus
		var portrait := get_node_or_null("Actor") as TextureRect
		if portrait: portrait.hide()

func _finish(group: Dictionary) -> void:
	_begin(group)
	_sample(INF, group)

func _shot(camera: Dictionary) -> Vector2:
	return Vector2(_cast.SLOTS[camera.anchor], camera.zoom)

func _amount(elapsed: float, duration: float) -> float:
	return 1.0 if duration <= 0.0 else smoothstep(0.0, duration, elapsed)

func _sample(elapsed: float, group: Dictionary) -> void:
	if group.has("background"): _blend(_amount(elapsed, group.fade))
	if group.has("camera"):
		_camera = _from_camera.lerp(_shot(group.camera), _amount(elapsed, group.camera.seconds))
	if group.has("cast"): _cast.advance(elapsed)
	if group.has("motion"): _motion(_amount(elapsed, group.seconds), group.motion)
	_scenery.queue_redraw()
	queue_redraw()

func _set_scene(path: String, fade: float, transition := "cut") -> void:
	_transition = transition
	_previous = _background if fade > 0.0 else null
	_background = load(path)
	_blend(0.0 if fade > 0.0 else 1.0)

func _blend(value: float) -> void:
	_opacity = value
	if value >= 1.0: _previous = null
	_scenery.queue_redraw()
	queue_redraw()

func _motion(progress: float, preset: String) -> void:
	var wave := sin(PI * progress)
	_move(Vector2(0, 16 * wave) if preset == "nod" else Vector2(18 * wave * sin(TAU * progress), 0))

func _move(value: Vector2) -> void:
	offset = value
	var actor := get_node_or_null("Actor") as TextureRect
	if actor: place_portrait(actor)
	queue_redraw()

func place_portrait(actor: TextureRect) -> void:
	var height := minf(size.y*1.14,size.x*1.34)
	actor.size = Vector2(size.x,height)
	actor.position = Vector2(0,maxf(size.y*.06,size.y*1.015-height)) + offset

func _paint_scene() -> void:
	if _background and _scenery.size.x > 0 and _scenery.size.y > 0:
		Backdrop.paint(_scenery, _previous, _background, _camera, _transition, _opacity)

func _draw() -> void:
	if size.x <= 0 or size.y <= 0: return
	if _cast.explicit:
		_cast.paint(self, _camera, offset)
		return
	if not _actor: return
	# 宿敌原画为整幅横图，人物位于右侧。斜切取景，竖屏时给人物更多空间。
	var tall := size.y > size.x * 1.05
	var top := Vector2(size.x * (0.32 if tall else 0.54), 0)
	var bottom := Vector2(top.x - size.x * 0.14, size.y)
	var frame := PackedVector2Array([top, Vector2(size.x, 0), size, bottom])
	var source := _actor.get_size()
	var zoom := maxf((size.x - bottom.x + 48) / (source.x * 0.70), (size.y + 48) / source.y)
	var base_zoom := zoom
	zoom *= lerpf(1.0, _camera.y, _camera.x)
	# 竖屏按脸部中心取景。贴齐原图右边会把眼睛裁到斜线外。
	var focus := size.x * (0.63 if tall else 0.75)
	var left := clampf(focus - 0.70 * source.x * zoom, size.x - source.x * zoom + 24, bottom.x - 24)
	var origin := Vector2(left, -20 - (zoom - base_zoom) * source.y * 0.25) + offset
	var uv := PackedVector2Array()
	for point in frame: uv.append((point - origin) / (source * zoom))
	draw_colored_polygon(frame, Color.WHITE, uv, _actor)
	draw_line(top, bottom, Color("133e5a"), 10.0, true)
	draw_line(top, bottom, Color("add8e6"), 5.0, true)
