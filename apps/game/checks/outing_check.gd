extends RefCounted

const District := preload("district_check.gd")

static func run(flow: Node) -> void:
	for key in ["New","Menu","Skip","Continue","Menu","Skip","Choice_1","ConfirmDeck","Menu","Skip",
			"ExploreDistrict","OpenOutings"]:
		await flow._press(key)
	if flow.failed: return
	var revision: int = flow.app.revision
	await flow._page("city","30-outings")
	if flow.failed: return
	var calendar: Node = flow.app.current.find_child("Outings",true,false)
	if not calendar or calendar.find_children("Outing_*","Button",true,false).size() != 13:
		flow._fail("expected 13 visible calendar entries in the first 30 days")
		return
	for day in [5,12,19,26]:
		if not calendar.find_child("Outing_friday_duo_"+str(day),true,false):
			flow._fail("missing Friday practice on day "+str(day))
			return
	var later := flow.app.current.find_child("Outing_out_cafe_18",true,false) as Button
	if not later:
		flow._fail("third Thursday is absent from the calendar")
		return
	later.grab_focus()
	await flow._settle()
	await flow._press("Outing_out_cafe_18")
	await flow._press("PreviewOuting")
	if flow.failed: return
	var note := flow.app.current.find_child("PlaceActivity",true,false) as Label
	if flow.app.current.district_preview() != "cafe" or not note or not note.text.contains("18"):
		flow._fail("later cafe preview fell back to the first Thursday")
		return
	await flow._press("OpenOutings")
	var resumed := flow.app.current.find_child("Outing_out_cafe_18",true,false) as Button
	if not resumed or not resumed.button_pressed or not resumed.has_focus():
		flow._fail("calendar lost its selected date after preview")
		return
	flow.app.current.find_child("Outing_out_harbor_2",true,false).grab_focus()
	await flow._settle()
	await flow._press("Outing_out_harbor_2")
	await flow._press("PreviewOuting")
	if not District._at(flow,"home","09:00"): return
	if flow.app.current.district_preview() != "harbor" or flow.app.revision != revision:
		flow._fail("calendar preview changed the save or did not select the old pier")
		return
	await flow._press("DistrictGo")
	if not District._at(flow,"harbor","09:00"): return
	revision = flow.app.revision
	await flow._press("DistrictGo")
	if flow.failed: return
	if not flow.app.current.find_child("PlaceNotice",true,false):
		flow._fail("missing ferry timetable")
		return
	await flow._press("Advance")
	if flow.app.revision != revision:
		flow._fail("reading the ferry timetable wrote a memory")
		return
	for key in ["Rest","Confirm","ExploreDistrict","Location_harbor","DistrictGo","DistrictWait","DistrictWait"]:
		await flow._press(key)
	if not District._at(flow,"harbor","18:00"): return
	if not District._can_meet(flow,"hayate") or not District._can_meet(flow,"shiori"):
		flow._fail("public meeting participants missing at the pier")
		return
	await flow._page("city","30-harbor")
	await flow._press("ReadNotice")
	await flow._press("Advance")
	await flow._press("DistrictGo")
	await flow._page("dialogue")
	if flow.failed: return
	for step in 10: await flow.get_tree().process_frame
	await flow._page("dialogue","30-pier-talk")
	await flow._press("Menu")
	var hint := flow.app.current.find_child("ListeningNote",true,false) as Label
	if not hint or not hint.is_visible_in_tree():
		flow._fail("public outing omitted the consequence of skipping")
		return
	await flow._press("Menu")
	await District._read(flow)
	if not District._at(flow,"harbor","18:00"): return
	for key in ["SandboxMenu","ReturnMain","ConfirmReturn","Profiles","Slot_0","DistrictWait","Confirm","PracticeInvite"]:
		await flow._press(key)
	if flow.failed: return
	var model: Dictionary = flow.app.current._model
	if model.district.invite.message != model.text["invite.shiori.out_harbor.seen"]:
		flow._fail("next day invitation lost witnessed event on reload")
		return
	await flow._press("CloseInvite")
	if "40-history" in flow.shot_names:
		revision = flow.app.revision
		await flow._press("StarLink")
		await flow._press("Channel_shiori")
		await flow._page("city","40-history")
		if flow.failed: return
		var line := flow.app.current.find_child("LinkHistory",true,false) as Label
		var event := {"day":2,"title":model.text["out_event.out_harbor"]}
		if not line or not line.text.contains(model.text["link.saw"].format(event)):
			flow._fail("star link lost the witness record after reload")
			return
		await flow._press("CloseStarLink")
		if revision != flow.app.revision or model.family.stage != "off":
			flow._fail("reading contacts opted an independent player into family life")
			return
	for key in ["ExploreDistrict","Location_street","DistrictGo","DistrictWait","Meet_hayate"]:
		await flow._press(key)
	await flow._page("dialogue","30-promenade")
	await District._read(flow)
	if not District._at(flow,"street","14:00"): return
	for key in ["Rest","Confirm","ExploreDistrict","Location_cafe","DistrictGo","Meet_shiori"]:
		await flow._press(key)
	await flow._page("dialogue","30-idle")
	if flow.failed: return
	if flow.app.current.find_child("Speech",true,false) == null:
		flow._fail("morning cafe walk has no dialogue")
		return
	await District._read(flow)
	if not District._at(flow,"cafe","09:00"): return
	await flow._press("DistrictWait")
	if not District._at(flow,"cafe","14:00"): return
	await flow._page("city","30-cafe")
	await flow._press("Meet_shiori")
	await flow._page("dialogue")
	await District._read(flow)
	if not District._at(flow,"cafe","14:00"): return
	print("GAME FLOW OK / district calendar, pier, reload, morning memory and cafe")
	flow.get_tree().quit(0)
