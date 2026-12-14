extends RefCounted

var _flow: Node
var _sessions := {}
var _team: Array

func _init(flow: Node) -> void:
	_flow = flow

func _node(id: String) -> Node:
	return _flow.app.current.find_child(id,true,false)

func run() -> void:
	await _flow._press("Watch")
	await _flow._page("arena","20-lineup")
	await _flow._press("Start")
	if not await _first_frame(): return
	await _flow._press("Pause")
	var frozen: Dictionary = _node("Table")._frame
	await _flow._press("Angle")
	await _flow._press("Angle")
	await _sizes("21-paused")
	await _flow._settle()
	if _node("Table")._frame != frozen:
		_flow._fail("paused playback advanced")
		return
	await _flow._press("Pause")
	if _flow.app.current._paused:
		_flow._fail("playback did not resume")
		return
	await _flow._press("Pause")
	await _flow._press("Back")
	await _flow._page("home")
	await _flow._press("Watch")
	await _flow._page("arena")
	for mode in ["Single","Tag","Replay"]:
		if mode == "Tag":
			await _flow._press("Tag")
			await _flow._press("Person_A2")
			await _flow._page("arena","20-picker")
			await _flow._press("Pick_tushan_ruotao")
			for seat in ["A1","B2"]:
				await _flow._press("Deck_"+seat)
				await _flow._press("Pick_astral_mecha")
			if _flow.failed: return
			_team = _node("Lineup").seats()
			if _team.size() != 4 or _team[1].id != "tushan_ruotao" or _team[0].deck_id != "astral_mecha" or _team[3].deck_id != _team[0].deck_id:
				_flow._fail("independent seat selection")
				return
			await _flow._page("arena","20-tag-lineup")
			await _sizes("20-tag")
		elif mode == "Single":
			_team = _node("Lineup").seats()
		await _flow._press("Replay" if mode == "Replay" else "Start")
		if not await _first_frame(): return
		if mode=="Tag": await _flow._page("arena","20-handoff")
		await _flow._press("Speed")
		await _flow._press("Speed")
		if not await _finish(mode): return
		if mode != "Tag": await _flow._press("Modes")
	if _node("Lineup").seats() != _team:
		_flow._fail("lineup lost on return")
		return
	await _flow._press("Back")
	await _flow._page("home","23-after-duel")
	if not _flow.failed:
		print("AI WATCH OK / leave + Single + Tag + Replay")
		_flow.get_tree().quit(0)

func _first_frame() -> bool:
	if _flow.failed: return false
	var start := Time.get_ticks_msec()
	while _node("Table")._frame.is_empty():
		if _node("Failure") or Time.get_ticks_msec()-start > 30000:
			_flow._fail("missing opening public board")
			return false
		await _flow.get_tree().process_frame
	var frame: Dictionary = _node("Table")._frame
	if _sessions.has(frame.session) or _flow.app.current._paused or _flow.app.current._rate != 1:
		_flow._fail("a new match inherited state")
		return false
	_sessions[frame.session] = true
	return true

func _finish(mode: String) -> bool:
	var start := Time.get_ticks_msec()
	var shot := false
	var table := _node("Table")
	var session: String = table._frame.session
	while not _flow.failed and not _node("Result"):
		if _node("Failure") or Time.get_ticks_msec()-start > 110000:
			_flow._fail("invalid arena ending " + mode)
			return false
		var frame: Dictionary = table._frame
		for side in [frame.a,frame.b]:
			for cell in side.monsters+side.spells:
				if cell.hidden and (not cell.card.is_empty() or cell.has("atk") or cell.has("def")):
					_flow._fail("private card data in public projection")
					return false
		var split := _team.size() >> 1
		if frame.session != session or frame.seat < 0 or frame.seat >= _team.size() or (frame.seat < split) != (frame.team=="A"):
			_flow._fail("public board seat/session mismatch")
			return false
		if not shot and frame.turn >= 3 and frame.a.monsters.size()+frame.b.monsters.size() >= 2:
			shot = true
			await _flow._press("Pause")
			await _flow._page("arena","21-"+mode)
			if mode == "Tag" and not table._visible_cards.is_empty():
				var key: String = table._visible_cards.keys()[0]
				var cell: Rect2 = table._field.grid.rects[key]
				var point: Vector2 = table._field.get_global_transform_with_canvas()*cell.get_center()
				for pressed in [true,false]:
					var click := InputEventMouseButton.new()
					click.position = point
					click.button_index = MOUSE_BUTTON_LEFT
					click.pressed = pressed
					_flow.get_tree().root.push_input(click,true)
				await _flow._settle()
				await _flow._press("CloseCardZoom")
				if not _flow.app.current._paused or table.inspecting():
					_flow._fail("public card zoom changed playback")
					return false
			await _flow._press("Pause")
		await _flow.get_tree().process_frame
	if _flow.failed: return false
	var result: Dictionary = _node("Result").result
	if result.session != session or result.seats.size() != _team.size() or result.a_lp != table._frame.a.lp or result.b_lp != table._frame.b.lp:
		_flow._fail("public result differs from the final board")
		return false
	for i in _team.size():
		if result.seats[i].seat != i or result.seats[i].id != _team[i].id or result.seats[i].deck_id != _team[i].deck_id:
			_flow._fail("seat changed in result")
			return false
	print("ARENA ",mode," / first ",result.first," / ",result.turn," turns / ",result.winner," / LP ",result.a_lp,"-",result.b_lp)
	await _flow._page("arena","22-result-"+mode)
	if mode == "Tag": await _sizes("22-tag")
	return not _flow.failed

func _sizes(prefix: String) -> void:
	if not OS.has_feature("editor"): return
	var window := _flow.get_window()
	var original := window.size
	for size in [Vector2i(620,1070),Vector2i(1760,780)]:
		window.size = size
		await _flow._page("arena",prefix+"-"+str(size.x))
		for id in ["Start","Person_A2","Deck_B2","Replay","Modes"]:
			var button := _node(id) as Control
			if button and button.is_visible_in_tree() and not Rect2(Vector2.ZERO,_flow.app.size).encloses(button.get_global_rect()):
				_flow._fail(id + " clipped at " + str(size))
				break
	window.size = original
	await _flow._settle()
