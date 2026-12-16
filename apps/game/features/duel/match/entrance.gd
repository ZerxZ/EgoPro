extends Control
## 只收取已公开的卡面快照和落点，不从手牌或提示推测卡名。
const Face := preload("res://generated/egogui/cards/card_face.gd")
const Sheet := preload("res://generated/egogui/cards/card_sheet.gd")
const Halo := preload("entrance.gdshader")
const Arrival := preload("arrival.gd")
const DURATION := 1.25
const SYNCHRO_DURATION := 1.65
const Tempo := preload("duel_tempo.gd")
var tempo: Tempo
var manual_clock := false
var _halo := ShaderMaterial.new()
var _cards: Array[Control] = []
var _targets: Array[Control] = []
var _rings: Array[ColorRect] = []
var _land: Callable
var _elapsed := 0.0
var _duration := DURATION

func _ready() -> void:
	mouse_filter = MOUSE_FILTER_IGNORE
	hide()
	set_process(false)
	var sky := preload("../screen_fill.gd").new()
	sky.mouse_filter = MOUSE_FILTER_IGNORE
	_halo.shader = Halo
	sky.material = _halo
	add_child(sky)

func can_present(card: Dictionary) -> bool:
	if card.get("hidden",false) or card.get("id",0) <= 0: return false
	if card.get("frame","") in ["","spell","trap"]: return false
	if card.get("read_art",Callable()).is_valid(): return true
	var path: String = card.full_art.portrait if card.has("full_art") else card.get("art","")
	return not path.is_empty() and ResourceLoader.exists(path,"Texture2D")

func begin(entries: Array, landed: Callable) -> void:
	finish()
	_land = landed
	if entries.is_empty() or get_tree().root.get_meta("reduce_motion",false):
		finish()
		return
	_elapsed = 0.0
	# 只按单张已公开卡面的星级点亮星轨，绝不据此写入召唤记录。
	var subject: Dictionary = entries.front().card
	var level := 0
	if entries.size()==1 and subject.get("frame")=="synchro":
		level = clampi(subject.get("level",0),0,12)
	_halo.set_shader_parameter("synchro_level",float(level))
	_duration = SYNCHRO_DURATION if level>0 else DURATION
	for entry in entries:
		var ring := Arrival.ring(entry.opposite,true)
		add_child(ring)
		move_child(ring,1)
		_rings.append(ring)
		var face := Face.new()
		face.style_override = Face.showcase_style(get_tree().root)
		face.size = Sheet.SIZE
		face.pivot_offset = face.size*0.5
		face.mouse_filter = MOUSE_FILTER_STOP
		face.gui_input.connect(_skip)
		add_child(face)
		face.setup(entry.card)
		face.feature(true)
		_cards.append(face)
		_targets.append(entry.target)
	_halo.set_shader_parameter("tint",Color("ff7594" if entries.front().opposite else "63e5ff"))
	show()
	set_process(not manual_clock)
	_animate()

func _skip(event: InputEvent) -> void:
	if event is InputEventScreenTouch or (event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT):
		if event.pressed:
			accept_event()
			finish()

func _process(delta: float) -> void:
	advance(delta*tempo.rate)

func advance(seconds: float) -> void:
	if not is_visible_in_tree() or get_tree().root.get_meta("reduce_motion",false):
		finish()
		return
	var previous := _elapsed
	_elapsed += seconds
	if _elapsed >= _duration:
		finish(true)
		return
	# 配合中央亮相，同批多张只响一次。跳过和切镜不会再进入这个时间点。
	if previous<_duration*.09 and _elapsed>=_duration*.09:
		GameSfx.play(self,&"summon")
	_animate()

func _animate() -> void:
	var t := _elapsed/_duration
	var focus := size*Vector2(0.5,0.485)
	var height := minf(size.y*0.60,size.x*0.84/(_cards.size()*0.79))
	var spacing := height*0.79
	_halo.set_shader_parameter("progress",t)
	_halo.set_shader_parameter("extent",size)
	_halo.set_shader_parameter("focus",focus)
	var local := get_global_transform().affine_inverse()
	for i in _cards.size():
		var card := _cards[i]
		var target := _targets[i]
		if not is_instance_valid(target) or target.is_queued_for_deletion():
			finish()
			return
		var cell := local*target.get_global_transform()
		var end := cell*target.pivot_offset
		# 同时出场的几张卡依次展开，在同一时刻落定。光圈和亮相都服从相同的播放进度。
		var delay := .072*i/maxi(1,_cards.size()-1)
		var phase := clampf((t-delay)/(1.-delay),0.,1.)
		var open := 1.-pow(1.-minf(1.,phase/.33),3.)
		var rise := sin(PI*smoothstep(.035,.48,phase))
		var flight := smoothstep(.62,1.,phase)
		var ring := _rings[i]
		ring.visible = phase>.53
		if ring.visible:
			var bounds := target.size*cell.get_scale().abs()
			ring.size = Vector2.ONE*maxf(bounds.x,bounds.y)*2.12
			ring.position = end-ring.size*.5
			ring.material.set_shader_parameter("progress",clampf((phase-.53)/.47,0.,1.))
		var step := i-(_cards.size()-1)*0.5
		var stage := focus+Vector2(step*spacing*(.70+.30*open),height*(.18*(1.-open)-.033*rise+.012*absf(step)))
		var curve := Vector2(-signf(end.x-focus.x)*.036,-.104)*sin(PI*flight)*height
		card.position = stage.lerp(end,flight)+curve-card.pivot_offset
		var zoom := height/Sheet.SIZE.y*(.42+.58*open+.063*rise)
		var fit := target.size*cell.get_scale().abs()/Sheet.SIZE
		card.scale = Vector2.ONE*lerpf(zoom,minf(fit.x,fit.y),flight)
		card.rotation = lerp_angle(-.18*(1.-open)+step*.021,cell.get_rotation(),flight)
		card.modulate = Color(1.+rise*.045,1.+rise*.08,1.+rise*.10,smoothstep(.0,.105,phase))

func finish(pulse := false) -> void:
	if not pulse: GameSfx.clear(self)
	set_process(false)
	hide()
	for ring in _rings:
		ring.hide()
		ring.queue_free()
	_rings.clear()
	for face in _cards:
		face.hide()
		face.queue_free()
	_cards.clear()
	_targets.clear()
	var landed := _land
	_land = Callable()
	if landed.is_valid(): landed.call(pulse)
