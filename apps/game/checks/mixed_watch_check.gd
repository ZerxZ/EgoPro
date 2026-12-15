extends RefCounted

# 不输出卡号、卡名、脚本或私有盘面。本机检查只输出汇总。
static func enter(flow: Node) -> void:
	await flow._press("Watch")
	for frame in 1300:
		if flow.failed: return
		if flow.app.current.find_child("Start",true,false):
			await flow._page("arena")
			return
		await flow.get_tree().process_frame
	flow._fail("watch catalog did not load")

static func preview(flow: Node, choose: Callable, expected: Array) -> void:
	await enter(flow)
	if flow.failed: return
	var arena: Control = flow.app.current
	var lineup: Control = arena.get_node("%Lineup")
	await flow._page("arena","36-single")
	await flow._press("Deck_A1")
	await flow._page("arena","36-picker")
	if flow.failed: return
	if arena._picker._decks.map(func(d: Dictionary): return d.id)!=expected:
		flow._fail("free play and AI watch have different deck catalogs")
		return
	var picker: Control = arena._picker
	var blocked: Array = picker._decks.filter(func(deck: Dictionary): return deck.get("issue","")=="error.draft_zone")
	if blocked.size()!=1:
		flow._fail("missing invalid-zone deck in the lineup")
		return
	var original: Array = lineup.seats()
	await flow._press(("Pick_"+str(blocked[0].id)).validate_node_name())
	if flow.failed: return
	if not picker._accept.disabled or not picker._summary.text.contains(picker._words["error.draft_zone"]):
		flow._fail("invalid-zone choice was playable or missing its reason")
		return
	await flow._press("CancelPick")
	if original!=lineup.seats():
		flow._fail("inspecting an unavailable deck changed the seat")
		return
	await choose.call(flow,"Deck_A1","mod")
	await choose.call(flow,"Deck_B1","mdpro")
	await flow._press("Tag")
	await choose.call(flow,"Deck_A2","ygopro2")
	await choose.call(flow,"Deck_B2","ygopro")
	if flow.failed: return
	var prior: Array = lineup.seats()
	await flow._page("arena","36-watch")
	await flow._press("Start")
	await flow._press("TrialBack")
	await flow._press("Single")
	await flow._press("Tag")
	if flow.failed: return
	if prior!=lineup.seats() or arena.is_processing():
		flow._fail("watch selection lost or started on cancel")
		return
	await flow._press("Back")
	await flow._page("home")

static func installed(flow: Node, choose: Callable) -> void:
	var client := OS.get_environment("EGOPRO_TEST_MIXED_WATCH")
	if OS.get_environment("EGOPRO_CDB_SAMPLE")!="all" or client not in ["mdpro","ygopro","ygopro2"]:
		flow._fail("missing trusted watch client")
		return
	await enter(flow)
	if flow.failed: return
	var arena: Control = flow.app.current
	var lineup: Control = arena.get_node("%Lineup")
	var table: Control = arena.get_node("%Table")
	await choose.call(flow,"Deck_A1","mod")
	await choose.call(flow,"Deck_B1",client,true)
	if flow.failed: return
	print("MIXED WATCH / roster ",lineup._pool.size()," ready ",lineup._pool.filter(func(d): return not d.has("issue")).size())
	for tag in [false,true]:
		if tag:
			await flow._press("Tag")
			await choose.call(flow,"Deck_B2",client,true)
			await flow._press("OpenHands")
		if flow.failed: return
		var selected: Array = lineup.seats()
		await flow._press("Start")
		if flow.failed: return
		if arena.is_processing() or not arena._permission:
			flow._fail("watch skipped approval")
			return
		await flow._press("Trial_"+client)
		await flow._press("TrialStart")
		if flow.failed: return
		var limit := Time.get_ticks_msec()+105000
		var inspected := false
		var running := false
		while Time.get_ticks_msec()<limit and not is_instance_valid(arena._end):
			await flow.get_tree().process_frame
			if flow.failed: return
			if arena._permission and arena._permission._notice and arena._permission._notice.text!="":
				flow._fail("source verification failed")
				return
			if not arena.is_processing(): continue
			if not running:
				running = true
				await flow._press("Speed")
				await flow._press("Speed")
			var frame: Dictionary = table._frame
			if frame.is_empty(): continue
			if not tag and (frame.has("hands") or not inspected and not arena._scout.call().is_empty()):
				flow._fail("private hand in public watch")
				return
			if not tag: inspected = true
			elif not inspected and frame.has("hands"):
				var rows: Array = arena._scout.call()
				var codes := func(card: Dictionary): return card.get("id",0)
				if rows.size()!=4 or rows[0].main.size()!=40 or rows[1].main.is_empty() or rows[2].main.size()<40 or rows[2].main.map(codes)!=rows[3].main.map(codes):
					flow._fail("mixed watch missing independent recipes")
					return
				if rows[0].main.any(func(c): return c.get("external",false)) or not rows[2].main.any(func(c): return c.get("external",false)):
					flow._fail("mixed watch exchanged card sources")
					return
				inspected = true
		if not inspected or not is_instance_valid(arena._end) or arena._end.name!="Result":
			flow._fail("incomplete mixed watch / "+str(tag)+" / "+str(arena._end.result.get("error","") if arena._end else "timeout"))
			return
		var report: Dictionary = arena._end.result
		if report.seats.size()!=selected.size() or not arena._scout.call().is_empty():
			flow._fail("incorrect mixed result or stale hands")
			return
		print("MIXED WATCH / seats ",selected.size()," turns ",report.turn," chains ",report.chains)
		await flow._press("Replay")
		await flow._press("TrialBack")
		await flow._press("Modes")
		if flow.failed: return
		if selected!=lineup.seats():
			flow._fail("mixed watch lost seats on restart")
			return
	await flow._press("Back")
	await flow._page("home")
	if not flow.failed:
		print("AI WATCH OK / mixed lineup + repeat approval")
		flow.get_tree().quit(0)
