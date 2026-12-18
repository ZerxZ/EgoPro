extends Control
## 直接回应本人收到的询问。按钮带原票据，不能把旧选项交给新问题。
signal picked(session: String, ticket: int, index: int)
signal inspect(card: Dictionary)
const UI := preload("chrome.gd")
const PositionButton := preload("position_button.gd")
const Echo := preload("prompt_echo.gd")
const Tempo := preload("duel_tempo.gd")
var tempo: Tempo
const FORM_LEAD := 0.145
const FORM_STEP := 0.065
const FORM_TIME := 0.55
const ANSWER_TIME := 0.48

var sleeve: Texture2D
var _words: Dictionary
var _intro: Tween
var _subject := {}
var _by_id := {}
var _echo: Echo
var _duration := 0.0
var _hovering := {}

func _ready() -> void:
	resized.connect(_settle_motion)
	set_process(false)

func setup(words: Dictionary, back: Texture2D) -> void:
	_words = words
	%ResponseBar.inspect.connect(inspect.emit)
	sleeve = back
	UI.panel(%Sheet,UI.LIGHT,22)
	%CardName.add_theme_font_override("font",get_tree().root.get_meta("card_heading"))
	%Question.add_theme_font_override("font",get_tree().root.get_meta("card_print"))
	%Face.thumbnail_caption = false
	%Face.compact_border = 4
	%EffectPreview.accessibility_name = words["inspect.zoom"]
	%EffectPreview.pressed.connect(func(): inspect.emit(_subject))
	%Face.pivot_offset = %EffectPreview.custom_minimum_size*0.5
	_connect_hover(%EffectPreview)

func clear() -> void:
	%ResponseBar.clear()
	_stop_tweens()
	_by_id.clear()
	_duration = 0.0
	if not _subject.is_empty():
		_subject = {}
		%Face.setup({},true)
	hide()
	UI.empty(%Options)
	set_process(is_instance_valid(_echo))

func offer(frame: Dictionary) -> void:
	_cancel_echo()
	clear()
	var ask: Dictionary = frame.prompt
	if ask.is_empty() or ask.multi or ask.max != 1: return
	var choices: Array = ask.choices
	var subject := {}
	var note := ""
	%Question.text = _words.get("ask."+ask.type,"")
	if ask.type == "select_position":
		if ask.cancel or choices.is_empty() or choices.size()>4: return
		for item in choices:
			if item.kind != "position" or item.get("position","") not in PositionButton.FORMS: return
		subject = choices.front().card
		var width := 289.0 if choices.size()<=2 else 240.0 if choices.size()==3 else 198.0
		for item in choices:
			var button := PositionButton.new()
			button.name = "Form_"+item.position
			%Options.add_child(button)
			button.present(item,sleeve,width)
			_by_id[item.id] = button
			button.pressed.connect(picked.emit.bind(frame.session,ask.id,item.id))
	elif ask.type in ["announce_number","select_option"]:
		if not _offer_values(frame): return
		subject = ask.resolving_card
		var printed: PackedStringArray = subject.get("printed",PackedStringArray())
		if ask.resolving_index>=0 and ask.resolving_index<printed.size():
			note = printed[ask.resolving_index]
		if frame.reviewing:
			%Question.text = _words["duel.partner_choice"].format({"action":%Question.text})
	elif ask.type in ["select_effect_yn","select_yes_no","select_chain"] and choices.size()==2:
		var chain: bool = ask.type=="select_chain"
		var yes := _find(choices,"chain_activate" if chain else "yes")
		var no := _find(choices,"pass_chain" if chain else "no")
		if yes.is_empty() or no.is_empty(): return
		var battle: bool = not chain and ask.get("purpose","") in ["direct_attack","attack_replay"]
		subject = yes.card
		note = "" if battle else yes.effect
		var printed: PackedStringArray = subject.get("printed",PackedStringArray())
		if battle:
			%Question.text = _words["ask."+ask.purpose]
		elif ask.type=="select_effect_yn" and printed.size()==1 and not subject.get("pendulum",false):
			note = printed[0]
		if chain and subject.is_empty(): return
		if chain: %ResponseBar.present(ask,_words)
		for item: Dictionary in [no,yes]:
			var label: String = item.label
			if battle: label = _words["play."+ask.purpose+"."+item.kind]
			elif ask.type=="select_effect_yn": label = _words["play.activate" if item==yes else "play.decline_effect"]
			var button := UI.button(%Options,"Answer_"+item.kind,label,
				picked.emit.bind(frame.session,ask.id,item.id),false,60)
			button.custom_minimum_size.x = 280
			button.add_theme_font_size_override("font_size",23)
			_by_id[item.id] = button
			_connect_hover(button)
	else: return
	var title: String = "" if subject.get("hidden",false) else subject.get("name","")
	var preview: bool = not title.is_empty() and ask.type!="select_position"
	%EffectPreview.visible = preview
	if preview:
		_subject = subject
		%Face.setup(subject,true)
		%EffectPreview.tooltip_text = title
	%Header.alignment = BoxContainer.ALIGNMENT_BEGIN if preview else BoxContainer.ALIGNMENT_CENTER
	%Question.visible = not preview or note.is_empty() or frame.invalid or ask.type in ["announce_number","select_option"]
	%Details.horizontal_alignment = HORIZONTAL_ALIGNMENT_LEFT if preview else HORIZONTAL_ALIGNMENT_CENTER
	%CardName.text = title
	%CardName.visible = not title.is_empty()
	%CardName.custom_minimum_size.x = minf(245 if preview and %Question.visible else 355,%CardName.get_theme_font("font").get_string_size(title,HORIZONTAL_ALIGNMENT_LEFT,-1,25).x+4)
	%CardName.tooltip_text = title
	%Details.text = _words["duel.retry"] if frame.invalid else note
	%Details.visible = not %Details.text.is_empty()
	%Details.tooltip_text = note
	_wire_focus()
	show()
	focus_action()
	_duration = FORM_LEAD + FORM_TIME + FORM_STEP*(choices.size()-1) if ask.type == "select_position" else ANSWER_TIME
	if get_tree().root.get_meta("reduce_motion",false):
		_settle_motion()
		return
	set_process(true)
	_enter(0.0)
	_intro = tempo.tween(self)
	_intro.tween_method(_enter,0.0,_duration,_duration)

