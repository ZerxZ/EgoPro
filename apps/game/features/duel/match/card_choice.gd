extends PanelContainer
## 选牌窗只持有当次询问的图像和焦点，确认与撤回都交回桌面处理。
signal picked(session: String, ticket: int, index: int)
signal decrement(session: String, ticket: int, index: int)
signal inspect(card: Dictionary)
signal preview(card: Dictionary)
signal submit
signal undo
signal cancel
signal fill_counters

const UI := preload("chrome.gd")
const Tile := preload("choice_card.gd")
const Decision := preload("decision.gd")
const Level := preload("material_level.gd")
const Arrow := preload("res://generated/starcity/art/icons/chevron-right.svg")
const Tempo := preload("duel_tempo.gd")
const ENTRY := 0.32
var tempo: Tempo
const TYPES := ["select_card","select_tribute","select_unselect","select_sum","select_counter",
	"sort_card","sort_chain","select_chain"]
const STEPS := ["finish","cancel","pass_chain","keep_order"]
var _words: Dictionary
var _sleeve: Texture2D
var _subject := {}
var _chain_detail := false
var _sequence := false
var _selected_id := -1
var _previous: Button
var _next: Button
var _submit: Button
var _undo: Button
var _fill: Button
var _motion: Tween
var _tuner := Level.new()
var _target := Level.new()

func setup(words: Dictionary, back: Texture2D) -> void:
	_words = words
	%ResponseBar.inspect.connect(inspect.emit)
	_sleeve = back
	UI.panel(self,UI.LIGHT,14)
	%Question.add_theme_font_override("font",get_tree().root.get_meta("card_heading"))
	%Count.add_theme_font_override("font",get_tree().root.get_meta("card_emphasis"))
	%Count.add_theme_color_override("font_color",UI.GOLD)
	%Gallery.add_theme_stylebox_override("panel",UI.Style.panel(Color("103151"),5))
	UI.dress(%InspectCandidate)
	%InspectCandidate.add_theme_constant_override("icon_max_width",24)
	%InspectCandidate.pressed.connect(func(): inspect.emit(_subject))
	UI.dress(%FoldCandidates)
	_chevron(%FoldCandidates,PI*0.5)
	%FoldCandidates.pressed.connect(_fold)
	_previous = _arrow(-1)
	%Row.move_child(_previous,0)
	_next = _arrow(1)
	%Row.add_child(_tuner)
	%Row.move_child(_tuner,0)
	_tuner.setup(false,words)
	%Row.add_child(_target)
	_target.setup(true,words)
	%Track.get_h_scroll_bar().value_changed.connect(func(_v): _limits())
	%Track.get_h_scroll_bar().changed.connect(_limits)
	%Track.gui_input.connect(_scroll)
	get_parent_control().resized.connect(_fit)

func _chevron(button: Button, angle: float) -> void:
	var icon := TextureRect.new()
	icon.texture = Arrow
	icon.mouse_filter = MOUSE_FILTER_IGNORE
	icon.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	button.add_child(icon)
	icon.set_anchors_and_offsets_preset(PRESET_CENTER)
	icon.size = Vector2(30,30)
	icon.pivot_offset = icon.size/2
	icon.position = button.size/2-icon.pivot_offset
	icon.rotation = angle

func _arrow(direction: int) -> Button:
	var button := UI.button(%Row,"NextPage" if direction==1 else "PreviousPage","",_page.bind(direction),false,74)
	button.custom_minimum_size.x = 44
	button.size_flags_vertical = SIZE_SHRINK_CENTER
	button.accessibility_name = _words["inspect.next" if direction==1 else "inspect.previous"]
	_chevron(button,0.0 if direction>0 else PI)
	return button

func clear() -> void:
	%ResponseBar.clear()
	if _motion: _motion.kill()
	hide()
	mouse_behavior_recursive = MOUSE_BEHAVIOR_INHERITED
	focus_behavior_recursive = FOCUS_BEHAVIOR_INHERITED
	UI.empty(%Cards)
	UI.empty(%Actions)
	%Sequence.clear()
	_tuner.hide()
	_target.hide()
	_sequence = false
	_subject = {}
	_selected_id = -1
	_chain_detail = false
	_undo = null
	_fill = null
	_submit = null

