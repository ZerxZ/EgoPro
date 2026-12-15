extends Control
## 按收件顺序播放上次桌面到本次快照之间的公开事件。下一条询问保持封闭，直到整个批次播完。
const UI := preload("chrome.gd")
const Grid := preload("geometry.gd")
const CutIn := preload("effect_cut_in.gd")
const Speech := preload("../speech/rival_strip.gd")
const Impact := preload("impact.gdshader")
const DURATIONS := {"draw":1.65,"activate":1.95,"target":0.86,"destroy":1.02,"depart":0.72,"attack":0.95,"control":1.52,
	"resolve":1.24,"disabled":1.45,"negated":1.45,"cost":0.77,"damage":0.87,"recover":0.79}

var _cut := CutIn.new()
var _chain := preload("chain_stage.gd").new()
var _transfer := preload("control_shift.gd").new()
var _speech := Speech.new()
var strip := preload("cue_strip.gd").new()
var paused := false
var _turn := 0
var _shade := ColorRect.new()
var _light := ShaderMaterial.new()
var _caption := UI.Style.label("",23,Color.WHITE)
var _ink := UI.strip(UI.LIGHT)
var _field: Control
var _score: Control
var _log: RefCounted
var _steps: Array = []
var _cursor := 0
var _stop_at := 0.54
var _removed := false
var _key := ""
var cue := {}
var progress := 0.0
var _held := -1
var _pressed_at := 0

func setup(field: Control, score: Control, journal: RefCounted) -> void:
	_field = field
	_score = score
	_log = journal
	hide()
	z_index = 2
	mouse_filter = MOUSE_FILTER_STOP
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	add_child(_transfer)
	_transfer.setup(field)
	_transfer.inspect.connect(strip.inspect.emit)
	_light.shader = Impact
	_shade.material = _light
	_shade.mouse_filter = MOUSE_FILTER_IGNORE
	add_child(_shade)
	_shade.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	add_child(_cut)
	_cut.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_caption.add_theme_font_override("font",get_tree().root.get_meta("card_heading"))
	_caption.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_caption.mouse_filter = MOUSE_FILTER_IGNORE
	_caption.add_theme_stylebox_override("normal",_ink)
	_caption.clip_text = true
	_caption.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	add_child(_caption)
	add_child(_chain)
	_chain.inspect.connect(strip.inspect.emit)
	_speech.z_index = 2
	add_child(_speech)
	add_child(strip)
	strip.setup(journal.words)
	strip.toggle.connect(toggle_pause)
	strip.step.connect(step_once)

func _has_point(point: Vector2) -> bool:
	# 四角的离场、倍率、战报等仍然可用。
	return Rect2(_field.position,_field.size).has_point(point)

func _gui_input(event: InputEvent) -> void:
	if event is InputEventScreenTouch or (event is InputEventMouseButton and event.button_index==MOUSE_BUTTON_LEFT):
		var pointer: int = event.index if event is InputEventScreenTouch else -2
		if event.pressed and _held==-1:
			_held = pointer
			_pressed_at = Time.get_ticks_msec()
		elif not event.pressed and pointer==_held:
			_held = -1
			if not event.canceled and Time.get_ticks_msec()-_pressed_at < 260: skip()
		accept_event()

func _notification(what: int) -> void:
	if what==NOTIFICATION_APPLICATION_FOCUS_OUT: _held = -1

func layout_changed(dim: Vector2, timing: Rect2) -> void:
	strip.dock(dim,timing)
	if visible and cue: _sample()

func draw_phase(frame: Dictionary) -> bool:
	return play([{"kind":"draw","speech":frame.draw_line,"turn":frame.turn,"side":frame.team,"handoff":frame.has("handoff")}])

func play(steps: Array, turn := 0) -> bool:
	if not steps or get_tree().root.get_meta("reduce_motion",false): return false
	_steps = steps
	_cursor = 0
	_turn = turn
	show()
	_begin()
	return true

func history() -> Array[Dictionary]:
	# 正式战报在整批播放后结转，中途查阅只追加已经看到的部分。
	if not visible or cue.kind=="draw": return _log.entries
	var entries: Array[Dictionary] = _log.entries.duplicate()
	for i in range(_cursor+1):
		entries.append(_log.event(_steps[i],_turn))
	return entries

