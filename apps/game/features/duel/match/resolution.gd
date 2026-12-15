extends Control
## 按收件顺序播放上次桌面到本次快照之间的公开事件。下一条询问保持封闭，直到整个批次播完。
signal cue_started

const Clock := preload("strike_clock.gd")
const UI := preload("chrome.gd")
const Grid := preload("geometry.gd")
const CutIn := preload("effect_cut_in.gd")
const Speech := preload("../speech/rival_strip.gd")
const Impact := preload("cue_impact.gd")
# 每行分别是正常和快速播放的时长。快速只给需辨认的时刻多留一点，观战 4× 用于赶进度。
const DURATIONS := {
	"draw":Vector2(1.65,.825), "activate":Vector2(2.38,1.42), "target":Vector2(1.02,.65),
	"destroy":Vector2(1.17,.73), "depart":Vector2(.86,.47), "attack":Vector2(.68,.4),
	"strike":Vector2(Clock.LENGTH,.5),
	"control":Vector2(1.52,.79), "resolve":Vector2(1.60,.95), "disabled":Vector2(1.68,1.0),
	"negated":Vector2(1.68,1.0), "cost":Vector2(.82,.48), "damage":Vector2(.95,.58), "recover":Vector2(.93,.55)
}

var _cut := CutIn.new()
var _chain := preload("chain_stage.gd").new()
var _transfer := preload("control_shift.gd").new()
var _speech := Speech.new()
var strip := preload("cue_strip.gd").new()
var paused := false
var _turn := 0
var _impact := Impact.new()
var _audio := preload("../audio/battle_audio.gd").new()
var _caption := UI.Style.label("",23,Color.WHITE)
var _ink := UI.strip(UI.LIGHT)
var _field: Control
var _score: Control
var _log: RefCounted
var _steps: Array = []
var _cursor := 0
var _stop_at := 0.54
var _removed := false
var _life_changed := false
var _duration := Vector2.ONE
var _key := ""
var cue := {}
var progress := 0.0
var _held := -1
var _pressed_at := 0

func setup(field: Control, score: Control, journal: RefCounted) -> void:
	_field = field
	_field.camera_moved.connect(_reproject)
	_score = score
	_log = journal
	hide()
	z_index = 2
	mouse_filter = MOUSE_FILTER_STOP
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	add_child(_audio)
	add_child(_transfer)
	_transfer.setup(field)
	_transfer.inspect.connect(strip.inspect.emit)
	add_child(_impact)
	_impact.setup(field,score,_log.words)
	add_child(_cut)
	_cut.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_caption.add_theme_font_override("font",get_tree().root.get_meta("card_heading"))
	_caption.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_caption.mouse_filter = MOUSE_FILTER_IGNORE
	_caption.add_theme_stylebox_override("normal",_ink)
	_caption.clip_text = true
	_caption.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_caption.max_lines_visible = 2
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
	_reproject()

func _reproject() -> void:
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

func reset() -> void:
	# 场次作废直接清理，不能补发上一局未播的离场或 LP 变化。
	_audio.reset()
	_end()
	strip.reset()
	paused = false
	_held = -1
	_pressed_at = 0
	_cursor = 0
	_turn = 0
	progress = 0.
	_stop_at = .54
	_removed = false
	_life_changed = false
	_key = ""

func history() -> Array[Dictionary]:
	# 正式战报在整批播放后结转，中途查阅只追加已经看到的部分。
	if not visible or cue.kind=="draw": return _log.entries
	var entries: Array[Dictionary] = _log.entries.duplicate()
	for i in range(_cursor+1):
		entries.append(_log.event(_steps[i],_turn))
	return entries

func _begin() -> void:
	cue = _steps[_cursor]
	cue_started.emit()
	progress = 0.0
	_stop_at = 0.54
	_removed = false
	_life_changed = false
	_duration = DURATIONS[cue.kind]
	var depleted: bool = cue.kind=="damage" and cue.get("depleted",false)
	if depleted: _duration = Vector2(1.54,.88)
	var land: bool = cue.kind in ["destroy","depart"] and cue.destination!="" and cue.destination_side in ["A","B"]
	var closing: bool = cue.get("final_blow",false)
	if closing:
		_duration = Vector2(Clock.FINISH_LENGTH,Clock.FINISH_LENGTH/1.8)
		_stop_at = Clock.FINISH_CONTACT+.03
	_audio.begin(cue.kind,depleted,land,closing,cue.get("target_slot",0)<0)
	strip.present(cue,_log.event(cue,_turn).card if cue.kind=="activate" else {})
	strip.sample(0.0)
	if cue.kind=="draw":
		_caption.hide()
		var phase: String = "" if cue.handoff else _log.words["duel.line.phase"].format(cue)
		_speech.begin(cue.speech,Speech.Stage.HANDOFF if cue.handoff else Speech.Stage.TURN,phase,cue.side=="B")
		return
	_key = Grid.key(cue.side,cue.zone,cue.slot)
	_caption.visible = cue.kind!="activate"
	if cue.kind in ["resolve","disabled","negated"]:
		var links := strip.window(cue.resolving)
		# 单环只在场上提示处理，保留目标和去向的视线。多环才需要再展开一次顺序。
		if cue.kind=="resolve" and cue.link==1 and links.size()==1:
			_duration = Vector2(.84,.5)
		elif _chain.begin(cue,links,_log.words):
			_caption.hide()
			if _chain.forming: _duration += Vector2(.48,.28)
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
		if _cut.visible and _impact.cell(_key).has_area():
			_impact.begin(cue,UI.PINK if cue.side=="B" else UI.LIGHT)
		elif _cut.visible: _duration = Vector2(1.95,1.13)
		else:
			_caption.text = _log.words["duel.trigger"].format({"side":_log.words["duel.you" if cue.side=="A" else "duel.enemy"],"n":cue.link})
			_caption.show()
			_ink.border_color = UI.PINK if cue.side=="B" else UI.LIGHT
			_caption.add_theme_color_override("font_color",_ink.border_color)
			_caption.add_theme_font_size_override("font_size",22)
			_duration = Vector2(1.36,.74)
		if cue.get("speech",{}): _speech.begin(cue.speech,Speech.Stage.EFFECT,"",cue.side=="B")
	else:
		var color := UI.LIGHT
		match cue.kind:
			"damage","destroy","disabled","negated": color = Color("ff715b")
			"attack","strike": color = Color("ff526e") if cue.side=="B" else Color("35c7ff")
			"cost","target": color = UI.GOLD
			"recover": color = Color("67ffc2")
		_ink.border_color = color
		_impact.begin(cue,color,strip.current_source())
		_caption.text = _log.describe(cue)
		_caption.visible = cue.kind not in ["attack","strike","damage"]
		_caption.add_theme_color_override("font_color",color.lightened(0.35))
		_caption.add_theme_font_size_override("font_size",30 if cue.amount else 22)
	_sample()

