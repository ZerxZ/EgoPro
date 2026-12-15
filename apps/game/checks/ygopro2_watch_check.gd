extends RefCounted
## 仅在明确指定这项实机检查时读取 YGOPro2。结果截图先收起牌桌，禁止留存客户端卡图。

static func run(flow: Node) -> void:
	await flow._press("Watch")
	await flow._page("arena")
	if flow.failed: return
	var arena: Control = flow.app.current
	var source = arena._source
	var original: Array = arena.get_node("%Lineup").seats()
	var directory := OS.get_environment("EGOPRO_YGOPRO2_WATCH")
	if directory: source.directory = directory
	if not source.directory:
		flow._fail("YGOPro2 directory required")
		return
	await flow._press("YgoPro2")
	var deadline := Time.get_ticks_msec()+30000
	while source.busy and Time.get_ticks_msec()<deadline:
		await flow.get_tree().process_frame
	if flow.failed: return
	if not source.active or source.busy or source.decks.is_empty():
		flow._fail("YGOPro2 deck list unavailable")
		return
	for deck: Dictionary in source.decks:
		if not deck.id.begins_with("ygopro2:"):
			flow._fail("foreign deck in YGOPro2 picker")
			return
	print("ARENA YGOPro2 / available ",source.decks.size())
	if "31-ygopro2-pick" in flow.shot_names:
		await _pick(flow,arena)
		if flow.failed: return
	var previous := ""
	for shot: String in ["31-ygopro2","31-ygopro2-tag"]:
		if shot not in flow.shot_names: continue
		var tag := shot.ends_with("-tag")
		if tag:
			await flow._press("Tag")
			await flow._press("OpenHands")
		if flow.failed: return
		previous = await _watch(flow,arena,shot,tag,previous)
		if flow.failed: return
		await flow._press("Modes")
		if flow.failed: return
	if arena.get_node("%Lineup").tag: await flow._press("Single")
	await flow._press("YgoPro2")
	if arena.get_node("%Lineup").seats()!=original:
		flow._fail("leaving the YGOPro2 source lost the original lineup")
		return
	await flow._press("Back")
	await flow._page("home")
	if flow.failed: return
	print("AI WATCH OK / YGOPro2")
	flow.get_tree().quit(0)

static func _pick(flow: Node, arena: Control) -> void:
	var lineup: Control = arena.get_node("%Lineup")
	var initial: String = lineup.seats()[0].deck_id
	await flow._press("Deck_A1")
	if flow.failed: return
	var target: Dictionary = arena._source.decks.back()
	var search := arena.find_child("DeckSearch",true,false) as LineEdit
	search.text = target.name
	search.text_changed.emit(search.text)
	await flow._settle()
	var name := ("Pick_"+str(target.id)).validate_node_name()
	var tile := arena.find_child(name,true,false) as Button
	if not tile or tile.get_node("%Covers").get_child_count()!=3:
		flow._fail("filtered YGOPro2 deck lost its cover or identity")
		return
	await preload("catalog_art_check.gd").wait_ready(flow,arena.get_node("LocalArtStream"))
	if flow.failed: return
	print("ARENA YGOPro2 / thumbnail cache ",arena.get_node("LocalArtStream")._recent.size())
	await flow._press(name)
	await flow._press("ConfirmDeck")
	await flow._press("Start")
	await flow._press("CancelLocalWatch")
	if flow.failed: return
	if arena.is_processing() or lineup.seats()[0].deck_id!=target.id:
		flow._fail("cancelling consent started a match or lost the selected deck")
		return
	await flow._press("Deck_A1")
	var grid: ScrollContainer = arena._picker._grid
	grid.focus_entry(0)
	await flow._settle()
	await flow._press(("Pick_"+initial).validate_node_name())
	await flow._press("ConfirmDeck")

