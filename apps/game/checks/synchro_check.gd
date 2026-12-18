extends RefCounted
## 只在要求同调截图时运行。沿用正式预组、随机起手与原生询问，最多开四次。
const TUNERS := [90000301,90000304]
const SYNCHROS := [90000305,90000306]
const Grid := preload("res://features/duel/match/geometry.gd")

static func run(flow: Node) -> void:
	var prep: Control = flow.app.current._screen
	await flow._press("SelfDeck")
	if flow.failed: return
	# 打开时滚动容器跟随上一副个人配方的焦点，先把正式预组滚回可视区。
	var tile: Button = prep._dialog._items[prep._index("astral_mecha")]
	tile.grab_focus()
	await flow._settle()
	await flow._press(tile.name)
	await flow._press("ConfirmDeck")
	if prep._decks[prep._selected[0]].id!="astral_mecha":
		flow._fail("expected the starsteel deck")
		return
	for attempt in 4:
		await flow._press("StartMatch")
		if flow.failed: return
		var table: Control = flow.app.current._screen
		var level := await _play(flow,table)
		if flow.failed: return
		await flow._press("Leave")
		await flow._press("Accept")
		if level>0:
			print("SYNCHRO OK / level ",level," / undo + confirm / attempt ",attempt+1)
			return
	flow._fail("no playable tuner in four openings")

static func _play(flow: Node, table: Control) -> int:
	var limit := Time.get_ticks_msec()+30000
	var target := 0
	var summoned := false
	var arrived := false
	var entrance: Control = table.get_node("Entrance")
	while not flow.failed and Time.get_ticks_msec()<limit:
		await flow.get_tree().process_frame
		if table.resolving(): table.skip_cue()
		if table.get_node("Overlays").locked: break
		if target>0 and not arrived and entrance.visible and entrance._elapsed>=entrance._duration*0.52:
			if int(entrance._halo.get_shader_parameter("synchro_level"))==target:
				arrived = true
				await flow.capture_frame("25-synchro-arrival")
		var ask: Dictionary = table._decision.question
		if not ask or table._decision.submitted: continue
		if table._frame.invalid or ask.id>36: break
		if target>0 and ask.type=="select_idle_cmd":
			for monster in table._frame.a.MonsterZone:
				if monster.card.get("id") not in SYNCHROS or monster.card.level!=target: continue
				if not arrived:
					flow._fail("missing synchro entrance")
					return 0
				await _inspect(flow,table,monster)
				return target
		var item: Dictionary = ask.choices.front()
		if ask.type=="select_idle_cmd":
			var legal := {}
			for option in ask.choices:
				var id: int = option.card.get("id",0)
				if option.kind=="summon" and id in TUNERS: legal.tuner = option
				if option.kind=="activate" and id==90000309: legal.search = option
				if option.kind=="spsummon" and id in SYNCHROS: legal.synchro = option
			if legal.has("synchro"):
				var button := "Extra_"+str(legal.synchro.id)
				table._touch("A:Extra",Vector2.ZERO)
				await flow._settle()
				await flow._press(button)
				await flow._press("Resume")
				if table._decision.submitted or table._decision.question.id != ask.id:
					flow._fail("previewing extra deck changed the native decision")
					return 0
				table._touch("A:Extra",Vector2.ZERO)
				await flow._settle()
				await flow._press(button)
				await flow._page("duel","25-extra")
				await flow._press("ConfirmExtra")
				continue
			elif legal.has("tuner"):
				item = legal.tuner
				summoned = true
			elif not summoned and legal.has("search"): item = legal.search
			elif not summoned: return 0
			else: break
		elif ask.type=="select_sum":
			target = ask.sum.target
			await _choose(flow,table,ask)
			continue
		else:
			for choice in ask.choices:
				if choice.kind==("no" if target else "yes") or (choice.kind=="chain_activate" and choice.card.get("id") in TUNERS):
					item = choice
					break
		table._pick(item)
		if not table._decision.submitted and table._decision.valid_count(): table._submit()
	if not flow.failed: flow._fail("synchro procedure did not reach the field")
	return 0

static func _inspect(flow: Node, table: Control, monster: Dictionary) -> void:
	var field: Control = table.get_node("Field")
	var cell: Rect2 = field.grid.rects[Grid.key("A","MonsterZone",monster.slot)]
	var move := InputEventMouseMotion.new()
	move.position = field.get_global_transform_with_canvas()*cell.get_center()
	flow.get_tree().root.push_input(move,true)
	await flow._page("duel","25-synchro-field")
	if table.get_node("Info").get_node("%CardName").text!=monster.card.name:
		flow._fail("inspector did not follow the summoned monster")

static func _choose(flow: Node, table: Control, ask: Dictionary) -> void:
	var state: RefCounted = table._decision
	var tray: Control = table.get_node("CardChoice")
	if not tray.visible or ask.purpose!="synchro" or ask.sum.locked!=1 or not ask.sum.exact or state.valid_count():
		flow._fail("missing locked tuner")
		return
	if state.materials.get("selectable",[]).is_empty():
		flow._fail("no compatible material")
		return
	if ask.choices.size()==1 and not (tray._tuner.visible and tray._target.visible):
		flow._fail("missing tuner and target level badges")
		return
	await flow.get_tree().create_timer(tray.entry_time()+0.1).timeout
	var button := "Candidate_"+str(state.materials.selectable[0])
	await flow._press(button)
	if not state.valid_count(): flow._fail("matching material not accepted")
	await flow._press("Undo")
	if state.valid_count() or state.question.id!=ask.id: flow._fail("undo lost ticket or retained sum")
	await flow._press(button)
	await flow._page("duel","25-synchro")
	await flow._press("Submit")
