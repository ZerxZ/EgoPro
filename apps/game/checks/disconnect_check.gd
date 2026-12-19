extends RefCounted
## 仅包裹一次正式开局。真实断开本地观察连接，随后由正式入口、故障页和再战按钮接管。

var flow: Node
var probe: Node
var game: Control
var _launch: Callable
var _accepted := false
var _completed := false

func run(check: Node, spectator: bool) -> void:
	flow = check
	if not OS.has_feature("editor"):
		flow._fail("disconnect exercise requires the editor")
		return
	probe = load("res://checks/DisconnectProbe.cs").new()
	flow.add_child(probe)
	await flow._press("Watch" if spectator else "Duel")
	await flow._page("arena" if spectator else "duel")
	if flow.failed: return
	game = flow.app.current
	if spectator: await _watch()
	else: await _play()
	if not flow.failed and not _completed:
		flow._fail("disconnect exercise did not finish the rematch and return")
		return
	if not flow.failed:
		print(("AI WATCH OK" if spectator else "PLAYER OK")+" / disconnect + public board + rematch")
		flow.get_tree().quit(0)

func _node(id: String) -> Node:
	return game.find_child(id,true,false)

# Godot 的托管 Callable 使用具名对象方法，匿名闭包留在 GDScript 侧调用。
func launch_once() -> void:
	_accepted = _launch.call()==true
	_launch = Callable()

func _until(ready: Callable, step: String, seconds := 10) -> bool:
	var deadline := Time.get_ticks_msec()+seconds*1000
	while not flow.failed and not ready.call():
		if Time.get_ticks_msec()>deadline:
			flow._fail("disconnect exercise / "+step)
			return false
		await flow.get_tree().process_frame
	return not flow.failed

func _watch() -> void:
	await flow._press("Tag")
	await flow._press("OpenHands")
	var watch: Callable = game._watch
	game._watch = func(people, decks, open, confirmed_directory):
		_launch = watch.bind(people,decks,open,confirmed_directory)
		probe.StartOnce(Callable(self,"launch_once"))
		return _accepted
	await flow._press("Start")
	game._watch = watch
	var table := _node("Table")
	if not await _until(func(): return table._frame.has("hands"),"open room"): return
	var session: String = table._frame.session
	var lineup: Array = game._seats.duplicate(true)
	await flow._press("Pause")
	await flow._press("OpenScout")
	await flow._press("ScoutMain")
	await flow._press("ScoutCard_0")
	if not game._reading() or not _node("CloseCardZoom") or not probe.DisconnectRoom(true):
		flow._fail("no active scout during interruption")
		return
	if not await _until(func(): return _node("Failure")!=null,"missing watch failure"): return
	await flow._settle()
	if game._reading() or not game._scout.call().is_empty() or table._open or table._frame.has("hands"):
		flow._fail("watch retained local data on disconnect")
		return
	if not await _check_failure(_node("Failure").result,session,true): return
	await flow._press("Replay")
	if not await _until(func(): return table._frame.has("hands"),"watch rematch"): return
	if table._frame.session==session or game._seats!=lineup or game._paused or game._rate!=1:
		flow._fail("watch rematch did not reset the room")
		return
	await flow._press("Speed")
	await flow._press("Speed")
	if not await _until(func(): return _node("Result")!=null or _node("Failure")!=null,"rematch result",110): return
	var result := _node("Result")
	if not result or result.result.session!=table._frame.session or result.result.seats.size()!=4:
		flow._fail("watch failed again or issued a stale result")
		return
	print("ARENA RECOVERY / ",result.result.turn," turns / ",result.result.winner,
		" / LP ",result.result.a_lp,"-",result.result.b_lp)
	await flow._press("Modes")
	if game._mode.button_pressed or _node("Lineup").seats()!=lineup: flow._fail("adjust lineup retained open authorization")
	_completed = true

