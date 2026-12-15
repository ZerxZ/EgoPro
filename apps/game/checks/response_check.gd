extends RefCounted

static func timing(flow: Node, table: Control) -> void:
	var timing: Control = table._timing
	for mode in ["ask","skip","auto"]:
		var button := timing.find_child(mode.capitalize(),true,false) as Button
		await flow._click(button.get_global_transform_with_canvas()*(button.size*0.5))
		if table.chain.mode()!=mode or table._decision.submitted:
			flow._fail("timing switch consumed prompt or did not change")
			return
	for pressed in [true,false]:
		var key := InputEventKey.new()
		key.keycode = KEY_A
		key.pressed = pressed
		flow.get_tree().root.push_input(key,true)
		await flow.get_tree().process_frame
		if table.chain.mode()!=("ask" if pressed else "auto"):
			flow._fail("temporary timing override not restored")
			return
		if pressed: await flow._page("duel","25-timing")
	print("TIMING OK / ask + skip + auto + hold")

static func opposition(flow: Node, table: Control, record: Callable) -> void:
	var turn: int = table._frame.turn
	var seen := {}
	var limit := Time.get_ticks_msec()+54000
	var sent := 0
	var last := {}
	var filming := false
	var tracked := false
	var pending_step: bool = "25-step" in flow.shot_names
	var after_step := false
	var check_route := false
	while not flow.failed and Time.get_ticks_msec()<limit:
		await flow.get_tree().process_frame
		if table.get_node("Overlays").locked:
			flow._fail("unexpected end before opponent animation check")
			return
		if table.resolving():
			var step: Dictionary = table._resolution.cue
			if not is_same(step,last):
				last = step
				check_route = step.kind in ["destroy","depart"]
				if step.kind=="draw":
					if seen.has("draw_turn_"+str(step.turn)) or table._frame.team!="B" or table._frame.phase!="Draw":
						flow._fail("duplicate or misattributed draw line")
						return
					seen["draw_turn_"+str(step.turn)] = true
					if not filming and "25-dialog" in flow.shot_names:
						filming = true
						table.set_meta("stop_recording",false)
						record.call(flow,table)
				else:
					print("CUE / ",step.side," ",step.kind," ",step.card.get("name","")," ",step.destination," ",step.amount)
				if step.kind=="draw" or (step.kind=="activate" and step.side=="B"):
					var speech: Control = table._resolution._speech
					if not speech.visible or speech._words.text.is_empty() or step.speech.name!=table._opponent:
						flow._fail("rival line missing or from the wrong speaker")
						return
					print("VOICE OK / ",step.speech.name," / ",step.speech.kind," / ",step.speech.text)
				if step.kind=="activate" and step.side=="B":
					# 优先留下这副预组的两张取对象破坏魔法。实际起手不保证抽到。
					tracked = step.card.id in [90000339,90000307,90000210,90000214]
					if tracked and not filming and "25-reaction" in flow.shot_names:
						filming = true
						table.set_meta("stop_recording",false)
						record.call(flow,table)
			if not table._decision.question.is_empty():
				flow._fail("enabled a decision during effect playback")
				return
			if check_route and table._resolution.progress>=(.54 if after_step else .63) and table._resolution.progress<.83:
				check_route = false
				if not _route_ok(table._resolution,step):
					flow._fail("departure lost its public source, route or hidden sleeve")
					return
				if step.destination and step.destination_side and "25-route" in flow.shot_names and not seen.has("25-route"):
					seen["25-route"] = true
					await flow.capture_frame("25-route")
			if after_step:
				if not table._resolution.paused:
					flow._fail("lost step mode between consecutive cues")
					return
				if table._resolution.progress<0.54: continue
				after_step = false
				await flow._press("PauseCue")
				if table._resolution.paused: flow._fail("could not resume the sequence")
				continue
			if step.kind=="activate" and table._resolution.progress>0.3:
				var detail: Label = table._resolution._cut._detail
				if not detail.is_visible_in_tree() or detail.text.is_empty() or detail.size.y<20:
					flow._fail("activation did not show the confirmed effect text")
					return
			var shot: String = "25-enemy" if step.kind=="activate" and step.side=="B" else "25-"+step.kind
			var capture_at := 0.44 if step.kind=="activate" else 0.40 if step.kind=="attack" else 0.26
			if shot=="25-enemy" and tracked and not seen.has("removal"):
				# 从首次取对象破坏的发动开始保留一组截图，避免后续效果单独覆盖目标。
				for previous in ["25-origin","25-enemy","25-target","25-destroy","25-route","25-damage"]:
					seen.erase(previous)
				seen["removal"] = true
			if shot=="25-enemy" and step.zone and "25-origin" in flow.shot_names and not seen.has("25-origin") and table._resolution.progress>=.10:
				seen["25-origin"] = true
				await flow.capture_frame("25-origin")
			if not seen.has(shot) and shot in flow.shot_names and table._resolution.progress>=capture_at:
				seen[shot] = true
				if step.kind in ["target","destroy","depart"]: await flow.capture_frame(shot)
				else: await flow._page("duel",shot)
			if pending_step and step.kind=="activate" and table._resolution.progress>=0.45:
				pending_step = false
				await _step(flow,table,step)
				after_step = true
			continue
		var ask: Dictionary = table._decision.question
		if ask.is_empty() or table._decision.submitted: continue
		after_step = false
		if table._resolution.paused:
			flow._fail("step mode persisted through an actionable prompt")
			return
		if ask.type=="select_idle_cmd" and table._frame.turn>turn:
			if pending_step:
				flow._fail("no real activation for step verification")
				return
			await flow._page("duel","25-resolved")
			await flow._press("History")
			var review := table.get_node("Overlays").find_child("ReviewEffect",true,false) as Button
			if review:
				# 战报跟随焦点滚动，同一帧再次定位会把较早的记录推出视口。
				review.grab_focus()
			await flow._page("duel","25-report")
			if review:
				await flow._press("ReviewEffect")
				var info: Control = table.get_node("Info")
				if not info.visible or info._index<0 or not info._history[info._index].has("recorded_turn"):
					flow._fail("history did not reopen the recorded effect")
					return
				await flow._page("duel","25-recall")
				await flow._press("Inspect")
				if table._decision.question.id!=ask.id or table._decision.submitted:
					flow._fail("review consumed a choice")
					return
				print("REVIEW OK / only the recorded effect / ticket unchanged")
			else: await flow._press("Resume")
			table.set_meta("stop_recording",true)
			print("OPPOSITION OK / returned to main phase / captured ",seen.keys())
			return
		if sent>32 or ask.choices.is_empty() or table._frame.invalid:
			flow._fail("invalid choice during opponent turn")
			return
		var option: Dictionary = ask.choices.front()
		for item in ask.choices:
			if item.kind in ["to_end_phase","pass_chain","cancel","no","finish"]:
				option = item
				break
		sent += 1
		table._pick(option)
		if table.get_node("Overlays").visible: await flow._press("Accept")
		if not table._decision.submitted and table._decision.valid_count(): table._submit()
	flow._fail("opponent turn failed to return")

