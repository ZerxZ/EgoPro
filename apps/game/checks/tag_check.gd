extends RefCounted

const Grid := preload("res://features/duel/match/geometry.gd")
const ALTERNATIVES := ["to_end_phase","to_m2","pass_chain","no","cancel"]

# 与提前离场的换手检查分开跑。使用默认双打阵容，走完原生终场、返回备战和大厅，再退出进程。
static func finale(flow: Node) -> void:
	for action in ["Duel","PlayTag","PartnerMode2","StartTag"]:
		await flow._press(action)
		if flow.failed: return
	var table: Control = flow.app.current._screen
	if not table.has_method("resolving"):
		flow._fail("tag match did not start")
		return
	var speed: Button = table.get_node("DuelSpeed")
	if speed.tempo.rate==1.0: speed.toggle_speed()
	var limit := Time.get_ticks_msec()+162000
	var ticket := 0
	while not flow.failed and Time.get_ticks_msec()<limit:
		await flow.get_tree().process_frame
		if table.resolving():
			table.skip_cue()
			continue
		var frame: Dictionary = table._frame
		if frame.is_empty(): continue
		if not table.is_processing():
			if not table.find_child("Resume",true,false) or (frame.a.lp>0 and frame.b.lp>0) or not ticket:
				flow._fail("expected native tag settlement")
				return
			await flow._page("duel","26-finale")
			await flow._press("Resume")
			await flow._page("duel")
			if flow.failed: return
			if not flow.app.current.find_child("StartTag",true,false):
				flow._fail("missing tag preparation after settlement")
				return
			await flow._press("Back")
			await flow._page("home","26-home")
			if flow.failed: return
			print("PLAYER OK / tag settlement / preparation / home / turn ",frame.turn," / LP ",frame.a.lp,"-",frame.b.lp)
			flow.get_tree().quit(0)
			return
		var q: Dictionary = table._decision.question
		if q.is_empty() or table._decision.submitted: continue
		if q.id<=ticket or q.choices.is_empty() or frame.invalid:
			flow._fail("invalid tag settlement ticket")
			return
		ticket = q.id
		var choice: Dictionary = q.choices.front()
		for kind in ALTERNATIVES + ["finish"]:
			var index: int = q.choices.find_custom(func(c): return c.kind==kind)
			if index>=0:
				choice = q.choices[index]
				break
		await _respond(flow,table,choice)
	if not flow.failed: flow._fail("tag settlement timed out")

static func _respond(flow: Node, table: Control, choice: Dictionary) -> void:
	table._pick(choice)
	if table.get_node("Overlays").visible:
		await flow._press("Accept")
	elif not table._decision.submitted and table._decision.valid_count():
		table._submit()

# 同一存档从单打返回，保留玩家卡组，实际轮到搭档后才做交接断言。
static func run(flow: Node) -> void:
	await flow._press("PlayTag")
	var handoff: bool = "26-handoff" in flow.shot_names
	var guard: bool = not handoff and "26-guard" in flow.shot_names
	var independent: bool = not handoff and not guard and "26-independent" in flow.shot_names
	var mode := 3 if guard else (0 if independent else 2)
	await flow._press("PartnerMode"+str(mode))
	if handoff:
		# 使用正式的支援型预组，顺便覆盖对方两席同组。快攻组对着空场可能在 A1 接回前已达胜利条件。
		for seat in ["B1","B2"]:
			await flow._press("Deck_"+seat)
			var deck: Button = flow.app.current.find_child("Pick_starlight_aria",true,false)
			if not deck:
				flow._fail("missing partner rotation deck")
				return
			deck.grab_focus()
			await flow._settle()
			await flow._press("Pick_starlight_aria")
			await flow._press("ConfirmDeck")
	await flow._page("duel","26-tag")
	await flow._press("StartTag")
	if flow.failed: return
	var table: Control = flow.app.current._screen
	if handoff: await _roundtrip(flow,table)
	else: await _review(flow,table,guard,independent)
	if flow.failed: return
	await flow._press("Leave")
	await flow._press("Accept")
	await flow._press("PlaySingle")

