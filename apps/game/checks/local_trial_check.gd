extends RefCounted
## 仅显式选择可信桌面客户端时走真实对局。只在接触外库之前截图，绝不记录原文和卡图。

static func run(flow: Node, story: RefCounted) -> void:
	var client := OS.get_environment("EGOPRO_TEST_LOCAL_TRIAL")
	var sample: bool = "30-story" in flow.shot_names
	if not sample and client not in ["mdpro","ygopro","ygopro2"]:
		flow._fail("30-local requires an explicitly trusted client")
		return
	var before: int = story._dp
	var rival: String = story._task.opponent
	await flow._press("PersonalRoute")
	await flow._page("challenge","30-table")
	await flow._press("StoryEditor")
	await flow._page("workshop")
	if flow.failed: return
	var editor: Control = flow.app.current
	var originals: PackedInt32Array = editor.draft.main
	await flow._press("LocalCards")
	if flow.failed: return
	if sample:
		# 只读本次隔离生成的公共预组。禁用所有默认来源，绝不执行外部脚本。
		var path := OS.get_environment("EGOPRO_GAME_SLOTS").get_base_dir().path_join("catalog")
		preload("catalog_art_check.gd").prepare(editor,path,10)
		await flow._press("SourceToggle_0")
		await flow._press("SourceToggle_2")
		editor._sheet.set_directory(path,1)
		await flow._settle()
	await flow._press("SourceApply")
	await _wait_pool(flow,editor)
	if flow.failed: return
	await flow._press("Recipes")
	await flow._press("ClientDecks")
	if flow.failed: return
	var browser: Control = editor.canvas.get_node("WorkshopTools")._recipes._clients
	var master := "" if sample else OS.get_environment("EGOPRO_MASTER_DECKS")
	if master: browser._start(master)
	for i in 950:
		if browser._poll.is_stopped(): break
		await flow.get_tree().process_frame
	var chosen: Dictionary
	for entry: Dictionary in browser._entries:
		if not sample and not master and client!="ygopro2" and entry.client!=client: continue
		if sample and entry.main!=40: continue
		if entry.error.is_empty() and entry.main>=40 and entry.main<=60 and entry.extra<=15 and entry.side<=15:
			chosen = entry
			break
	if not chosen:
		flow._fail("no complete local recipe")
		return
	browser._search.text = chosen.name
	browser._search.text_changed.emit(chosen.name)
	await flow._settle()
	await flow._press("ClientOpen_"+str(chosen.index))
	if flow.failed: return
	if not editor.draft.external or not editor.draft.drawable or editor.draft.main.size()!=chosen.main:
		flow._fail("client recipe not ready · mounted=%s external=%s main=%s need=%s missing=%s" %
			[editor.draft.mounted,editor.draft.external,editor.draft.main.size(),editor.draft.shortage,editor.draft.unavailable])
		return
	if editor.draft.main.size()<60:
		for original: int in originals:
			if not Array(editor.draft.main).any(func(id): return editor.cards[id].name==editor.cards[original].name):
				editor._submit("add",original,"main")
				break
		if not editor.draft.ready or editor.draft.main.size()!=chosen.main+1:
			flow._fail("story and local cards could not share a deck")
			return
	if sample:
		await preload("catalog_art_check.gd").wait_ready(flow,editor.get_node("LocalArtStream"))
		await flow._page("workshop","30-integrated")
	await flow._press("TryHand")
	await flow._press("Redraw")
	if flow.failed: return
	if not editor.close_modal():
		flow._fail("practice did not return to the local draft")
		return
	await flow._settle()
	await flow._press("Save")
	if flow.failed: return
	var saved: Dictionary = editor.draft
	if saved.dirty or not saved.id.begins_with("story:") or not saved.ready:
		flow._fail("import did not save to the current story character")
		return
	await flow._press("Back")
	await flow._page("challenge")
	await flow._press("PreviewLoan")
	await flow._page("practice")
	await flow._press("Redraw")
	await flow._press("MainTab")
	await flow._press("Card_2")
	await flow._press("Back")
	await flow._page("challenge")
	if flow.failed: return
	await flow._press("PersonalDuel")
	await _wait_authorization(flow)
	if flow.failed: return
	if sample:
		await flow._page("workshop","30-consent")
		await flow._press("TrialBack")
		await flow._press("Back")
		await flow._page("challenge")
		if flow.failed: return
		await _check_cover(flow,"30-saved")
		await flow._press("Back")
		await flow._page("city")
		if flow.failed: return
		await flow._press("Back")
		await flow._press("Reload")
		await flow._press("Resume")
		await flow._page("city")
		if flow.failed: return
		await _check_cover(flow,"30-city")
		await flow._press("Practice")
		await flow._page("practice")
		await flow._press("MainTab")
		await flow._press("Card_2")
		await flow._press("Back")
		await flow._page("city")
		if flow.failed: return
		print("PLAYER OK / story catalog / save, preview, confirm, cancel")
		flow.get_tree().quit(0)
		return
	await _start(flow,client)
	if flow.failed: return
	if not flow.app.current._model.get("personal",false) or flow.app.current._model.deck_id!=saved.id:
		flow._fail("the challenge did not use this character's saved deck")
		return
	var played: Control = flow.app.current._screen
	await story._play(flow,played)
	if flow.failed: return
	var seen := false
	for card: Dictionary in played._frame.hand:
		if card.get("external",false) and card.has("read_art") and not card.name.is_empty():
			seen = true
			break
	if not seen:
		flow._fail("the local hand lost its visible card data or artwork binding")
		return
	await flow._press("ReturnChallenge")
	await flow._page("challenge")
	if flow.failed: return
	var receipt: Dictionary = story._task
	if not receipt.finished or not receipt.personal or not receipt.local or receipt.opponent!=rival or not receipt.outcome or (
			story._dp!=before+receipt.earned or story._sealed!=0):
		flow._fail("local trial wrote an incorrect receipt")
		return
	for key in ["Replay","ReplayNext","Back","Back","Back","Reload","Resume","StreetChallenge","Replay","ReplayLast"]:
		await flow._press(key)
	if flow.failed: return
	var replay: Control = flow.app.current
	var stream := replay.get_node("LocalArtStream")
	await preload("catalog_art_check.gd").wait_ready(flow,stream)
	if flow.failed: return
	if replay._index!=replay._length-1 or replay._table._frame.has("hands") or not story._task.local:
		flow._fail("reloading a story replay changed its public frame or result")
		return
	await flow._press("Back")
	await flow._press("PersonalDuel")
	await _wait_authorization(flow)
	if flow.failed: return
	editor = flow.app.current
	if editor.draft.main!=saved.main or editor.draft.extra!=saved.extra or editor.draft.side!=saved.side or (
			editor.draft.dirty or not editor.draft.ready or editor.draft.id!=saved.id):
		flow._fail("automatic reload lost the saved story deck")
		return
	await flow._press("TrialBack")
	await flow._press("WorkshopDuel")
	await _start(flow,client)
	if flow.failed: return
	if flow.app.current._model.deck_id!=saved.id:
		flow._fail("challenge changed the owner after reload")
		return
	await flow._press("Leave")
	await flow._press("Accept")
	await flow._page("challenge")
	if flow.failed: return
	if story._dp!=before+receipt.earned or story._task.outcome!=receipt.outcome:
		flow._fail("leaving a new game altered the last receipt")
		return
	print("PLAYER OK / local / ",client," / ",chosen.client," / turns=",receipt.turns," / result=",receipt.outcome," / story deck, preview, replay, reload, rematch")
	flow.get_tree().quit(0)

