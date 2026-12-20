extends RefCounted

## 从新档点击到第二周和换季。只用睡觉和现有时段按钮推进世界。
const Week := preload("family_check.gd")

static func run(flow: Node) -> void:
	var late: bool = "41-repair" in flow.shot_names or "42-repair" in flow.shot_names
	var choice := "demo" if "41-play" in flow.shot_names else ("listen" if "41-voice" in flow.shot_names else "draw")
	if "42-play" in flow.shot_names: choice = "listen"
	if "44-heard" in flow.shot_names: choice = "listen"
	if "44-play" in flow.shot_names: choice = "demo"
	if "42-voice" in flow.shot_names or "43-swap" in flow.shot_names: choice = "demo"
	var topic: String = {"demo":"play","listen":"voice","draw":"art"}[choice]
	await Week._press(flow,["New","Menu","Skip","Continue","Menu","Skip","Choice_1","ConfirmDeck","Menu","Skip",
		"Move_lounge","FamilyDesk"])
	if flow.failed: return
	flow.app.current.find_child("FamilyName",true,false).text = "小禾"
	flow.app.current.find_child("FamilyAddress",true,false).text = "妈妈"
	await Week._press(flow,["Family_start","ConfirmFamily","CloseStarLink"])
	if "41-housemate" in flow.shot_names:
		await Week._press(flow,["Housemates","Housemate_shiori","PickBedroom_bedroom2","AskInvite","ConfirmInvite"])
	await flow._press("Move_kitchen")
	await flow._page("city","41-daughter")
	if flow.failed: return
	await Week._press(flow,["FamilyActor","Family_"+choice,"ConfirmFamily","CloseStarLink","Move_bedroom"])
	if Array(flow.shot_names).any(func(key): return key.begins_with("44-")):
		await preload("family_club_check.gd").run(flow,topic)
		return
	await Week._sleep(flow,2)
	if late: await Week._press(flow,["StarLink","Family_accept","ConfirmFamily","CloseStarLink"])
	await Week._sleep(flow,4)
	if flow.failed: return
	if Week._family(flow).has("life") or Week._family(flow).has("first_card"):
		flow._fail("weekly project became available during the first week")
		return
	await Week._sleep(flow,1)
	await flow._press("StarLink")
	if flow.failed: return
	if late:
		await Week._press(flow,["Family_apologize","ConfirmFamily","FamilyPage_week"])
		if flow.failed: return
		if Week._family(flow).meeting_day != 13:
			flow._fail("missed event did not preserve the next Saturday")
			return
	var initial := _life(flow)
	if initial.is_empty() or initial.week != 2 or initial.location != "kitchen" or initial.here or initial.topic != topic:
		flow._fail("the new project did not follow breakfast or the kitchen schedule")
		return
	if Array(flow.shot_names).any(func(key): return key.begins_with("42-") or key.begins_with("43-")):
		await preload("family_card_check.gd").run(flow,_repair if late else Callable())
		return
	await flow._page("city","41-away")
	await flow._press("FindFamily")
	await flow._page("city","41-kitchen")
	if flow.failed: return
	if not _life(flow).here or _life(flow).joined or flow.app.current._model.district.time != "09:00" or not _portrait(flow):
		flow._fail("walking to the kitchen committed a choice or changed time")
		return
	if "41-housemate" in flow.shot_names:
		await _housemate(flow)
		if flow.failed: return
	await flow._press("FamilyTogether")
	await flow._page("city","41-week")
	if flow.failed: return
	var saved: int = flow.app.revision
	var id := "Family_join_"+topic
	await flow._press(id)
	if flow.failed: return
	if flow.get_viewport().gui_get_focus_owner().name != "CancelFamily":
		flow._fail("weekly action did not default to cancel")
		return
	await Week._key(flow,KEY_ESCAPE)
	await Week._press(flow,[id,"Channel_shiori","Channel_family",id,"FamilyPage_season","FamilyPage_week"])
	if flow.failed: return
	if flow.app.revision != saved or _life(flow).joined or flow.app.current.find_child("ConfirmFamily",true,false):
		flow._fail("switching tabs or cancelling committed the weekly project")
		return
	if "41-other" in flow.shot_names:
		for action: String in Week._family(flow).actions:
			if action.begins_with("join_") and action != "join_"+topic:
				topic = action.trim_prefix("join_")
				break
		if id == "Family_join_"+topic:
			flow._fail("no alternate activity")
			return
	await Week._press(flow,["Family_join_"+topic,"ConfirmFamily"])
	await flow._page("city","41-other" if "41-other" in flow.shot_names else "41-"+topic)
	if flow.failed: return
	if _life(flow).joined != topic or flow.app.revision != saved+1 or _life(flow)[topic] != 1:
		flow._fail("incorrect project or number of writes")
		return
	var reactions: Array = {
		"art":["shy","surprised","excited"],"play":["confident","surprised","smile"],
		"voice":["flustered","happy","proud"]
	}[topic]
	await Week._read_episode(flow,reactions)
	await flow._page("city","41-done")
	if flow.failed: return
	if flow.app.current.find_child("Family_join_*",true,false):
		flow._fail("a second project was offered after completion")
		return
	await Week._press(flow,["ReadProject"])
	await Week._read_episode(flow,reactions)
	await Week._press(flow,["FamilyPage_album","TurnCard"])
	await flow._page("city","41-first")
	await Week._press(flow,["FamilyPage_season"])
	await flow._page("city","41-season")
	if flow.failed: return
	if flow.app.revision != saved+1 or Week._family(flow).memory != ("missed" if late else "hearsay"):
		flow._fail("reading the notebook changed the save or first postcard")
		return
	await Week._press(flow,["CloseStarLink","SandboxMenu","ReturnMain","ConfirmReturn","Profiles","Slot_0"])
	if flow.failed: return
	if _life(flow).joined != topic or flow.app.current._model.dp != 10000:
		flow._fail("project lost or charged on reload")
		return
	await Week._press(flow,["Move_lounge","Action_Sofa","StarLink","FamilyPage_week"])
	await flow._page("city","41-school")
	if flow.failed: return
	if _life(flow).location != "school" or _life(flow).here or _life(flow).next_location != "lounge" or _life(flow).next_time != "18:00" or _portrait(flow):
		flow._fail("school or next encounter was projected incorrectly")
		return
	await Week._press(flow,["CloseStarLink","Action_Sofa"])
	await flow._page("city","41-lounge")
	if flow.failed: return
	if not _life(flow).here or not _portrait(flow) or not flow.app.current.find_child("FamilyTogether",true,false):
		flow._fail("missing family in the lounge")
		return
	await Week._press(flow,["Move_bedroom"])
	await Week._sleep(flow,5)
	if late:
		await _repair(flow)
	else:
		await Week._press(flow,["Move_lounge","Action_Sofa","Move_cards","FamilyActor"])
		await flow._page("city","41-cards")
		if flow.failed: return
		if not _life(flow).here or _life(flow).location != "cards":
			flow._fail("weekend project was not in the card room")
			return
		await Week._press(flow,["CloseStarLink","Move_bedroom"])
	if flow.failed: return
	await Week._sleep(flow,2)
	await Week._press(flow,["Move_kitchen","FamilyTogether"])
	await flow._page("city","41-renew")
	if flow.failed: return
	if _life(flow).week != 3 or _life(flow).joined or _life(flow)[topic] != 1 or not flow.app.current.find_child("Family_join_*",true,false):
		flow._fail("weekly turnover lost progress or the next choice")
		return
	if "41-quarter" in flow.shot_names:
		await Week._press(flow,["CloseStarLink","Move_bedroom"])
		await Week._sleep(flow,76)
		await Week._press(flow,["StarLink","FamilyPage_season"])
		await flow._page("city","41-quarter")
		if flow.failed: return
		var before := _life(flow).duplicate()
		if before.season != 2 or before.previous_season != 1 or before["previous_"+topic] != 1 or before[topic] != 0:
			flow._fail("quarter did not preserve the correct activity")
			return
		await Week._press(flow,["CloseStarLink","SandboxMenu","ReturnMain","ConfirmReturn","Profiles","Slot_0"])
		if flow.failed: return
		if _life(flow) != before or flow.app.current._model.day != 91:
			flow._fail("the new season changed after loading the day 91 save")
			return
	print("GAME FLOW OK / family life / ",choice," -> ",topic," / late ",late," / day ",flow.app.current._model.day)
	await flow.finish_with_sfx()