func _play() -> void:
	await flow._press("PlayTag")
	await flow._press("PartnerMode2")
	var start: Callable = game._start
	game._start = func(decks,mode):
		_launch = start.bind(decks,mode)
		probe.StartOnce(Callable(self,"launch_once"))
		return _accepted
	await flow._press("StartTag")
	game._start = start
	var table: Control = game._screen
	if not _accepted or not table.has_method("resolving"):
		flow._fail("disconnect exercise did not reach a player table")
		return
	if not await _reach_partner(table): return
	var session: String = table._frame.session
	var ticket: int = table._decision.question.id
	var decks: Array = game._model.tag_seats.duplicate(true)
	await flow._press("ViewPartner")
	await flow._press("ScoutMain")
	await flow._press("ScoutCard_0")
	if not table.scouting() or not _node("CloseCardZoom") or not probe.DisconnectRoom(false):
		flow._fail("partner was not inspecting when the room closed")
		return
	if not await _until(func(): return game._screen.name=="SeatFailure","pending reply not interrupted"): return
	await flow._settle()
	if is_instance_valid(table) or not game._scout.call().is_empty() or game._answer.call(session,ticket,PackedInt32Array()):
		flow._fail("partner view or old reply remained active")
		return
	if not await _check_failure(game._screen.result,session,false): return
	await flow._press("Replay")
	var next: Control = game._screen
	if not await _until(func(): return not next._decision.question.is_empty(),"new player prompt"): return
	var q: Dictionary = next._decision.question
	if next._frame.session==session or game._model.tag_seats!=decks or game._model.partner_mode!=2 or game._answer.call(session,q.id,PackedInt32Array()):
		flow._fail("rematch accepted old session or changed partner")
		return
	next._send([q.choices[0].id])
	if not await _until(func(): return next._decision.question.get("id",0)>q.id,"first rematch reply"): return
	await flow._press("Leave")
	await flow._press("Accept")
	if not _node("StartTag"): flow._fail("did not return to partner preparation")
	_completed = true

func _reach_partner(table: Control) -> bool:
	var deadline := Time.get_ticks_msec()+55000
	while not flow.failed and Time.get_ticks_msec()<deadline:
		await flow.get_tree().process_frame
		if not is_instance_valid(table): break
		if table.resolving():
			table.skip_cue()
			continue
		var q: Dictionary = table._decision.question
		if q.is_empty() or table._decision.submitted: continue
		if q.type=="select_idle_cmd" and table._frame.local_seat==1: return true
		var pick: Dictionary = q.choices.front()
		for option in q.choices:
			if option.kind in ["pass_chain","finish","no","to_end_phase","cancel"]:
				pick = option
				break
		table._pick(pick)
		if table.get_node("Overlays").visible: await flow._press("Accept")
		elif not table._decision.submitted and table._decision.valid_count(): table._submit()
	flow._fail("no A2 main phase reached")
	return false

func _check_failure(report: Dictionary, session: String, spectator: bool) -> bool:
	probe.queue_free()
	var last: Dictionary = report.get("last",{})
	if report.get("error")!="error.arena_disconnected" or report.has("winner") or last.get("session")!=session:
		flow._fail("wrong disconnect diagnosis or session")
		return false
	if _node("Scout") or _node("CloseCardZoom") or flow.get_tree().root.gui_get_focus_owner()!=_node("Replay"):
		flow._fail("modal or focus leaked into failure page")
		return false
	for key in ["hand","hands","prompt","proposal","Extra","cues","activated","opening"]:
		if last.has(key) or report.has(key):
			flow._fail("private data in final public board")
			return false
	for side in [last.a,last.b]:
		var cards: Array = side.monsters+side.spells if spectator else side.MonsterZone+side.SpellZone
		for cell in cards:
			if cell.hidden and (not cell.card.is_empty() or cell.has("atk") or cell.has("def")):
				flow._fail("hidden card in final public board")
				return false
	var page := "arena" if spectator else "duel"
	var shot := "21-interrupt" if spectator else "26-interrupt"
	await flow._page(page,shot)
	var window := flow.get_window()
	var original := window.size
	for size in [Vector2i(620,1070),Vector2i(1760,780)]:
		window.size = size
		await flow._page(page,shot+"-"+str(size.x))
		for id in ["Replay","Modes"]:
			if not Rect2(Vector2.ZERO,flow.app.size).encloses(_node(id).get_global_rect()):
				flow._fail("disconnect actions clipped")
				return false
	window.size = original
	await flow._settle()
	return not flow.failed
