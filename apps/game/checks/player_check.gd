extends RefCounted

const ResponseCheck := preload("response_check.gd")
const RECIPE := "星辉 · 实战验证"

## 从真实编辑器保存 41 张的自由牌组，重载后用真人席走到合法询问。
static func run(flow: Node) -> void:
	await flow._press("Loadout")
	await flow._press("Choice_5")
	await flow._press("EditDeck")
	if flow.app.current.find_child("SourcesBack",true,false): await flow._press("SourcesBack")
	await flow._page("workshop")
	if flow.failed: return
	var editor: Control = flow.app.current
	await flow._press("Pool_90000101")
	await flow._press("AddCard")
	if editor.draft.main.size() != 41 or not editor.draft.ready:
		flow._fail("expected a legal edited deck with 41 cards")
		return
	await flow._press("WorkshopDuel")
	await flow._page("duel")
	if flow.failed: return
	if not flow.app.current._model.deck_id.begins_with("trial:") or flow.app.current._model.decks[0].main_count!=41:
		flow._fail("trial must use the live draft")
		return
	await flow._press("Back")
	await flow._page("workshop")
	editor = flow.app.current
	await flow._press("Save")
	var input := editor.find_child("RecipeName",true,false) as LineEdit
	if input == null:
		flow._fail("missing recipe name")
		return
	input.text = RECIPE
	var covers: Array[int] = []
	for code: int in editor.draft.main:
		if covers.has(code): continue
		await flow._press("Cover_"+str(code))
		covers.append(code)
		if covers.size()==3: break
	await flow._page("workshop","24-save")
	await flow._press("SaveRecipe")
	if not editor.draft.local or editor.draft.dirty or editor.draft.name != RECIPE or editor.draft.pickups != PackedInt32Array(covers):
		flow._fail("local recipe was not committed")
		return
	await flow._press("Recipes")
	await flow._page("workshop","24-recipes")
	await flow._press("CloseRecipes")
	await flow._press("Back")
	await flow._press("ConfirmDeck")
	await flow._press("Reload")
	await flow._press("Duel")
	await flow._page("duel","24-prep")
	if flow.failed: return
	var game: Control = flow.app.current
	var model: Dictionary = game._model
	if model.deck != RECIPE or not model.deck_id.begins_with("local:"):
		flow._fail("saved deck lost on reload")
		return
	var prep: Control = game._screen
	if not prep.get_node("Sky/Daylight").size.is_equal_approx(prep.get_node("Sky").size):
		flow._fail("preparation background did not cover the arena")
		return
	var picked: Array = prep._selected.duplicate()
	await flow._press("Rival")
	var actor := "ryugu_aone" if prep.find_child("Pick_ryugu_aone",true,false) else "shiori"
	await flow._press("Pick_"+actor)
	if prep._speaker.item.id!=actor or picked!=prep._selected or not prep._talk.button_pressed:
		flow._fail("changing opponent changed deck or disabled lines")
		return
	await flow._page("duel","24-rival")
	await flow._press("StartMatch")
	var table := game.find_child("Play",true,false) as Control
	if not table or table.get_script() == null:
		flow._fail("missing player seat")
		return
	for modal in [table.get_node("OpeningPrompt"), table.get_node("CenterPrompt")]:
		if not modal.get_rect().is_equal_approx(Rect2(Vector2.ZERO,table.size)):
			flow._fail("duel prompt outside the arena: " + str(modal.name))
			return
	var info: Control = table.get_node("Info")
	if not info.visible or table.get_node("Cover").visible:
		flow._fail("landscape should open the inspector without a modal")
		return
	var started := Time.get_ticks_msec()
	var activity := started
	var last_frame: Dictionary = table._frame
	var handled := 0
	var summoned := false
	var response: bool = ["25-origin","25-enemy","25-target","25-destroy","25-route","25-reaction","25-draw","25-dialog","25-step"].any(
		func(shot): return shot in flow.shot_names)
	var try_position: bool = response or "25-position" in flow.shot_names or "25-candidates" in flow.shot_names or "25-mark" in flow.shot_names
	var deployed := false
	var defended := 0
	var opening: Control = table.get_node("OpeningPrompt")
	var tray: Control = table.get_node("CardChoice")
	var speed: Button = table.get_node("DuelSpeed")
	var fast: bool = "25-fast" in flow.shot_names
	var recorded := false
	var shown := false
	var revealed := false
	var searched := false
	while not flow.failed:
		# 后攻可能先看完对手的一整回合。区分连续播放和停在同一份快照。
		var now := Time.get_ticks_msec()
		if not is_same(last_frame,table._frame):
			activity = now
			last_frame = table._frame
		if now-activity>15000 or now-started>54000 or table.get_node("Overlays").locked:
			flow._fail("no actionable main phase / turn %d / %s / cue %s / idle %d ms" % [
				last_frame.get("turn",0),last_frame.get("phase",""),table._resolution.cue.get("kind",""),now-activity])
			return
		var question: Dictionary = table._decision.question
		if question.is_empty() or table._decision.submitted:
			if "25-summon" in flow.shot_names and not shown and table.get_node("Entrance").visible and summoned:
				shown = true
				await flow.get_tree().create_timer(0.39/speed.tempo.rate).timeout
				await flow._page("duel","25-summon")
			elif "25-reveal" in flow.shot_names and not revealed and opening.visible and opening.find_child("mine",true,false):
				revealed = true
				await flow.get_tree().create_timer(0.23/speed.tempo.rate).timeout
				await flow._page("duel","25-reveal")
			await flow.get_tree().process_frame
			continue
		if question.type in ["rock_paper_scissors","duel_rps","select_turn_order"]:
			if fast and handled==0:
				if not is_equal_approx(opening.entry_time()*2,opening.ENTRY):
					flow._fail("expected fast opening after reload")
					return
				await flow._press("DuelSpeed")
				if not is_equal_approx(opening.entry_time(),opening.ENTRY):
					flow._fail("table control did not restore standard speed")
					return
				for pressed in [true,false]:
					var key := InputEventKey.new()
					key.keycode = KEY_F
					key.pressed = pressed
					flow.get_tree().root.push_input(key,true)
					await flow.get_tree().process_frame
				if speed.tempo.rate!=2.0 or table._decision.submitted or table._decision.question.id!=question.id:
					flow._fail("speed change lost or answered the active opening")
					return
			if not opening.visible or table.get_node("Commands").visible:
				flow._fail("expected a gesture or turn-order prompt")
				return
			if not recorded and "25-motion" in flow.shot_names:
				recorded = true
				record_clip(flow,table)
			await flow.get_tree().create_timer(opening.entry_time()+0.12).timeout
			await flow._page("duel","25-order" if question.type=="select_turn_order" else "25-rps")
			await flow._press("Pick_0")
			handled += 1
			continue
		if question.type == "select_idle_cmd":
			if not summoned and "25-actions" in flow.shot_names:
				await flow._page("duel","25-actions")
				if flow.failed: return
			var legal: Array = question.choices.filter(func(item): return item.kind=="summon")
			if try_position and summoned and not deployed:
				var extend: Array = question.choices.filter(func(item):
					return item.kind=="activate" and item.zone=="Hand" and item.card.get("id",0) in [90000101,90000102,90000204])
				if not extend.is_empty():
					deployed = true
					await _hand_action(flow,table,extend.front())
					continue
			if summoned or legal.is_empty(): break
			summoned = true
			var normal: Dictionary = legal.front()
			for option in legal:
				if option.card.id==90000103:
					normal = option
					break
				if option.card.id==90000104 or (normal.card.id!=90000104 and option.card.id!=90000204):
					normal = option
			await _hand_action(flow,table,normal,"25-menu")
			continue
		if handled >= 20 or question.choices.is_empty():
			flow._fail("unexpected opening question")
			return
		var choice: Dictionary = question.choices[0]
		for item in question.choices:
			if item.kind in ["pass_chain","no","cancel","finish"]:
				choice = item
				break
		handled += 1
		if question.type=="select_place" and table._field_prompt.visible:
			if not deployed: await flow._page("duel","25-place")
			var field: Control = table.get_node("Field")
			var cell: Rect2 = field.grid.rects[table._decision.places.keys().front()]
			await flow._click(field.get_global_transform_with_canvas()*cell.get_center())
			continue
		if question.type=="select_card" and tray.visible:
			if table.get_node("Commands").visible:
				flow._fail("card selection duplicated in action list")
				return
			await flow.get_tree().create_timer(tray.entry_time()).timeout
			await flow._press("Candidate_"+str(choice.id))
			if table._decision.submitted or choice.id not in table._decision.picked:
				flow._fail("selection consumed the ticket before confirmation")
				return
			if not searched or question.choices.size()>1:
				await flow._page("duel","25-candidates")
			if question.choices.size()>1 and table._decision.confirm_single and not searched:
				var other: Dictionary = question.choices[1]
				if other.kind==choice.kind:
					await flow._press("Candidate_"+str(other.id))
					if table._decision.picked!=[other.id]:
						flow._fail("switching candidates did not replace the first choice")
						return
					await flow._press("Candidate_"+str(choice.id))
			if not searched and not choice.card.is_empty():
				var inspect := tray.find_child("InspectCandidate",true,false) as Button
				inspect.grab_focus()
				for pressed in [true,false]:
					var key := InputEventKey.new()
					key.keycode = KEY_ENTER
					key.pressed = pressed
					flow.get_tree().root.push_input(key,true)
					await flow.get_tree().process_frame
				await flow._settle()
				if not table.get_node("Info").has_modal() or table._decision.submitted:
					flow._fail("Enter on inspect must not submit the candidate")
					return
				await flow._press("CloseCardZoom")
				await flow._press("FoldCandidates")
				await flow._press("FoldCandidates")
				if table._decision.question.id!=question.id or choice.id not in table._decision.picked:
					flow._fail("inspecting or folding lost candidate")
					return
			searched = true
			await flow._press("Submit")
			print("CANDIDATES OK / ",question.choices.size()," choices / inspect + fold + confirm")
			continue
		if question.type=="select_position" and try_position:
			if not table.get_node("CenterPrompt").visible or table.get_node("Commands").visible:
				flow._fail("expected a visual position choice")
				return
			await flow.get_tree().create_timer(table.get_node("CenterPrompt").entry_time()).timeout
			defended = question.choices.front().card.id
			await flow._page("duel","25-position")
			for option in question.choices:
				var button := table.find_child("Form_"+option.position,true,false) as Button
				var preview := button.find_child("PositionCard",true,false) as Control if button else null
				if not preview or not is_equal_approx(absf(preview.rotation),PI/2 if option.position.ends_with("Defence") else 0.0):
					flow._fail("position preview lost orientation")
					return
			await flow._press("Form_FaceUpDefence")
			continue
		if question.type=="select_effect_yn" and table.get_node("CenterPrompt").visible:
			await flow.get_tree().create_timer(table.get_node("CenterPrompt").entry_time()).timeout
			await flow._page("duel","25-effect")
			if try_position and not question.choices.front().card.is_empty():
				await flow._press("EffectPreview")
				await flow._press("CloseCardZoom")
				if table._decision.submitted or table._decision.question.id!=question.id:
					flow._fail("inspecting effect changed the pending prompt")
					return
			var accept: bool = try_position and question.choices.front().card.get("id",0) in [90000101,90000103,90000104]
			await flow._press("Answer_yes" if accept else "Answer_no")
			continue
		table._pick(choice)
		if table._decision.multiple() and not table._decision.submitted:
			table._submit()
		await flow.get_tree().process_frame
	if flow.failed: return
	if defended:
		if not table._frame.a.MonsterZone.any(func(m): return m.defending and m.card.get("id",0)==defended):
			flow._fail("position reply did not produce face-up defense")
			return
		print("POSITION OK / face-up defense")
	elif try_position: print("POSITION not offered by this opening hand")
	var ticket: int = table._decision.question.id
	var session: String = table._frame.session
	if table._frame.hand.is_empty():
		flow._fail("missing player hand")
		return
	if not _check_projection(flow,table): return
	await flow._page("duel","25-player")
	await ResponseCheck.timing(flow,table)
	if flow.failed: return
	if fast: await flow._page("duel","25-fast")
	table.set_meta("stop_recording",true)
	await flow.get_tree().process_frame
	if not info.visible or info._history.is_empty():
		flow._fail("inspector did not preview a card after the deal")
		return
	if "25-mark" in flow.shot_names:
		for cell in table._frame.a.MonsterZone:
			if cell.card.has("effect_key") and table._frame.activated.has(cell.card.effect_key):
				table._inspect(cell.card)
				await flow._page("duel","25-mark")
				print("MARK OK / instance ",cell.card.effect_key," / ",cell.card.name)
				break
	await flow._page("duel","25-inspector")
	await flow._press("InspectArt")
	await flow._page("duel","25-detail")
	await flow._press("CloseCardZoom")
	await flow._press("Inspect")
	await flow._press("Angle")
	if info.visible:
		flow._fail("angle change reopened a collapsed inspector")
		return
	await flow._page("duel","25-flat")
	await flow._press("History")
	await flow._page("duel","25-log")
	await flow._press("Resume")
	await flow._press("Overview")
	await flow._press("Resume")
	if flow.failed: return
	if not table.flat or table._frame.session != session or table._decision.question.id != ticket or table._decision.submitted:
		flow._fail("view switch or history consumed the current ticket")
		return
	await flow._press("Angle")
	if table.flat or table.get_node("Field").spatial:
		flow._fail("expected angled 2D after flat view")
		return
	await flow._press("Angle")
	if not _check_projection(flow,table) or table._decision.question.id!=ticket or table._decision.submitted:
		flow._fail("3D return consumed the current ticket")
		return
	await flow._press("Inspect")
	await flow._page("duel","33-3d")
	var window := flow.get_window()
	var original := window.size
	var layouts := [Vector2i(800,600),Vector2i(1760,780)]
	if "25-player-620" in flow.shot_names: layouts.append(Vector2i(620,1070))
	for size: Vector2i in layouts:
		window.size = size
		await flow._page("duel","25-player-"+str(size.x))
		if window.size != size or info.visible != (size.x > size.y) or table.get_node("Cover").visible:
			flow._fail("sidebar or window mismatch at %s, got %s, table %s" % [size,window.size,table.size])
			return
	window.size = original
	await flow._settle()
	if response:
		await ResponseCheck.opposition(flow,table,record_clip)
		if flow.failed: return
	if fast: await flow._press("DuelSpeed")
	await flow._press("Leave")
	await flow._press("Accept")
	if "25-synchro" in flow.shot_names:
		await preload("synchro_check.gd").run(flow)
		if flow.failed: return
	if ["26-tag","26-guard","26-control","26-independent","26-handoff"].any(func(shot): return shot in flow.shot_names):
		await preload("tag_check.gd").run(flow)
		if flow.failed: return
	await flow._press("Back")
	await flow._page("home")
	if fast and not flow.failed:
		await flow._press("Reload")
		await flow._page("home")
		if flow.get_tree().root.get_meta("fast_duel_motion",true):
			flow._fail("in-match speed preference lost after reload")
			return
		print("SPEED OK / settings + reduced motion + live toggle + F + reload")
	if not flow.failed:
		print("PLAYER OK / trial / saved 41 / covers / reload / seat / summon ",summoned," / angle / history / overview / leave")
		flow.get_tree().quit(0)

