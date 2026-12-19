extends Control

signal restart
signal retry_save
signal leave
signal interrupted(result: Dictionary)
signal speed_changed(fast: bool)

const Layout := preload("res://features/duel/match/layout.gd")
const SleeveFallback := preload("res://generated/starcity/art/scenes/astral_frame.png")
var chain := preload("chain_policy.gd").new()
var _timing := preload("timing_switch.gd").new()
var _resolution := preload("resolution.gd").new()
var _decision := preload("res://features/duel/match/decision.gd").new()
var _log := preload("res://features/duel/match/journal.gd").new()
var _lines := preload("../speech/duel_lines.gd").new()
var _opponent: String
const TagMatch := preload("tag_match.gd")
var _tag: TagMatch
var _banner := preload("turn_banner.gd").new()
var _field_prompt := preload("field_prompt.gd").new()
var _words: Dictionary
var _read: Callable
var _answer: Callable
var _fault: Callable
var _poll := 0.0
var _frame := {}
var _delay := 0.0
var _after_motion: Callable
var _target := ""
var _attack := preload("attack_intent.gd").new()
var _tall := false
const Views := preload("../spatial/views.gd")
var mode := Views.Mode.SPATIAL
var flat: bool:
	get: return mode==Views.Mode.FLAT
var _history := preload("live_history.gd").new()
var _full := false
var _show_info := true
var _show_commands := false
var _auto_commands := false
var _drawer_owner: WeakRef
var _pinned_card := ""
var _pin_time := 0

func setup(model: Dictionary, read: Callable, answer: Callable, scout: Callable, materials: Callable,
		fault: Callable = Callable()) -> void:
	_decision.preview_materials = materials
	_words = model.text
	$DuelSpeed.setup(_words)
	$DuelSpeed.changed.connect(speed_changed.emit)
	for view in [$Hand,$Entrance,$Dial,$Field,_banner,_field_prompt,$OpeningPrompt,$CenterPrompt,$CardChoice]:
		view.tempo = $DuelSpeed.tempo
	var path: String = model.get("sleeve","")
	var sleeve: Texture2D = preload("res://generated/egogui/cards/sleeve.gd").get_texture(path) if path and ResourceLoader.exists(path) else SleeveFallback
	texture_filter = TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	$Toolbar.sleeve = sleeve
	$Field.sleeve = sleeve
	$Hand.sleeve = sleeve
	$Hand.words = _words
	_read = read
	_answer = answer
	_fault = fault
	_log.words = _words
	_log.record(_words["duel.start"])
	add_child(_history)
	move_child(_history,$Commands.get_index())
	_history.setup(_words)
	_history.inspect.connect(_show_card)
	_history.present(_log.entries)
	$Guide.minimum_size_changed.connect(_dock_history)
	_resolution.visibility_changed.connect(_dock_history)
	_resolution.cue_started.connect(_review_cue)
	$Field.reprojected.connect(_refit_markers)
	$Field.words = _words
	$Field.add_child(_banner)
	$Field.add_child(_field_prompt)
	_field_prompt.picked.connect(_answer_prompt)
	# 导出后嵌套场景根节点的锚点可能被重置。两种居中询问始终铺满牌桌，选卡条自行定位。
	for modal in [$OpeningPrompt,$CenterPrompt]:
		modal.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	for prompt in [$OpeningPrompt,$CenterPrompt,$CardChoice]:
		prompt.setup(_words,sleeve)
		prompt.picked.connect(_answer_prompt)
	for prompt in [$CenterPrompt,$CardChoice]:
		prompt.inspect.connect(func(card: Dictionary):
			_inspect(card)
			$Info.open_zoom())
	$CardChoice.preview.connect(_inspect)
	$CardChoice.decrement.connect(_decrement)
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
	_opponent = model.rival.name
	var cast: Array = [model.rival]
	if model.get("tag_seats",[]).size()==4:
		_tag = TagMatch.new()
		cast = model.tag_seats.map(func(seat): return seat.person)
	_lines.setup(model.duel_lines,cast if model.speak else [])
	$Score.setup(_words,model.player_name,_opponent)
	$Score.leave.connect(_leave)
	$Score.history.connect(open_history)
	$Score.inspect.connect(_open_info)
	$Toolbar.setup(_words)
	if _tag: _tag.setup(self,model,scout)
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

	$Commands.setup(_words)
	add_child(_timing)
	move_child(_timing,$Quick.get_index())
	_timing.setup(_words)
	_timing.chosen.connect(_set_timing)
	add_child(_resolution)
	move_child(_resolution,$CardChoice.get_index())
	_resolution.setup($Field,$Score,_log)
	_resolution.strip.inspect.connect(_show_card)
	sync_chain()
	$Commands.inspect.connect(_inspect)
	$Commands.pick.connect(_pick)
	for choices in [$Commands,$CardChoice]:
		choices.undo.connect(_undo)
		choices.fill_counters.connect(_fill_counters)
		choices.submit.connect(_submit)
		choices.cancel.connect(_cancel)
	$Overlays.words = _words
	$Overlays.pick.connect(_pick)
	$Overlays.inspect.connect(_show_card)
	$Overlays.zone.connect(show_zone)
	$Overlays.pressed_again.connect(_second_tap)
	$Overlays.hidden.connect($Hand.unpin)
	$Info.setup(_words)
	$Info.dismiss.connect(close_modal)
	$Cover.gui_input.connect(_dismiss)
	get_viewport().gui_focus_changed.connect(_guard_focus)
	$Shade.item_rect_changed.connect(_fit_dial)
	resized.connect(_fit)
	_fit()

