extends Control

signal pick(choice: Dictionary)
signal inspect(card: Dictionary)
signal zone(pile: String, enemy: bool)
signal pressed_again(point: Vector2)

const UI := preload("res://features/duel/match/chrome.gd")
const Style := UI.Style
const Face := preload("res://generated/egogui/cards/card_face.gd")
const Readout := preload("readout.gd")
const CardAction := preload("card_action.gd")
var words: Dictionary
var locked := false
var log_open := false
var overview_open := false
var _box: PanelContainer
var _focus: WeakRef
var _pinned := false
var _anchor := Vector2.ZERO
var _body: VBoxContainer
var _rail := Rect2()
var _drawer := ""
var _center_size := Vector2.ZERO
var _shade: ColorRect
var _review: Control

func _ready() -> void:
	hide()
	resized.connect(_move)

func close() -> bool:
	if not visible or locked: return false
	log_open = false
	overview_open = false
	_drawer = ""
	hide()
	UI.empty(self)
	if _focus:
		var old: Control = _focus.get_ref()
		if old and old.is_inside_tree() and old.is_visible_in_tree(): old.grab_focus()
	return true

func dock(rect: Rect2) -> void:
	_rail = rect
	_move()

func _open(caption: String, pin: bool, dim: Vector2, drawer := "") -> void:
	close()
	_drawer = drawer
	_center_size = dim
	var focus := get_viewport().gui_get_focus_owner()
	_focus = weakref(focus) if focus else null
	_pinned = pin
	show()
	if not pin:
		_shade = preload("../screen_fill.gd").new()
		_shade.color = Color("020e20bf")
		_shade.mouse_filter = MOUSE_FILTER_IGNORE
		add_child(_shade)
	_box = PanelContainer.new()
	add_child(_box)
	if drawer == "actions":
		_box.add_theme_stylebox_override("panel",StyleBoxEmpty.new())
		_box.mouse_filter = MOUSE_FILTER_IGNORE
		_box.size = dim
		_move()
		return
	UI.panel(_box,UI.GOLD,16)
	_box.size = dim
	_body = Style.column(_box,10)
	var title := Style.label(caption,21,UI.GOLD)
	title.clip_text = true
	title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	if pin: title.add_theme_font_size_override("font_size",16)
	_body.add_child(title)
	_move()

func select_by_number(index: int) -> bool:
	if not _pinned or not visible: return false
	var actions := _box.find_children("Act_*","Button",true,false)
	if index < 0 or index >= actions.size(): return false
	actions[index].pressed.emit()
	return true

func reclaim_focus() -> void:
	if is_instance_valid(_review) and _review.is_visible_in_tree():
		_review.focus_safe()
		return
	var resume := find_child("Act_*" if _drawer == "actions" else "Resume",true,false) as Button
	if resume: resume.grab_focus()

func _move() -> void:
	if not is_instance_valid(_box) or not visible: return
	if not _pinned:
		var docked := _rail.has_area() and not _drawer.is_empty()
		_shade.visible = not docked
		if docked:
			_box.size = Vector2(414 if _drawer == "cards" else _rail.size.x,_rail.size.y)
			_box.position = Vector2(_rail.end.x-_box.size.x,_rail.position.y)
			return
		_box.size = _center_size
		_box.position = (size-_box.size)/2
		return
	var spot := _anchor-Vector2(_box.size.x/2,_box.size.y+(6 if _drawer=="actions" else 14))
	if spot.y<70: spot.y = _anchor.y+90
	_box.position = spot.clamp(Vector2(15,10),size-_box.size-Vector2(15,10))

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed or event is InputEventScreenTouch and event.pressed:
		accept_event()
		if _pinned and ((event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT) or event is InputEventScreenTouch):
			pressed_again.emit(event.position)
		else: close()

func _apply(action: Callable) -> void:
	locked = false
	close()
	action.call()

func confirm(title: String, note: String, yes: String, action: Callable, no: String, reject: Callable = Callable()) -> void:
	_open(title,false,Vector2(540,235))
	var msg := Style.label(note,20,Color.WHITE)
	msg.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	Style.fill(msg,true)
	_body.add_child(msg)
	var row := Style.row(_body)
	var back := UI.button(row,"Resume",no,_apply.bind(reject) if reject.is_valid() else close)
	var ok := UI.button(row,"Accept",yes,_apply.bind(action))
	Style.fill(back)
	Style.fill(ok)
	locked = reject.is_valid()
	back.grab_focus()

