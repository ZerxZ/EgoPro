extends Button
## 候选独立命中，升起的是卡面。相同卡号也保留各自的协议动作和来源。
signal decrement
const UI := preload("chrome.gd")
const Face := preload("res://generated/egogui/cards/card_face.gd")
const Light := preload("action_light.gd")
const Decision := preload("decision.gd")
var item: Dictionary
var _face: Control
var _focus_ring := Panel.new()
var _badge := UI.Style.label("",19,UI.INK)
var _check := TextureRect.new()
var _location := UI.Style.label("",16,UI.LIGHT)
var _more: Button
var _less: Button
var _amount: Label
var _hover := false
var _active := false
var _tween: Tween

func setup(choice: Dictionary, decision: Decision, words: Dictionary, sleeve: Texture2D) -> void:
	item = choice
	custom_minimum_size = Vector2(151,236)
	mouse_filter = MOUSE_FILTER_PASS
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	accessibility_name = decision.caption(item,words,true)
	accessibility_description = item.effect
	for style in ["normal","focus","disabled","hover","pressed","hover_pressed"]:
		add_theme_stylebox_override(style,StyleBoxEmpty.new())
	if item.card.get("id",0)>0:
		var front := Face.new()
		front.compact_border = 4
		add_child(front)
		front.setup(item.card,true)
		_face = front
	else:
		var back := TextureRect.new()
		back.texture = sleeve
		back.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		back.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		back.mouse_filter = MOUSE_FILTER_IGNORE
		add_child(back)
		_face = back
	_face.size = Vector2(130,182)
	_face.position = Vector2(10,24)
	_face.pivot_offset = _face.size/2
	var frame := UI.Style.panel(Color.TRANSPARENT,6)
	frame.set_border_width_all(2)
	frame.border_color = UI.FOREGROUND
	_focus_ring.add_theme_stylebox_override("panel",frame)
	_focus_ring.mouse_filter = MOUSE_FILTER_IGNORE
	_face.add_child(_focus_ring)
	_focus_ring.set_anchors_and_offsets_preset(PRESET_FULL_RECT,PRESET_MODE_MINSIZE,-4)
	_focus_ring.hide()
	var chip := UI.Style.panel(UI.GOLD,4)
	chip.skew.x = 0.16
	chip.shadow_size = 6
	chip.shadow_color = Color("ffc44b9f")
	_badge.add_theme_stylebox_override("normal",chip)
	_badge.add_theme_font_override("font",get_tree().root.get_meta("card_heading"))
	_badge.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_badge.size = Vector2(34,32)
	_badge.position = Vector2(100,77)
	_face.add_child(_badge)
	_check.texture = preload("choice_mark.svg")
	_check.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_check.size = Vector2(38,38)
	_check.position = Vector2(102,72)
	_check.mouse_filter = MOUSE_FILTER_IGNORE
	_face.add_child(_check)
	_location.position = Vector2(0,207)
	_location.size = Vector2(151,29)
	_location.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_location.clip_text = true
	_location.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	_location.text = _source(decision,words)
	add_child(_location)
	if decision.counters(): _stepper()
	mouse_entered.connect(_point.bind(true))
	mouse_exited.connect(_point.bind(false))
	focus_entered.connect(_lift)
	focus_exited.connect(_lift)

func _source(decision: Decision, words: Dictionary) -> String:
	if item.get("effect_index",-1)>=0:
		return decision.effect_label(item,words)
	if item.kind in ["sum_card","tribute_card","sort_item","unselect_card"]:
		return decision.caption(item,words,false)
	if item.zone.is_empty(): return item.label if item.label else words["play.card"]+" "+str(item.id+1)
	var zone: String = words.get("zone."+item.zone,item.zone)
	if item.zone not in ["Deck","Extra"] and item.slot>=0:
		zone += " · "+str(item.slot+1)
	if item.side == "B": zone = words["duel.enemy"]+" "+zone
	return zone

