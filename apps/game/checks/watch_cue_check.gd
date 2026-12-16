extends RefCounted

## 从真实观众连接读单打，锁住一个公开发动，查卡后逐步继续，最后核对结算。
static func run(flow: Node) -> void:
	await flow._press("Watch")
	await flow._page("arena")
	await flow._press("Start")
	var arena: Control = flow.app.current
	var table: Control = arena.get_node("%Table")
	var stage: Control = table.sequence.show
	var deadline := Time.get_ticks_msec()+110000
	var counted := {}
	var frozen := false
	var landed := false
	var captured := false
	var struck := false
	var need_table: bool = "33-watch" in flow.shot_names
	var need_entrance: bool = "32-enter" in flow.shot_names
	var last := {}
	while arena.is_processing() and not flow.failed and Time.get_ticks_msec()<deadline:
		await flow.get_tree().process_frame
		var arrival: Control = table.sequence.arrival
		if need_entrance and arrival.visible and arrival._elapsed>.48:
			await flow._press("Pause")
			var progress: float = arrival._elapsed
			await flow._page("arena","32-enter")
			for i in 3: await flow._press("Angle")
			if not arrival.visible or arrival._elapsed!=progress:
				flow._fail("watch summon did not freeze")
				return
			await flow._press("WatchNext")
			if arrival.visible or not arena._paused:
				flow._fail("watch summon did not land on step")
				return
			need_entrance = false
			if frozen:
				await flow._press("Speed")
				await flow._press("Speed")
			await flow._press("Pause")
		if need_table and not stage.visible and not arrival.visible and table._frame.get("turn",0)>=3 and table._visible_cards.size()>=2 and not table._banner.visible:
			need_table = false
			await flow.capture_frame("33-watch")
		if not stage.visible: continue
		var cue: Dictionary = stage.cue
		if not is_same(cue,last):
			counted[cue.kind] = counted.get(cue.kind,0)+1
			last = cue
		if table._frame.has("hands") or not arena._scout.call().is_empty():
			flow._fail("private cards during public cue")
			return
		if not frozen and cue.kind=="activate" and cue.card and stage.progress>=0.49:
			var music: AudioStreamPlayer = arena.get_node("DuelMusic")
			if not music.playing or not music.stream.loop:
				flow._fail("watch music did not start or loop")
				return
			await flow._press("Pause")
			var frame: Dictionary = table._frame
			var stamp: float = stage.progress
			if not stage.visible or not stage.paused or not arena._paused or stage.cue.card.id!=cue.card.id:
				flow._fail("watch pause missed activation")
				return
			if not table._field.spatial or not table._history.visible or table._history._events.back().card.id!=cue.card.id:
				flow._fail("watch rail missing current public activation")
				return
			await flow._page("arena","32-watch")
			if "32-safe" in flow.shot_names:
				var pages: Control = flow.app.get_node("Pages")
				if not _check_edges(flow,table,stage,pages): return
				await flow.capture_frame("32-safe")
				pages.position.x = 0.0
				await flow._settle()
				if not _check_edges(flow,table,stage,pages): return
			var latest := table._history._rows.get_child(-1).get_node_or_null("HistoryCard") as Button
			if not latest:
				flow._fail("public card not inspectable from live history")
				return
			latest.pressed.emit()
			if not table.inspecting():
				flow._fail("public history did not open the announced card")
				return
			await flow._press("CloseCardZoom")
			await flow._press("CueSource")
			if not table.inspecting():
				flow._fail("watch source not inspectable")
				return
			await flow._press("CloseCardZoom")
			if not is_same(table._frame,frame) or stage.progress!=stamp:
				flow._fail("watch advanced during inspection")
				return
			await flow._press("WatchNext")
			await flow._settle()
			if not arena._paused or not music.stream_paused or is_same(stage.cue,cue) or (stage.visible and not stage.paused):
				flow._fail("watch next failed to stop")
				return
			if not need_entrance:
				await flow._press("Speed")
				await flow._press("Speed")
			await flow._press("Pause")
			if music.stream_paused or not is_equal_approx(music.pitch_scale,1.0):
				flow._fail("watch music did not resume at normal pitch")
				return
			frozen = true
		elif frozen and not landed and cue.kind in ["destroy","damage","depart"] and stage.progress<.35:
			var pending: Dictionary = table.sequence._pending
			await flow._press("Pause")
			await flow._press("WatchNext")
			await flow._settle()
			if not arena._paused or not pending or not is_same(table._frame,pending) or stage.visible:
				flow._fail("watch step skipped the resulting board")
				return
			landed = true
			await flow._press("Pause")
		elif not captured and cue.kind=="attack" and stage.progress>=.47 and "32-attack" in flow.shot_names:
			captured = true
			await flow.capture_frame("32-attack")
		elif not struck and cue.kind=="strike" and stage.progress>=.48 and "32-strike" in flow.shot_names:
			struck = true
			await flow.capture_frame("32-strike")
	if flow.failed: return
	if need_entrance or not frozen or not landed or not is_instance_valid(arena._end) or arena._end.name!="Result":
		flow._fail("watch cue sequence incomplete "+str(counted))
		return
	var result: Dictionary = arena._end.result
	if result.a_lp!=table._frame.a.lp or result.b_lp!=table._frame.b.lp or stage.visible or table._frame.has("hands"):
		flow._fail("cue timeline outlived final board")
		return
	print("AI WATCH OK / public step / ",counted," / ",result.turn," turns / LP ",result.a_lp,"-",result.b_lp)
	flow.get_tree().quit(0)

static func _check_edges(flow: Node, table: Control, stage: Control, pages: Control) -> bool:
	var screen: Rect2 = flow.app.get_viewport_rect()
	if table.clip_contents or pages.size.x >= screen.size.x:
		flow._fail("watch must draw beyond the simulated safe area")
		return false
	for paint: Control in [table._mat,stage._cut.backdrop]:
		if not paint.is_visible_in_tree() or not paint.get_global_rect().is_equal_approx(screen):
			flow._fail("watch background or effect stops at safe inset: "+str(paint.get_global_rect()))
			return false
	for hud: Control in [table.navigation,table._info,table.playback,table._history]:
		if not pages.get_global_rect().encloses(hud.get_global_rect()):
			flow._fail("watch control outside safe area: "+str(hud.get_path()))
			return false
	print("WATCH SAFE OK / ",screen," / ",pages.get_global_rect())
	return true
