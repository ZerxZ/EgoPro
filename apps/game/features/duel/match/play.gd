extends Control

signal restart
signal leave

const Layout := preload("res://features/duel/match/layout.gd")
const SleeveFallback := preload("res://generated/starcity/art/scenes/astral_frame.png")
var chain := preload("chain_policy.gd").new()
var _decision := preload("res://features/duel/match/decision.gd").new()
var _log := preload("res://features/duel/match/journal.gd").new()
var _banner := preload("turn_banner.gd").new()
var _words: Dictionary
var _read: Callable
var _answer: Callable
var _frame := {}
var _delay := 0.0
var _target := ""
var _attack_target := false
var _tall := false
var flat := false
var _full := false
var _show_info := false
var _show_commands := false
var _auto_commands := false
var _drawer_owner: WeakRef
var _pinned_card := ""
var _pin_time := 0

func setup(model: Dictionary, read: Callable, answer: Callable) -> void:
	_words = model.text
	var path: String = model.get("sleeve","")
	var sleeve: Texture2D = preload("res://generated/egogui/cards/sleeve.gd").get_texture(path) if path and ResourceLoader.exists(path) else SleeveFallback
	texture_filter = TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	$Toolbar.sleeve = sleeve
	$Field.sleeve = sleeve
	$Hand.sleeve = sleeve
	$Hand.words = _words
	_read = read
	_answer = answer
	_log.words = _words
	_log.record(_words["duel.start"])
	$Field.words = _words
	$Field.add_child(_banner)
	$Field.inspect.connect(_inspect)
	$Field.touched.connect(_touch)
	$Field.dropped.connect(_drop)
	for layer in [$Field,$Hand]:
		layer.hovered.connect(_hover)
		layer.clear_hover.connect($Quick.clear)
		layer.aim.connect(_aim)
		layer.released.connect($Trajectory.clear)
	$Hand.inspect.connect(_inspect)
	$Hand.tapped.connect(_touch)
	$Hand.drop.connect(func(key,point,setting): _drop(key,$Field.zone_at(point-$Field.position),setting))
	$Score.setup(_words,model.player_name)
	$Score.leave.connect(_leave)
	$Score.history.connect(open_history)
	$Score.inspect.connect(_open_info)
	$Toolbar.setup(_words)
	$Toolbar.switch_view.connect(switch_angle)
	$Toolbar.overview.connect(open_overview)
	$Toolbar.phase_menu.connect(choose_phase)
	$Toolbar.toggle_actions.connect(_toggle_commands)
	$Phases.setup(_words)
	$Phases.pick.connect(_pick)
	$Phases.request_menu.connect(choose_phase)
	$Quick.pick.connect(_pick)
	$Guide.setup(_words)
	$Guide.pick.connect(_pick)
	$Guide.cycle.connect(cycle_chain)
	$Commands.setup(_words)
	$Commands.change_chain.connect(cycle_chain)
	sync_chain()
	$Commands.inspect.connect(_inspect)
	$Commands.pick.connect(_pick)
	$Commands.undo.connect(_undo)
	$Commands.fill_counters.connect(_fill_counters)
	$Commands.submit.connect(_submit)
	$Commands.cancel.connect(_cancel)
	$Overlays.words = _words
	$Overlays.pick.connect(_pick)
	$Overlays.inspect.connect(_show_card)
	$Overlays.zone.connect(show_zone)
	$Overlays.pressed_again.connect(_second_tap)
	$Info.setup(_words)
	$Info.dismiss.connect(close_modal)
	$Cover.gui_input.connect(_dismiss)
	get_viewport().gui_focus_changed.connect(_guard_focus)
	resized.connect(_fit)
	_fit()

func _guard_focus(owner: Control) -> void:
	if not is_visible_in_tree() or $Info.has_modal(): return
	if $Overlays.visible and not $Overlays.is_ancestor_of(owner):
		$Overlays.reclaim_focus()
	elif $Cover.visible and not $Info.is_ancestor_of(owner): $Info.focus_drawer()

