extends RefCounted

## 每条记录保存换位前后的归一化横坐标。窗口重排时只需按当前视口重新取景。
const SLOTS := {"left":0.0, "center":0.5, "right":1.0}

var members: Dictionary = {}
var explicit := false
var speaker := ""

func arrange(actors: Array) -> void:
	explicit = true
	var next := {}
	for actor: Dictionary in actors:
		var target := float(SLOTS[actor.position])
		var previous: Dictionary = members.get(actor.id, {})
		var origin := float(previous.get("x", target))
		var texture := load(actor.texture) as Texture2D
		var body := load(actor.portrait_base) as Texture2D if actor.has("portrait_base") else null
		if body and body.get_size() != texture.get_size():
			texture = body
			body = null
		var blend: float = actor.get("blend", 0.0)
		var old := previous.get("texture") as Texture2D
		var fading: bool = blend > 0.0 and old != texture and previous.get("illustration") == actor.illustration
		next[actor.id] = {
			"texture":texture, "body":body, "illustration":actor.illustration,
			"same_pose":previous.get("appearance") == actor.appearance,
			"previous":old if fading else null, "previous_body":previous.get("body") if fading else null,
			"blend":blend, "mix":0.0,
			"expression":actor.expression, "appearance":actor.appearance,
			"start":origin, "target":target, "x":origin, "seconds":actor.seconds
		}
	members = next

func advance(elapsed: float) -> void:
	for member: Dictionary in members.values():
		var progress := 1.0 if member.seconds == 0.0 else smoothstep(0.0, member.seconds, elapsed)
		member.x = lerpf(member.start, member.target, progress)
		if member.previous:
			member.mix = smoothstep(0.0, member.blend, elapsed)
			if member.mix >= 1.0:
				member.previous = null
				member.previous_body = null

func paint(surface: Control, camera: Vector2, offset: Vector2) -> void:
	# 主讲人最后绘制，交换站位时仍然能分辨发言者。
	for id in members:
		if id != speaker: _paint_actor(surface, members[id], camera, Vector2.ZERO, false)
	if members.has(speaker): _paint_actor(surface, members[speaker], camera, offset, true)

func _paint_actor(surface: Control, member: Dictionary, camera: Vector2, offset: Vector2, speaking: bool) -> void:
	var size := surface.size
	var x := float(member.x)
	var compact := members.size() > 1 and members.values().any(
		func(item: Dictionary) -> bool: return item.target == 0.5
	)
	var width := size.x * (0.32 if compact else 0.465)
	var center := lerpf(width / 2.0, size.x - width / 2.0, x)
	var focus := clampf(1.0 - absf(camera.x - x), 0.0, 1.0)
	var scale := lerpf(1.0, camera.y, focus)
	var tint := Color.WHITE if speaking else Color("b1c9df")
	if member.previous:
		# 同姿势只叠入新表情，避免两层同时半透明导致身体短暂透出背景。
		var old_alpha: float = 1.0 if member.illustration or member.same_pose else 1.0 - member.mix
		if member.previous_body:
			_paint_image(surface, member.previous_body, member, offset, speaking, center, width, scale, Color(tint, old_alpha))
		_paint_image(surface, member.previous, member, offset, speaking, center, width, scale, Color(tint, old_alpha))
		tint.a = member.mix
	if member.body:
		_paint_image(surface, member.body, member, offset, speaking, center, width, scale, tint)
	_paint_image(surface, member.texture, member, offset, speaking, center, width, scale, tint)

func _paint_image(surface: Control, image: Texture2D, member: Dictionary, offset: Vector2, speaking: bool,
		center: float, width: float, scale: float, tint: Color) -> void:
	var size := surface.size
	var tall := size.y > size.x * 1.05
	var source := image.get_size()
	if not member.illustration:
		var height := minf(size.y * 1.08, width * 2.35) * scale
		var extent := source * (height / source.y)
		surface.draw_texture_rect(image, Rect2(Vector2(center - extent.x / 2, size.y * 0.05) + offset, extent), false, tint)
		return

	# 横幅插画采用斜边分镜。竖屏降低画框高度，让两张脸都留在各自画框内。
	var top := size.y * (0.12 if tall else 0.0)
	var bottom := size.y * (0.805 if tall else 0.9)
	var slope := width * (0.055 if tall else 0.09)
	var left := center - width / 2.0
	var right := center + width / 2.0
	var frame := PackedVector2Array([Vector2(left + slope, top), Vector2(right + slope, top),
		Vector2(right - slope, bottom), Vector2(left - slope, bottom)])
	var zoom := maxf((width + 2 * slope + 40) / (source.x * 0.74), (bottom - top + 44) / source.y) * scale
	var face := Vector2(0.70, 0.255)
	var origin := Vector2(center, top + (bottom - top) * 0.31) - face * source * zoom
	origin.x = clampf(origin.x, right + slope - source.x * zoom + 20, left - slope - 20)
	origin.y = clampf(origin.y, bottom - source.y * zoom + 22, top - 22)
	var uv := PackedVector2Array()
	for point in frame: uv.append((point - origin - offset) / (source * zoom))
	surface.draw_colored_polygon(frame, tint, uv, image)
	frame.append(frame[0])
	surface.draw_polyline(frame, Color("133e5a"), 9.0, true)
	surface.draw_polyline(frame, Color("ffe292") if speaking else Color("add8e6"), 4.0, true)
