extends RefCounted

## 从首周早餐一路走到纸船社出刊。出刊前不挑纪念牌、不组牌，也不要求每周陪伴。
const Week := preload("family_check.gd")
const District := preload("district_check.gd")

static func run(flow: Node, topic: String) -> void:
	var heard: bool = "44-heard" in flow.shot_names
	var delayed: bool = "44-delayed" in flow.shot_names
	var day := 34 if delayed else 27
	if delayed:
		await Week._sleep(flow,2)
		await Week._press(flow,["StarLink","Family_accept","ConfirmFamily","CloseStarLink"])
		await Week._sleep(flow,18)
		await Week._press(flow,["Move_lounge","Action_Sofa","Action_Sofa","StarLink",
				"Family_apologize","ConfirmFamily","CloseStarLink","Move_bedroom"])
		if flow.failed: return
		if Week._family(flow).meeting_day != 27:
			flow._fail("expected a make-up booking for the fourth Saturday")
			return
	else:
		await Week._sleep(flow,20)
	if flow.failed: return
	if Week._family(flow).has("club"):
		flow._fail("paper club started before the fourth Monday")
		return
	await Week._sleep(flow,1)
	await Week._press(flow,["StarLink","FamilyPage_club","FindFamily","FamilyClub"])
	await flow._page("city","44-club")
	if flow.failed: return
	var saved: int = flow.app.revision
	var club: Dictionary = Week._family(flow).club
	if not club.can_reply or club.topic != topic or club.meet_day != day or club.memory:
		flow._fail("wrong invitation from the school club: "+str(club))
		return
	await flow._press("ClubEncourage")
	await flow._page("city","44-check")
	if flow.failed: return
	if flow.get_viewport().gui_get_focus_owner().name != "CancelClub":
		flow._fail("reply should focus cancel")
		return
	await Week._key(flow,KEY_ESCAPE)
	await Week._press(flow,["ClubListen","FamilyPage_week","FamilyPage_club"])
	if flow.failed: return
	if flow.app.revision != saved or flow.app.current.find_child("ConfirmClub",true,false):
		flow._fail("cancel or switching tabs submitted the reply")
		return
	var reply := ""
	if not heard:
		reply = "listen" if topic == "play" else "encourage"
		await Week._press(flow,["ClubListen" if reply == "listen" else "ClubEncourage","ConfirmClub"])
		await Week._read_episode(flow,["serious","blush","smirk"] if reply == "listen" else ["surprised","shy","proud"])
		if flow.failed: return
		await flow._press("ReadClubReply")
		await Week._read_episode(flow)
		if flow.app.revision != saved+1 or Week._family(flow).club.reply != reply or Week._family(flow).life.joined:
			flow._fail("club reply should only commit once without consuming this week's activity")
			return
	await Week._press(flow,["CloseStarLink","Move_bedroom"])
	var joined := ""
	if not delayed and "44-conflict" in flow.shot_names:
		await Week._sleep(flow,4)
		joined = await _cancel_booking(flow)
		if flow.failed: return
		await Week._sleep(flow,1)
	else:
		await Week._sleep(flow,5)
	if delayed:
		await Week._press(flow,["ExploreDistrict","Location_shop","DistrictGo","DistrictWait","FamilySeat"])
		if flow.failed: return
		if Week._family(flow).life.location != "shop" or Week._family(flow).club.stage != "preparing":
			flow._fail("paper club displaced her earlier promise")
			return
		await Week._press(flow,["Family_repair","ConfirmFamily"])
		await Week._read_episode(flow,["shy","sad","smile"])
		await Week._press(flow,["FamilyPage_club"])
		await flow._page("city","44-delayed")
		await Week._press(flow,["CloseStarLink","Rest","Confirm"])
		await Week._sleep(flow,6)
	await Week._press(flow,["ExploreDistrict","OpenOutings"])
	if flow.failed: return
	saved = flow.app.revision
	var entry := flow.app.current.find_child("Outing_paper_club_"+str(day),true,false) as Button
	if not entry:
		flow._fail("the cafe event is missing from the calendar")
		return
	entry.grab_focus()
	await flow._settle()
	await flow._press(entry.name)
	await flow._page("city","44-calendar")
	await flow._press("PreviewOuting")
	await flow._page("city","44-preview")
	if flow.failed: return
	if flow.app.revision != saved or flow.app.current.district_preview() != "cafe" or Week._family(flow).club.here:
		flow._fail("calendar moved the player or recorded attendance")
		return
	await Week._press(flow,["DistrictWait","StarLink","FamilyPage_club"])
	await flow._page("city","44-now")
	if flow.failed: return
	if Week._family(flow).life.location != "cafe" or Week._family(flow).club.can_attend:
		flow._fail("club projection in a different location")
		return
	await flow._press("ClubGo")
	await flow._page("city","44-cafe")
	if flow.failed: return
	var scene: Node = flow.app.current
	var route := scene.find_child("DistrictGo",true,false) as Button
	if day == 27 and not scene._model.text["out_event.out_month"] in route.text:
		flow._fail("overlapping cafe events lost the public screening title")
		return
	if day == 27 and "44-screening" in flow.shot_names:
		await flow._press("DistrictGo")
		await flow._page("dialogue","44-screening")
		await District._read(flow)
		if not District._at(flow,"cafe","14:00"): return
		var after: Dictionary = flow.app.current._model.district
		var watched := false
		for event: Dictionary in after.outings:
			if event.id == "out_month" and event.now: watched = event.witnessed
		if not watched or Week._family(flow).club.memory:
			flow._fail("the cafe screening and paper club did not keep separate attendance")
			return
	await Week._press(flow,["CafeClub","CloseStarLink","Meet_family_daughter","AttendClub"])
	await flow._page("city","44-seat")
	if flow.failed: return
	saved = flow.app.revision
	await Week._key(flow,KEY_ESCAPE)
	if flow.failed: return
	if flow.app.revision != saved or Week._family(flow).club.memory:
		flow._fail("just arriving or cancelling counted as witnessing")
		return
	if not heard:
		await Week._press(flow,["AttendClub","ConfirmClub"])
		await flow._page("city","44-seen")
		await Week._read_episode(flow)
		if flow.failed: return
		if flow.app.revision != saved+1 or Week._family(flow).club.memory != "seen":
			flow._fail("attendance was not recorded once")
			return
	var available: Dictionary = flow.app.current._model.district.home.memories
	if available.has("memory.cover") or available.has("memory.spread"):
		flow._fail("the cafe preview unlocked the wall before publication")
		return
	await Week._press(flow,["CloseStarLink","Rest","Confirm","SandboxMenu","ReturnMain","ConfirmReturn",
		"Profiles","Slot_0","StarLink","FamilyPage_club"])
	await flow._page("city","44-reload")
	if flow.failed: return
	saved = flow.app.revision
	var f: Dictionary = Week._family(flow)
	if delayed and (f.memory != "missed" or f.stage != "repaired"):
		flow._fail("the new issue rewrote the original apology")
		return
	if f.club.memory != ("heard" if heard else "seen") or f.club.stage != "published" or f.club.reply != reply or f.life.joined != joined:
		flow._fail("wrong issue after resuming: "+str(f.club))
		return
	await flow._press("OpenIssue")
	await flow._page("city","44-issue")
	await Week._press(flow,["CloseIssue","ReadClub"])
	await flow._page("city","44-heard" if heard else "44-reread")
	await Week._read_episode(flow)
	await flow._press("CloseStarLink")
	if flow.failed: return
	if flow.app.revision != saved or flow.app.current._model.dp != 10000 or flow.app.current._model.day != day+1:
		flow._fail("reading the issue changed time, DP or save")
		return
	if "44-room" in flow.shot_names:
		await preload("family_room_check.gd").run(flow)
		if flow.failed: return
	print("GAME FLOW OK / paper club / ",topic," / ",f.club.memory," / reload, reread, DP 10000")
	await flow.finish_with_sfx()