func offer(frame: Dictionary, decision: Decision) -> void:
	clear()
	var ask := decision.question
	if ask.get("type","") not in TYPES: return
	if not ask.choices.any(func(c): return c.kind not in STEPS): return
	%ResponseBar.present(ask,_words)
	decision.confirm_single = not decision.multiple()
	if ask.type=="select_sum" and ask.purpose=="synchro" and ask.sum.exact and ask.sum.locked==1 and (
		ask.max==1 and ask.min==1 and ask.choices.size()==1 and decision.locked_totals.is_valid_int() and
		int(decision.locked_totals) in range(1,13) and ask.sum.target in range(1,13)):
		_tuner.present(int(decision.locked_totals),false)
		_target.present(ask.sum.target,false)
	_sequence = decision.multiple() and not decision.counters() and not _tuner.visible
	_chain_detail = ask.type=="select_chain" and ask.choices.any(func(c): return not c.effect.is_empty())
	%Question.text = _words["duel.retry"] if frame.invalid else decision.title(_words)
	%Question.tooltip_text = %Question.text
	var has_cancel := false
	for option in ask.choices:
		var action := picked.emit.bind(frame.session,ask.id,option.id)
		if option.kind in STEPS:
			_action("Pick_"+str(option.id),option.label,action)
			has_cancel = has_cancel or option.kind!="keep_order"
			continue
		var tile := Tile.new()
		tile.name = "Candidate_"+str(option.id)
		%Cards.add_child(tile)
		tile.setup(option,decision,_words,_sleeve)
		tile.pressed.connect(action)
		if decision.counters():
			tile.decrement.connect(decrement.emit.bind(frame.session,ask.id,option.id))
		tile.mouse_entered.connect(_look.bind(option))
		tile.focus_entered.connect(_look.bind(option))
	if ask.cancel and not has_cancel: _action("Cancel",_words["play.cancel"],cancel.emit)
	if decision.counters(): _fill = _action("Fill",_words["duel.counter_fill"],fill_counters.emit)
	if decision.multiple(): _undo = _action("Undo",_words["duel.undo"],undo.emit)
	_submit = _action("Submit",_words["duel.submit"],submit.emit,true)
	_submit.tooltip_text = _words["duel.submit"]
	_expanded(true)
	show()
	%Track.scroll_horizontal = 0
	refresh(decision)
	focus_action()
	_fit()
	modulate = Color.WHITE
	if entry_time()>0:
		_motion = tempo.tween(self).set_parallel().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		_motion.tween_property(self,"position:y",position.y,ENTRY).from(position.y+72)
		_motion.tween_property(self,"modulate:a",1.0,ENTRY*0.72).from(0.0)

func entry_time() -> float:
	return 0.0 if get_tree().root.get_meta("reduce_motion",false) else ENTRY/tempo.rate

func _action(id: String, caption: String, action: Callable, accent := false) -> Button:
	var btn := UI.button(%Actions,id,caption,action,accent)
	btn.custom_minimum_size.x = maxf(148 if accent else 99,caption.length()*20+34)
	return btn

func _look(item: Dictionary) -> void:
	if _chain_detail and _selected_id>=0 and _selected_id!=item.id: return
	_subject = item.card
	if _chain_detail:
		%Effect.text = item.effect if item.effect else item.label
		%ChainDetail.scroll_vertical = 0
	%InspectCandidate.text = _subject.get("name",_words["inspect.hidden"])
	%InspectCandidate.disabled = _subject.is_empty()
	%InspectCandidate.tooltip_text = item.effect if item.effect else %InspectCandidate.text
	preview.emit(_subject)

