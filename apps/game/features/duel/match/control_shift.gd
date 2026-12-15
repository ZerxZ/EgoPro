extends Control
## 真人演出只显示事件记录的卡面。双方同时交换时，先落地的卡保留到权威盘面到达。
signal inspect(card: Dictionary)
const Grid := preload("geometry.gd")
const Face := preload("res://generated/egogui/cards/card_face.gd")
const Passage := preload("control_shift.gdshader")
const CARD := Vector2(150,210)
var _light := ShaderMaterial.new()
var _path := ColorRect.new()
var _field: Control
var _moving: Control
var _to := ""
var _from := ""
var _landed := {}
var _defense := false

# 已经按移动消息飞入的卡不再触发一次召唤演出或新的上场记录。
static func arrived(frame: Dictionary, side: String, zone: String, entry: Dictionary) -> bool:
	for cue in frame.get("cues",[]):
		if cue.kind!="control" or cue.destination_side!=side or cue.destination!=zone or cue.target_slot!=entry.slot: continue
		if cue.card and not entry.hidden and cue.card.id==entry.card.get("id"): return true
	return false

func setup(field: Control) -> void:
	_field = field
	mouse_filter = MOUSE_FILTER_IGNORE
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_light.shader = Passage
	_path.material = _light
	_path.mouse_filter = MOUSE_FILTER_IGNORE
	add_child(_path)
	_path.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	hide()

func begin(cue: Dictionary, source: String) -> void:
	_from = source
	_to = Grid.key(cue.destination_side,cue.destination,cue.target_slot)
	_defense = cue.target_defending
	# 交换时第二张卡仍在原格。格子里的原卡优先于刚飞进该格的临时投影。
	if not _field.has_card(_from): remove_landed(_from)
	_field.lift_card(_from)
	if cue.card.is_empty():
		var back := TextureRect.new()
		back.texture = _field.sleeve
		back.mouse_filter = MOUSE_FILTER_IGNORE
		back.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		_moving = back
	else:
		var face := Face.new()
		face.style_override = Face.showcase_style(get_tree().root)
		face.mouse_filter = MOUSE_FILTER_IGNORE
		face.setup(cue.card,true)
		var open := Button.new()
		open.name = "TransferCard"
		open.flat = true
		open.accessibility_name = cue.card.name
		open.mouse_default_cursor_shape = CURSOR_POINTING_HAND
		open.pressed.connect(inspect.emit.bind(cue.card))
		open.add_child(face)
		face.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
		_moving = open
	add_child(_moving)
	_moving.size = CARD
	_moving.pivot_offset = CARD*.5
	_light.set_shader_parameter("to_ally",cue.destination_side=="A")
	_path.show()
	show()

func sample(t: float) -> void:
	var rects: Dictionary = _field.grid.rects
	for key in _landed:
		var face: Control = _landed[key]
		face.visible = rects.has(key) and not _field.has_card(key)
		if face.visible: _place(face,rects[key])
	if not _moving: return
	_moving.visible = rects.has(_from) and rects.has(_to)
	_path.visible = _moving.visible
	if not _moving.visible: return
	var first: Rect2 = rects[_from]
	var last: Rect2 = rects[_to]
	var unit := maxf(first.size.y,last.size.y)
	var start := _field.position+first.get_center()
	var end := _field.position+last.get_center()
	var travel := smoothstep(.16,.88,t)
	var rise := sin(PI*smoothstep(.03,.94,t))
	var focus := start.lerp(end,travel)
	var height := lerpf(unit*.83,clampf(unit*1.72,146.,235.),rise)
	_moving.position = focus-_moving.pivot_offset
	_moving.scale = Vector2.ONE*height/CARD.y
	_moving.rotation = (.5*PI if _defense else .0)*(1.-smoothstep(.0,.32,rise)) + .065*sin(travel*TAU)
	_light.set_shader_parameter("origin",start)
	_light.set_shader_parameter("destination",end)
	_light.set_shader_parameter("extent",size)
	_light.set_shader_parameter("unit",unit)
	_light.set_shader_parameter("t",t)

func _place(face: Control, cell: Rect2) -> void:
	face.position = _field.position+cell.get_center()-face.pivot_offset
	face.scale = Vector2.ONE*cell.size.y*.83/CARD.y

func land() -> void:
	if not _moving: return
	remove_landed(_to)
	_landed[_to] = _moving
	_moving.mouse_filter = MOUSE_FILTER_IGNORE
	_moving.focus_mode = FOCUS_NONE
	_moving.name = "Landed"+str(_moving.get_instance_id())
	_moving.rotation = PI*.5 if _defense else .0
	_moving = null
	_path.hide()
	sample(1.)

func remove_landed(key: String) -> void:
	if not _landed.has(key): return
	_landed[key].hide()
	_landed[key].queue_free()
	_landed.erase(key)

func finish() -> void:
	land()
	for key in _landed.keys(): remove_landed(key)
	hide()
