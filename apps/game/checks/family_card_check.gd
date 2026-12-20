extends RefCounted

## 共用首周流程，从第八天卧室的星讯接续，跨周读档后重听原话。
const Week := preload("family_check.gd")
const LOOKS := {
	"art":["shy","surprised","happy"],
	"play":["confident","serious","smirk"],
	"voice":["surprised","shy","proud"]
}

static func run(flow: Node, repair: Callable) -> void:
	var reply := "play" if "42-play" in flow.shot_names else ("voice" if "42-voice" in flow.shot_names else "art")
	var saved: int = flow.app.revision
	await flow._press("FamilyPage_card")
	await flow._page("city","42-away")
	if flow.failed: return
	if Week._family(flow).first_card.has("hand") or flow.app.revision != saved or _node(flow,"FirstHand"):
		flow._fail("private card shown or saved before meeting")
		return
	if reply == "play":
		await Week._press(flow,["CloseStarLink","Move_lounge","Action_Sofa","StarLink","FamilyPage_card"])
		await flow._page("city","42-school")
		if flow.failed: return
		if _node(flow,"FindFamily") or _node(flow,"FirstHand") or Week._family(flow).life.next_time != "18:00":
			flow._fail("school attendance allowed remote card sharing or hid the next meeting")
			return
		await Week._press(flow,["CloseStarLink","Action_Sofa"])
		await flow._page("city","42-lounge")
	elif reply == "voice":
		await flow._press("CloseStarLink")
		await Week._sleep(flow,5)
		await Week._press(flow,["Move_lounge","Action_Sofa","Move_cards"])
		await flow._page("city","42-room")
	else:
		await flow._press("FindFamily")
		await flow._page("city","42-kitchen")
	if flow.failed: return
	saved = flow.app.revision
	await flow._press("FamilyCards")
	await flow._page("city","42-hand")
	if flow.failed: return
	var family := Week._family(flow)
	var day := 13 if reply == "voice" else 8
	var time: String = {"art":"09:00","play":"18:00","voice":"14:00"}[reply]
	var hand: Dictionary = family.first_card
	var choice := "Family_first_"+reply
	if not hand.can_share or hand.day or hand.hand.size() != 5 or hand.reason != family.life.interest or not _node(flow,"Card_"+str(hand.code)):
		flow._fail("expected a real hand and a favorite based on her own interest")
		return
	var original: String = _node(flow,"FamilyNote").text
	await flow._press(choice)
	await flow._page("city","42-check")
	if flow.failed: return
	if flow.get_viewport().gui_get_focus_owner() != _node(flow,"CancelFamily"):
		flow._fail("first card confirmation must default to cancel")
		return
	await Week._key(flow,KEY_ESCAPE)
	await Week._press(flow,[choice,"FamilyPage_album","FamilyPage_card",choice,"Channel_shiori","Channel_family",
		"FamilyPage_card",choice,"CancelFamily","CloseStarLink","FamilyCards"])
	if flow.failed: return
	if _node(flow,"ConfirmFamily") or flow.app.revision != saved or _node(flow,"FamilyNote").text != original:
		flow._fail("preview changed or accepted a reply during cancellation")
		return
	await Week._press(flow,[choice,"ConfirmFamily"])
	await flow._page("city","42-card")
	await flow._page("city","42-"+reply)
	if flow.failed: return
	var city: Dictionary = flow.app.current._model
	var kept: Dictionary = city.family.first_card
	if kept.day != day or kept.reply != reply or kept.code != hand.code or kept.can_share or kept.hand.size() != 1 or (
			flow.app.revision != saved+1 or city.dp != 10000 or city.district.time != time or city.family.life.joined):
		flow._fail("card memory consumed money, time, a second write or the weekly project")
		return
	if not _node(flow,"Speech").text.contains(hand.title):
		flow._fail("favorite card name missing from dialogue")
		return
	await Week._read_episode(flow,LOOKS[reply])
	await flow._page("city","42-note")
	if flow.failed: return
	var note: String = _node(flow,"FirstCardReply").text
	await Week._press(flow,["FamilyPage_week","Family_join_"+family.life.topic,"ConfirmFamily"])
	await Week._read_episode(flow)
	await Week._press(flow,["CloseStarLink","Move_bedroom"])
	if repair.is_valid():
		await Week._sleep(flow,13-day)
		await repair.call(flow)
		if flow.failed: return
		await Week._sleep(flow,2)
	else:
		await Week._sleep(flow,15-day)
	await Week._press(flow,["SandboxMenu","ReturnMain","ConfirmReturn","Profiles","Slot_0","StarLink","FamilyPage_album","TurnCard"])
	await flow._page("city","42-album")
	if flow.failed: return
	if Week._family(flow).memory != ("missed" if repair.is_valid() else "hearsay") or (
			repair.is_valid() and not _node(flow,"AddedLine")):
		flow._fail("the new card overwrote the first postcard")
		return
	await flow._press("OpenFirstCard")
	await flow._page("city","42-reload")
	if flow.failed: return
	city = flow.app.current._model
	var again: Dictionary = city.family.first_card
	if city.day != 15 or again.day != day or again.code != hand.code or again.reason != hand.reason or again.reply != reply or (
			_node(flow,"FamilyNote").text != original or _node(flow,"FirstCardReply").text != note or _node(flow,choice)):
		flow._fail("next week or reload rewrote the family album")
		return
	saved = flow.app.revision
	await flow._press("ReadFirstCard")
	await Week._read_episode(flow,LOOKS[reply])
	if flow.failed: return
	if flow.app.revision != saved:
		flow._fail("rereading the first card modified the save")
		return
	if Array(flow.shot_names).any(func(key): return key.begins_with("43-")):
		await preload("family_deck_check.gd").run(flow)
		return
	print("GAME FLOW OK / first card / ",hand.reason," -> ",reply," / ",hand.code," / reread on day 15")
	await flow.finish_with_sfx()

static func _node(flow: Node, key: String) -> Node:
	return flow.app.current.find_child(key,true,false)