func advance(seconds: float, rate := 1.0) -> void:
	if not visible or _held!=-1: return
	if get_tree().root.get_meta("reduce_motion",false):
		_audio.reset()
		resume()
		_end()
		return
	# 逐步时仍播放入场，停在卡文、目标和移动轨迹都已显现的画面。
	if paused and progress>=_stop_at: return
	var duration := _duration.y if rate==2.0 else _duration.x/rate
	progress = minf(_stop_at if paused else 1.0,progress+seconds/duration)
	_sample()
	_audio.sample(progress,rate)
	if progress>=1.0: skip()

func toggle_pause() -> void:
	if not visible: return
	if paused:
		resume()
		return
	paused = true
	strip.set_paused(true)
	# 手动暂停立即定住，避开入场和淡出时不可读的几帧。下一步自动停在中景。
	_stop_at = clampf(progress,.34 if cue.kind=="activate" or _chain.forming else .28,.8)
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

func _life() -> void:
	if _life_changed or not cue.get("amount",0): return
	_life_changed = true
	_score.change_life(cue.side,cue.amount if cue.kind=="recover" else -cue.amount,cue.get("depleted",false))

func _departure() -> void:
	if not _removed and cue.kind in ["destroy","depart"]:
		_removed = true
		_transfer.remove_landed(_key)
		_field.conceal_departure(_key,cue.card)
		strip.remember_departure(_key,_ink.border_color)

func skip() -> void:
	if not visible: return
	_held = -1
	_life()
	_departure()
	if cue.kind=="control": _transfer.land()
	_cursor += 1
	if _cursor>=_steps.size(): _end()
	else:
		_chain.finish()
		_impact.finish()
		_cut.finish()
		_speech.finish()
		_begin()

func _end() -> void:
	_impact.finish()
	_caption.hide()
	_caption.text = ""
	_chain.finish()
	if _transfer.visible: _transfer.finish()
	_cut.finish()
	_speech.finish()
	hide()
	_steps = []
	cue = {}

func _sample() -> void:
	strip.sample(progress)
	if _transfer.visible: _transfer.sample(progress)
	if cue.kind=="draw":
		_speech.animate(progress)
		return
	if _chain.visible:
		_chain.sample(progress)
		return
	var motion := progress
	if cue.kind=="strike":
		var closing: bool = cue.get("final_blow",false)
		motion = Clock.motion(progress,closing)
		var direct: bool = cue.target_slot<0
		var target := Grid.key(cue.destination_side,"SpellZone" if direct else "MonsterZone",2 if direct else cue.target_slot)
		_field.frame_battle(_key,target,direct,motion,closing)
	var area := _impact.cell(_key)
	if _impact.visible: _impact.sample(cue,area,motion)
	if cue.kind=="activate":
		_cut.origin = area
		_cut.animate(progress)
		if _speech.visible: _speech.animate(maxf(0.,(progress-.14)/.86))
		if _cut.visible: return
	if progress>=Impact.RELEASE: _departure()
	if progress>=(preload("damage_burst.gd").CONTACT if cue.kind=="damage" else .20): _life()
	if not _caption.visible: return
	var source := area.get_center()
	var top := 0.18 if source.y>size.y*0.5 else 0.77
	if cue.amount: top = .70 if _score.life_focus(cue.side).y>size.y*.5 else .24
	elif cue.kind=="control": top = 0.15
	elif cue.kind in ["resolve","negated","disabled"]: top = 0.21
	var font := _caption.get_theme_font("font")
	var width := font.get_string_size(_caption.text,HORIZONTAL_ALIGNMENT_LEFT,-1,_caption.get_theme_font_size("font_size")).x+92
	var limit := size.x*.84
	var height := 62 if cue.amount else (79 if width>limit else 52)
	_caption.size = Vector2(minf(width,limit),height)
	var y := (1.-smoothstep(.0,.24,progress))*28.0
	_caption.position = size*Vector2(.5,top)-_caption.size*.5+Vector2(0,y)
	_caption.modulate.a = smoothstep(.0,.13,progress)*(1.-smoothstep(.82,1.,progress))
