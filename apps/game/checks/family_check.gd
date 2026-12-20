extends RefCounted

## 从新档真实按键进入家庭线。每个分支独立启动，不改档案内容或系统时钟。
static func run(flow: Node) -> void:
	await _press(flow,["New","Menu","Skip","Continue","Menu","Skip","Choice_1","ConfirmDeck","Menu","Skip"])
	if flow.failed: return
	var original: int = flow.app.revision
	await _key(flow,KEY_Y)
	await _key(flow,KEY_E)
	if flow.failed: return
	var hayate := flow.app.current.find_child("Channel_hayate",true,false) as Button
	if not hayate or not hayate.button_pressed:
		flow._fail("keyboard did not select the next star link contact")
		return
	await flow._page("city","40-contacts")
	if flow.failed: return
	await _press(flow,["LinkPractice","CloseInvite","Move_lounge","FamilyDesk"])
	await flow._page("city","40-family")
	if flow.failed: return
	var form := flow.app.current.find_child("FamilyName",true,false) as LineEdit
	var address := flow.app.current.find_child("FamilyAddress",true,false) as LineEdit
	var portrait := flow.app.current.find_child("CharacterPortrait",true,false) as TextureRect
	if not portrait or not portrait.texture or not portrait.is_visible_in_tree():
		flow._fail("the family introduction is missing the daughter's portrait")
		return
	if not form or not address or flow.app.revision != original+1:
		flow._fail("reading contacts must not alter the profile")
		return
	form.text = "小禾"
	address.text = "妈妈"
	var start: int = flow.app.revision
	await flow._press("Family_start")
	if flow.failed: return
	if flow.get_viewport().gui_get_focus_owner().name != "CancelFamily":
		flow._fail("enrolment did not focus cancel")
		return
	await _key(flow,KEY_ESCAPE)
	if not form.is_visible_in_tree() or not form.editable or form.text != "小禾":
		flow._fail("escape lost the draft or dismissed the entire channel")
		return
	for pending in [false,true]:
		if pending: await flow._press("Family_start")
		await _press(flow,["Channel_shiori","Channel_family"])
		if flow.failed: return
		if not is_instance_valid(form) or not form.is_visible_in_tree() or not form.editable or \
				form.text != "小禾" or address.text != "妈妈" or flow.app.current.find_child("ConfirmFamily",true,false):
			flow._fail("switching contacts lost the family form or retained an unconfirmed action")
			return
	await flow._press("CloseStarLink")
	if flow.failed: return
	if flow.app.revision != start or _family(flow).stage != "off":
		flow._fail("cancelled enrolment changed the family")
		return
	await flow._press("FamilyDesk")
	if flow.failed: return
	flow.app.current.find_child("FamilyName",true,false).text = "小禾"
	flow.app.current.find_child("FamilyAddress",true,false).text = "妈妈"
	await _press(flow,["Family_start","ConfirmFamily","CloseStarLink","Move_kitchen","FamilyBreakfast"])
	await flow._page("city","40-breakfast")
	if flow.failed: return
	if _family(flow).name != "小禾" or _family(flow).address != "妈妈":
		flow._fail("lost custom name or address")
		return
	var watch: bool = "40-watch" in flow.shot_names
	var conflict: bool = "40-conflict" in flow.shot_names
	var early: bool = "40-reschedule" in flow.shot_names or conflict
	var saturday: bool = "40-saturday" in flow.shot_names
	var choice := "listen" if watch else ("demo" if early else "draw")
	await _press(flow,["Family_"+choice,"ConfirmFamily","CloseStarLink","Move_bedroom"])
	await _sleep(flow,2)
	await flow._press("StarLink")
	await flow._page("city","40-invite")
	if flow.failed: return
	if _family(flow).choice != choice or _family(flow).stage != "invitation":
		flow._fail("missing Wednesday invitation")
		return
	var before: int = flow.app.revision
	await _press(flow,["Family_accept","CancelFamily"])
	if flow.failed: return
	if flow.app.revision != before or _family(flow).stage != "invitation":
		flow._fail("cancel wrote a reply")
		return
	var decline: bool = "40-decline" in flow.shot_names
	var ignored: bool = "40-ignored" in flow.shot_names
	var missed: bool = "40-missed" in flow.shot_names
	var reply := "decline" if decline else ("reschedule" if early else "accept")
	if saturday: reply = "reschedule_sat"
	if ignored:
		reply = "ignored"
	else:
		await _press(flow,["Family_"+reply,"ConfirmFamily"])
	await flow._press("CloseStarLink")
	await _sleep(flow,3 if saturday else 2)
	if flow.failed: return
	if conflict:
		await _shop_conflict(flow)
		return
	if missed:
		await flow._press("Action_Bed")
		await flow._page("rest","40-warning")
		if flow.failed: return
		if not flow.app.current.find_child("FamilyReminder",true,false):
			flow._fail("sleep would skip today's meeting without warning")
			return
		await flow._press("Confirm")
	elif decline or ignored:
		await _sleep(flow,1)
	else:
		await flow._press("ExploreDistrict")
		await flow._page("city","40-map")
		await flow._press("DistrictWait")
		if early or saturday:
			await flow._press("DistrictWait")
			await flow._page("city","40-reschedule")
			await _press(flow,["ReviewAppointment","CloseStarLink"])
		else:
			await flow._press("DistrictWait")
		await flow._press("Location_shop")
		if flow.failed: return
		var seat := flow.app.current.find_child("FamilySeat",true,false) as Button
		if not _family(flow).due or (seat and seat.is_visible_in_tree()) or "attend" in _family(flow).actions:
			flow._fail("preview of shop allowed remote attendance")
			return
		await flow._press("DistrictGo")
		await flow._page("city","40-seat")
		if flow.failed: return
		await _press(flow,["FamilySeat","Family_spectate" if watch else "Family_attend","ConfirmFamily"])
		await flow._page("city","40-watch" if choice == "listen" else "40-together")
		if flow.failed: return
		await _read_episode(flow)
		await _press(flow,["CloseStarLink","Rest" if early or saturday else "DistrictWait","Confirm"])
	await _press(flow,["SandboxMenu","ReturnMain","ConfirmReturn","Profiles","Slot_0","StarLink"])
	if flow.failed: return
	if flow.app.current._model.day != (7 if saturday else 6) or flow.app.current._model.dp != 10000 or _family(flow).name != "小禾":
		flow._fail("family reload, day or balance mismatch")
		return
	var memory: String = _family(flow).memory
	var expected := "hearsay" if decline or ignored else ("missed" if missed else ("spectate" if watch else "witnessed"))
	if ignored:
		if _family(flow).outcome != "ignored" or _family(flow).reply != "":
			flow._fail("an unanswered invitation was treated as a promise or refusal")
			return
		await flow.capture_frame("40-ignored")
	if memory != expected:
		flow._fail("wrong hand drawn card after reload: "+memory)
		return
	var saved: int = flow.app.revision
	await flow._press("TurnCard")
	await flow._page("city","40-decline" if decline else ("40-missed" if missed else "40-album"))
	if saturday: await flow.capture_frame("40-saturday")
	if flow.failed: return
	await flow._press("ReadKeepsake")
	await _read_episode(flow,[],missed)
	await _press(flow,["TurnCard","CloseStarLink","Move_lounge","FamilyDesk","TurnCard"])
	if flow.failed: return
	if _family(flow).memory != memory or flow.app.revision != saved+1:
		flow._fail("album replay wrote progress")
		return
	if missed:
		await _make_up(flow)
		if flow.failed: return
	print("GAME FLOW OK / family / ",reply," / ",choice," / ",memory," / reload, reread, DP 10000")
	await flow.finish_with_sfx()

