extends Control
## 真人场上新出现的明牌。只收取已公开的卡面快照和落点，不从手牌或提示推测卡名。
const Face := preload("res://generated/egogui/cards/card_face.gd")
const Sheet := preload("res://generated/egogui/cards/card_sheet.gd")
const Halo := preload("entrance.gdshader")
const DURATION := 1.25
const SYNCHRO_DURATION := 1.65
const Tempo := preload("duel_tempo.gd")
var tempo: Tempo
var _halo := ShaderMaterial.new()
var _cards: Array[Control] = []
var _targets: Array[Control] = []
var _land: Callable
var _elapsed := 0.0
var _duration := DURATION

func _ready() -> void:
	mouse_filter = MOUSE_FILTER_IGNORE
	hide()
	set_process(false)
	var sky := ColorRect.new()
	sky.mouse_filter = MOUSE_FILTER_IGNORE
	_halo.shader = Halo
	sky.material = _halo
	add_child(sky)
	sky.set_anchors_and_offsets_preset(PRESET_FULL_RECT)

func can_present(card: Dictionary) -> bool:
	if card.get("hidden",false) or card.get("id",0) <= 0: return false
	if card.get("frame","") in ["","spell","trap"]: return false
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
	set_process(true)
	_animate()

func _skip(event: InputEvent) -> void:
	if event is InputEventScreenTouch or (event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT):
		if event.pressed:
			accept_event()
			finish()

func _process(delta: float) -> void:
	if not is_visible_in_tree() or get_tree().root.get_meta("reduce_motion",false):
		finish()
		return
	_elapsed += delta*tempo.rate
	if _elapsed >= _duration:
		finish(true)
		return
	_animate()

func _animate() -> void:
	var t := _elapsed/_duration
	var open := 1.0-pow(1.0-minf(1.0,t/0.29),3.0)
	var flight := smoothstep(0.65,1.0,t)
	var rise := sin(PI*smoothstep(0.0,0.52,t))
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
		var step := i-(_cards.size()-1)*0.5
		var stage := focus+Vector2(step*spacing, height*(0.14*(1.0-open)-0.02*rise))
		var curve := Vector2.UP*sin(PI*flight)*height*0.10
		card.position = stage.lerp(end,flight)+curve-card.pivot_offset
		var zoom := height/Sheet.SIZE.y*(0.44+0.56*open+0.045*rise)
		var fit := target.size*cell.get_scale().abs()/Sheet.SIZE
		card.scale = Vector2.ONE*lerpf(zoom,minf(fit.x,fit.y),flight)
		card.rotation = lerp_angle(-0.15*(1.0-open),cell.get_rotation(),flight)
		card.modulate = Color(1.0+rise*0.08,1.0+rise*0.07,1.0+rise*0.04,smoothstep(0.0,0.12,t))

func finish(pulse := false) -> void:
	set_process(false)
	hide()
	for face in _cards:
		face.hide()
		face.queue_free()
	_cards.clear()
	_targets.clear()
	var landed := _land
	_land = Callable()
	if landed.is_valid(): landed.call(pulse)
