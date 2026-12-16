extends Node
## 局内按键只操作当前询问。上层弹窗拦截输入，只有明确离场才弹离场确认。
@onready var play = get_parent()

func _notification(what: int) -> void:
	if what == NOTIFICATION_APPLICATION_FOCUS_OUT and is_node_ready():
		if play.chain.overridden():
			play.chain.reset_keys()
			play.sync_chain()
		play.cancel_drag()

func _input(event: InputEvent) -> void:
	if not play.is_visible_in_tree(): return
	# 弹窗可能在一次长按期间打开。松键仍要还原连锁策略，但不截获输入。
	if event is InputEventKey and not event.pressed and event.keycode in [KEY_A,KEY_S]:
		if play.chain.hold(event.keycode,false): play.sync_chain()
		return
	if event is InputEventMouseButton and not event.pressed and event.button_index == MOUSE_BUTTON_RIGHT:
		if play.chain.hold(MOUSE_BUTTON_RIGHT,false): play.sync_chain()
		return
	if play.scouting(): return
	if play.get_node("Info").has_modal():
		if event is InputEventKey and event.keycode == KEY_TAB and event.pressed and not event.echo:
			play.close_modal()
			get_viewport().set_input_as_handled()
		return
	var owner := get_viewport().gui_get_focus_owner()
	if owner is LineEdit or owner is TextEdit: return
	if _handle(event): get_viewport().set_input_as_handled()

func _handle(event: InputEvent) -> bool:
	var right: bool = event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_RIGHT
	var key: Key = KEY_NONE
	if event is InputEventKey and not event.echo:
		key = event.keycode
		if not event.pressed: return false
	var overlays = play.get_node("Overlays")
	if overlays.visible or play.get_node("Cover").visible:
		if overlays.visible and key in [KEY_1,KEY_2,KEY_3,KEY_4,KEY_5,KEY_6]:
			return overlays.select_by_number(key-KEY_1)
		if right or (key in [KEY_I,KEY_L] and overlays.log_open) or (key==KEY_O and overlays.overview_open) or (key==KEY_TAB and play.get_node("Cover").visible):
			play.close_modal()
			return true
		if key == KEY_TAB:
			_step_focus(overlays if overlays.visible else play.get_node("Info"),event.shift_pressed)
			return true
		return false
	if play.resolving() and key in [KEY_SPACE,KEY_K,KEY_N]:
		match key:
			KEY_SPACE: play.skip_cue()
			KEY_K: play._resolution.toggle_pause()
			KEY_N: play._resolution.step_once()
		return true
	if play.get_node("Entrance").visible and key==KEY_SPACE:
		play.get_node("Entrance").finish()
		return true
	for prompt in [play.get_node("OpeningPrompt"),play.get_node("CenterPrompt"),play.get_node("CardChoice")]:
		if not prompt.visible: continue
		if key in [KEY_1,KEY_2,KEY_3,KEY_4,KEY_5,KEY_6,KEY_7,KEY_8,KEY_9]:
			return prompt.select_by_number(key-KEY_1)
		if key == KEY_TAB:
			_step_focus(prompt,event.shift_pressed)
			return true
	var hand = play.get_node("Hand")
	if hand.dragging() and (right or key in [KEY_SHIFT,KEY_SPACE] or
			(event is InputEventScreenTouch and event.pressed and event.index != hand.pointer())):
		hand.toggle_set()
		return true
	if right:
		if not _idle_for_timing():
			play.quick_confirm()
		elif not play.cancel_drag() and play.chain.hold(MOUSE_BUTTON_RIGHT,true):
			play.sync_chain()
		return true
	if key == KEY_NONE: return false
	match key:
		KEY_ESCAPE: return play.cancel_drag()
		KEY_A, KEY_S:
			if play.chain.hold(key,true): play.sync_chain()
		KEY_C: play.cycle_chain()
		KEY_V: play.switch_angle()
		KEY_F: play.get_node("DuelSpeed").toggle_speed()
		KEY_M: return play.is_processing() and play.get_node("DuelMusic").toggle_mute(event)
		KEY_O: play.open_overview()
		KEY_BRACKETLEFT: play.get_node("Info").browse(-1)
		KEY_BRACKETRIGHT: play.get_node("Info").browse(1)
		KEY_L, KEY_I: play.open_history()
		KEY_P: play.choose_phase()
		KEY_G: play.show_zone("Grave")
		KEY_E: play.show_zone("Extra")
		KEY_B: play.show_zone("Removed")
		KEY_TAB: play._open_info()
		KEY_BACKSPACE: play._undo()
		KEY_ENTER:
			# 查卡、换选和调速按键不能被当成提交。
			var owner := get_viewport().gui_get_focus_owner()
			if owner is Button and (owner==play.get_node("DuelSpeed") or play._timing.is_ancestor_of(owner)
					or play.get_node("CardChoice").is_ancestor_of(owner)):
				return false
			if not play._decision.valid_count(): return false
			play._submit()
		_: return false
	return true

func _idle_for_timing() -> bool:
	if not play._timing.visible or play.get_node("Quick").visible: return false
	for panel in ["OpeningPrompt","CenterPrompt","CardChoice"]:
		if play.get_node(panel).visible: return false
	var decision = play._decision
	if decision.submitted: return true
	return decision.picked.is_empty() and not decision.question.get("cancel",false) and (
		decision.question.get("type","") in ["","select_idle_cmd","select_battle_cmd"])

func _step_focus(panel: Control, reverse: bool) -> void:
	var buttons := panel.find_children("*","Button",true,false).filter(
		func(b): return b.is_visible_in_tree() and not b.disabled)
	if buttons.is_empty(): return
	var current := buttons.find(get_viewport().gui_get_focus_owner())
	buttons[posmod(current+(-1 if reverse else 1),buttons.size())].grab_focus()
