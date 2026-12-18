extends RefCounted

## 一班只交一次账。手动营业下代售一包和一盒，验证店内与街区顾客共用的真实余额。
static func run(flow: Node) -> void:
	var app: Node = flow.app
	for key in ["New","Menu","Skip","Continue","Menu","Skip","Choice_0","ConfirmDeck","Menu","Skip",
			"ExploreDistrict","Location_shop","DistrictGo","DistrictGo","Pack_starter_pack","BuyPack","StorePack","Retail","ShelfPacks",
			"GoodsItem_starter_pack","GoodsList","GoodsConfirm","ShopBoxes","SKU_astral_mecha",
			"Restock","ConfirmTrade","ListStandard","OpenJournal","JournalStaff","StaffHire_shiori",
			"StaffSlot_0_shiori","StaffCancel"]:
		await flow._press(key)
	if flow.failed: return
	if app.current._journal._book._journal.staff.people.any(func(p): return p.hired):
		flow._fail("roster changed on cancel")
		return
	for key in ["JournalClose","Back","Back","Back","OpenJournal",
			"JournalStaff","StaffHire_shiori","StaffSlot_0_shiori"]:
		await flow._press(key)
	await flow._page("city","30-staff")
	if flow.failed: return
	await flow._press("StaffSave")
	if flow.failed: return
	var journal: Dictionary = app.current._district.journal._book._journal
	if journal.open or not journal.staff.active or journal.today.wages or journal.today.sold:
		flow._fail("staff plan changed sales mode or charged on save")
		return
	if not journal.visitors.any(func(c): return c.remote and c.price == 380):
		flow._fail("missing street order preview")
		return
	for key in ["JournalClose","Location_shop"]:
		await flow._press(key)
	await flow._page("city","30-duty")
	if flow.failed: return
	var visit := app.current.find_child("Visit_shiori",true,false) as Button
	if not app.current.find_child("Meet_shiori",true,false) or (visit and not visit.disabled):
		flow._fail("on-duty worker missing from shop or still available on agenda")
		return
	for key in ["DistrictWait","OpenJournal"]:
		await flow._press(key)
	await flow._page("city","30-handover")
	if flow.failed: return
	journal = app.current._district.journal._book._journal
	var report: Dictionary = journal.today
	if report.shifts.size() != 1 or report.sold != 2 or report.shifts[0].sold != 2 or report.revenue != 480:
		flow._fail("shift sales differ from actual receipts")
		return
	var closing := 10_000 - 300 - 80 + 468
	if report.net != 468 or report.wages != 12 or app.current._model.dp != closing or journal.staff.active:
		flow._fail("daily wage or balance mismatch")
		return
	for key in ["JournalClose","SandboxMenu","ReturnMain","ConfirmReturn","Profiles","Slot_0",
			"DistrictWait","DistrictWait","Confirm","ExploreDistrict","OpenJournal","JournalYesterday"]:
		await flow._press(key)
	if flow.failed: return
	journal = app.current._district.journal._book._journal
	if journal.yesterday.wages != 12 or journal.today.wages != 0 or app.current._model.dp != closing:
		flow._fail("payroll repeated or lost after reload and sleep")
		return
	if not journal.staff.people.any(func(p): return p.hired) or journal.staff.slots.any(func(s): return s.worker):
		flow._fail("contracts and single-day assignments were not separated")
		return
	for key in ["JournalStaff","StaffRepeat"]:
		await flow._press(key)
	if flow.failed: return
	var draft = app.current._district.journal._book._staff
	if draft._plan[0] != "shiori":
		flow._fail("yesterday's shift did not populate the empty slot")
		return
	await flow.capture_frame("30-repeat")
	await flow._press("StaffCancel")
	if app.current._district.journal._book._journal.staff.slots[0].worker != "":
		flow._fail("repeating yesterday bypassed confirmation")
		return
	print("GAME FLOW OK / shop staff / cancellation, shop and street orders, wages, handover, reload and reuse")
	flow.get_tree().quit(0)