static func _check_projection(flow: Node, table: Control) -> bool:
	var field: Control = table.get_node("Field")
	if not field.spatial or field.grid.rects.size()!=32:
		flow._fail("missing spatial court or zones")
		return false
	var camera: Camera3D = field._table.camera
	if camera.get_node("Host").get_active_pcam()!=field._table.get_node("View/Play"):
		flow._fail("3D gameplay camera unavailable")
		return false
	for key: String in field._table.plan.centers:
		var at := camera.unproject_position(field._table.plan.centers[key])*field.size/Vector2(camera.get_viewport().size)
		if field.zone_at(at)!=key:
			flow._fail("3D zone picking mismatch "+key)
			return false
	return true

static func _hand_action(flow: Node, table: Control, item: Dictionary, shot := "") -> void:
	var hand: Control = table.get_node("Hand")
	var tile: Control = hand._tiles[item.slot]
	if shot and "25-menu" in flow.shot_names:
		var before: int = table._decision.question.id
		await flow._click(tile.get_global_transform_with_canvas()*(tile.size*0.5))
		var other: Array = table._decision.question.choices.filter(func(c): return c.zone=="Hand" and c.slot!=item.slot)
		if other:
			var next: Control = hand._tiles[other.front().slot]
			await flow._click(next.get_global_transform_with_canvas()*(next.size*0.5))
			if not table.get_node("Overlays").find_child("Act_"+str(other.front().id),true,false):
				flow._fail("second tap did not switch hand actions")
				return
		var cancel := InputEventMouseButton.new()
		cancel.button_index = MOUSE_BUTTON_RIGHT
		cancel.pressed = true
		flow.get_tree().root.push_input(cancel,true)
		cancel = cancel.duplicate()
		cancel.pressed = false
		flow.get_tree().root.push_input(cancel,true)
		await flow._settle()
		if table.get_node("Overlays").visible or table._decision.submitted or table._decision.question.id!=before:
			flow._fail("right-click did not close the menu or consumed prompt")
			return
	await flow._click(tile.get_global_transform_with_canvas()*(tile.size*0.5))
	if shot: await flow._page("duel",shot)
	await flow._press("Act_"+str(item.id))

