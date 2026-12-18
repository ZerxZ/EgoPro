extends RefCounted

## 真实页面验证预览、移动、相遇、换班和读档，沿用流程检查的隔离档。
static func run(flow: Node) -> void:
	for key in ["New","Menu","Skip","Continue","Menu","Skip","Choice_1","ConfirmDeck","Menu","Skip"]:
		await flow._press(key)
	await flow._page("city","30-overview")
	for key in ["PracticeInvite","InviteSlot_840","InviteSlot_1080","CloseInvite"]:
		await flow._press(key)
	await flow._press("ExploreDistrict")
	if not _at(flow,"home","09:00"): return
	var revision: int = flow.app.revision
	await flow._press("Location_street")
	if not _at(flow,"home","09:00"): return
	if flow.app.revision != revision or _can_meet(flow,"hayate"):
		flow._fail("preview moved the player or enabled a remote meeting")
		return
	await flow.capture_frame("30-preview")
	await flow._press("Location_shop")
	await flow._press("DistrictGo")
	if not _at(flow,"shop","09:00"): return
	if _resident(flow,"shiori") or not _resident(flow,"harbor_collector"):
		flow._fail("wrong morning visitors")
		return
	await flow._press("Meet_tushan_qingzhi")
	await flow._page("dialogue","30-talk")
	await _read(flow)
	if not _at(flow,"shop","09:00"): return
	await flow._press("Location_street")
	await flow._press("DistrictGo")
	if not _at(flow,"street","09:00"): return
	await flow._page("city","30-street")
	await flow._press("Meet_hayate")
	await flow._page("dialogue")
	await _read(flow)
	await flow._page("city")
	if not _at(flow,"street","14:00"): return
	if _can_meet(flow,"hayate"):
		flow._fail("completed meeting can still be started")
		return
	await flow._press("Location_shop")
	await flow._press("DistrictGo")
	if not _at(flow,"shop","14:00"): return
	await flow._page("city","30-district")
	if not _can_meet(flow,"shiori") or not _resident(flow,"harbor_collector"):
		flow._fail("afternoon shop visitors did not arrive")
		return
	await flow._press("Meet_harbor_collector")
	await flow._page("singles")
	if flow.failed: return
	if flow.app.current._window._desk._portraits.remote:
		flow._fail("customer present in shop but shown as remote")
		return
	await flow._press("Back")
	await flow._page("city")
	for key in ["SandboxMenu","ReturnMain","ConfirmReturn","Profiles","Slot_0"]:
		await flow._press(key)
	if not _at(flow,"shop","14:00"): return
	await flow._press("DistrictWait")
	if not _at(flow,"shop","18:00"): return
	if _resident(flow,"harbor_collector") or not _resident(flow,"hayate"):
		flow._fail("wrong evening visitors")
		return
	await flow._press("DistrictGo")
	await flow._press("StoreSingles")
	await flow._page("singles")
	if flow.failed: return
	if not flow.app.current._window._desk._portraits.remote:
		flow._fail("absent customer shown in shop")
		return
	for key in ["Back","Back","PracticeInvite","InviteGo"]: await flow._press(key)
	if not _at(flow,"street","18:00"): return
	await flow._press("Meet_shiori")
	await flow._press("InviteJoin")
	await flow._page("challenge")
	await flow._press("Back")
	if not _at(flow,"street","18:00"): return
	await flow._press("DistrictWait")
	await flow._page("rest")
	await flow._press("Confirm")
	await flow._press("ExploreDistrict")
	if not _at(flow,"home","09:00"): return
	await flow._press("Back")
	await flow._page("city")
	if flow.failed: return
	print("GAME FLOW OK / district preview, meet, shop, resume and next morning")
	flow.get_tree().quit(0)

static func friday(flow: Node) -> void:
	for key in ["New","Menu","Skip","Continue","Menu","Skip","Choice_1","ConfirmDeck","Menu","Skip"]:
		await flow._press(key)
	for day in 4:
		await flow._press("Action_Bed")
		await flow._press("Confirm")
	for key in ["ExploreDistrict","Location_shop","DistrictGo","DistrictWait","Meet_hayate"]:
		await flow._press(key)
	await flow._page("dialogue")
	if flow.failed: return
	for step in 10: await flow.get_tree().process_frame
	await flow._page("dialogue","30-friday")
	await _read(flow)
	if not _at(flow,"shop","14:00"): return
	for key in ["Rest","Confirm","PracticeInvite"]: await flow._press(key)
	if flow.failed: return
	await flow._page("city","30-after-table")
	print("GAME FLOW OK / weekly shop practice and next morning")
	flow.get_tree().quit(0)