func _fit() -> void:
	if size.x < 1 or size.y < 1: return
	_tall = size.y>size.x
	if not _tall: $Cover.hide()
	var rects := Layout.regions(size)
	_full = rects.full
	$Info.visible = _show_info if _full else (not _tall or $Cover.visible)
	$Info.set_drawer(_tall)
	Layout.place($Field,rects.field)
	Layout.place($Dial,Rect2(Vector2.ZERO,size) if _full else rects.field)
	Layout.place($Phases,rects.field)
	Layout.place($Toolbar,rects.toolbar)
	$Toolbar.arrange(_full)
	if _full: $Guide.dock(rects.guide)
	_show_actions()
	Layout.place($Score,rects.score)
	$Score.arrange(_full)
	Layout.place($Commands,rects.commands)
	Layout.place($Info,rects.inspector)
	$Overlays.dock(rects.commands if _full else Rect2())
	$Quick.clear()
	cancel_drag()
	$Field.switch_view(flat)
	Layout.place($Hand,$Field.grid.hand_band(rects.hand) if _full else rects.hand)
	$Phases.fit($Field.grid.phases,_full and not flat)
	$Hand.switch_view(flat)

func switch_angle() -> void:
	if $Info.has_modal() or $Cover.visible or $Overlays.visible: return
	flat = not flat
	$Toolbar.set_view(flat)
	_fit()

func _toggle_commands() -> void:
	_show_commands = not $Commands.visible
	_auto_commands = false
	_show_actions()
	if _show_commands: $Commands.focus_action()

func _show_actions() -> void:
	$Commands.visible = not _full or _show_commands or _auto_commands
	$Toolbar.show_commands($Commands.visible)
	$Guide.visible = not $Commands.visible
	_restore_focus.call_deferred()

func _restore_focus() -> void:
	if not is_visible_in_tree() or $Overlays.visible or $Cover.visible or $Info.has_modal(): return
	var owner := get_viewport().gui_get_focus_owner()
	if owner and owner.is_visible_in_tree() and not (owner is Button and owner.disabled): return
	if $Commands.visible: $Commands.focus_action()
	else: $Toolbar/Actions.grab_focus()

func _wait(key: String) -> void:
	_auto_commands = false
	_show_actions()
	$Commands.wait(key)
	$Guide.waiting(key)

func _process(delta: float) -> void:
	if not is_visible_in_tree(): return
	if $Overlays.visible or $Info.has_modal() or $Cover.visible:
		$Quick.clear()
		return
	_delay -= delta
	if _delay > 0 or not _read.is_valid(): return
	_delay = 0.08
	var frame: Dictionary = _read.call()
	if frame.is_empty(): return
	if frame.has("winner") or frame.has("error"):
		_finish(frame)
		return
	if frame.has("waiting") and not frame.has("prompt"):
		_wait(frame.waiting)
		return
	$Quick.clear()
	_log.track(frame,_frame)
	$Info.set_activations(frame.activated)
	if frame.turn != _frame.get("turn",0):
		var actor: String = _words["duel.enemy" if frame.team=="B" else "duel.you"]
		_banner.announce(_words,frame,actor)
	if not frame.prompt.is_empty(): _banner.clear()
	if _frame.get("hand",[]).is_empty() and not frame.hand.is_empty(): _inspect(frame.hand.front())
	_frame = frame
	cancel_drag()
	$Score.update_board(frame)
	$Toolbar.update_board(frame,_log.phase(frame),_log.new_effect)
	$Dial.turn(frame.team == "B")
	$Field.set_board(frame)
	$Hand.present(frame.hand)
	_decision.load_prompt(frame.prompt)
	_refresh()
	if frame.prompt.is_empty():
		_wait(frame.waiting)
		return
	_auto_commands = frame.invalid or frame.prompt.type not in ["select_idle_cmd","select_battle_cmd"]
	_show_actions()
	$Guide.offer(frame.prompt)
	$Commands.offer(_decision,frame.invalid)
	if _auto_commands and $Toolbar/Actions.has_focus(): $Commands.focus_action()
	if not frame.invalid:
		var auto := chain.automatic(frame.prompt)
		if auto:
			_pick(auto)
			return
		if frame.prompt.type == "select_position" and not _attack_target: return
	var dest := _target
	_target = ""
	var expected := "select_card" if _attack_target else "select_place"
	_attack_target = false
	if dest and frame.prompt.type==expected and _decision.places.has(dest) and not frame.invalid and not _decision.multiple():
		_touch(dest,$Field.anchor_of(dest))