func scouting() -> bool:
	return _tag!=null and _tag.is_open()

func _guard_focus(owner: Control) -> void:
	if scouting(): return
	if not is_visible_in_tree() or $Info.has_modal(): return
	if $Overlays.visible and not $Overlays.is_ancestor_of(owner):
		$Overlays.reclaim_focus()
	elif $Cover.visible and not $Info.is_ancestor_of(owner): $Info.focus_drawer()

func _fit_dial() -> void:
	Layout.place($Dial,$Shade.get_rect() if _full else $Field.get_rect())

func _fit() -> void:
	if size.x < 1 or size.y < 1: return
	_tall = size.y>size.x
	if not _tall: $Cover.hide()
	var rects := Layout.regions(size,mode==Views.Mode.SPATIAL)
	if _full != rects.full:
		# 横屏侧栏位于选卡窗与发动演出下方，竖屏抽屉则位于遮罩上方。输入顺序也跟随布局。
		move_child($Info,$CenterPrompt.get_index() if rects.full else $Cover.get_index())
		$Info.z_index = 1 if rects.full else 4
	_full = rects.full
	$Info.visible = _show_info if _full else $Cover.visible
	$Info.set_drawer(_tall)
	Layout.place($Field,rects.field)
	_fit_dial()
	Layout.place($Phases,rects.field)
	Layout.place($Toolbar,rects.toolbar)
	$Toolbar.arrange(_full,$DuelSpeed)
	if _full: $Guide.dock(rects.guide)
	_show_actions()
	Layout.place($Score,rects.score)
	$Score.arrange(_full)
	Layout.place($Commands,rects.commands)
	_dock_history()
	_timing.arrange(size,_full,rects.commands)
	Layout.place($Info,rects.inspector)
	$Overlays.dock(rects.commands if _full else Rect2())
	$Quick.clear()
	cancel_drag()
	$Field.switch_view(flat,mode==Views.Mode.SPATIAL)
	_field_prompt.align()
	Layout.place($Hand,$Field.grid.hand_band(rects.hand) if _full else rects.hand)
	$Phases.fit($Field.grid.phases,_full and not flat)
	$Hand.switch_view(flat)
	_resolution.layout_changed(size,_timing.get_rect())

func _review_cue() -> void:
	var entries: Array = _resolution.history()
	_history.present(entries)
	if entries and _resolution.cue.kind=="activate" and entries.back().card:
		_inspect(entries.back().card)

func _dock_history() -> void:
	if not _full or not is_inside_tree() or not _history.is_inside_tree(): return
	var rail: Rect2 = $Commands.get_rect()
	var reserved := 200.0 if _resolution.visible else maxf(64,$Guide.get_combined_minimum_size().y)
	rail.end.y -= reserved+12
	Layout.place(_history,rail)

func _refit_markers() -> void:
	$Phases.fit($Field.grid.phases,_full and not flat)
	_field_prompt.align()