func entry_time() -> float:
	return _duration/tempo.rate

# 只在短列表中横排显示，复杂分支保留可滚动的完整候选。点击返回动作编号，不把数字当编号。
func _offer_values(frame: Dictionary) -> bool:
	var ask: Dictionary = frame.prompt
	var items: Array = ask.choices
	if ask.cancel or items.is_empty() or items.size()>4: return false
	var width := 282 if items.size()<=2 else 198 if items.size()==3 else 157
	var numeric: bool = ask.type=="announce_number"
	var font: Font = get_tree().root.get_meta("card_numbers" if numeric else "card_heading")
	var px := 32 if numeric else 21
	for item in items:
		if "\n" in item.label or font.get_string_size(item.label,HORIZONTAL_ALIGNMENT_LEFT,-1,px).x>width-26:
			return false
	for item in items:
		var button := UI.button(%Options,"Value_"+str(item.id),item.label,
			picked.emit.bind(frame.session,ask.id,item.id),false,74)
		button.custom_minimum_size.x = width
		button.add_theme_font_override("font",font)
		button.add_theme_font_size_override("font_size",px)
		_by_id[item.id] = button
		_connect_hover(button)
	return true

# 只推进入场表现。按钮始终停留在命中位置，第一帧就能点击和使用快捷键。
func _enter(seconds: float) -> void:
	self_modulate.a = lerpf(0.18,1.0,smoothstep(0.0,0.32,seconds))
	%Sheet.self_modulate.a = lerpf(0.44,1.0,smoothstep(0.0,0.25,seconds))
	%Header.modulate.a = lerpf(0.50,1.0,smoothstep(0.04,0.31,seconds))
	%Details.modulate.a = lerpf(0.38,1.0,smoothstep(0.09,0.38,seconds))
	if %EffectPreview.visible:
		var turn := smoothstep(0.02,0.41,seconds)
		%Face.scale = Vector2.ONE*lerpf(0.72,1.0,turn)
		%Face.rotation = lerpf(-0.15,0.0,turn)
	var options := %Options.get_children()
	for i in options.size():
		var button: Button = options[i]
		var start := FORM_LEAD+i*FORM_STEP
		button.modulate.a = lerpf(0.52,1.0,smoothstep(start-0.09,start+0.20,seconds))
		if button is PositionButton:
			button.unfold(clampf((seconds-start)/FORM_TIME,0.0,1.0),signf(i-(options.size()-1)*0.5))

func _connect_hover(button: Button) -> void:
	button.mouse_entered.connect(_hover.bind(button,true))
	button.mouse_exited.connect(_hover.bind(button,false))

func _hover(button: Button, active: bool) -> void:
	if not is_visible_in_tree() or get_tree().root.get_meta("reduce_motion",false): return
	if _hovering.has(button): _hovering[button].kill()
	var tween := button.create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	_hovering[button] = tween
	var face: Control = %Face if button == %EffectPreview else button
	tween.tween_property(face,"self_modulate",Color(1.13,1.15,1.18) if active else Color.WHITE,0.19)

func _stop_tweens() -> void:
	if _intro:
		_intro.kill()
		_intro = null
	for tween: Tween in _hovering.values(): tween.kill()
	_hovering.clear()
	%Face.self_modulate = Color.WHITE

func _cancel_echo() -> void:
	if is_instance_valid(_echo): _echo.cancel()
	_echo = null

func _settle_motion() -> void:
	_cancel_echo()
	_stop_tweens()
	_duration = 0.0
	if visible:
		_enter(1.0)
		for button: Button in %Options.get_children():
			button.self_modulate = Color.WHITE
			if button is PositionButton: button.settle()
	set_process(false)

func _process(_delta: float) -> void:
	if get_tree().root.get_meta("reduce_motion",false): _settle_motion()
	elif not visible and not is_instance_valid(_echo): set_process(false)

# 仅在后端收下本次回答后调用。索引来自票据，和“否、是”的视觉顺序无关。
func selection_feedback(index: int) -> float:
	if not is_visible_in_tree() or get_tree().root.get_meta("reduce_motion",false): return 0.0
	var button := _by_id.get(index) as Button
	if not button or not button.size.x or not button.size.y: return 0.0
	_settle_motion()
	_by_id.clear()
	_echo = Echo.new()
	add_sibling(_echo)
	_echo.play(self,button,_subject,tempo)
	set_process(true)
	return Echo.DURATION

func _find(items: Array, kind: String) -> Dictionary:
	for item in items:
		if item.kind == kind: return item
	return {}

func _wire_focus() -> void:
	var options := %Options.get_children()
	for i in options.size():
		var button: Button = options[i]
		var left := button.get_path_to(options[i-1])
		var right := button.get_path_to(options[(i+1)%options.size()])
		button.focus_neighbor_left = left
		button.focus_previous = left
		button.focus_neighbor_right = right
		button.focus_next = right

func focus_action() -> void:
	if is_visible_in_tree() and %Options.get_child_count():
		%Options.get_child(0).grab_focus()

func select_by_number(index: int) -> bool:
	if not is_visible_in_tree() or index<0 or index>=%Options.get_child_count(): return false
	%Options.get_child(index).pressed.emit()
	return true
