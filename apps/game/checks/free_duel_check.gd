extends RefCounted

const Mixed := preload("mixed_watch_check.gd")

static func _enter(flow: Node) -> void:
	await flow._press("Duel")
	for i in 950:
		if flow.failed: return
		if is_instance_valid(flow.app.current._screen):
			await flow._page("duel")
			return
		await flow.get_tree().process_frame
	flow._fail("free duel roster did not load")

static func _choose(flow: Node, seat: String, origin: String, bot := false) -> void:
	if flow.failed: return
	await flow._press(seat)
	await flow._press("Origin_"+origin)
	if flow.failed: return
	var picker: Control = flow.app.current._picker if flow.app.screen=="arena" else flow.app.current._screen._dialog
	if picker._matches.is_empty() or picker._matches[0].source!=origin:
		flow._fail("free duel source filter")
		return
	var target: Dictionary = picker._matches[0]
	if bot:
		for deck: Dictionary in picker._matches:
			if deck.bot:
				target = deck
				picker._search.text = deck.name
				picker._filter()
				await flow._settle()
				break
	if seat.begins_with("Deck_"):
		await flow._press(("Pick_"+str(target.id)).validate_node_name())
	elif bot: await flow._press("Choice_"+str(target.index))
	await flow._press("ConfirmDeck")

# 使用隔离目录中的样例，只到授权对话框，绝不执行样例脚本。
static func preview(flow: Node) -> void:
	await _enter(flow)
	await _choose(flow,"SelfDeck","mod")
	if "35-start" in flow.shot_names and not flow.failed:
		var action := flow.app.current.find_child("StartMatch",true,false) as Button
		action.grab_focus()
		await flow._page("duel","35-start")
		var moved := InputEventMouseMotion.new()
		moved.position = action.get_global_transform_with_canvas()*(action.size*0.5)
		flow.get_tree().root.push_input(moved,true)
		await flow._page("duel","35-hover")
	await _choose(flow,"OpponentDeck","mdpro")
	if flow.failed: return
	var prep: Control = flow.app.current._screen
	var available: Array = prep._decks.map(func(d: Dictionary): return d.id)
	if prep._decks[prep._selected[0]].source!="mod" or prep._decks[prep._selected[1]].source!="mdpro":
		flow._fail("wrong single lineup")
		return
	await flow._page("duel","35-lineup")
	var selected := prep._selected.duplicate() as Array
	await flow._press("StartMatch")
	await flow._press("TrialBack")
	if flow.failed: return
	if flow.app.current._screen._selected!=selected:
		flow._fail("cancel lost single lineup")
		return
	await flow._press("PlayTag")
	await _choose(flow,"Deck_A2","ygopro2")
	await flow._press("Deck_B2")
	await flow._page("duel","35-select")
	await flow._press("Origin_ygopro")
	if flow.failed: return
	var picker: Control = flow.app.current._screen._dialog
	await flow._press(("Pick_"+str(picker._matches[0].id)).validate_node_name())
	await flow._press("ConfirmDeck")
	await flow._press("PlaySingle")
	await _choose(flow,"SelfDeck","base")
	await flow._press("PlayTag")
	if flow.failed: return
	var restored: Array = flow.app.current._screen.get_node("%TagLineup").selection()
	if restored[0].deck.source!="base" or restored[1].deck.source!="ygopro2":
		flow._fail("format switch did not preserve the leads and reserve slots")
		return
	await _choose(flow,"Deck_A1","mod")
	await flow._page("duel","35-tag")
	await flow._press("StartTag")
	await flow._press("TrialBack")
	if flow.failed: return
	var seats: Array = flow.app.current._screen.get_node("%TagLineup").selection()
	if seats.map(func(slot: Dictionary): return slot.deck.source)!=["mod","ygopro2","mdpro","ygopro"]:
		flow._fail("cancel lost tag lineup")
		return
	await flow._press("Back")
	await flow._page("home")
	if "36-watch" in flow.shot_names and not flow.failed:
		await Mixed.preview(flow,_choose,available)
	if not flow.failed: print("LINEUP OK / mixed seats and authorization cancel")

static func installed(flow: Node) -> void:
	var watch: bool = "36-mixed" in flow.shot_names
	var client := OS.get_environment("EGOPRO_TEST_MIXED_WATCH" if watch else "EGOPRO_TEST_FREE_PLAY")
	if OS.get_environment("EGOPRO_CDB_SAMPLE")!="all" or client not in ["mdpro","ygopro","ygopro2"]:
		flow._fail("missing trusted test client")
		return
	await flow._press("Loadout")
	await flow._press("ManageSources")
	await flow._press("SourceApply")
	for i in 950:
		if flow.failed: return
		if not flow.app.current._loading and not flow.app.current._sheet: break
		await flow.get_tree().process_frame
	await flow._settle()
	await flow._press("Back")
	await flow._press("Reload")
	if watch:
		await Mixed.installed(flow,_choose)
		return
	await _enter(flow)
	await _choose(flow,"SelfDeck",client,true)
	await _choose(flow,"OpponentDeck","mod")
	await _start(flow,client,"StartMatch")
	if flow.failed: return
	await flow._press("PlayTag")
	var partner := OS.get_environment("EGOPRO_TEST_FREE_TEAMMATE")
	if partner not in ["mdpro","ygopro","ygopro2"]: partner = "mod"
	await _choose(flow,"Deck_A2",partner,partner!="mod")
	await _start(flow,client,"StartTag")
	if flow.failed: return
	print("PLAYER OK / free duel / "+client+" + mod / single and tag opening hands / partner "+partner)
	flow.get_tree().quit(0)

static func _start(flow: Node, client: String, start: String) -> void:
	if flow.failed: return
	for id in [start,"Trial_"+client,"TrialStart"]: await flow._press(id)
	var end := Time.get_ticks_msec()+22000
	while Time.get_ticks_msec()<end:
		if flow.failed: return
		await flow.get_tree().process_frame
		var table: Control = flow.app.current._screen
		var permission: Control = flow.app.current._permission
		if permission and permission._notice and permission._notice.text!="":
			flow._fail("free duel permission / "+permission._notice.text)
			return
		if table.name!="Play": continue
		var q: Dictionary = table._decision.question
		if not q.is_empty() and not table._decision.submitted and q.type in ["rock_paper_scissors","duel_rps","select_turn_order"]:
			await flow.get_tree().create_timer(0.55).timeout
			await flow._press("Pick_0")
		if not table._frame.get("hand",[]).is_empty():
			await flow._press("Leave")
			await flow._press("Accept")
			await flow._page("duel")
			return
	flow._fail("missing free duel hand at "+start+" / "+flow.app.current._screen.name)
