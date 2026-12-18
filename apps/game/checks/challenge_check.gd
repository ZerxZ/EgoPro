extends RefCounted
## 真实借组单打。只通过真人席当前可选项应答，战果与奖励从重载后的故事档复核。

var _task: Dictionary
var _dp := 0
var _sealed := 0

func _observe(model: Dictionary) -> void:
	if model.screen=="challenge":
		_task = model.challenge
		_dp = model.dp
		_sealed = model.sealed_count

func run(flow: Node) -> void:
	flow.app.get_node("BackendBridge").Changed.connect(_observe)
	var meeting: bool = "27-hayate" in flow.shot_names
	var opening := ["New","Menu","Skip","Continue","Menu","Skip","Choice_1","ConfirmDeck","Menu","Skip"]
	if meeting:
		opening.append_array(["PracticeInvite","InviteActor_hayate","InviteSlot_840","InviteGo",
			"DistrictWait","Meet_hayate","InviteJoin"])
	else:
		opening.append_array(["Move_cards","Action_Table"])
	for id in opening:
		await flow._press(id)
	await flow._page("challenge","27-challenge")
	if flow.failed: return
	if "30-local" in flow.shot_names or "30-story" in flow.shot_names:
		await preload("local_trial_check.gd").run(flow,self)
		return
	if "29-personal" in flow.shot_names and "27-challenge" not in flow.shot_names:
		await _personal(flow)
		return
	var before := _dp
	await flow._press("PreviewLoan")
	await flow._page("practice")
	await flow._press("Redraw")
	await flow._press("MainTab")
	await flow._press("Card_2")
	await flow._press("Back")
	await flow._page("challenge")
	if flow.failed: return
	await flow._press("BorrowDuel")
	if flow.failed: return
	var match_view: Dictionary = flow.app.current._model
	if not match_view.get("borrowed",false) or match_view.rival.name!=_task.rival or match_view.deck!=_task.deck:
		flow._fail("the practice table did not seat the advertised loan or rival")
		return
	await flow._press("Leave")
	await flow._press("Accept")
	await flow._page("challenge")
	if flow.failed: return
	if _task.finished or _task.outcome or _dp!=before or _sealed!=0:
		flow._fail("leaving a borrowed game awarded a result")
		return
	await flow._press("BorrowDuel")
	if flow.failed: return
	await _play(flow,flow.app.current._screen)
	if flow.failed: return
	await flow._page("duel","27-result")
	await flow._press("ReturnChallenge")
	await flow._page("challenge","27-return")
	if flow.failed: return
	var saved := _task
	var earned: int = saved.reward if saved.outcome=="win" else 0
	var packs := 1 if earned>0 else 0
	if _sealed != packs:
		flow._fail("the practice table gave an incorrect number of sealed packs")
		return
	if not saved.finished or saved.turns<=0 or not saved.outcome or saved.earned!=earned or _dp!=before+earned:
		flow._fail("inconsistent receipt on the practice table")
		return
	var reopen := ["Back","SandboxMenu","ReturnMain","ConfirmReturn","Profiles","Slot_0"]
	if meeting: reopen.append_array(["PracticeInvite","InviteActor_hayate","InviteTable"])
	else: reopen.append("Action_Table")
	for id in reopen:
		await flow._press(id)
	await flow._page("challenge")
	if flow.failed: return
	if _task.finished or _task.earned!=0 or _sealed!=packs or _task.outcome!=saved.outcome or _task.turns!=saved.turns or (
			_task.won!=saved.won or _task.opponent!=saved.opponent or _dp!=before+earned):
		flow._fail("reopening the practice table changed the saved receipt")
		return
	if meeting:
		await flow._press("TableNote")
		await flow._page("letter","27-hayate")
		if flow.failed: return
	print("PLAYER OK / challenge / cancel / %s / turns=%d / award=%d / reload" % [saved.outcome,saved.turns,earned])
	if "29-personal" in flow.shot_names:
		await _personal(flow)
		return
	flow.get_tree().quit(0)