static func _portrait(flow: Node) -> bool:
	var actor := flow.app.current.find_child("FamilyActor",true,false) as Button
	if not actor or not actor.is_visible_in_tree(): return false
	var face := actor.get_node_or_null("Portrait") as TextureRect
	return face and face.texture != null and face.size.y > 0 and face.get_global_rect().position.y >= 0

static func _housemate(flow: Node) -> void:
	var saved: int = flow.app.revision
	await flow._page("city","41-housemate")
	await Week._press(flow,["FamilyTogether","CloseStarLink"])
	if flow.failed: return
	if flow.get_viewport().gui_get_focus_owner() != flow.app.current.find_child("FamilyTogether",true,false):
		flow._fail("family thread did not give focus back to its room button")
		return
	await Week._press(flow,["HousemateActor_shiori","CloseTalk"])
	if flow.failed: return
	if flow.app.revision != saved or _life(flow).joined or flow.app.current.find_child("HousemateTalk",true,false):
		flow._fail("housemate and family encounters interfered with each other")

static func _repair(flow: Node) -> void:
	await Week._press(flow,["ExploreDistrict","Location_shop","DistrictGo","DistrictWait","FamilySeat"])
	if flow.failed: return
	if not Week._family(flow).due or _life(flow).location != "shop":
		flow._fail("weekend visit displaced the pending make-up")
		return
	await Week._press(flow,["Family_repair","ConfirmFamily"])
	await Week._read_episode(flow,["shy","sad","smile"])
	await Week._press(flow,["TurnCard"])
	await flow._page("city","42-repair" if "42-repair" in flow.shot_names else "41-repair")
	if flow.failed: return
	if not flow.app.current.find_child("AddedLine",true,false) or Week._family(flow).memory != "missed":
		flow._fail("repair erased the original memory")
		return
	await Week._press(flow,["CloseStarLink","Location_home","DistrictGo"])
	if not flow.failed and flow.app.current._model.district.home.room != "bedroom":
		await flow._press("Move_bedroom")

static func _life(flow: Node) -> Dictionary:
	return Week._family(flow).get("life",{})