func switch_angle() -> void:
	if $Info.has_modal() or $Cover.visible or $Overlays.visible: return
	mode = Views.cycle(mode)
	$Toolbar.set_view(mode)
	_fit()

func _toggle_commands() -> void:
	_show_commands = not $Commands.visible
	_auto_commands = false
	_show_actions()
	if _show_commands: $Commands.focus_action()

func _show_actions() -> void:
	var centered: bool = $Overlays.locked or $CenterPrompt.visible or $OpeningPrompt.visible or $CardChoice.visible or _after_motion.is_valid() or (
		_field_prompt.visible and _decision.question.get("type","")=="select_card")
	$Toolbar/Actions.visible = _full and not centered
	var detailed := _show_commands if _full else not _field_prompt.visible
	$Commands.visible = not centered and (detailed or _auto_commands)
	$Toolbar.show_commands($Commands.visible)
	_history.visible = _full and not $Commands.visible and not $OpeningPrompt.visible
	$Guide.visible = not centered and not _field_prompt.visible and not $Commands.visible
	_restore_focus.call_deferred()

func _restore_focus() -> void:
	if scouting(): return
	if not is_visible_in_tree() or $Overlays.visible or $Cover.visible or $Info.has_modal(): return
	var owner := get_viewport().gui_get_focus_owner()
	if owner and owner.is_visible_in_tree() and not (owner is Button and owner.disabled): return
	if _after_motion.is_valid(): $Toolbar/Angle.grab_focus()
	elif $OpeningPrompt.visible: $OpeningPrompt.focus_action()
	elif $CenterPrompt.visible: $CenterPrompt.focus_action()
	elif $CardChoice.visible: $CardChoice.focus_action()
	elif _field_prompt.visible: _field_prompt.focus_action()
	elif $Commands.visible: $Commands.focus_action()
	elif $Toolbar/Actions.visible: $Toolbar/Actions.grab_focus()
	else: $Toolbar/Angle.grab_focus()

func _wait(key: String) -> void:
	$OpeningPrompt.clear()
	$CenterPrompt.clear()
	$CardChoice.clear()
	_field_prompt.clear()
	_auto_commands = false
	_show_actions()
	if key=="duel.sent":
		$Commands.hide()
		$Guide.hide()
	$Commands.wait(key)
	$Guide.waiting(key)

func _process(delta: float) -> void:
	if not is_visible_in_tree(): return
	# 查卡、搭档确认、暂停演出只阻止播放，故障单独读取，不提前消费询问或正常终场。
	_poll -= delta
	if _poll <= 0.0 and _fault.is_valid():
		_poll = 0.10
		var failure: Dictionary = _fault.call()
		if failure.has("error"):
			_finish(failure)
			return
	if scouting(): return
	if $Overlays.visible or $Info.has_modal() or $Cover.visible:
		$Quick.clear()
		return
	if _resolution.visible:
		_resolution.advance(delta,$DuelSpeed.tempo.rate)
		return
	_delay -= delta * ($DuelSpeed.tempo.rate if _after_motion.is_valid() else 1.0)
	if _delay > 0 or not _read.is_valid() or $Entrance.visible or $Hand.dealing_time()>0 or _banner.visible: return
	if _after_motion.is_valid():
		var next := _after_motion
		_after_motion = Callable()
		next.call()
		return
	_delay = 0.05
	var frame: Dictionary = _read.call()
	if frame.is_empty(): return
	if frame.has("winner") or frame.has("error"):
		_finish(frame)
		return
	if frame.has("waiting") and not frame.has("prompt"):
		_wait(frame.waiting)
		return
	if _frame.is_empty(): $DuelMusic.begin()
	$Quick.clear()
	_lines.identify(frame)
	if frame.get("opening",{}):
		_delay = $OpeningPrompt.reveal(frame.opening)
		_after_motion = _present.bind(frame)
		_show_actions()
		return
	if _resolution.play(frame.cues,frame.turn):
		cancel_drag()
		_decision.load_prompt({})
		_after_motion = _present.bind(frame)
		_refresh()
		_show_actions()
		return
	_present(frame)

func resolving() -> bool:
	return _resolution.visible

func skip_cue() -> void:
	_resolution.skip()