static func friends(flow: Node) -> void:
	for key in ["New","Menu","Skip","Continue","Menu","Skip","Choice_1","ConfirmDeck","Menu","Skip",
			"PracticeInvite","InviteSlot_840","InviteActor_hayate"]:
		await flow._press(key)
	if flow.app.current.find_child("InviteSlot_840",true,false):
		flow._fail("an occupied appointment is offered to a second rival")
		return
	await flow._press("InviteSlot_1080")
	await flow._page("city","30-friends")
	for key in ["CloseInvite","SandboxMenu","ReturnMain","ConfirmReturn","Profiles","Slot_0",
			"PracticeInvite","InviteGo","DistrictWait","Meet_shiori","InviteJoin","Back",
			"DistrictWait","Meet_hayate","InviteJoin"]:
		await flow._press(key)
	await flow._page("challenge","30-hayate")
	if flow.failed: return
	print("GAME FLOW OK / two independent appointments, reload, two tables")
	flow.get_tree().quit(0)

static func makeup(flow: Node) -> void:
	for key in ["New","Menu","Skip","Continue","Menu","Skip","Choice_1","ConfirmDeck","Menu","Skip",
			"PracticeInvite","InviteSlot_840","CloseInvite","ExploreDistrict","DistrictWait","DistrictWait",
			"InviteWaitAnyway","PracticeInvite"]:
		await flow._press(key)
	await flow._page("city","30-makeup")
	if flow.failed: return
	await flow._press("InviteSlot_next_840")
	await flow._page("city","30-tomorrow")
	if flow.failed: return
	var city: Control = flow.app.current
	if city.find_child("InviteGo",true,false) or city.find_child("InviteJoin",true,false):
		flow._fail("tomorrow's appointment can be joined today")
		return
	for key in ["CloseInvite","SandboxMenu","ReturnMain","ConfirmReturn","Profiles","Slot_0",
			"ExploreDistrict","DistrictWait","Confirm","PracticeInvite","InviteGo","DistrictWait","Meet_shiori"]:
		await flow._press(key)
	await flow._page("city","30-reunion")
	if not _at(flow,"shop","14:00"): return
	if not flow.app.current._model.district.invite.makeup:
		flow._fail("lost the missed appointment on resume")
		return
	await flow._press("InviteJoin")
	await flow._page("challenge")
	if flow.failed: return
	print("GAME FLOW OK / missed, rebooked tomorrow, resumed and met at shop")
	flow.get_tree().quit(0)

static func reach_mailbox(flow: Node) -> void:
	for key in ["New","Menu","Skip","Continue","Menu","Skip","Choice_1","ConfirmDeck","Menu","Skip",
			"ExploreDistrict","Location_street","DistrictGo","Meet_hayate"]:
		await flow._press(key)
	await _read(flow)
	if not _at(flow,"street","14:00"): return
	for key in ["Rest","Confirm","ExploreDistrict","Location_shop","DistrictGo","Visit_shop"]:
		await flow._press(key)
	await _read(flow)
	if not _at(flow,"shop","14:00"): return
	await flow._press("Meet_shiori")
	await _read(flow)
	await flow._page("city")

static func _read(flow: Node) -> void:
	# 第一次点击可能只是显示整句，只有真正离开对话页才继续。
	for step in 12:
		if flow.failed or flow.app.screen != "dialogue": return
		await flow._press("Advance")
	flow._fail("district conversation did not finish")

static func _at(flow: Node, place: String, clock: String) -> bool:
	if flow.failed: return false
	var view = flow.app.current.find_child("District",true,false)
	if not view or view.district.place != place or view.district.time != clock:
		flow._fail("expected district at "+place+" "+clock)
		return false
	return true

static func _resident(flow: Node, id: String) -> Button:
	return flow.app.current.find_child("Meet_"+id,true,false) as Button

static func _can_meet(flow: Node, id: String) -> bool:
	var button := _resident(flow,id)
	return button != null and not button.disabled