func _personal(flow: Node) -> void:
	var player := flow.app as Control
	var rival: String = _task.opponent
	var start := _dp
	var packs := _sealed
	await flow._press("PersonalRoute")
	await flow._page("challenge","29-personal")
	await flow._press("StoryEditor")
	await flow._page("workshop")
	if flow.failed: return
	var editor: Control = player.current
	var planned := 0
	for card: Dictionary in editor.cards.values():
		if not card.owned and card.limit>0 and card.sources.any(func(s): return s.kind=="pack"):
			planned = card.id
			break
	editor._submit("add",planned,"side")
	if not planned or editor.draft.shortage!=1 or not editor._save.disabled or not editor._duel.disabled:
		flow._fail("an unowned side card must prevent saving and playing")
		return
	await flow._press("StoryStock")
	await flow._page("workshop","29-missing")
	for key in ["StockShop","BuyPack","OpenPack","ShowAll","Back","Back"]:
		await flow._press(key)
	await flow._page("workshop","29-draft")
	if flow.failed: return
	editor = player.current
	if editor._pulls.is_empty() or not editor.draft.side.has(planned) or editor.draft.shortage!=int(not editor._pulls.has(planned)):
		flow._fail("shop did not restore the pending personal draft and update its shortfall")
		return
	await flow._press("Undo")
	await flow._press("StoryStock")
	await flow._page("workshop","29-stock")
	if flow.failed: return
	var inserted := 0
	for code: int in editor._pulls:
		var button := editor.find_child("StockAdd_"+str(code),true,false) as Button
		if button and not button.disabled:
			await flow._press(str(button.name))
			if editor.draft.dirty and editor.draft.ready:
				inserted = code
				break
			await flow._press("StoryStock")
	if not inserted:
		# 随机整包恰好全已满编时，改用洗牌验收持久化。
		await flow._press("StockBack")
		await flow._press("Shuffle")
	await flow._press("Save")
	if flow.failed: return
	var saved: Dictionary = editor.draft
	if saved.dirty or not saved.ready:
		flow._fail("personal recipe not committed")
		return
	await flow._press("WorkshopDuel")
	await flow._page("duel")
	if flow.failed: return
	if not player.current._model.get("personal",false) or not player.current._model.deck_id.begins_with("story:"):
		flow._fail("personal game seated a free or loan deck")
		return
	await _play(flow,player.current._screen)
	if flow.failed: return
	await flow._press("ReturnChallenge")
	await flow._page("challenge","29-return")
	if flow.failed: return
	var expected: int = start-80+(_task.reward if _task.outcome=="win" else 0)
	if not _task.personal or not _task.finished or _dp!=expected or _sealed!=packs or _task.opponent!=rival:
		flow._fail("personal route changed the loan reward or rival")
		return
	for key in ["Back","SandboxMenu","ReturnMain","ConfirmReturn","Profiles","Slot_0","Action_Table","StoryEditor"]:
		await flow._press(key)
	await flow._page("workshop")
	if flow.failed: return
	var actual: Dictionary = player.current.draft
	if saved.main!=actual.main or saved.extra!=actual.extra or saved.side!=actual.side or actual.dirty:
		flow._fail("story deck not restored after reload")
		return
	await flow._press("Back")
	await flow._press("Replay")
	await flow._page("replay")
	if flow.failed: return
	var replay: Control = player.current
	var length: int = replay._length
	await flow._press("ReplayNext")
	if length<2 or replay._index!=1 or replay._table._frame.has("hands"):
		flow._fail("missing public timeline")
		return
	await flow._press("ReplayPlay")
	await flow._press("ReplayLast")
	await flow._page("replay","29-replay")
	if replay._playing or replay._index!=length-1:
		flow._fail("last frame did not pause playback")
		return
	await flow._press("ReplayFirst")
	await flow._press("Back")
	await flow._page("challenge")
	if flow.failed: return
	if _dp!=expected or _sealed!=packs or _task.finished or _task.earned!=0:
		flow._fail("replay changed the saved receipt")
		return
	print("PLAYER OK / personal / ",_task.outcome," / turns=",_task.turns," / added=",inserted," / frames=",length," / DP=",_dp)
	flow.get_tree().quit(0)

func _play(flow: Node, table: Control) -> void:
	var deadline := Time.get_ticks_msec()+61000
	while not flow.failed and Time.get_ticks_msec()<deadline:
		await flow.get_tree().process_frame
		if not is_instance_valid(table): break
		if table.find_child("ReturnChallenge",true,false): return
		if table.resolving():
			table.skip_cue()
			continue
		var decision = table._decision
		var question: Dictionary = decision.question
		if not question or decision.submitted: continue
		var pick: Dictionary = {}
		for choice in question.choices:
			if choice.kind in ["to_end_phase","no","pass_chain","finish","cancel"]:
				pick = choice
				break
			if not pick and choice.id not in decision.picked and decision.available(choice.id): pick = choice
		if not pick: break
		table._pick(pick)
		if table.get_node("Overlays").visible: await flow._press("Accept")
		elif not decision.submitted and decision.valid_count(): table._submit()
	flow._fail("borrowed match did not reach a saved native result")
