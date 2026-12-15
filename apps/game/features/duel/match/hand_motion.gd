extends Control
## 外层是扇面上的固定命中格，只有内部卡面和卡背参与飞行。
const Face := preload("res://generated/egogui/cards/card_face.gd")
const Stack := preload("deck_stack.gd")
const FLIGHT := 0.62
const INTERVAL := 0.145
const SLIDE := 0.30

var visual := Control.new()
var face := Face.new()
var _back := TextureRect.new()
var _start := Vector2.INF
var _angle := 0.0
var _elapsed := 0.0
var _duration := 0.0
var _dealing := false
var _used: TextureRect

func set_used(enabled: bool) -> void:
	if enabled and not _used:
		_used = TextureRect.new()
		_used.mouse_filter = MOUSE_FILTER_IGNORE
		_used.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		_used.texture = preload("choice_mark.svg")
		face.add_child(_used)
		_used.set_anchors_preset(PRESET_CENTER_LEFT)
		_used.offset_left = 4
		_used.offset_top = -16
		_used.size = Vector2(32,32)
	if _used: _used.visible = enabled

func setup(card: Dictionary) -> void:
	mouse_filter = MOUSE_FILTER_IGNORE
	visual.mouse_filter = MOUSE_FILTER_IGNORE
	add_child(visual)
	visual.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	visual.add_child(face)
	face.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	face.compact_border = 4
	face.setup(card,true)
	_back.mouse_filter = MOUSE_FILTER_IGNORE
	_back.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_back.texture_filter = TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	visual.add_child(_back)
	_back.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_back.hide()

func remember() -> void:
	if _dealing: return
	_start = position+pivot_offset+visual.position.rotated(rotation)
	_angle = rotation+visual.rotation

func pass_hand(center: float) -> void:
	# 换席时接过已有的手牌，一起展开。真正的新抽牌仍从卡组逐张飞入。
	_start = Vector2(lerpf(center,position.x+pivot_offset.x,.52),position.y+pivot_offset.y+size.y*.65)
	_angle = rotation*.35

func arrange(deck: Vector2, sleeve: Texture2D, flat: bool, delay: float) -> float:
	if not visible or size.y <= 0.0:
		finish()
		return delay
	visual.pivot_offset = pivot_offset
	# 连续到达的抽牌帧沿用上一张的时钟，不让已翻面的卡重新飞出。
	if _start == Vector2.INF:
		_start = deck
		_angle = 0.0 if flat else -Stack.TILT
		_back.texture = sleeve
		_dealing = true
		_elapsed = -delay
		_duration = FLIGHT
	elif not _dealing:
		if _start.is_equal_approx(position+pivot_offset) and is_equal_approx(_angle,rotation):
			finish()
			return delay
		_elapsed = 0.0
		_duration = SLIDE
	advance(0.0)
	return maxf(delay,INTERVAL-_elapsed) if _dealing else delay

func remaining() -> float:
	return maxf(0.0,_duration-_elapsed)

func advance(delta: float) -> void:
	if _duration <= 0.0: return
	_elapsed += delta
	if _elapsed >= _duration:
		finish()
		return
	visual.visible = _elapsed >= 0.0
	if not visual.visible: return
	var t := _elapsed/_duration
	var u := 1.0-pow(1.0-t,2.1) if _dealing else smoothstep(0.0,1.0,t)
	var lift := sin(PI*t)
	var target := position+pivot_offset
	var center := _start.lerp(target,u)+Vector2.UP*lift*(size.y*0.68 if _dealing else 4.0)
	visual.position = (center-target).rotated(-rotation)
	visual.rotation = lerp_angle(_angle,rotation,u)-rotation
	if not _dealing: return
	visual.z_index = 1
	var flip := smoothstep(0.20,0.68,t) if _back.texture else 1.0
	_back.visible = flip < 0.5
	face.visible = not _back.visible
	var zoom := lerpf(0.59,1.0,u)+0.16*lift
	visual.scale = Vector2(maxf(0.035,absf(cos(PI*flip))),1.0)*zoom

func finish() -> void:
	_dealing = false
	_duration = 0.0
	_elapsed = 0.0
	visual.position = Vector2.ZERO
	visual.rotation = 0.0
	visual.scale = Vector2.ONE
	visual.z_index = 0
	visual.show()
	face.show()
	_back.hide()
