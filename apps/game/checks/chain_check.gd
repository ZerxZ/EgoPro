extends RefCounted
## 牌桌、询问、投影均走真人流程。仅在编辑器显式请求时换用独立的原生演练牌库。

const ORDER := [
	["resolve",5,5,1],["negated",2,5,4],["resolve",4,4,2],
	["disabled",3,4,3],["resolve",1,1,5]
]
const SHOTS := ["25-chain","25-negated","","25-disabled","25-solve"]

static func run(flow: Node, exercise: String) -> void:
	if not OS.has_feature("editor"):
		flow._fail("chain exercise requires the editor")
		return
	await flow._press("Duel")
	await flow._page("duel")
	if flow.failed: return
	var game: Control = flow.app.current
	var probe: Node = load("res://checks/ChainProbe.cs").new()
	game.add_child(probe)
	var result := {}
	var read := func() -> Dictionary:
		var frame: Dictionary = probe.ReadSeat()
		if frame.has("winner") or frame.has("error"): result.merge(frame)
		return frame
	game.bind_match(
		func(_decks: PackedStringArray,_mode: int) -> bool:
			probe.Begin(exercise)
			return true,
		read,Callable(probe,"Respond"),Callable(probe,"LeaveSeat"),Callable(probe,"ReadPartner"),Callable())
	if exercise=="guard":
		await flow._press("PlayTag")
		await flow._press("PartnerMode3")
		await flow._press("StartTag")
	else: await flow._press("StartMatch")
	if not flow.failed:
		if exercise=="guard": await preload("guard_check.gd").play(flow,game._screen,result)
		elif exercise=="control": await preload("control_check.gd").play(flow,game._screen,result)
		elif exercise=="battle": await preload("battle_check.gd").new().play(flow,game._screen,result)
		else: await _play(flow,game._screen,result)
	probe.LeaveSeat()
	if flow.failed: return
	await flow._press("Resume")
	await flow._page("duel")
	if not flow.failed:
		if exercise=="guard": print("PLAYER OK / native partner guard / reject + reprice + declare / lethal")
		elif exercise=="control": print("PLAYER OK / native control exercise / transfer + return / cross-turn / lethal")
		elif exercise=="battle": print("PLAYER OK / native battle / cancel + drag + target + direct / 8000")
		else: print("PLAYER OK / native five-link exercise / inverse order / negated + disabled / inspect / lethal")
		flow.get_tree().quit(0)

static func _play(flow: Node, table: Control, result: Dictionary) -> void:
	var deadline := Time.get_ticks_msec()+48000
	var previous := {}
	var starts := []
	var prompts := []
	var cursor := 0
	var chain := 0
	var damage := 0
	while not flow.failed and Time.get_ticks_msec()<deadline:
		await flow.get_tree().process_frame
		if table.get_node("Overlays").locked:
			if result.get("winner")!="TeamA" or result.a_lp!=8000 or result.b_lp!=0 or damage!=8000:
				flow._fail("five-link exercise ended without its real LP result")
			elif starts!=[0,5,4,3,2,1] or prompts!=[5,4,3,2] or cursor!=ORDER.size():
				flow._fail("missing confirmed activation, ordering prompt or resolution")
			return
		if table.resolving():
			var cue: Dictionary = table._resolution.cue
			if is_same(previous,cue) or table._resolution.progress<0.52: continue
			previous = cue
			if cue.kind=="activate":
				starts.append(cue.index)
				if cue.index==5: chain = cue.chain_id
				continue
			if cue.kind=="damage":
				if cue.side!="B" or cue.chain_id!=chain or cue.link!=1:
					flow._fail("damage attributed to a different link")
					return
				damage += cue.amount
				continue
			if cue.kind not in ["resolve","negated","disabled"]: continue
			if not chain or cue.chain_id!=chain or cursor>=ORDER.size() or (
					[cue.kind,cue.link,cue.resolving,cue.index]!=ORDER[cursor]):
				flow._fail("incorrect processing or affected link at step "+str(cursor))
				return
			await flow.capture_frame(SHOTS[cursor])
			if cursor==0: await _inspect(flow,table,cue,"Link2",4)
			if cursor==3: await _inspect(flow,table,cue,"ChainCard3",3)
			cursor += 1
			continue
		var ask: Dictionary = table._decision.question
		if not ask or table._decision.submitted: continue
		if table._frame.invalid or ask.id>=40 or not ask.choices:
			flow._fail("invalid or repeated chain exercise ticket")
			return
		if ask.type=="select_chain":
			prompts.append(ask.choices.size())
			await _choose_last(flow,table,ask)
			continue
		var choice: Dictionary = ask.choices.front()
		if ask.type=="select_idle_cmd":
			var legal: Array = ask.choices.filter(func(item): return item.kind=="activate")
			if not legal:
				flow._fail("no exercise card to activate")
				return
			choice = legal.front()
		table._pick(choice)
		if not table._decision.submitted and table._decision.valid_count(): table._submit()
	if not flow.failed: flow._fail("native chain exercise timed out")

static func _choose_last(flow: Node, table: Control, ask: Dictionary) -> void:
	var tray: Control = table.get_node("CardChoice")
	var option: Dictionary = ask.choices.back()
	if not tray.visible or ask.cancel or option.kind!="chain_activate" or option.effect_index!=ask.choices.size():
		flow._fail("expected a mandatory ordered choice of effects")
		return
	await flow.get_tree().create_timer(tray.entry_time()).timeout
	await flow._press("Candidate_"+str(option.id))
	if table._decision.submitted or table._decision.picked!=[option.id] or tray._submit.disabled:
		flow._fail("selecting a mandatory effect changed the ticket before confirmation")
		return
	if ask.choices.size()==5: await flow.capture_frame("25-chain-order")
	await flow._click(tray._submit.get_global_transform_with_canvas()*(tray._submit.size*0.5))

static func _inspect(flow: Node, table: Control, cue: Dictionary, target: String, printed: int) -> void:
	await flow._press(target)
	var info: Control = table.get_node("Info")
	if not info.has_modal() or info._index<0 or info._history[info._index].get("recorded_effect")!=printed:
		flow._fail(target+" did not inspect its own printed effect")
		return
	if not is_same(cue,table._resolution.cue) or table._decision.question:
		flow._fail("inspecting another link advanced the chain")
		return
	await flow._press("CloseCardZoom")