func guard(person: Dictionary, items: Array[Dictionary], frame: Dictionary, allow: Callable, takeover: Callable, info: Control) -> void:
	close()
	var focus := get_viewport().gui_get_focus_owner()
	_focus = weakref(focus) if focus else null
	_pinned = false
	locked = true
	show()
	_review = preload("partner_review.tscn").instantiate()
	add_child(_review)
	_review.accepted.connect(_apply.bind(allow),CONNECT_ONE_SHOT)
	_review.declined.connect(_apply.bind(takeover),CONNECT_ONE_SHOT)
	_review.setup(words,person,items,frame,info)

func restore_review() -> bool:
	return is_instance_valid(_review) and _review.is_visible_in_tree() and _review.restore()

func settlement(result: Dictionary, rematch: Callable, leave: Callable, retry_save: Callable) -> void:
	if result.has("earned"):
		_challenge(result,leave,retry_save)
		return
	var height := 560 if result.has("family_note") else 490
	_open(words["duel.title"],false,Vector2(770,height) if result.has("partners") else Vector2(630,382))
	Readout.result(_body,words,result)
	if result.has("family_note"):
		var line := Style.label(result.family_note,21,UI.GOLD)
		line.name = "FamilyMatchNote"
		line.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		line.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		_body.add_child(line)
	var row := Style.row(_body,12)
	if result.get("local_trial",false):
		var workshop := UI.button(row,"ReturnWorkshop",words["workshop.return"],_apply.bind(leave),true)
		Style.fill(workshop)
		locked = true
		workshop.grab_focus()
		return
	var back := UI.button(row,"Resume",words["duel.prep"],_apply.bind(leave))
	var again := UI.button(row,"Accept",words["duel.again"],_apply.bind(rematch),true)
	Style.fill(back)
	Style.fill(again)
	locked = true
	back.grab_focus()

func _challenge(result: Dictionary, leave: Callable, retry_save: Callable) -> void:
	_open(words["challenge.title"],false,Vector2(630,446))
	Readout.result(_body,words,result)
	var failed := result.has("save_error")
	var note: String = words["challenge.recorded"]
	if failed:
		note = words["challenge.unsaved"]+"  ·  "+words.get(result.save_error,"")
	elif result.earned>0:
		note = words["challenge.earned"].format({"dp":result.earned})
		if result.has("reward_pack"): note += words["booster.award"].format(result)
	var label := Style.label(note,21,UI.PINK if failed else UI.GOLD)
	label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_body.add_child(label)
	var row := Style.row(_body,12)
	locked = true
	if failed:
		# 写入仍失败时保留同一结算页，允许再次保存原战果。
		Style.fill(UI.button(row,"DiscardChallenge",words["challenge.leave"],leave))
		var retry := UI.button(row,"RetryChallenge",words["challenge.retry_save"],retry_save,true)
		Style.fill(retry)
		retry.grab_focus()
	else:
		var back := UI.button(row,"ReturnChallenge",words["challenge.return"],leave,true)
		Style.fill(back)
		back.grab_focus()

func history(events: Array[Dictionary]) -> void:
	_open(words["duel.history"]+"  "+str(events.size()),false,Vector2(580,minf(size.y-80,695)),"history")
	log_open = true
	var list := UI.scroll(_body)
	for i in range(events.size()-1,-1,-1):
		Readout.entry(list,events[i],_apply.bind(inspect.emit.bind(events[i].card)))
	UI.button(_body,"Resume",words["duel.keep"],close).grab_focus()

