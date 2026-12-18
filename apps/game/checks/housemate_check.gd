extends RefCounted

## 实机验收 201 室友流程：客厅同住安排（免费/二次确认/取消不写档）、私密卧室防旁路、
## 厨房同室点击立绘阅读 line（中途关闭不提交、读完才发 home_chat、已聊过可复看）、告别与看房隔离。
static func run(flow: Node) -> void:
	for key in ["New","Menu","Skip","Continue","Menu","Skip","Choice_1","ConfirmDeck","Menu","Skip"]:
		await flow._press(key)
	await flow._page("city")
	if flow.failed: return

	await flow._press("Move_lounge")
	await flow._page("city")
	await flow._press("Housemates")
	if flow.failed: return
	if not _find(flow,"HousemateSheet") or not _find(flow,"Housemate_shiori"):
		flow._fail("housemate arrangement panel or shiori entry missing")
		return
	if _find(flow,"PickBedroom_bedroom"):
		flow._fail("player master bedroom should not be offered to housemates")
		return
	var ask_invite := _find(flow,"AskInvite") as Button
	if not ask_invite or not ask_invite.disabled:
		flow._fail("invite should stay disabled until an empty bedroom is selected")
		return
	await flow.capture_frame("30-housemate-panel")

	# 选人、选空卧室后进入二次确认，取消不写档。
	var revision: int = flow.app.revision
	for key in ["Housemate_shiori","PickBedroom_bedroom2","AskInvite"]:
		await flow._press(key)
	if flow.failed: return
	if not _find(flow,"ConfirmInvite") or flow.get_viewport().gui_get_focus_owner() != _find(flow,"CancelHousemateAction"):
		flow._fail("invite confirmation missing or unsafe default focus")
		return
	await flow._press("CancelHousemateAction")
	if flow.failed: return
	if flow.app.revision != revision or _find(flow,"ConfirmInvite"):
		flow._fail("cancelled housemate invite mutated profile or stayed open")
		return

	# 确认免费邀请入住卧室 2。
	var dp_before: int = int(flow.app.current._model.dp)
	for key in ["AskInvite","ConfirmInvite"]:
		await flow._press(key)
	await flow._page("city")
	if flow.failed: return
	if _find(flow,"HousemateSheet"):
		flow._fail("housemate panel did not close after invite rebuild")
		return
	if int(flow.app.current._model.dp) != dp_before:
		flow._fail("201 housemate invite should be free")
		return
	var shiori := _mate(flow,"shiori")
	if str(shiori.get("bedroom","")) != "bedroom2":
		flow._fail("shiori was not assigned bedroom2")
		return

	# 走廊与右侧移动栏均禁止进入他人卧室。
	await flow._press("Move_corridor")
	await flow._page("city","30-housemate-corridor")
	if flow.failed: return
	var move_bed2 := _find(flow,"Move_bedroom2") as Button
	if not move_bed2 or not move_bed2.disabled:
		flow._fail("housemate bedroom should be disabled on the movement rail")
		return
	revision = flow.app.revision
	await flow._press("Door_bedroom2")
	if flow.failed: return
	if flow.app.revision != revision or flow.app.current._model.district.home.room != "corridor":
		flow._fail("corridor door allowed entering housemate private bedroom")
		return

	# 前往厨房与白栞同室相遇：点立绘阅读，中途收起不发 home_chat，读完才提交。
	for key in ["Move_entry","Move_kitchen"]:
		await flow._press(key)
	await flow._page("city","30-housemate-kitchen")
	if flow.failed: return
	if not _find(flow,"HousemateActor_shiori"):
		flow._fail("shiori portrait did not appear in kitchen")
		return
	revision = flow.app.revision
	await flow._press("HousemateActor_shiori")
	if flow.failed: return
	var speech := _find(flow,"Speech") as Label
	if not _find(flow,"HousemateTalk") or not speech or speech.text.strip_edges().is_empty():
		flow._fail("clicking housemate portrait did not display her line")
		return
	if flow.app.revision != revision:
		flow._fail("opening housemate talk should not send home_chat before finishing")
		return
	await flow.capture_frame("30-housemate-talk")
	await flow._press("CloseTalk")
	if flow.failed: return
	if _find(flow,"HousemateTalk") or flow.app.revision != revision:
		flow._fail("closing talk early should not submit home_chat")
		return

	await flow._press("HousemateActor_shiori")
	await _finish_talk(flow)
	await flow._page("city")
	if flow.failed: return
	shiori = _mate(flow,"shiori")
	if not bool(shiori.get("chatted",false)) or int(shiori.get("visits",0)) < 1:
		flow._fail("finishing housemate line did not record home_chat")
		return

	# 本时段已聊过后仍允许重复点立绘回看，不重复写档。
	revision = flow.app.revision
	await flow._press("HousemateActor_shiori")
	if flow.failed: return
	speech = _find(flow,"Speech") as Label
	if not _find(flow,"HousemateTalk") or not speech or speech.text.strip_edges().is_empty():
		flow._fail("cannot re-read housemate line after chatting")
		return
	await _finish_talk(flow)
	if flow.failed: return
	if _find(flow,"HousemateTalk") or flow.app.revision != revision:
		flow._fail("re-reading housemate line should close locally without writing")
		return

	# 客厅查看同住状态与记忆，测试告别同住的取消与确认。
	for key in ["Move_lounge","Housemates","Housemate_shiori"]:
		await flow._press(key)
	if flow.failed: return
	if not _find(flow,"AskFarewell"):
		flow._fail("settled housemate should offer farewell action")
		return
	await flow.capture_frame("30-housemate-memory")
	revision = flow.app.revision
	await flow._press("AskFarewell")
	if flow.failed: return
	if flow.get_viewport().gui_get_focus_owner() != _find(flow,"CancelHousemateAction"):
		flow._fail("farewell confirmation did not default focus to cancel")
		return
	await flow._press("CancelHousemateAction")
	if flow.failed: return
	if flow.app.revision != revision or str(_mate(flow,"shiori").get("bedroom","")) != "bedroom2":
		flow._fail("cancelled farewell changed housemate status")
		return
	for key in ["AskFarewell","ConfirmFarewell"]:
		await flow._press(key)
	await flow._page("city")
	if flow.failed: return
	if str(_mate(flow,"shiori").get("bedroom","")) != "":
		flow._fail("farewell did not release bedroom2")
		return
	await flow._press("Move_corridor")
	if flow.failed: return
	move_bed2 = _find(flow,"Move_bedroom2") as Button
	if not move_bed2 or move_bed2.disabled:
		flow._fail("bedroom2 stayed locked after farewell")
		return

	# 看空房或拜访租户时不得出现 201 室友功能。
	for key in ["ExploreDistrict","Location_apartment","DistrictGo","Suite_202","Inspect_202","Move_lounge"]:
		await flow._press(key)
	if flow.failed: return
	if _find(flow,"Housemates"):
		flow._fail("housemate controls should not appear outside 201")
		return

	print("GAME FLOW OK / 201 housemates invite, private lock, kitchen talk, reread and farewell")
	flow.get_tree().quit(0)

static func _finish_talk(flow: Node) -> void:
	for step in 8:
		if flow.failed or not _find(flow,"HousemateTalk"): return
		await flow._press("Advance")
	if _find(flow,"HousemateTalk"):
		flow._fail("housemate talk did not close after advancing")

static func _mate(flow: Node, id: String) -> Dictionary:
	var list: Array = flow.app.current._model.district.home.get("housemates",[])
	for item: Dictionary in list:
		if str(item.get("id","")) == id: return item
	return {}

static func _find(flow: Node, id: String) -> Node:
	return flow.app.current.find_child(id,true,false)