static func _shop_conflict(flow: Node) -> void:
	await _press(flow,["ExploreDistrict","Location_shop","DistrictGo","Ask_harbor_collector",
			"InquiryAction","InquiryTab_tushan_qingzhi","InquiryAction","CloseInquiry","DistrictWait"])
	await flow._page("city","40-counter")
	if flow.failed: return
	var page: Control = flow.app.current
	var seat := page.find_child("FamilySeat",true,false) as Button
	var go := page.find_child("DistrictGo",true,false) as Button
	if not seat or not seat.is_visible_in_tree() or seat.size.x < 190 or not go or (
			go.get_global_rect().end.x > page.get_viewport_rect().end.x+1 or
			not page.find_child("ShopArrivals",true,false) or not _family(flow).due):
		flow._fail("the promised seat or shop actions are missing or clipped")
		return
	for confirm in [false,true]:
		await flow._press("Visit_shop")
		for step in 10:
			if flow.failed: return
			if flow.app.screen != "dialogue" or flow.app.current.find_child("FamilyConflict",true,false): break
			await flow._press("Advance")
		var line := flow.app.current.find_child("FamilyConflict",true,false) as Label
		if not line or not line.is_visible_in_tree() or not line.text.contains("小禾") or (
				not line.text.contains("14:00") or not line.text.contains("18:00") or
				flow.get_viewport().gui_get_focus_owner() != flow.app.current.find_child("Back",true,false)):
			flow._fail("missing appointment warning or unsafe default")
			return
		if confirm:
			await preload("district_check.gd")._read(flow)
		else:
			await flow.capture_frame("40-conflict")
			await flow._press("Back")
		await flow._page("city")
		if flow.failed: return
		var city: Dictionary = flow.app.current._model
		if confirm:
			if city.dp != 10200 or city.district.time != "18:00" or city.family.stage != "missed":
				flow._fail("explicit trade-off should complete one job and miss the meeting")
				return
		elif city.dp != 10000 or city.district.time != "14:00" or not city.family.due:
			flow._fail("cancelling the job lost the meeting, time or money")
			return
	print("GAME FLOW OK / family / pending orders, cancel, explicit job over meeting")
	await flow.finish_with_sfx()

