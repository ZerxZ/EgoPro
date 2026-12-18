extends RefCounted

## 两次成交都应只在离开时段时结算。保存选项、取消编辑和查看账目不触发交易。
static func run(flow: Node) -> void:
	var app: Node = flow.app
	for key in ["New","Menu","Skip","Continue","Menu","Skip","Choice_0","ConfirmDeck","Menu","Skip",
			"ExploreDistrict","Location_shop","DistrictGo","DistrictGo",
			"Pack_starter_pack","BuyPack","StorePack","Retail","ShelfPacks",
			"GoodsItem_starter_pack","GoodsList","GoodsConfirm","ShopBoxes","SKU_astral_mecha",
			"Restock","ConfirmTrade","ListStandard","OpenJournal","JournalAuto","JournalDaily",
			"JournalRestock","JournalCancel"]:
		await flow._press(key)
	if flow.failed: return
	var book = app.current._journal._book
	if book._journal.open or book._journal.automation.restock:
		flow._fail("cancelling shop settings changed the register")
		return
	for key in ["JournalAuto","JournalDaily","JournalRestock"]:
		await flow._press(key)
	if flow.failed: return
	var budget: LineEdit = book.find_child("JournalBudget",true,false)
	budget.text = "400"
	budget.text_changed.emit(budget.text)
	await flow._page("retail","30-auto")
	await flow._press("JournalSave")
	if flow.failed: return
	var plan: Dictionary = book._journal.automation
	if plan.mode != "daily" or not plan.restock or plan.budget != 400 or book._journal.today.sold:
		flow._fail("saving shop settings did not round-trip cleanly")
		return
	for key in ["JournalClose","Back","Back","Back","DistrictWait","OpenJournal"]:
		await flow._press(key)
	if flow.failed: return
	var noon: Dictionary = app.current._district.journal._book._journal.today
	if noon.revenue != 100 or noon.expense != 80 or noon.net != 20 or noon.refilled != 1:
		flow._fail("morning pack sale and replenishment do not balance")
		return
	for key in ["JournalClose","DistrictWait","DistrictWait","Confirm","ExploreDistrict","OpenJournal","JournalYesterday"]:
		await flow._press(key)
	await flow._page("city","30-refill")
	if flow.failed: return
	var journal: Dictionary = app.current._district.journal._book._journal
	var closed: Dictionary = journal.yesterday
	if closed.revenue != 480 or closed.expense != 380 or closed.net != 100 or closed.refilled != 2:
		flow._fail("daily pack and box receipts do not balance")
		return
	if not journal.open or journal.automation.mode != "daily" or journal.today.expense or journal.today.sold:
		flow._fail("new-day shop settings or budget lost")
		return
	var funds: Dictionary = closed.funds
	if funds.opening != 10_000 or funds.wholesale != -300 or funds.cards != -80 or funds.register != 100 or funds.other != 0:
		flow._fail("manual and automatic purchases must be charged once")
		return
	await flow._press("JournalFunds")
	await flow._page("city","30-funds")
	await flow._press("JournalToday")
	var closing := 10_000 - 300 - 80 + 100
	if journal.today.funds.opening != closing or journal.today.funds.change or app.current._model.dp != closing:
		flow._fail("switching reports altered the balance")
		return
	await flow._press("JournalFunds")
	if flow.failed: return
	print("GAME FLOW OK / shop automation / daily sales, pack and box replenishment, cash flow and reopening")
	flow.get_tree().quit(0)
