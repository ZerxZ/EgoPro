extends RefCounted
## 专用原生演练。两张同名卡只有一张换边，跨回合归还须保持守备且不再播放召唤。

static func play(flow: Node, table: Control, result: Dictionary) -> void:
	var deadline := Time.get_ticks_msec()+44000
	var previous := {}
	var moved: Array[Dictionary] = []
	var played := false
	var seen := false
	var moved_turn := 0
	var last := 0
	var stage: Control = table._resolution
	while not flow.failed and Time.get_ticks_msec()<deadline:
		await flow.get_tree().process_frame
		if table.get_node("Overlays").locked:
			if result.get("winner")!="TeamA" or result.a_lp!=8000 or result.b_lp!=0:
				flow._fail("control exercise ended without the confirmed damage")
			elif moved.size()!=2 or not seen or not _returned(table._frame):
				flow._fail("missing cross-turn transfer or matching final field")
			return
		if table.resolving():
			var cue: Dictionary = stage.cue
			if cue.kind!="control" or is_same(previous,cue) or stage.progress<.46: continue
			previous = cue
			var index := moved.size()
			if index>1 or cue.side!=["B","A"][index] or cue.destination_side!=["A","B"][index] or not cue.target_defending:
				flow._fail("unexpected handover order or position")
				return
			if not stage._transfer.visible or not stage._transfer._moving.visible or table._decision.question or not cue.card:
				flow._fail("transfer card missing or input open during control change")
				return
			if index==0:
				moved_turn = stage._turn
			elif stage._turn<=moved_turn or moved[0].target_slot!=cue.slot or cue.card.id!=moved[0].card.id:
				flow._fail("different card or wrong turn returned")
				return
			moved.append(cue)
			stage.toggle_pause()
			await flow.capture_frame("25-control" if index==0 else "25-give-back")
			if index==0:
				await flow._press("TransferCard")
				var info: Control = table.get_node("Info")
				if not info.has_modal() or info._history[info._index].get("id")!=cue.card.id:
					flow._fail("transfer did not open the public card")
					return
				await flow._press("CloseCardZoom")
			if not is_same(cue,stage.cue) or not stage.paused or stage.history().back().kind!="control":
				flow._fail("paused transfer lost the current event")
				return
			print("CONTROL / turn ",stage._turn," / ",cue.side,":",cue.slot," -> ",cue.destination_side,":",cue.target_slot)
			stage.resume()
			continue
		var frame: Dictionary = table._frame
		if not frame: continue
		var q: Dictionary = table._decision.question
		if q.is_empty() or table._decision.submitted: continue
		if q.id<=last or q.id>50 or frame.invalid or not q.choices:
			flow._fail("invalid or stale control exercise ticket")
			return
		last = q.id
		var choice: Dictionary = q.choices.front()
		if q.type=="select_idle_cmd":
			if played and not seen:
				if moved.size()!=1 or not _captured(frame,moved.front()) or table.get_node("Entrance").visible:
					flow._fail("controller or monster orientation lost at next decision")
					return
				seen = true
				await flow.capture_frame("25-taken")
			var kind := "to_end_phase" if played else "activate"
			var at: int = q.choices.find_custom(func(option): return option.kind==kind)
			if at<0:
				flow._fail("missing exercise action "+kind)
				return
			choice = q.choices[at]
			played = true
		else:
			for option in q.choices:
				if option.kind in ["pass_chain","no","finish"]:
					choice = option
					break
		table._pick(choice)
		if choice.kind=="to_end_phase" and table.get_node("Overlays").visible: await flow._press("Accept")
		elif not table._decision.submitted and table._decision.valid_count(): table._submit()
	if not flow.failed: flow._fail("control exercise timed out / ticket "+str(last))

static func _captured(frame: Dictionary, cue: Dictionary) -> bool:
	var mine: Array = frame.a.MonsterZone
	return mine.size()==2 and frame.b.MonsterZone.is_empty() and mine.all(func(entry): return (
		entry.card.get("id")==cue.card.id and entry.defending==(entry.slot==cue.target_slot)))

static func _returned(frame: Dictionary) -> bool:
	var mine: Array = frame.a.MonsterZone
	var theirs: Array = frame.b.MonsterZone
	return mine.size()==1 and theirs.size()==1 and not mine[0].defending and theirs[0].defending