static func _review(flow: Node, table: Control, guard: bool, independent: bool) -> void:
	var limit := Time.get_ticks_msec()+41000
	var opened := false
	var set_cards := 0
	var last := 0
	while not flow.failed and Time.get_ticks_msec()<limit:
		await flow.get_tree().process_frame
		if table.resolving():
			table.skip_cue()
			continue
		var frame: Dictionary = table._frame
		if independent and frame.get("local_seat",-1)==1 and frame.a.hand>0:
			if frame.hand or table.find_child("ViewPartner",true,false) or table._tag._backs._count!=frame.a.hand:
				flow._fail("independent partner must only show card backs")
				return
			await flow._page("duel","26-independent")
			print("REVIEW OK / A2 independent / masked")
			break
		var q: Dictionary = table._decision.question
		if q.is_empty() or table._decision.submitted or last==q.id: continue
		last = q.id
		if last>150:
			flow._fail("excessive tag decisions")
			return
		if frame.reviewing and table.find_child("ApprovePartner",true,false):
			var review: Control = table.find_child("PartnerReview",true,false)
			if not review or not frame.proposal or review._items.size()!=frame.proposal.size():
				flow._fail("incomplete partner proposal")
				return
			await flow.get_tree().create_timer(0.19).timeout
			await flow._page("duel","26-guard")
			for i in frame.proposal.size():
				if review._items[review._position].id!=frame.proposal[i] or review._approve.disabled!=(i+1<frame.proposal.size()):
					flow._fail("approval did not follow proposal order")
					return
				if i+1<frame.proposal.size(): await flow._press("NextChoice")
			await flow._press("ReviewCard")
			await flow._press("CloseCardZoom")
			if flow.failed: return
			var window := flow.get_window()
			var original := window.size
			for size in [Vector2i(620,1070),Vector2i(1760,780)]:
				window.size = size
				await flow._page("duel","26-guard-"+str(size.x))
				if not review.get_global_rect().encloses(review.get_node("%Sheet").get_global_rect()) or table._decision.question.id!=last:
					flow._fail("rotation lost partner review")
					return
			window.size = original
			await flow._settle()
			await flow._press("ReviewBoard")
			await flow._page("duel","26-guard-board")
			if review._approve.is_visible_in_tree() or table._decision.submitted or not table.get_node("Overlays").locked:
				flow._fail("field preview must stay read-only")
				return
			for i in review._items.size():
				var c: Dictionary = review._items[i]
				if c.zone not in ["MonsterZone","SpellZone","Hand"]: continue
				var surface: Control = table.get_node("Hand" if c.zone=="Hand" else "Field")
				if surface._selected.get(Grid.key("A",c.zone,c.slot))!=i+1:
					flow._fail("proposal did not light its slot")
					return
			table.close_modal()
			await flow._settle()
			if flow.get_tree().root.gui_get_focus_owner()!=review._manual:
				flow._fail("return should focus the safe choice")
				return
			if not q.choices.any(func(c): return c.kind in ALTERNATIVES):
				await flow._press("ApprovePartner")
				if flow.failed: return
				await _advanced(flow,table,frame)
				continue
			await flow._press("Resume")
			if table._decision.submitted or table._decision.question.id!=last:
				flow._fail("takeover submitted proposal")
				return
			await _play_instead(flow,table,q)
			if flow.failed: return
			print("REVIEW OK / ",frame.proposal.size()," choices / ",q.type," / board + zoom + manual handoff")
			break
		if q.type=="select_idle_cmd" and not opened and (guard or frame.local_seat==1):
			opened = true
			await flow._press("ViewPartner")
			await flow._page("duel","26-partner")
			var scout: Control = table.find_child("Scout",true,false)
			if not scout or scout._seats.size()!=1 or scout._seats[0].seat!=1:
				flow._fail("partner view must only contain A2")
				return
			if not guard and (not scout._seats[0].active or scout._seats[0].hand.size()!=frame.hand.size()):
				flow._fail("partner hand differs from active A2")
				return
			await flow._press("ScoutMain")
			await flow._press("CloseScout")
			if flow.failed: return
			if table._decision.submitted or table._decision.question.id!=last:
				flow._fail("scouting consumed tag ticket")
				return
			if not guard:
				await flow._page("duel","26-control")
				await _play_instead(flow,table,q)
				if flow.failed: return
				print("REVIEW OK / A2 manual / ",frame.hand.size()," cards")
				break
		var pick: Dictionary = q.choices.front()
		for kind in ["pass_chain","finish","no","set_spell" if set_cards<2 else "skip","summon","to_end_phase"]:
			var index: int = q.choices.find_custom(func(c): return c.kind==kind)
			if index<0: continue
			pick = q.choices[index]
			break
		if pick.kind=="set_spell": set_cards+=1
		table._send([pick.id])
	if Time.get_ticks_msec()>=limit:
		flow._fail("tag handoff did not occur")