func _refresh() -> void:
	var places := {} if _decision.submitted else _decision.places
	var selected := _decision.ordered()
	var choosing: bool = _decision.question.get("type","") not in ["select_idle_cmd","select_battle_cmd"]
	$Field.mark(places,selected,choosing)
	$Hand.mark(places,selected,not _decision.submitted and _decision.question.get("type","") in ["select_place","select_disfield"])
	$Phases.present(_frame,[] if _decision.submitted else _decision.question.get("choices",[]))
	$Toolbar.can_change_phase($Phases.available())

func _hover(key: String, region: Rect2) -> void:
	if not ($Overlays.visible or $Cover.visible or $Info.has_modal()):
		$Quick.offer(key,region,_decision,_words)

func _touch(key: String, anchor: Vector2) -> void:
	$Quick.clear()
	_pinned_card = ""
	var actions: Array = [] if _decision.submitted else _decision.places.get(key,[])
	if not actions.is_empty():
		var quick: bool = _decision.question.type in ["select_idle_cmd","select_battle_cmd"]
		if actions.size()==1 and (not quick or actions.front().kind == "attack"):
			_pick(actions.front())
		else:
			if quick:
				_pinned_card = key
				_pin_time = Time.get_ticks_msec()
			$Overlays.context(actions,anchor,_decision)
	elif key in ["A:Grave","A:Removed","A:Extra","B:Grave","B:Removed"] and _frame:
		show_zone(key.get_slice(":",1),key.begins_with("B:"))
	elif _tall and (key.begins_with("A:Hand:") or $Field.has_card(key)):
		_open_info()
	elif _full and not _show_info and (key.begins_with("A:Hand:") or $Field.has_card(key)):
		_open_info()

func _second_tap(point: Vector2) -> void:
	var key: String = $Hand.card_at(point)
	if not key: key = $Field.zone_at(point-$Field.position)
	if key and key == _pinned_card and Time.get_ticks_msec()-_pin_time <= 320:
		var action: Dictionary = preload("action_ribbon.gd").primary(_decision.places.get(key,[]))
		if action:
			$Overlays.close()
			_pick(action)
		return
	$Overlays.close()

func _aim(key: String, origin: Vector2, tip: Vector2) -> void:
	var options: Array = _decision.places.get(key,[])
	if _decision.submitted or not options: return
	var attack := options.any(func(c): return c.kind=="attack")
	$Trajectory.aim(origin,tip,attack,$Field.target_at(tip,attack))

func _drop(key: String, dest: String, setting := false) -> void:
	if _decision.submitted or not dest: return
	var options: Array = _decision.places.get(key,[])
	if options.is_empty(): return
	if dest == "forward":
		var attacks := options.filter(func(c): return c.kind == "attack")
		if attacks.size()==1: _pick(attacks.front())
		elif attacks: $Overlays.context(attacks,$Field.anchor_of(key),_decision)
		return
	var attack: bool = dest.begins_with("B:MonsterZone") or (dest.begins_with("EM:") and $Field.enemy_at(dest))
	if dest.begins_with("EM:") and not attack and options.any(func(c): return c.kind == "attack"): return
	var matches: Array = _decision.drop_choices(options,dest,setting)
	if matches.size()==1:
		_targeted(matches.front(),dest,attack)
	elif matches.size()>1:
		_pinned_card = ""
		$Overlays.context(matches,$Field.anchor_of(dest),_decision,_targeted.bind(dest,attack))

func _targeted(choice: Dictionary, dest: String, attack: bool) -> void:
	_attack_target = attack
	_target = dest
	_pick(choice)

func _pick(choice: Dictionary) -> void:
	$Quick.clear()
	if _decision.submitted: return
	if not choice.card.is_empty(): _inspect(choice.card)
	if choice.kind == "to_end_phase" and _decision.places:
		$Overlays.confirm(_words["duel.finish"],_words["duel.finish_note"],_words["duel.pass"],
			_send.bind([choice.id]),_words["duel.resume"])
	elif _decision.multiple() and choice.kind not in ["finish","cancel","keep_order"]:
		_decision.toggle(choice.id)
		$Commands.refresh(_decision)
		_refresh()
	else:
		_send([choice.id])

func _submit() -> void:
	if _decision.valid_count(): _send(_decision.picked)

func _fill_counters() -> void:
	if _decision.submitted or not _decision.counters(): return
	_decision.fill_counters()
	$Commands.refresh(_decision)
	_refresh()

