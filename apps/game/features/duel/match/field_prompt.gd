extends Control
## 单选落点直接点场地。键盘焦点复用场区投影，鼠标交给 Field 的八边形命中测试。
signal picked(session: String, ticket: int, index: int)
const UI := preload("chrome.gd")
const Grid := preload("geometry.gd")
const Tempo := preload("duel_tempo.gd")
var tempo: Tempo
var _caption := UI.Style.label("",23,UI.GOLD)
var _buttons := {}
var _grid: Grid
var _cancel: Button
var _attack := false

func _ready() -> void:
	hide()
	mouse_filter = MOUSE_FILTER_IGNORE
	var bar := UI.strip(UI.GOLD)
	bar.content_margin_left = 48
	bar.content_margin_right = 48
	bar.content_margin_top = 9
	bar.content_margin_bottom = 9
	_caption.z_index = 2
	_caption.mouse_filter = MOUSE_FILTER_IGNORE
	_caption.add_theme_stylebox_override("normal",bar)
	_caption.add_theme_font_override("font",get_tree().root.get_meta("card_heading"))
	add_child(_caption)
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)

func clear() -> void:
	hide()
	if _cancel:
		remove_child(_cancel)
		_cancel.queue_free()
		_cancel = null
	for button in _buttons.values():
		remove_child(button)
		button.queue_free()
	_buttons.clear()

func offer(frame: Dictionary, decision: RefCounted, grid: Grid, words: Dictionary) -> void:
	clear()
	var ask: Dictionary = frame.prompt
	if ask.get("type","") not in ["select_place","select_card"]: return
	var attack: bool = decision.attack_targeting()
	_attack = attack
	if (frame.invalid and not attack) or ask.min != 1 or ask.max != 1 or decision.multiple(): return
	# 普通攻击常附带一项取消。该项不占场格，仍要用本次询问给出的原始操作号。
	var cancel := {}
	if ask.cancel:
		if not attack: return
		for item in ask.choices:
			if item.kind=="cancel": cancel = item
		if not cancel: return
	if not decision.places or decision.places.size()!=ask.choices.size()-int(ask.cancel): return
	for key in decision.places:
		if not grid.rects.has(key) or decision.places[key].size()!=1: return
		if attack and decision.places[key][0].zone!="MonsterZone": return
		# 牌堆坐标只代表整个区域，即使只有一个候选也不能让玩家盲点整叠牌。
		if ask.type=="select_card" and decision.places[key][0].zone not in ["MonsterZone","SpellZone"]: return
	_grid = grid
	_caption.text = words["duel.retry_attack"] if frame.invalid else decision.title(words)
	_caption.reset_size()
	if cancel:
		_cancel = UI.button(self,"CancelAttack",words["play.cancel_attack"],
			picked.emit.bind(frame.session,ask.id,cancel.id))
		_cancel.z_index = 2
		_cancel.custom_minimum_size.x = 128
		_cancel.reset_size()
	for key in decision.places:
		var item: Dictionary = decision.places[key][0]
		var button := Button.new()
		button.name = "Zone_"+str(item.id)
		button.flat = true
		button.mouse_filter = MOUSE_FILTER_IGNORE
		button.accessibility_name = decision.caption(item,words,true)
		var focus := UI.Style.panel(Color("fff7a93c"),9)
		focus.set_border_width_all(3)
		focus.border_color = Color.WHITE
		button.add_theme_stylebox_override("focus",focus)
		button.pressed.connect(picked.emit.bind(frame.session,ask.id,item.id))
		add_child(button)
		_buttons[key] = button
	show()
	align()
	if not get_tree().root.get_meta("reduce_motion",false):
		_caption.modulate.a = 0.0
		tempo.tween(_caption).tween_property(_caption,"modulate:a",1.0,0.2)

func align() -> void:
	if not visible: return
	var y := 0.21
	for key in _buttons:
		var rect: Rect2 = _grid.rects[key]
		var button: Button = _buttons[key]
		button.size = rect.size-Vector2.ONE*10
		button.position = rect.position+Vector2.ONE*5
		if rect.get_center().y < size.y*0.42: y = 0.79
	if _attack and size.y>0.:
		# 以牌桌投影为准，在前场攻防数字和手牌之间定位，切换机位后仍避开目标。
		var front: Rect2 = _grid.rects.get("A:MonsterZone:2",Rect2())
		if front.has_area():
			var clearance := maxf(_caption.size.y,_cancel.size.y if _cancel else 0.)*.5+9.
			y = minf(front.end.y+clearance,size.y-clearance)/size.y
	var extra := _cancel.size.x+10. if _cancel else 0.
	_caption.position = Vector2((size.x-extra)*.5,size.y*y)-_caption.size*.5
	if _cancel:
		_cancel.position = Vector2(_caption.get_rect().end.x+10.,size.y*y-_cancel.size.y*.5)

func focus_action() -> void:
	if is_visible_in_tree() and _buttons: _buttons.values().front().grab_focus()
