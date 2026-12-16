extends Control

## 只发回当前票据中的合法下标。对手图标只由已公开的结算触发。
signal picked(session: String, ticket: int, index: int)

const UI := preload("chrome.gd")
const DIAL := preload("opening_dial.svg")
const HANDS := [
	preload("opening_scissors.svg"),
	preload("opening_rock.svg"),
	preload("opening_paper.svg")
]
const INKS := [Color("80e4ff"), Color("ffbe83"), Color("c2afff")]
const ENTRY := 0.21
const IMPACT := 0.26
const Tempo := preload("duel_tempo.gd")
var tempo: Tempo

var _words: Dictionary
var _sleeve: Texture2D
var _motion: Tween
var _still := false
var _choosing := false
var _elapsed := 0.0

func setup(words: Dictionary, sleeve: Texture2D) -> void:
	_words = words
	_sleeve = sleeve
	%Question.add_theme_font_override("font",get_tree().root.get_meta("card_heading"))
	resized.connect(_fit)
	clear()

func clear() -> void:
	if _motion: _motion.kill()
	_choosing = false
	_elapsed = 0.0
	set_process(false)
	hide()
	UI.empty(%Choices)

func offer(frame: Dictionary) -> void:
	clear()
	var ask: Dictionary = frame.get("prompt",{})
	var kind: String = ask.get("type","")
	if kind not in ["rock_paper_scissors","duel_rps","select_turn_order"]: return
	var order := kind=="select_turn_order"
	var count := 2 if order else 3
	var options: Array = ask.choices
	if ask.cancel or ask.multi or ask.max!=1 or options.size()!=count: return
	var seen := {}
	for item in options:
		if item.kind!=("turn_order" if order else "rps") or item.id<0 or item.id>=count or seen.has(item.id): return
		seen[item.id] = true
	%Question.text = _words["ask."+kind]
	%Question.add_theme_color_override("font_color",UI.GOLD)
	%Note.text = _words["duel.rps"] if kind=="rock_paper_scissors" else ""
	if frame.get("invalid",false): %Note.text = _words["duel.retry"]
	for item in options:
		var tint: Color = [UI.GOLD,UI.LIGHT][item.id] if order else INKS[item.id]
		var token := _token("Pick_"+str(item.id),item.label,item.id,order,tint)
		token.pressed.connect(_pick.bind(frame.session,ask.id,item.id))
	_choosing = true
	var all := %Choices.get_children()
	for i in all.size():
		var button: Button = all[i]
		button.focus_neighbor_left = button.get_path_to(all[i-1])
		button.focus_neighbor_right = button.get_path_to(all[(i+1)%all.size()])
		button.focus_previous = button.focus_neighbor_left
		button.focus_next = button.focus_neighbor_right
	_present()
	focus_action()

func _present() -> void:
	_still = get_tree().root.get_meta("reduce_motion",false)
	$Night.material.set_shader_parameter("moving",not _still)
	%Note.visible = not %Note.text.is_empty()
	%Question.modulate = Color.WHITE
	modulate = Color.WHITE
	show()
	_fit()
	if _still: return
	_motion = tempo.tween(self).set_parallel().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	_motion.tween_property(self,"modulate:a",1.0,ENTRY).from(0.35)
	for option in %Choices.get_children():
		var face: Control = option.get_node("Face")
		_motion.tween_property(face,"scale",Vector2.ONE,ENTRY).from(Vector2.ONE*0.72)
		_motion.tween_property(face,"rotation",0.0,ENTRY).from(-0.15)
	set_process(_choosing)

func _pick(session: String, ticket: int, id: int) -> void:
	if _choosing and is_visible_in_tree(): picked.emit(session,ticket,id)

func _token(key: String, caption: String, id: int, order: bool, tint: Color) -> Button:
	var button := Button.new()
	button.name = key
	button.accessibility_name = caption
	button.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	var empty := StyleBoxEmpty.new()
	for state in ["normal","hover","pressed","disabled","focus"]:
		button.add_theme_stylebox_override(state,empty)
	%Choices.add_child(button)
	var face := AspectRatioContainer.new()
	face.name = "Face"
	face.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	button.add_child(face)
	face.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	face.offset_bottom = -54
	face.resized.connect(func(): face.pivot_offset = face.size/2)
	var circle := Control.new()
	face.add_child(circle)
	var ring := _image(circle,DIAL,0.0)
	ring.self_modulate = tint
	if order:
		var back := _image(circle,_sleeve,0.21)
		back.self_modulate = Color(0.78,0.8,0.86)
		var number := _label(circle,str(id+1),82)
		number.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
		number.add_theme_font_override("font",get_tree().root.get_meta("card_numbers"))
		number.add_theme_constant_override("outline_size",12)
		number.add_theme_color_override("font_outline_color",UI.INK)
	else:
		_image(circle,HANDS[id],0.23)
	var label := _label(button,caption,27)
	label.set_anchors_and_offsets_preset(PRESET_BOTTOM_WIDE)
	label.offset_top = -54
	var cap := UI.Style.panel(Color("091f36ed"),0)
	cap.corner_detail = 1
	cap.corner_radius_top_left = 14
	cap.corner_radius_bottom_right = 14
	cap.set_border_width_all(2)
	cap.border_color = Color(tint,0.72)
	label.add_theme_stylebox_override("normal",cap)
	var light := func():
		var active := button.has_focus() or button.is_hovered()
		cap.bg_color = tint if active else Color("091f36ed")
		label.add_theme_color_override("font_color",UI.INK if active else UI.FOREGROUND)
		ring.self_modulate = tint*1.35 if active else tint
	button.mouse_entered.connect(light)
	button.mouse_exited.connect(light)
	button.focus_entered.connect(light)
	button.focus_exited.connect(light)
	return button