# 双方都使用真实自由牌组。以收到主要阶段询问的持牌席为准，后攻时可能先看到 A2 待命。
static func _roundtrip(flow: Node, table: Control) -> void:
	var speed: Button = table.get_node("DuelSpeed")
	var fast: bool = speed.tempo.rate==1.0
	if fast: speed.toggle_speed()
	var limit := Time.get_ticks_msec()+60000
	var sequence: Array[int] = []
	var hand: Control = table.get_node("Hand")
	var announced := -1
	var ticket := 0
	var reached := false
	var first := ""
	var last_main := 0
	while not flow.failed and Time.get_ticks_msec()<limit:
		await flow.get_tree().process_frame
		var frame: Dictionary = table._frame
		if frame.is_empty(): continue
		if frame.turn>0 and not first: first = frame.team
		if not table.is_processing() or frame.invalid:
			var reason := "rejected reply" if frame.invalid else "duel ended" if table.get_node("Overlays").locked else "interrupted"
			flow._fail("handoff %s / first %s / turn %d / %s / LP %d-%d / ticket %d" % [
				reason,first,frame.turn,frame.get("turn_label",""),frame.a.lp,frame.b.lp,ticket])
			return
		if frame.has("handoff") and frame.team=="A" and announced!=frame.turn and sequence:
			announced = frame.turn
			if frame.phase!="Draw":
				flow._fail("expected a draw phase on handoff in this lineup, got "+frame.phase)
				return
			if not table._banner.visible or not table._decision.question.is_empty() or hand._selected or hand._pinned:
				flow._fail("tag handoff retained a choice or missed its banner")
				return
			if frame.handoff.previous!=["A1","A2"][sequence.back()] or frame.local_seat==sequence.back():
				flow._fail("tag banner named the wrong outgoing seat")
				return
			await flow.get_tree().create_timer(0.35/speed.tempo.rate).timeout
			await flow._page("duel","26-handoff" if frame.local_seat==1 else "26-return")
		if table.resolving():
			table.skip_cue()
			continue
		var q: Dictionary = table._decision.question
		if q.is_empty() or table._decision.submitted: continue
		if q.id<=ticket or q.choices.is_empty():
			flow._fail("stale tag ticket")
			return
		ticket = q.id
		var new_main: bool = q.type=="select_idle_cmd" and last_main!=frame.turn
		if new_main:
			last_main = frame.turn
			if frame.team!="A" or frame.local_seat!=sequence.size()%2 or (sequence and announced!=frame.turn):
				flow._fail("main phase was not offered to the incoming holder")
				return
			if hand._cards!=frame.hand or hand._tiles.size()!=frame.a.hand or table._decision.picked:
				flow._fail("tag prompt does not match the current hand")
				return
			sequence.append(frame.local_seat)
			if sequence.size()==2: await flow._page("duel","26-control")
			if sequence.size()==3:
				await flow._page("duel","26-resume")
				reached = true
				break
		var choice: Dictionary = q.choices.front()
		for option in q.choices:
			if option.kind in ALTERNATIVES or option.kind=="finish":
				choice = option
				break
		if new_main:
			# 两席各优先盖一只低星怪兽，检查实际操作后的再次询问。无合法怪兽时可直接结束。
			for option in q.choices:
				if option.kind=="set_monster" and option.card.get("level",0) in [1,2,3,4]:
					choice = option
					break
		await _respond(flow,table,choice)
	if fast: speed.toggle_speed()
	if not reached:
		flow._fail("missing A1 / A2 / A1 rotation")
		return
	print("HANDOFF OK / A1 > A2 > A1 / first ",first," / turn ",table._frame.turn,
		" / LP ",table._frame.a.lp,"-",table._frame.b.lp," / ticket ",ticket)

# 从 A2 的真实询问改选，等核心交还下一帧，不能只检查确认窗是否消失。
static func _play_instead(flow: Node, table: Control, q: Dictionary) -> void:
	for choice in q.choices:
		if choice.kind not in ALTERNATIVES: continue
		var before: Dictionary = table._frame
		table._send([choice.id])
		if not table._decision.submitted:
			flow._fail("A2 reply was refused")
			return
		await _advanced(flow,table,before)
		if flow.failed: return
		print("A2 REPLY OK / ",choice.kind)
		return
	flow._fail("no alternate A2 action was submitted")

static func _advanced(flow: Node, table: Control, before: Dictionary) -> void:
	var limit := Time.get_ticks_msec()+5000
	while is_same(before,table._frame) and Time.get_ticks_msec()<limit:
		await flow.get_tree().process_frame
		if table.resolving(): table.skip_cue()
	if is_same(before,table._frame) or table._frame.invalid:
		flow._fail("A2 reply did not advance")