func reset_handoff() -> void:
	# 两席可能拿相同的卡。换手后不要让旧列表的卡片实例或候选继续成为输入目标。
	cancel_drag()
	_target = ""
	_attack.clear()
	_pinned_card = ""
	_decision.load_prompt({})
	$Quick.clear()
	$Hand.unpin()
	$Hand.mark({},{})
	$Hand.present([])
	$Info.clear_card()

func _present(frame: Dictionary) -> void:
	$OpeningPrompt.clear()
	_resolution.strip.sync(frame.open_chain_id)
	var changed_hand: bool = _tag.identify(frame) if _tag else false
	_log.track(frame,_frame)
	_history.present(_log.entries)
	$Info.set_activations(frame.activated)
	var new_turn: bool = frame.turn>0 and frame.turn!=_frame.get("turn",0)
	var speaking: bool = frame.has("draw_line") and _resolution.draw_phase(frame)
	if frame.has("handoff") or (not speaking and frame.turn != _frame.get("turn",0)):
		var actor: String = _opponent if frame.team=="B" else _words["duel.you"]
		_banner.announce(_words,frame,frame.get("turn_label",actor))
	if _frame.get("hand",[]).is_empty() and not frame.hand.is_empty(): _inspect(frame.hand.front())
	_frame = frame
	cancel_drag()
	$Score.update_board(frame)
	$Toolbar.update_board(frame,_log.phase(frame),_log.new_effect if get_tree().root.get_meta("reduce_motion",false) else "")
	$Dial.turn(frame.team == "B")
	var arrival: bool = $Field.set_board(frame,$Entrance)
	var deck: Rect2 = $Field.grid.rects.get("A:Deck",Rect2())
	$Hand.set_deck_origin($Field.position+deck.get_center()-$Hand.position)
	var dealt: StringName = $Hand.present(frame.hand,changed_hand)
	if not frame.cues:
		if arrival:
			if not $Entrance.visible: GameSfx.play(self,&"summon")
		elif dealt!=&"": GameSfx.play(self,dealt)
		elif new_turn: GameSfx.play(self,&"turn")
	# 一份快照可以同时包含新明牌和下一次询问。只延后显示，房间已收到上一个应答。
	if speaking or $Entrance.visible or $Hand.dealing_time()>0 or _banner.visible:
		_decision.load_prompt({})
		_after_motion = _offer.bind(frame)
		_refresh()
		_show_actions()
		return
	_offer(frame)

func _offer(frame: Dictionary) -> void:
	# 演出期间开始的按压不能在松开时替下一条询问作答。
	cancel_drag()
	var attack_target := _attack.offer(frame)
	_decision.load_prompt(frame.prompt,frame.session)
	_refresh()
	if frame.prompt.is_empty():
		_wait(frame.waiting)
		return
	if _tag and _tag.review(frame,_send,_take_over.bind(frame)):
		_resolution.resume()
		$Commands.hide()
		$Guide.hide()
		return
	_manual(frame,attack_target)

func _take_over(frame: Dictionary) -> void:
	_refresh()
	_manual(frame)

func _manual(frame: Dictionary, attack_target := "") -> void:
	if _auto_pass(): return
	_resolution.resume()
	$OpeningPrompt.offer(frame)
	$CenterPrompt.offer(frame)
	_field_prompt.offer(frame,_decision,$Field.grid,_words)
	if not $CenterPrompt.visible and not _field_prompt.visible:
		$CardChoice.offer(frame,_decision)
	_auto_commands = not _field_prompt.visible and (frame.invalid or frame.prompt.type not in ["select_idle_cmd","select_battle_cmd"])
	_show_actions()
	if not ($CenterPrompt.visible or $OpeningPrompt.visible or $CardChoice.visible):
		$Guide.offer(frame.prompt)
		$Commands.offer(_decision,frame.invalid)
		if _auto_commands and $Toolbar/Actions.has_focus(): $Commands.focus_action()
	elif $CenterPrompt.visible and not frame.prompt.choices.front().card.is_empty():
		_inspect(frame.prompt.choices.front().card)
	if attack_target and _field_prompt.visible and attacking_from() and $Field.enemy_at(attack_target):
		var targets: Array = _decision.places.get(attack_target,[])
		if targets.size()==1 and targets[0].side=="B" and targets[0].kind=="card":
			_answer_prompt(frame.session,frame.prompt.id,targets[0].id)
		return
	if not frame.invalid and frame.prompt.type=="select_position": return
	var dest := _target
	_target = ""
	if dest and frame.prompt.type=="select_place" and _decision.places.has(dest) and not frame.invalid and not _decision.multiple():
		_touch(dest,$Field.anchor_of(dest))