static func _watch(flow: Node, arena: Control, shot: String, tag: bool, previous: String) -> String:
	var seats: Array = arena.get_node("%Lineup").seats()
	var selected := {}
	for seat: Dictionary in seats:
		selected[seat.deck_id] = true
		if not seat.deck_id.begins_with("ygopro2:"):
			flow._fail("non-YGOPro2 lineup")
			return ""
	if seats.size()!=(4 if tag else 2) or selected.size()!=mini(seats.size(),arena._source.decks.size()):
		flow._fail("YGOPro2 default seats not populated independently")
		return ""
	await flow._press("Start")
	if flow.failed: return ""
	if arena.is_processing():
		flow._fail("room started before source confirmation")
		return ""
	await flow._press("ConfirmLocalWatch")
	if flow.failed: return ""
	if arena.is_processing():
		await flow._press("Speed")
		await flow._press("Speed")
		if flow.failed: return ""
	var table: Control = arena.get_node("%Table")
	var deadline := Time.get_ticks_msec()+105000
	var session := ""
	var visible_cards := false
	var inspected := false
	var last: Dictionary = {}
	while arena.is_processing() and Time.get_ticks_msec()<deadline:
		await flow.get_tree().process_frame
		var frame: Dictionary = table._frame
		if not arena.is_processing() or frame.is_empty() or is_same(frame,last): continue
		last = frame
		if session.is_empty(): session = frame.session
		if session==previous or session!=frame.session or frame.seat<0 or frame.seat>=seats.size():
			flow._fail("invalid YGOPro2 session or acting seat")
			return ""
		for side: Dictionary in [frame.a,frame.b]:
			for cell: Dictionary in side.monsters+side.spells:
				if cell.hidden:
					if not cell.card.is_empty() or cell.has("atk") or cell.has("def"):
						flow._fail("private card data in public projection")
						return ""
				elif not cell.card.get("external",false):
					flow._fail("card from another source")
					return ""
				elif not cell.card.get("unavailable",false):
					visible_cards = true
		if not tag:
			if frame.has("hands") or not arena._scout.call().is_empty():
				flow._fail("private cards available in public watch")
				return ""
		elif not inspected and frame.get("hands",[]).any(func(row: Dictionary): return row.seen and not row.hand.is_empty()):
			var scout: Array = arena._scout.call()
			if scout.size()!=4 or not _external_recipes(scout):
				flow._fail("missing YGOPro2 scout deck or hand")
				return ""
			inspected = true
	if not is_instance_valid(arena._end) or arena._end.name!="Result":
		var reason: String = arena._end.result.get("error","unknown") if is_instance_valid(arena._end) else "timeout"
		flow._fail("%s failed (%s), turn %s" % [shot,reason,last.get("turn",0)])
		return ""
	var report: Dictionary = arena._end.result
	if not visible_cards or tag!=inspected or report.session!=session or report.seats.size()!=seats.size():
		flow._fail("incomplete YGOPro2 match")
		return ""
	if table._frame.has("hands") or report.has("hands") or not arena._scout.call().is_empty():
		flow._fail("private data left on YGOPro2 result")
		return ""
	if report.a_lp!=table._frame.a.lp or report.b_lp!=table._frame.b.lp:
		flow._fail("YGOPro2 result LP mismatch")
		return ""
	for i in seats.size():
		if report.seats[i].seat!=i or report.seats[i].id!=seats[i].id or report.seats[i].deck_id!=seats[i].deck_id:
			flow._fail("YGOPro2 seat or deck changed at settlement")
			return ""
	print("ARENA YGOPro2 ", "Tag" if tag else "Single", " / first ",report.first," / ",report.turn,
		" turns / ",report.winner," / ",report.win_type," / LP ",report.a_lp,"-",report.b_lp,
		" / summons ",report.summons," / attacks ",report.attacks," / chains ",report.chains)
	table.hide()
	await flow._page("arena",shot)
	return session

static func _external_recipes(scout: Array) -> bool:
	var hand_seen := false
	for row: Dictionary in scout:
		if row.main.size()<40: return false
		for card: Dictionary in row.main+row.extra:
			if not card.get("external",false) or card.get("id",0)<=0: return false
		for card: Dictionary in row.hand:
			if card.get("external",false) and card.get("id",0)>0: hand_seen = true
	return hand_seen