static func _cancel_booking(flow: Node) -> String:
	await Week._press(flow,["PracticeInvite","InviteSlot_840","InviteSlot_next_840","CloseInvite",
		"Move_kitchen","StarLink","FamilyPage_club"])
	await flow._page("city","44-conflict")
	if flow.failed: return ""
	var family: Dictionary = Week._family(flow)
	if family.club.meet_day != 34 or family.club.original_day != 27:
		flow._fail("paper club did not avoid the next-day practice")
		return ""
	var topic: String = family.life.topic
	await Week._press(flow,["FamilyPage_week","Family_join_"+topic,"ConfirmFamily"])
	await Week._read_episode(flow)
	await Week._press(flow,["CloseStarLink","PracticeInvite","InviteDecline","InviteDecline"])
	if flow.failed: return ""
	var close := flow.app.current.find_child("CloseInvite",true,false) as Button
	if close and close.is_visible_in_tree(): await flow._press("CloseInvite")
	await Week._press(flow,["StarLink","FamilyPage_club"])
	await flow._page("city","44-restored")
	if flow.failed: return ""
	var after: Dictionary = Week._family(flow)
	if after.club.meet_day != 27 or after.club.original_day or after.club.topic != family.club.topic or after.life.joined != topic:
		flow._fail("cancelling practice after a shared project left the club on the wrong Saturday")
		return ""
	await Week._press(flow,["CloseStarLink","Move_bedroom"])
	return topic