func attacking_from() -> String:
	if not _decision.attack_targeting() or not $Field.has_card(_attack.source) or $Field.enemy_at(_attack.source): return ""
	return _attack.source

func _refresh() -> void:
	var places := {} if _decision.submitted else _decision.places
	var selected := _decision.ordered()
	var choosing: bool = _decision.question.get("type","") not in ["select_idle_cmd","select_battle_cmd"]
	$Field.mark(places,selected,choosing)
	$Field.aim_attack(attacking_from() if _decision.attack_targeting() else "")
	$Hand.mark(places,selected,not _decision.submitted and _decision.question.get("type","") in ["select_place","select_disfield"])
	$Phases.present(_frame,[] if _decision.submitted else _decision.question.get("choices",[]))
	$Toolbar.can_change_phase($Phases.available())

func _answer_prompt(session: String, ticket: int, index: int) -> void:
	if $Overlays.visible or $Cover.visible or $Info.has_modal() or _decision.submitted: return
	if _frame.get("session","")!=session or _decision.question.get("id",-1)!=ticket: return
	for choice in _decision.question.choices:
		if choice.id == index:
			_pick(choice)
			return

func _hover(key: String, region: Rect2) -> void:
	if not ($Overlays.visible or $Cover.visible or $Info.has_modal()):
		$Quick.offer(key,region,_decision,_words)

func _touch(key: String, anchor: Vector2) -> void:
	$Quick.clear()
	_pinned_card = ""
	var actions: Array = [] if _decision.submitted else _decision.places.get(key,[])
	if not actions.is_empty():
		if $CardChoice.visible and (actions.size()>1 or actions.front().zone in ["Deck","Grave","Removed","Extra"]):
			$CardChoice.show_group(actions)
			return
		var quick: bool = _decision.question.type in ["select_idle_cmd","select_battle_cmd"]
		if actions.size()==1 and (not quick or actions.front().kind == "attack"):
			_pick(actions.front())
		else:
			if quick:
				_pinned_card = key
				_pin_time = Time.get_ticks_msec()
				anchor = $Hand.pin(key,anchor)
			$Overlays.context(actions,anchor,_decision)
	elif key in ["A:Grave","A:Removed","A:Extra","B:Grave","B:Removed"] and _frame:
		show_zone(key.get_slice(":",1),key.begins_with("B:"))
	elif _tall and (key.begins_with("A:Hand:") or $Field.has_card(key)):
		_open_info()
	elif _full and not _show_info and (key.begins_with("A:Hand:") or $Field.has_card(key)):
		_open_info()

func _second_tap(point: Vector2) -> void:
	var key: String = $Hand.card_at(point)
	# 换选手牌时直接把菜单移过去，绝不把第二张牌当作双击确认。
	if _pinned_card and key and key!=_pinned_card and _decision.places.has(key):
		$Overlays.close()
		_touch(key,point)
		return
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
	_target = "" if attack else dest
	_pick(choice,dest if attack and $Field.enemy_at(dest) else "")

func _pick(choice: Dictionary, attack_target := "") -> void:
	$Quick.clear()
	if _decision.submitted: return
	if choice.kind=="attack":
		if _decision.question.get("type","")!="select_battle_cmd" or choice not in _decision.question.choices: return
		_attack.begin(_frame,choice,attack_target)
	if not choice.card.is_empty(): _inspect(choice.card)
	if choice.kind == "to_end_phase" and _decision.places:
		$Overlays.confirm(_words["duel.finish"],_words["duel.finish_note"],_words["duel.pass"],
			_send.bind([choice.id]),_words["duel.resume"])
	elif (_decision.multiple() or _decision.confirm_single) and choice.kind not in ["finish","cancel","keep_order","pass_chain"]:
		_decision.toggle(choice.id)
		_refresh_selection()
	else:
		_send([choice.id])