static func _route_ok(player: Control, cue: Dictionary) -> bool:
	var impact: Control = player._impact
	var face: Control = impact._flight
	if not cue.destination or not cue.destination_side: return not face
	if not face or not face.visible or (not cue.card and not face is TextureRect): return false
	var source: Dictionary = player.strip.current_source()
	var start: Vector2 = impact.cell(player._key).get_center()
	var caster: Rect2 = impact.cell(source.get("origin",""))
	var expected := caster.get_center() if caster.has_area() and not source.void and not source.done else start
	if not expected.is_equal_approx(impact._light.get_shader_parameter("caster")): return false
	var end: Vector2 = impact._light.get_shader_parameter("destination")
	if cue.destination!="Hand":
		var pile: Rect2 = impact.cell(cue.destination_side+":"+cue.destination)
		if not end.is_equal_approx(pile.get_center()): return false
	# 飞卡需要实际离开两端之间的直线，且与真实目的地同向。
	var point := face.position+face.pivot_offset
	var path := end-start
	var along := (point-start).dot(path)
	return along>0. and along<path.length_squared() and absf((point-start).cross(path.normalized()))>.5

static func _step(flow: Node, table: Control, cue: Dictionary) -> void:
	var player: Control = table._resolution
	await flow._press("PauseCue")
	if not player.paused or not is_same(cue,player.cue) or not cue.chain_id:
		flow._fail("pause missed the current activation")
		return
	if player.progress<0.28:
		flow._fail("paused before the activation became legible")
		return
	var t: float = player.progress
	var previous: int = table._log.entries.size()
	var count: int = player._cursor+1
	if player.history().size()!=previous+count or player.history().back().card.id!=cue.card.id:
		flow._fail("partial history omitted the present or showed future events")
		return
	var shown: Array = table._history._events
	if not table._history.visible or shown!=player.history().slice(-36):
		flow._fail("live rail and public cue history disagree")
		return
	await flow._page("duel","25-step")
	var window := flow.get_window()
	var original := window.size
	for dims in [Vector2i(620,1070),Vector2i(1760,780)]:
		window.size = dims
		await flow._page("duel","25-step-"+str(dims.x))
		var strip: Control = player.strip
		if not Rect2(Vector2.ZERO,table.size).encloses(strip.get_rect()) or strip.get_rect().intersects(table._timing.get_rect()):
			flow._fail("step controls outside the viewport or overlapping timing")
			return
	window.size = original
	await flow._settle()
	await flow._press("CueSource")
	var info: Control = table.get_node("Info")
	if not info.has_modal() or info._index<0 or info._history[info._index].get("recorded_effect")!=cue.index:
		flow._fail("link did not inspect the confirmed effect")
		return
	await flow._press("CloseCardZoom")
	await flow._press("History")
	await flow._press("Resume")
	if not is_same(cue,player.cue) or player.progress!=t or not table._decision.question.is_empty():
		flow._fail("inspecting a paused effect changed playback or offered a choice")
		return
	var following: Dictionary = player._steps[count] if count<player._steps.size() else {}
	await flow._press("NextCue")
	if is_same(cue,player.cue) or (following and not is_same(following,player.cue)):
		flow._fail("single step did not advance exactly once")
		return
	print("STEP OK / paused / inspected / partial history / single advance")
