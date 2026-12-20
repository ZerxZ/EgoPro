extends RefCounted

const Week := preload("family_check.gd")
const Tag := preload("tag_check.gd")
const LOOKS := {
	"hand":["serious","surprised","happy"], "listen":["flustered","smile","proud"],
	"keep":["shy","serious","confident"], "swap":["serious","excited","confident"]
}

static func _node(flow: Node, key: String) -> Node:
	return flow.app.current.find_child(key,true,false)

static func run(flow: Node) -> void:
	var advice := "listen" if "43-listen" in flow.shot_names else ("hand" if "43-hand" in flow.shot_names else "swap")
	var decision := "swap" if "43-swap" in flow.shot_names else "keep"
	var looks: Array = LOOKS[decision if advice == "swap" else advice]
	var saved: int = flow.app.revision
	await flow._press("FamilyPage_deck")
	await flow._page("city","43-away")
	if flow.failed: return
	if Week._family(flow).deck.has("hand") or flow.app.revision != saved:
		flow._fail("private draft exposed away from home")
		return
	await Week._press(flow,["FindFamily","FamilyDeck"])
	await flow._page("city","43-deck")
	if flow.failed: return
	var original: Dictionary = Week._family(flow)
	var deck: Dictionary = original.deck
	saved = flow.app.revision
	if deck.day or deck.original.main_count != 40 or deck.hand.size() != 5 or not deck.here:
		flow._fail("expected a 40 card draft and a sample hand")
		return
	await flow._press("ViewOriginal")
	await flow._page("city","43-recipe")
	if flow.failed: return
	if not _node(flow,"RecipeCard_"+str(original.first_card.code)):
		flow._fail("missing favorite in draft")
		return
	await Week._key(flow,KEY_ESCAPE)
	await flow._press("Advice_hand")
	await flow._page("city","43-sample")
	if flow.failed: return
	if flow.get_viewport().gui_get_focus_owner() != _node(flow,"CancelAdvice"):
		flow._fail("unsafe advice focus")
		return
	await Week._key(flow,KEY_ESCAPE)
	await Week._press(flow,["Advice_swap","Channel_shiori","Channel_family","FamilyPage_deck","Advice_listen",
		"FamilyPage_album","FamilyPage_deck","Advice_"+advice])
	await flow._page("city","43-choice")
	await flow.capture_frame("43-"+advice if advice != "swap" else "43-"+decision)
	if flow.failed: return
	if flow.app.revision != saved or Week._family(flow).deck.day:
		flow._fail("browsing committed the advice")
		return
	await flow._press("ConfirmAdvice")
	await flow._page("city","43-scene")
	if flow.failed: return
	var cards: Array = []
	if advice == "swap":
		var picked: int = deck.in_card.id if decision == "swap" else deck.out_card.id
		cards = [deck.out_card.id if decision == "swap" else deck.in_card.id,picked,picked]
	elif advice == "hand" and _node(flow,"FirstHand").get_child_count() != 5:
		flow._fail("the sample hand should be on the table")
		return
	await Week._read_episode(flow,looks,false,cards)
	await flow._page("city","43-final")
	if flow.failed: return
	var chosen: Dictionary = Week._family(flow).deck
	if chosen.day != 15 or chosen.advice != advice or chosen.decision != decision or (
			(chosen.final == chosen.original) != (decision == "keep") or flow.app.revision != saved+1 or (
			Week._family(flow).first_card != original.first_card or Week._family(flow).life != original.life)):
		flow._fail("unexpected choice, card or weekly memory")
		return
	saved = flow.app.revision
	await flow._press("ReadDeck")
	await Week._read_episode(flow,looks)
	await Week._press(flow,["ViewFinal","CancelAdvice","FamilyTeam"])
	await flow._page("city","43-lineup")
	if flow.failed: return
	if flow.get_viewport().gui_get_focus_owner() != _node(flow,"CancelAdvice") or not _node(flow,"FamilySeatB2"):
		flow._fail("missing a seat or unsafe start focus")
		return
	var caption: String = flow.app.current._model.text["family_deck.edition."+decision].format({"incoming":chosen.in_card.name})
	if _node(flow,"FamilyDeckA2").text != caption:
		flow._fail("wrong draft on the family lineup")
		return
	await Week._key(flow,KEY_ESCAPE)
	if flow.app.revision != saved or _node(flow,"StartFamilyTag"):
		flow._fail("lineup preview started the duel")
		return
	await Week._press(flow,["FamilyTeam","StartFamilyTag"])
	await flow._page("duel")
	if flow.failed: return
	var model: Dictionary = flow.app.current._model
	if not model.get("family_tag") or model.tag_seats[1].person.name != original.name or model.partner_mode:
		flow._fail("family lineup not seated")
		return
	await _play(flow)
	await flow._page("city","43-return")
	if flow.failed: return
	if not _node(flow,"FamilyTeam") or Week._family(flow).deck != chosen or flow.app.current._model.dp != 10000:
		flow._fail("missing book or unexpected settlement")
		return
	await Week._press(flow,["CloseStarLink","SandboxMenu","ReturnMain","ConfirmReturn","Profiles","Slot_0","StarLink","FamilyPage_deck"])
	await flow._page("city","43-reload")
	if flow.failed: return
	var city: Dictionary = flow.app.current._model
	if city.day != 15 or city.district.time != "09:00" or city.dp != 10000 or city.family.deck != chosen or (
			city.family.first_card != original.first_card or city.family.memory != original.memory):
		flow._fail("practice or reload changed her deck, album, time or funds")
		return
	if advice == "hand":
		await Week._press(flow,["CloseStarLink","Move_lounge","StarLink","FamilyPage_deck"])
		await flow._page("city","43-elsewhere")
		if flow.failed: return
		if _node(flow,"FamilyTeam") or not _node(flow,"FindFamily") or not _node(flow,"ReadDeck"):
			flow._fail("expected a read-only recipe and directions while in another room")
			return
		await Week._press(flow,["CloseStarLink","Action_Sofa","StarLink","FamilyPage_deck"])
		await flow._page("city","43-school")
		if flow.failed: return
		if _node(flow,"FamilyTeam") or _node(flow,"FindFamily") or Week._family(flow).life.location != "school":
			flow._fail("unexpected remote duel or navigation to school")
			return
	print("GAME FLOW OK / family deck / ",advice," -> ",decision," / practice, return, reload")
	await flow.finish_with_sfx()