func cards(title: String, items: Array, current: String) -> void:
	_open(title,false,Vector2(430,668),"cards")
	var tabs := Style.row(_body,4)
	for pile: String in ["Grave","Removed","Extra","OpponentGrave","OpponentRemoved"]:
		var select := zone.emit.bind(pile.trim_prefix("Opponent"),pile.begins_with("Opponent"))
		var tab := UI.button(tabs,"Zone_"+pile,words["table.pile."+pile],_apply.bind(select),pile==current,42)
		tab.add_theme_font_size_override("font_size",15)
		Style.fill(tab)
	var list := UI.scroll(_body)
	if items.is_empty(): list.add_child(Style.label(words["duel.empty"],20,Color.WHITE))
	var grid := GridContainer.new()
	grid.columns = 3
	grid.add_theme_constant_override("h_separation",7)
	grid.add_theme_constant_override("v_separation",9)
	list.add_child(grid)
	for card in items:
		var b := UI.button(grid,"View_"+str(grid.get_child_count()),"",_apply.bind(inspect.emit.bind(card)))
		b.custom_minimum_size = Vector2(112,155)
		b.accessibility_name = card.get("name",words["duel.hidden"])
		b.tooltip_text = b.accessibility_name
		b.disabled = card.is_empty() or card.get("hidden",false)
		if _rail.has_area() and not b.disabled:
			b.mouse_entered.connect(inspect.emit.bind(card))
			b.focus_entered.connect(inspect.emit.bind(card))
		var face := Face.new()
		b.add_child(face)
		face.set_anchors_and_offsets_preset(PRESET_FULL_RECT,PRESET_MODE_MINSIZE,5)
		face.setup(card,true)
		if card.has("effect_key"):
			var used := TextureRect.new()
			used.mouse_filter = MOUSE_FILTER_IGNORE
			used.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
			used.texture = preload("choice_mark.svg")
			b.add_child(used)
			used.position = Vector2(3,62)
			used.size = Vector2(30,30)
	UI.button(_body,"Resume",words["duel.keep"],close).grab_focus()

func overview(frame: Dictionary) -> void:
	_open(words["table.summary"],false,Vector2(660,526))
	overview_open = true
	if frame:
		var row := Style.row(_body,16)
		for side in ["a","b"]:
			var data: Dictionary = frame[side]
			var enemy: bool = side == "b"
			var stack := Style.column(row,6)
			Style.fill(stack)
			var who: String = words["duel.enemy" if enemy else "duel.you"]
			stack.add_child(Style.label(who+"    LP "+str(data.lp),21,UI.PINK if enemy else UI.LIGHT))
			for pile in ["Hand","Deck","Extra","Grave","Removed"]:
				var n: int = data.hand if pile == "Hand" else data[pile]
				var caption: String = words["table.card_count"].format({"zone":words["zone."+pile],"n":n})
				if frame.has(("Opponent" if enemy else "")+pile):
					UI.button(stack,side+"_"+pile,caption,_apply.bind(zone.emit.bind(pile,enemy)),false,42)
				else:
					var label := Style.label(caption,19,Color.WHITE)
					label.custom_minimum_size.y = 42
					label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
					stack.add_child(label)
	for key in ["table.keys","table.piles","table.drag","table.selection"]:
		var tip := Style.label(words[key],17,UI.LIGHT)
		tip.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		_body.add_child(tip)
	UI.button(_body,"Resume",words["duel.keep"],close).grab_focus()

func context(items: Array, anchor: Vector2, decision: RefCounted, on_pick := Callable()) -> void:
	if items.is_empty(): return
	if items.all(func(c): return c.zone == "Extra" and not c.card.is_empty() and c.kind in ["spsummon","activate"]):
		_open(words["zone.Extra"],false,Vector2(790,545))
		var gallery := preload("extra_gallery.gd").new()
		_body.add_child(gallery)
		gallery.cancelled.connect(close)
		gallery.chosen.connect(func(item: Dictionary):
			_apply(on_pick.bind(item) if on_pick.is_valid() else pick.emit.bind(item)))
		gallery.present(items,words)
		return
	_anchor = anchor
	if CardAction.supports(items, decision):
		_open("", true, CardAction.extent(items.size()), "actions")
		var row := Style.row(_box, CardAction.GAP)
		row.mouse_filter = MOUSE_FILTER_IGNORE
		for item in items:
			var action := CardAction.new()
			row.add_child(action)
			var callback := on_pick.bind(item) if on_pick.is_valid() else pick.emit.bind(item)
			action.setup(item, words, _apply.bind(callback), true)
		row.get_child(0).grab_focus()
		return
	var many: bool = items.any(func(item): return item.card != items.front().card)
	var title: String = words["duel.action"] if many else items.front().card.get("name",words["duel.action"])
	_open(title,true,Vector2(326,135+mini(items.size(),4)*(76 if many else 57)))
	var list := UI.scroll(_body)
	for item in items:
		var label: String = decision.caption(item,words,many)
		var choice := on_pick.bind(item) if on_pick.is_valid() else pick.emit.bind(item)
		var button := UI.button(list,"Act_"+str(item.id),label,_apply.bind(choice),true)
		button.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		if many: button.custom_minimum_size.y = 68
		button.tooltip_text = item.effect if item.effect else label
	UI.button(_body,"Resume",words["play.cancel"],close,false,40)
	list.get_child(0).grab_focus()