func _refresh_selection() -> void:
	if $CardChoice.visible: $CardChoice.refresh(_decision)
	else: $Commands.refresh(_decision)
	_refresh()

func _submit() -> void:
	if _decision.valid_count(): _send(_decision.picked)

func _fill_counters() -> void:
	if _decision.submitted or not _decision.counters(): return
	_decision.fill_counters()
	_refresh_selection()

func _decrement(session: String, ticket: int, index: int) -> void:
	if $Overlays.visible or $Cover.visible or $Info.has_modal() or _decision.submitted: return
	if _frame.get("session","")!=session or _decision.question.get("id",-1)!=ticket: return
	if not _decision.counters(): return
	var last := _decision.picked.rfind(index)
	if last < 0: return
	_decision.picked.remove_at(last)
	_refresh_selection()

func _undo() -> void:
	if not _decision.picked or _decision.submitted: return
	_decision.undo()
	_refresh_selection()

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
		_delay = $CardChoice.depart()
		if ids.size()==1:
			_delay = maxf(_delay,maxf($OpeningPrompt.selection_feedback(ids[0]),$CenterPrompt.selection_feedback(ids[0])))
		if _delay>0:
			_after_motion = _wait.bind("duel.sent")
			$CenterPrompt.clear()
			_show_actions()
		else: _wait("duel.sent")
		_refresh()
	else:
		_target = ""
		_attack.clear()

func _finish(result: Dictionary) -> void:
	$DuelMusic.finish()
	_attack.clear()
	_banner.clear()
	$OpeningPrompt.clear()
	$CenterPrompt.clear()
	$CardChoice.clear()
	_field_prompt.clear()
	$Quick.clear()
	cancel_drag()
	set_process(false)
	if result.has("winner"):
		match result.winner:
			"TeamA":
				var reward: bool = result.get("earned",0)>0 and not result.has("save_error")
				GameSfx.play(self,&"claim" if reward else &"win")
			"TeamB": GameSfx.play(self,&"lose")
			_: GameSfx.play(self,&"finish")
		if _tag: result["partners"] = _tag.seats
		$Overlays.settlement(result,restart.emit,leave.emit,retry_save.emit)
	else:
		_after_motion = Callable()
		_resolution.reset()
		_decision.load_prompt({})
		interrupted.emit(result)

func _inspect(card: Dictionary) -> void:
	if not $Overlays.visible and not $Cover.visible: $Info.inspect(card)

func _show_card(card: Dictionary) -> void:
	if resolving():
		_inspect(card)
		$Info.open_zoom()
		return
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
	if _tag and _tag.close(): return true
	if cancel_drag(): return true
	if $Info.close_modal() or $Overlays.restore_review() or $Overlays.close() or $Overlays.locked: return true
	if $Cover.visible:
		$Cover.hide()
		$Info.hide()
		var focus: Control = _drawer_owner.get_ref() if _drawer_owner else null
		if focus and focus.is_visible_in_tree(): focus.grab_focus()
	elif not _decision.submitted and _decision.picked:
		_undo()
	elif not _decision.submitted and _decision.question.get("cancel",false):
		_cancel()
	elif $OpeningPrompt.visible: $OpeningPrompt.focus_action()
	elif $CardChoice.visible: $CardChoice.focus_action()
	elif $CenterPrompt.visible: $CenterPrompt.focus_action()
	else: _leave()
	return true

func cancel_drag() -> bool:
	var hand: bool = $Hand.cancel_drag()
	return $Field.cancel_drag() or hand

func open_history() -> void:
	$Quick.clear()
	cancel_drag()
	$Overlays.history(_resolution.history())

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

func _set_timing(mode: String) -> void:
	chain.set_preference(mode)
	sync_chain()

func sync_chain() -> void:
	_timing.sync(chain.preference(),chain.mode(),chain.overridden())
	if _decision.question and not _decision.picked and not $Overlays.visible and not $Info.has_modal() and not $Cover.visible:
		_auto_pass()

func _auto_pass() -> bool:
	if _frame.get("reviewing",false) or scouting(): return false
	if _decision.submitted or _frame.get("invalid",false): return false
	var option := chain.automatic(_decision.question)
	if not option: return false
	$CardChoice.clear()
	_send([option.id])
	return _decision.submitted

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