func _image(parent: Control, texture: Texture2D, margin: float) -> TextureRect:
	var image := TextureRect.new()
	image.texture = texture
	image.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	image.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	parent.add_child(image)
	image.anchor_left = margin
	image.anchor_top = margin
	image.anchor_right = 1.0-margin
	image.anchor_bottom = 1.0-margin
	return image

func _label(parent: Control, caption: String, px: int) -> Label:
	var label := UI.Style.label(caption,px,UI.FOREGROUND)
	label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	label.add_theme_font_override("font",get_tree().root.get_meta("card_heading"))
	parent.add_child(label)
	return label

func _fit() -> void:
	var count: int = %Choices.get_child_count()
	if count==0: return
	var width := minf(282,(size.x-96)/count)
	width = minf(width,size.y*0.39)
	for option in %Choices.get_children():
		option.custom_minimum_size = Vector2(width,width+54)

func _process(delta: float) -> void:
	_elapsed += delta
	for option in %Choices.get_children():
		var face: Control = option.get_node("Face")
		face.position.y = sin(_elapsed*2.7+option.get_index()*1.8)*4.0

func entry_time() -> float:
	return ENTRY/tempo.rate if visible and not _still else 0.0

func selection_feedback(id: int) -> float:
	if not _choosing: return 0.0
	_choosing = false
	set_process(false)
	if _motion: _motion.kill()
	modulate = Color.WHITE
	for option in %Choices.get_children():
		option.disabled = true
	if _still: return 0.0
	_motion = tempo.tween(self).set_parallel().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
	for option in %Choices.get_children():
		var face: Control = option.get_node("Face")
		if option.name=="Pick_"+str(id):
			_motion.tween_property(face,"position:y",-31.0,IMPACT)
			_motion.tween_property(face,"scale",Vector2.ONE*1.18,IMPACT)
			_motion.tween_property(face,"modulate",Color.WHITE,IMPACT).from(Color(1.8,1.8,1.8))
		else:
			_motion.tween_property(option,"modulate:a",0.15,IMPACT*0.65)
	return IMPACT

func reveal(result: Dictionary) -> float:
	clear()
	if result.get("outcome","") not in ["win","lose","draw"]: return 0.0
	for key in ["mine","opponent"]:
		if result.get(key,-1) not in [0,1,2]: return 0.0
	%Question.text = _words["play.rps."+result.outcome]
	var ink: Color = {"win":UI.GOLD,"draw":UI.LIGHT,"lose":UI.PINK}[result.outcome]
	%Question.add_theme_color_override("font_color",ink)
	%Note.text = ""
	for key in ["mine","opponent"]:
		var mine: bool = key=="mine"
		var id: int = result[key]
		var caption: String = _words["duel.you" if mine else "duel.enemy"]+"  "+_words["play.rps."+str(id)]
		var token := _token(key,caption,id,false,UI.LIGHT if mine else UI.PINK)
		token.disabled = true
		token.mouse_filter = MOUSE_FILTER_IGNORE
	_present()
	if _still:
		GameSfx.play(self,&"rps")
		return 0.85
	_motion.tween_callback(GameSfx.play.bind(self,&"rps")).set_delay(.18)
	_motion.tween_property(%Question,"modulate:a",1.0,0.12).from(0.0).set_delay(0.14)
	for option in %Choices.get_children():
		var face: Control = option.get_node("Face")
		var direction := -1.0 if option.name=="mine" else 1.0
		_motion.tween_property(face,"position:x",0.0,0.28).from(direction*126).set_trans(Tween.TRANS_BACK)
		var win := "win" if option.name=="mine" else "lose"
		if result.outcome==win:
			_motion.tween_property(face,"modulate",Color.WHITE,0.34).from(Color(1.75,1.58,1.30)).set_delay(0.18)
		elif result.outcome!="draw":
			_motion.tween_property(face,"modulate:a",0.68,0.16).set_delay(0.2)
	return 1.18

func focus_action() -> void:
	if is_visible_in_tree() and _choosing: %Choices.get_child(0).grab_focus()

func select_by_number(index: int) -> bool:
	if not _choosing or not is_visible_in_tree() or index<0 or index>=%Choices.get_child_count(): return false
	%Choices.get_child(index).pressed.emit()
	return true