static func _check_cover(flow: Node, shot: String) -> void:
	for frame in 240:
		var cover := flow.app.current.find_child("StoryCover",true,false) as TextureRect
		if cover and cover.texture:
			await flow.capture_frame(shot)
			return
		await flow.get_tree().process_frame
	flow._fail("story cover missing on "+flow.app.screen)

static func _wait_authorization(flow: Node) -> void:
	for i in 950:
		if flow.failed: return
		if flow.app.current.find_child("TrialStart",true,false):
			await flow._settle()
			return
		await flow.get_tree().process_frame
	flow._fail("saved story deck did not request script confirmation")

static func _wait_pool(flow: Node, editor: Control) -> void:
	for frame in 950:
		if flow.failed: return
		if editor.draft.mounted and not is_instance_valid(editor._sheet): return
		await flow.get_tree().process_frame
	flow._fail("configured clients did not mount")

static func _start(flow: Node, client: String) -> void:
	for key in ["Trial_"+client,"TrialStart"]:
		await flow._press(key)
	if flow.failed: return
	for frame in 1100:
		if flow.app.screen=="duel": break
		var start := flow.app.current.find_child("TrialStart",true,false) as Button
		if start and not start.disabled:
			flow._fail("local setup: "+flow.app.current._sheet._notice.text)
			return
		await flow.get_tree().process_frame
	await flow._page("duel")
	if not flow.failed and not flow.app.current._model.get("local_trial",false):
		flow._fail("local deck went to a normal match")