static func _play(flow: Node) -> void:
	var table: Control = flow.app.current._screen
	if not table.has_method("resolving"):
		flow._fail("family team did not start")
		return
	var rematch: bool = "43-rematch" in flow.shot_names
	var finish: bool = "43-finish" in flow.shot_names or rematch
	var previous := ""
	var partner := false
	var ticket := 0
	var speed: Button = table.get_node("DuelSpeed")
	if speed.tempo.rate == 1.0: speed.toggle_speed()
	var limit := Time.get_ticks_msec()+162000
	while not flow.failed and Time.get_ticks_msec()<limit:
		await flow.get_tree().process_frame
		if not is_instance_valid(table):
			flow._fail("unexpected interruption")
			return
		if table.resolving():
			table.skip_cue()
			continue
		var frame: Dictionary = table._frame
		if frame.is_empty(): continue
		if not table.is_processing():
			if not ticket or not partner or not _node(flow,"FamilyMatchNote"):
				flow._fail("missing genuine team turns or final note")
				return
			await flow._page("duel","43-finish")
			print("FAMILY TAG OK / turn ",frame.turn," / LP ",frame.a.lp,"-",frame.b.lp)
			if rematch:
				previous = frame.session
				await flow._press("Accept")
				if flow.failed: return
				table = flow.app.current._screen
				if not table.has_method("resolving"):
					flow._fail("expected a fresh team after rematch")
					return
				finish = false
				rematch = false
				ticket = 0
				continue
			await flow._press("Resume")
			return
		if frame.get("local_seat",-1)==1 and frame.a.hand>0:
			if frame.hand or _node(flow,"ViewPartner"):
				flow._fail("independent partner hand revealed")
				return
			if not partner: await flow.capture_frame("43-partner")
			partner = true
		var q: Dictionary = table._decision.question
		if q.is_empty() or table._decision.submitted: continue
		if q.id<=ticket or q.choices.is_empty() or frame.invalid:
			flow._fail("invalid player ticket")
			return
		if not finish:
			if previous and (previous == frame.session or _node(flow,"FamilyMatchNote")):
				flow._fail("rematch retained the previous session or its note")
				return
			await flow._page("duel","43-table" if not previous else "43-rematch")
			await Week._press(flow,["Leave","Accept"])
			return
		ticket = q.id
		var choice: Dictionary = q.choices.front()
		for kind in Tag.ALTERNATIVES + ["finish"]:
			var index: int = q.choices.find_custom(func(c): return c.kind==kind)
			if index>=0:
				choice = q.choices[index]
				break
		await Tag._respond(flow,table,choice)
	if not flow.failed: flow._fail("family practice timed out")