func _begin() -> void:
	cue = _steps[_cursor]
	progress = 0.0
	_stop_at = 0.54
	_removed = false
	strip.present(cue,_log.event(cue,_turn).card if cue.kind=="activate" else {})
	strip.sample(0.0)
	if cue.kind=="draw":
		_shade.hide()
		_caption.hide()
		var phase: String = "" if cue.handoff else _log.words["duel.line.phase"].format(cue)
		_speech.begin(cue.speech,Speech.Stage.HANDOFF if cue.handoff else Speech.Stage.TURN,phase,cue.side=="B")
		return
	_key = Grid.key(cue.side,cue.zone,cue.slot)
	_shade.visible = cue.kind in ["target","destroy","depart","attack"] or cue.amount>0
	_caption.visible = cue.kind!="activate"
	if cue.kind in ["resolve","disabled","negated"] and _chain.begin(cue,strip.window(cue.resolving),_log.words):
		_caption.hide()
		return
	if cue.kind=="control":
		_transfer.begin(cue,_key)
		var ally: bool = cue.destination_side=="A"
		var receiver: String = _log.words["duel.you" if ally else "duel.enemy"]
		_caption.text = _log.words["duel.cue.control_to"].format({"side":receiver})
		_ink.border_color = UI.LIGHT if ally else UI.PINK
		_caption.add_theme_color_override("font_color",_ink.border_color)
		_caption.add_theme_font_size_override("font_size",26)
	elif cue.kind=="activate":
		_cut.begin(cue,_log.words)
		if cue.get("speech",{}): _speech.begin(cue.speech,Speech.Stage.EFFECT,"",cue.side=="B")
	else:
		var color := UI.LIGHT
		match cue.kind:
			"damage","destroy","attack","disabled","negated": color = Color("ff715b")
			"cost","target": color = UI.GOLD
			"recover": color = Color("67ffc2")
		_ink.border_color = color
		_light.set_shader_parameter("tint",color)
		_light.set_shader_parameter("mode",{"target":0,"destroy":1,"depart":2,"attack":3}.get(cue.kind,4))
		_caption.text = _log.describe(cue)
		_caption.add_theme_color_override("font_color",color.lightened(0.35))
		_caption.add_theme_font_size_override("font_size",30 if cue.amount else 22)
		if cue.amount:
			_score.change_life(cue.side,cue.amount if cue.kind=="recover" else -cue.amount)
		if cue.kind in ["attack","destroy","depart"]: _field.flash_source(_key)
	_sample()

func advance(seconds: float) -> void:
	if not visible or _held!=-1: return
	if get_tree().root.get_meta("reduce_motion",false):
		resume()
		_end()
		return
	# 逐步时仍播放入场，停在卡文、目标和移动轨迹都已显现的画面。
	if paused and progress>=_stop_at: return
	progress = minf(_stop_at if paused else 1.0,progress+seconds/DURATIONS[cue.kind])
	_sample()
	if progress>=1.0: skip()

func toggle_pause() -> void:
	if not visible: return
	if paused:
		resume()
		return
	paused = true
	strip.set_paused(true)
	# 手动暂停立即定住，避开入场和淡出时不可读的几帧。下一步自动停在中景。
	_stop_at = clampf(progress,0.28,0.8)
	progress = _stop_at
	_sample()

func resume() -> void:
	if not paused: return
	paused = false
	strip.set_paused(false)

func step_once() -> void:
	if not visible: return
	if not paused: toggle_pause()
	skip()

func _departure() -> void:
	if not _removed and cue.kind in ["destroy","depart"]:
		_removed = true
		_transfer.remove_landed(_key)
		_field.conceal_departure(_key,cue.card)

func skip() -> void:
	if not visible: return
	_held = -1
	_departure()
	if cue.kind=="control": _transfer.land()
	_chain.finish()
	_cursor += 1
	if _cursor>=_steps.size(): _end()
	else:
		_cut.finish()
		_speech.finish()
		_begin()

func _end() -> void:
	if _chain.visible: _chain.finish()
	if _transfer.visible: _transfer.finish()
	_cut.finish()
	_speech.finish()
	hide()
	_steps = []
	cue = {}

func _sample() -> void:
	strip.sample(progress)
	if _transfer.visible: _transfer.sample(progress)
	if _speech.visible: _speech.animate(progress)
	if cue.kind=="draw": return
	if _chain.visible:
		_chain.sample(progress)
		return
	if cue.kind=="activate":
		_cut.animate(progress)
		return
	if progress>0.38: _departure()
	var rects: Dictionary = _field.grid.rects
	var area: Rect2 = rects.get(_key,Rect2())
	var source := _field.position+area.get_center()
	var dest := source
	var direction := 1.0 if cue.side=="A" else -1.0
	if cue.kind=="attack":
		var other := "B" if cue.side=="A" else "A"
		var target := Grid.key(other,"MonsterZone",cue.target_slot)
		dest = _field.position+rects[target].get_center() if rects.has(target) else Vector2(size.x/2,size.y*(0.1 if direction>0 else 0.9))
	elif cue.amount:
		source = Vector2(size.x/2,size.y if direction>0 else 0.0)
	elif cue.destination and cue.kind!="control":
		var owner: String = cue.destination_side if cue.destination_side else cue.side
		var pile := Grid.key(owner,cue.destination,0)
		if rects.has(pile): dest = _field.position+rects[pile].get_center()
		elif cue.destination=="Hand": dest = size*Vector2(.5,.91 if owner=="A" else .09)
	_light.set_shader_parameter("origin",source)
	_light.set_shader_parameter("destination",dest)
	_light.set_shader_parameter("extent",size)
	_light.set_shader_parameter("unit",maxf(1.0,area.size.y))
	_light.set_shader_parameter("t",progress)
	var top := 0.18 if source.y>size.y*0.5 else 0.77
	if cue.amount: top = 0.70 if direction>0 else 0.24
	elif cue.kind=="control": top = 0.15
	elif cue.kind in ["attack","resolve","negated","disabled"]: top = 0.21
	var font := _caption.get_theme_font("font")
	var width := font.get_string_size(_caption.text,HORIZONTAL_ALIGNMENT_LEFT,-1,_caption.get_theme_font_size("font_size")).x+92
	_caption.size = Vector2(minf(width,size.x*0.84),62 if cue.amount else 52)
	var y := (1.-smoothstep(.0,.24,progress))*28.0
	_caption.position = size*Vector2(.5,top)-_caption.size*.5+Vector2(0,y)
	_caption.modulate.a = smoothstep(.0,.13,progress)*(1.-smoothstep(.82,1.,progress))
