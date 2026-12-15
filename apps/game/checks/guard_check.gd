extends RefCounted
## 同一局里先改选、后两次同意。检查真实确认窗、询问与终场，不能拿预估数值替代扣费。

static func play(flow: Node, table: Control, result: Dictionary) -> void:
	var deadline := Time.get_ticks_msec()+70000
	var last := 0
	var seats: Array[int] = []
	var payments: Array[int] = []
	var numbers: Array[int] = []
	var previous := {}
	while not flow.failed and Time.get_ticks_msec()<deadline:
		await flow.get_tree().process_frame
		if result:
			if result.get("winner")!="TeamA" or result.a_lp!=4000 or result.b_lp!=0:
				flow._fail("guard exercise missing confirmed LP result")
			elif seats!=[0,1,0,1,0,1] or numbers!=[10000,6000] or payments!=[8000,4000]:
				flow._fail("incorrect partner rotation, number or charge")
			else:
				print("GUARD OK / turns ",result.turn," / seats ",seats," / paid ",payments,
					" / declared ",numbers," / LP ",result.a_lp,"-",result.b_lp)
			return
		if table.resolving():
			var cue: Dictionary = table._resolution.cue
			if not is_same(cue,previous) and cue.kind=="cost" and cue.side=="A":
				payments.append(cue.amount)
			previous = cue
			continue
		var q: Dictionary = table._decision.question
		if not q or table._decision.submitted: continue
		var frame: Dictionary = table._frame
		if q.id<=last or q.id>100 or frame.invalid or not q.choices:
			flow._fail("guard exercise stale or repeated ticket")
			return
		last = q.id
		if q.type=="announce_number":
			if payments.size()!=numbers.size()+1 or not frame.manual or not frame.reviewing or not q.resolving_card:
				flow._fail("number must follow a confirmed cost and a known effect")
				return
			var center: Control = table.get_node("CenterPrompt")
			await flow.get_tree().create_timer(center.entry_time()).timeout
			var index := 2 if not numbers else 0
			var button := center.find_child("Value_"+str(index),true,false) as Button
			if not button or not button.is_visible_in_tree() or button.text!=str(q.choices[index].value):
				flow._fail("number value missing or replaced by its choice index")
				return
			if not numbers:
				await flow.capture_frame("26-number")
				await flow._press("EffectPreview")
				await flow._press("CloseCardZoom")
				if table._decision.submitted or table._decision.question.id!=last:
					flow._fail("inspection answered the number prompt")
					return
			numbers.append(q.choices[index].value)
			await flow._press(button.name)
			continue
		if q.type=="select_idle_cmd":
			seats.append(frame.local_seat)
			if frame.local_seat==1:
				await _check_cost(flow,table,frame,seats.size())
				if seats.size()!=2 or flow.failed: continue
			var end: int = q.choices.find_custom(func(c): return c.kind=="to_end_phase")
			if end<0:
				flow._fail("missing end phase action")
				return
			table._pick(q.choices[end])
			if table.get_node("Overlays").visible: await flow._press("Accept")
			continue
		var skip: int = q.choices.find_custom(func(c): return c.kind in ["pass_chain","no","finish"])
		if skip>=0: table._pick(q.choices[skip])
		else: table._send(q.choices.slice(0,maxi(q.min,1)).map(func(c): return c.id))
	if not flow.failed: flow._fail("partner exercise timed out at ticket "+str(last))

static func _check_cost(flow: Node, table: Control, frame: Dictionary, turn: int) -> void:
	var review := table.find_child("PartnerReview",true,false) as Control
	if not review or not frame.reviewing or frame.proposal.size()!=1 or turn not in [2,4,6]:
		flow._fail("expected a fresh A2 proposal")
		return
	await flow.get_tree().create_timer(0.21).timeout
	var before := 8000 if turn==6 else 16000
	var after := 4000 if turn==6 else 8000
	var bar: ProgressBar = review.get_node("%LpBar")
	if frame.a.lp!=before or not bar.is_visible_in_tree() or bar.max_value!=before or bar.value!=after or (
			review.get_node("%LpBefore").text!=str(before) or review.get_node("%LpAfter").text!=str(after) or
			review.get_node("%LpCost").text!="-"+str(after)):
		flow._fail("incorrect LP estimate on handoff "+str(turn))
		return
	if turn==2:
		await flow.capture_frame("26-cost")
		var window := flow.get_window()
		var original := window.size
		for size in [Vector2i(620,1070),Vector2i(1760,780)]:
			window.size = size
			await flow._settle()
			if not review.get_global_rect().encloses(review.get_node("%Sheet").get_global_rect()):
				flow._fail("payment prompt outside viewport")
				return
		window.size = original
		await flow._settle()
		await flow._press("ReviewBoard")
		table.close_modal()
		await flow._settle()
		if flow.get_tree().root.gui_get_focus_owner()!=review._manual:
			flow._fail("review did not return to the safe choice")
			return
		await flow._press("Resume")
		if table._decision.submitted or table._decision.question.id!=frame.prompt.id:
			flow._fail("takeover spent the pending answer")
	elif not flow.failed:
		if turn==6: await flow.capture_frame("26-cost-low")
		await flow._press("ApprovePartner")