func _stepper() -> void:
	custom_minimum_size.y = 258
	_face.size = Vector2(115,161)
	_face.position.x = (custom_minimum_size.x-_face.size.x)*0.5
	_face.pivot_offset = _face.size/2
	_location.position.y = 184
	var row := UI.Style.row(self,2)
	row.set_anchors_and_offsets_preset(PRESET_BOTTOM_WIDE)
	row.offset_top = -45
	_less = _step(row,"Subtract_","−",decrement.emit)
	_amount = UI.Style.label("",17,UI.LIGHT)
	_amount.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_amount.add_theme_font_override("font",get_tree().root.get_meta("card_emphasis"))
	_amount.clip_text = true
	UI.Style.fill(_amount)
	row.add_child(_amount)
	_more = _step(row,"Add_","+",pressed.emit)

func _step(row: HBoxContainer, prefix: String, sign_text: String, action: Callable) -> Button:
	var button := UI.button(row,prefix+str(item.id),sign_text,action,false,44)
	button.custom_minimum_size.x = 45
	button.add_theme_font_size_override("font_size",25)
	button.focus_entered.connect(_lift)
	button.focus_exited.connect(_lift)
	return button

func _refresh_stepper(decision: Decision) -> void:
	var count := decision.picked.count(item.id)
	var focused := get_viewport().gui_get_focus_owner() as Button
	var add: bool = count < item.value and decision.picked.size() < decision.question.max
	disabled = not add
	_more.disabled = not add
	_less.disabled = count == 0
	_amount.text = "%d/%d" % [count,item.value]
	_amount.add_theme_font_size_override("font_size",17 if _amount.text.length()<=5 else 13)
	_amount.add_theme_color_override("font_color",UI.GOLD if count else UI.LIGHT)
	for button in [_more,_less]:
		button.accessibility_name = button.text+"  "+accessibility_name
		button.tooltip_text = button.accessibility_name
		button.focus_neighbor_top = NodePath() if disabled else button.get_path_to(self)
	focus_neighbor_bottom = get_path_to(_more if add else _less)
	if focused in [self,_more,_less] and focused.disabled and is_visible_in_tree():
		focus_option()

func focus_option() -> bool:
	if not disabled: grab_focus()
	elif _less and not _less.disabled: _less.grab_focus()
	else: return false
	return true

func refresh(decision: Decision, words: Dictionary) -> void:
	var picks := decision.picked
	_active = item.id in picks
	accessibility_name = decision.caption(item,words,true)
	var single: bool = decision.confirm_single or (item.kind=="sum_card" and decision.question.max==1)
	_badge.visible = _active and not single and not decision.counters()
	_check.visible = _active and single
	_badge.text = str(picks.find(item.id)+1)
	if decision.counters():
		_refresh_stepper(decision)
	else:
		disabled = not decision.available(item.id) or (
			not decision.confirm_single and not _active and picks.size() >= decision.question.max)
	_location.add_theme_color_override("font_color",UI.GOLD if _active else UI.LIGHT)
	if item.kind=="sum_card":
		_location.add_theme_font_size_override("font_size",19)
		_location.modulate.a = 0.48 if disabled else 1.0
		tooltip_text = accessibility_name
	_lift()

func _point(value: bool) -> void:
	_hover = value
	_lift()

func _lift() -> void:
	var stepped := _more and (_more.has_focus() or _less.has_focus())
	var hot := _active or stepped or ((_hover or has_focus()) and not disabled)
	var y := 12.0 if _active else 16.0 if hot else 24.0
	Light.show_for(_face,[{"kind":"activate"}] if _active else [],false)
	_focus_ring.visible = hot and not _active
	if _tween: _tween.kill()
	_face.self_modulate = Color(0.58,0.65,0.76) if disabled and not _active else Color.WHITE
	if get_tree().root.get_meta("reduce_motion",false): _face.position.y = y
	else:
		_tween = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		_tween.tween_property(_face,"position:y",y,0.16)