func _undo() -> void:
	if not _decision.picked or _decision.submitted: return
	_decision.picked.pop_back()
	$Commands.refresh(_decision)
	_refresh()

func _cancel() -> void:
	if not _decision.question.get("cancel",false): return
	for item in _decision.question.choices:
		if item.kind in ["cancel","finish","pass_chain","no"]:
			_send([item.id])
			return
	_send([])

func _send(ids: Array) -> void:
	if _decision.submitted or _decision.question.is_empty(): return
	if _answer.call(_frame.session,_decision.question.id,PackedInt32Array(ids)):
		_decision.submitted = true
		_wait("duel.sent")
		_refresh()

func _finish(result: Dictionary) -> void:
	_banner.clear()
	$Quick.clear()
	cancel_drag()
	set_process(false)
	if result.has("winner"):
		$Overlays.settlement(result,restart.emit,leave.emit)
	else:
		$Overlays.confirm(_words["duel.title"],_words[result.error],_words["duel.again"],
			restart.emit,_words["duel.prep"],leave.emit)

func _inspect(card: Dictionary) -> void:
	if not $Overlays.visible and not $Cover.visible: $Info.inspect(card)

func _show_card(card: Dictionary) -> void:
	if _full:
		_show_info = true
		$Info.show()
		$Info.inspect(card)
		return
	_inspect(card)
	_open_info()

func _open_info() -> void:
	$Quick.clear()
	cancel_drag()
	if _full:
		_show_info = not _show_info
		$Info.visible = _show_info
	elif _tall:
		var focus := get_viewport().gui_get_focus_owner()
		_drawer_owner = weakref(focus) if focus else null
		$Cover.show()
		$Info.show()
		$Info.focus_drawer()
	else: $Info.open_zoom()

func _dismiss(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed or event is InputEventScreenTouch and event.pressed:
		close_modal()
		accept_event()

func _leave() -> void:
	$Overlays.confirm(_words["duel.leave_title"],_words["duel.leave_note"],_words["duel.leave"],leave.emit,_words["duel.keep"])

func close_modal() -> bool:
	if cancel_drag(): return true
	if $Info.close_modal() or $Overlays.close() or $Overlays.locked: return true
	if $Cover.visible:
		$Cover.hide()
		$Info.hide()
		var focus: Control = _drawer_owner.get_ref() if _drawer_owner else null
		if focus and focus.is_visible_in_tree(): focus.grab_focus()
	elif not _decision.submitted and _decision.picked:
		_undo()
	elif not _decision.submitted and _decision.question.get("cancel",false):
		_cancel()
	else: _leave()
	return true

func cancel_drag() -> bool:
	var hand: bool = $Hand.cancel_drag()
	return $Field.cancel_drag() or hand

func open_history() -> void:
	$Quick.clear()
	cancel_drag()
	$Overlays.history(_log.entries)

func open_overview() -> void:
	$Quick.clear()
	cancel_drag()
	$Overlays.overview(_frame)

func show_zone(zone: String, enemy := false) -> void:
	$Quick.clear()
	cancel_drag()
	var key := ("Opponent" if enemy else "")+zone
	if not _frame.has(key): return
	var caption: String = _words["table.pile"].format({"side":_words["duel.enemy" if enemy else "duel.you"],
		"zone":_words["zone."+zone],"n":_frame[key].size()})
	$Overlays.cards(caption,_frame[key],key)

func choose_phase() -> void:
	if _decision.submitted: return
	var phases: Array = _decision.question.get("choices",[]).filter(
		func(item): return item.kind in ["to_m2","to_battle_phase","to_end_phase"])
	if phases:
		$Quick.clear()
		cancel_drag()
		_pinned_card = ""
		$Overlays.context(phases,$Commands.position+Vector2($Commands.size.x/2,80),_decision)

func cycle_chain() -> void:
	chain.cycle()
	sync_chain()

func sync_chain() -> void:
	$Commands.show_chain(chain.mode())
	$Guide.show_chain(chain.mode())

func quick_confirm() -> void:
	if cancel_drag(): return
	if $Quick.visible:
		$Quick.clear()
		return
	if _decision.submitted: return
	var skip := chain.pass_option(_decision.question)
	if _decision.picked and _decision.valid_count(): _submit()
	elif _decision.picked: _undo()
	elif skip: _pick(skip)
	elif _decision.question.get("cancel",false): _cancel()
