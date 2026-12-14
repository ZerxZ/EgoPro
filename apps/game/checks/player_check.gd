extends RefCounted

const RECIPE := "星辉 · 实战验证"

## 从真实编辑器保存 41 张的自由牌组，重载后用真人席走到合法询问。
static func run(flow: Node) -> void:
	await flow._press("Loadout")
	await flow._press("Choice_5")
	await flow._press("EditDeck")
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
	await flow._press("StartMatch")
	var table := game.find_child("Play",true,false) as Control
	if not table or table.get_script() == null:
		flow._fail("missing player seat")
		return
	var started := Time.get_ticks_msec()
	var handled := 0
	var summoned := false
	while not flow.failed:
		if Time.get_ticks_msec() - started > 30000 or table.get_node("Overlays").locked:
			flow._fail("no actionable main phase after launch")
			return
		var question: Dictionary = table._decision.question
		if question.is_empty() or table._decision.submitted:
			await flow.get_tree().process_frame
			continue
		if question.type == "select_idle_cmd":
			var legal: Array = question.choices.filter(func(item): return item.kind=="summon")
			if summoned or legal.is_empty(): break
			summoned = true
			table._pick(legal[0])
			await flow.get_tree().process_frame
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
		table._pick(choice)
		if table._decision.multiple() and not table._decision.submitted:
			table._submit()
		await flow.get_tree().process_frame
	if flow.failed: return
	var ticket: int = table._decision.question.id
	var session: String = table._frame.session
	if table._frame.hand.is_empty():
		flow._fail("missing player hand")
		return
	await flow._page("duel","25-player")
	await flow._press("Inspect")
	await flow._page("duel","25-inspector")
	await flow._press("InspectArt")
	await flow._page("duel","25-detail")
	await flow._press("CloseCardZoom")
	await flow._press("Inspect")
	await flow._press("Angle")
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
	var window := flow.get_window()
	var original := window.size
	for size in [Vector2i(620,1070),Vector2i(1760,780)]:
		window.size = size
		await flow._page("duel","25-player-"+str(size.x))
	window.size = original
	await flow._settle()
	await flow._press("Leave")
	await flow._press("Accept")
	await flow._press("Back")
	await flow._page("home")
	if not flow.failed:
		print("PLAYER OK / trial / saved 41 / covers / reload / seat / summon ",summoned," / angle / history / overview / leave")
		flow.get_tree().quit(0)