func refresh(decision: Decision) -> void:
	_selected_id = decision.picked.back() if decision.picked else -1
	for tile in %Cards.get_children(): tile.refresh(decision,_words)
	if _sequence: %Sequence.refresh(decision,_words,%Cards.get_children())
	if _undo: _undo.disabled = decision.picked.is_empty()
	if _fill: _fill.disabled = decision.valid_count()
	_submit.disabled = not decision.valid_count()
	%Glass.material.set_shader_parameter("ready",0.0 if _submit.disabled else 1.0)
	var ask := decision.question
	%Count.tooltip_text = decision.material_totals(false) if ask.get("sum",{}) else ""
	%Count.add_theme_color_override("font_color",UI.LIGHT if ask.get("sum",{}) and _submit.disabled else UI.GOLD)
	if _tuner.visible:
		_target.present(ask.sum.target,not _submit.disabled)
		%Count.text = decision.summary(_words)
	elif decision.confirm_single or ask.type=="select_card" and ask.min==ask.max:
		%Count.text = "%d  /  %d" % [decision.picked.size(),1 if decision.confirm_single else ask.max]
	else: %Count.text = decision.summary(_words)
	if decision.picked:
		for tile in %Cards.get_children():
			if tile.item.id==decision.picked.back(): _look(tile.item)

func _fit() -> void:
	if not visible: return
	if _motion: _motion.kill()
	modulate = Color.WHITE
	var dim := get_parent_control().size
	var room := dim.x-48 if dim.y>dim.x else dim.x-2*clampf(dim.x*0.20+16,320,405)
	var count: int = %Cards.get_child_count()
	var minimum := maxf(508 if count==1 else 588,%Actions.get_combined_minimum_size().x+258)
	if _sequence or _tuner.visible: minimum = maxf(minimum,718)
	var width := minf(clampf(count*159+52,minimum,1030),room)
	var pages: bool = %Cards.get_child_count()*159-8>width-28
	_previous.visible = pages
	_next.visible = pages
	size = Vector2(width,0)
	position = Vector2((dim.x-size.x)*0.5,dim.y-size.y-14)

func _limits() -> void:
	var bar: HScrollBar = %Track.get_h_scroll_bar()
	_previous.disabled = bar.value<=0
	_next.disabled = bar.value+bar.page>=bar.max_value-1
	for arrow in [_previous,_next]: arrow.modulate.a = 0.38 if arrow.disabled else 1.0

func _scroll(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed and event.button_index in [MOUSE_BUTTON_WHEEL_UP,MOUSE_BUTTON_WHEEL_DOWN]:
		%Track.scroll_horizontal += -159 if event.button_index==MOUSE_BUTTON_WHEEL_UP else 159
		accept_event()

func _page(direction: int) -> void:
	%Track.scroll_horizontal += direction*maxi(1,floori(%Track.size.x/159))*159

func _expanded(value: bool) -> void:
	%ResponseBar.expand(value)
	%Gallery.visible = value
	%Sequence.visible = value and _sequence
	%ChainDetail.visible = value and _chain_detail
	%Tools.visible = value
	%FoldCandidates.get_child(0).rotation = PI*0.5 if value else -PI*0.5
	%FoldCandidates.accessibility_name = _words["table.close" if value else "ask.select_card"]

func _fold() -> void:
	if _motion: _motion.kill()
	modulate = Color.WHITE
	_expanded(not %Gallery.visible)
	_fit()
	if %Gallery.visible: focus_action()
	else: %FoldCandidates.grab_focus()

func show_group(items: Array) -> void:
	if not %Gallery.visible: _fold()
	for tile in %Cards.get_children():
		if tile.item in items and tile.focus_option():
			%Track.ensure_control_visible(tile)
			return

func depart() -> float:
	if not visible or get_tree().root.get_meta("reduce_motion",false): return 0.0
	if _motion: _motion.kill()
	mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED
	focus_behavior_recursive = FOCUS_BEHAVIOR_DISABLED
	_motion = tempo.tween(self).set_parallel().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_IN)
	_motion.tween_property(self,"position:y",position.y+74,0.22)
	_motion.tween_property(self,"modulate:a",0.0,0.22)
	return 0.22

func focus_action() -> void:
	if not is_visible_in_tree(): return
	if %Gallery.visible:
		for tile in %Cards.get_children():
			if tile.item.id==_selected_id and tile.focus_option(): return
		for tile in %Cards.get_children():
			if tile.focus_option(): return
	%FoldCandidates.grab_focus()

func select_by_number(index: int) -> bool:
	if not %Gallery.visible or index<0 or index>=%Cards.get_child_count(): return false
	var tile: Button = %Cards.get_child(index)
	if tile.disabled: return false
	tile.grab_focus()
	tile.pressed.emit()
	return true