# 仅显式请求时录制一段实机动画，写入本次验证的临时目录。一个 JPEG 流，不产生逐帧文件。
static func record_clip(flow: Node, table: Control) -> void:
	var path := OS.get_environment("EGOPRO_GAME_SLOTS").path_join("live.mjpeg")
	var stream := FileAccess.open(path,FileAccess.WRITE)
	if not stream:
		flow._fail("cannot open isolated clip")
		return
	var battle: bool = "37-motion" in flow.shot_names
	var track := preload("clip_audio.gd").new() if battle else null
	if track: track.begin(table.get_node("DuelMusic"))
	for i in (510 if battle else 372):
		await RenderingServer.frame_post_draw
		if not is_instance_valid(table) or table.get_meta("stop_recording",false): break
		var frame := flow.get_tree().root.get_texture().get_image()
		frame.resize(960,540,Image.INTERPOLATE_BILINEAR)
		stream.store_buffer(frame.save_jpg_to_buffer(0.91))
		if track: track.frame += 1
	stream.close()
	if battle and (not is_instance_valid(table) or not table.get_meta("stop_recording",false)):
		flow._fail("battle clip ended before the final LP change")
	elif track and not track.finish(path.get_base_dir()):
		flow._fail("battle clip missed a contact or repeated LP loss")