static func _make_up(flow: Node) -> void:
	await _press(flow,["TurnCard","Family_apologize","ConfirmFamily"])
	if flow.failed: return
	if _family(flow).stage != "repair" or _family(flow).outcome != "missed":
		flow._fail("apology alone repaired a missed meeting")
		return
	await _press(flow,["CloseStarLink","ExploreDistrict","Location_shop","DistrictGo","DistrictWait",
			"FamilySeat","Family_repair","ConfirmFamily"])
	await _read_episode(flow,["shy","sad","smile"])
	await _press(flow,["CloseStarLink","SandboxMenu","ReturnMain",
			"ConfirmReturn","Profiles","Slot_0","StarLink","TurnCard"])
	await flow._page("city","40-repaired")
	if flow.failed: return
	if _family(flow).stage != "repaired" or _family(flow).memory != "missed" or not flow.app.current.find_child("AddedLine",true,false):
		flow._fail("making up a meeting must append a line without replacing the old memory")

static func _read_episode(flow: Node, expected: Array = [], empty_chair := false, cards: Array = []) -> void:
	if flow.failed: return
	var saved: int = flow.app.revision
	for step in 3:
		var scene: Node = flow.app.current.find_child("FamilyScene",true,false)
		var daughter := scene.find_child("Daughter",true,false) as TextureRect if scene else null
		if not scene or (daughter == null) != empty_chair or (daughter and (
				not daughter.texture or daughter.texture.get_size() != Vector2(832,1216))):
			flow._fail("expected a complete family portrait or the empty chair")
			return
		if expected and not daughter.texture.resource_path.ends_with("/family_daughter/default/"+expected[step]+".webp"):
			flow._fail("unexpected expression in family scene: "+daughter.texture.resource_path)
			return
		var line := flow.app.current.find_child("Speech",true,false) as Label
		if cards and not scene.find_child("Card_"+str(cards[step]),true,false):
			flow._fail("displayed card disagrees with the daughter's line")
			return
		if step == 1 and cards: await flow.capture_frame("43-answer")
		if not line or line.text.is_empty() or line.text.contains("{address}"):
			flow._fail("missing scene text or unresolved address")
			return
		await flow._press("Advance")
		if flow.failed: return
	if flow.app.revision != saved or flow.app.current.find_child("FamilyScene",true,false):
		flow._fail("scene playback changed a save or failed to end")

static func _family(flow: Node) -> Dictionary:
	return flow.app.current._model.family

static func _key(flow: Node, code: Key) -> void:
	for down in [true,false]:
		var event := InputEventKey.new()
		event.keycode = code
		event.pressed = down
		flow.get_viewport().push_input(event,true)
	await flow._settle()

static func _press(flow: Node, keys: Array) -> void:
	for key in keys:
		if flow.failed: return
		await flow._press(key)

static func _sleep(flow: Node, days: int) -> void:
	for night in days:
		if flow.failed: return
		await _press(flow,["Action_Bed","Confirm"])
