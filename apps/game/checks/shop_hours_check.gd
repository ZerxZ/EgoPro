extends RefCounted

## 隔离档购买并拆开整盒，店主收一笔现款，其余交给当天在场顾客。
static func run(flow: Node) -> void:
	for key in ["New","Menu","Skip","Continue","Menu","Skip","Choice_1","ConfirmDeck","Menu","Skip",
			"ExploreDistrict","Location_shop","DistrictGo","DistrictGo",
			"StoreDecks","Box_astral_mecha","BuyBox","ConfirmTrade","OpenBox","ConfirmTrade",
			"Back","StoreSingles","DisplayAdd","DisplayEach","DisplaySubmit","DisplayCheckout","SingleConfirm"]:
		await flow._press(key)
	if flow.failed: return
	var original: Dictionary = flow.app.current.store
	var cash: int = original.dp
	var on_display: int = original.shelf.slots.size()
	await flow.capture_frame("30-till")
	await flow._press("OpenJournal")
	await flow._page("singles")
	if flow.failed: return
	var button = flow.app.current._window.journal
	if button._book._journal.open or button._book._journal.today.sold != 1:
		flow._fail("the register should contain exactly the manual sale")
		return
	var visitors: Array = button._book._journal.visitors
	if visitors.size() != 2 or visitors.any(func(v): return not v.choice or v.price <= 0):
		flow._fail("expected two tentative choices before opening")
		return
	await flow._press("JournalToggle")
	await flow.capture_frame("30-open")
	if not button._book._journal.open or flow.app.current.store.dp != cash:
		flow._fail("opening the store triggered an early sale")
		return
	for key in ["JournalClose","Back","Back","DistrictWait","OpenJournal"]:
		await flow._press(key)
	await flow._page("city","30-business")
	if flow.failed: return
	var book = flow.app.current._district.journal._book
	var journal: Dictionary = book._journal
	var receipts: Dictionary = journal.today
	if journal.time != "14:00" or receipts.sold != 3 or receipts.rows.size() != 3 or journal.visitors.size() != 2:
		flow._fail("the morning shift did not settle once alongside manual payment")
		return
	var actual: int = cash+receipts.rows[0].price+receipts.rows[1].price
	if flow.app.current._model.dp != actual or not receipts.rows[0].card.has("art"):
		flow._fail("display receipts do not match cash and card art")
		return
	for visitor: Dictionary in visitors:
		var matches := func(row):
			return (row.status=="auto" and row.name==visitor.name and row.price==visitor.price
					and row.card.name==visitor.choice)
		if not receipts.rows.any(matches):
			flow._fail("a morning sale differed from its unchanged display preview")
			return
	for key in ["JournalToggle","JournalClose","SandboxMenu","ReturnMain","ConfirmReturn",
			"Profiles","Slot_0","DistrictGo","StoreSingles"]:
		await flow._press(key)
	await flow._page("singles")
	if flow.failed: return
	var restored: Dictionary = flow.app.current.store
	if restored.dp != actual or restored.till.open or restored.shelf.slots.size() != on_display-2:
		flow._fail("reload replayed a sale or lost the closed setting")
		return
	for key in ["OpenJournal","JournalToggle","JournalClose","Back","Back","DistrictWait",
			"DistrictWait"]:
		await flow._press(key)
	await flow._page("rest","30-closing")
	for key in ["Confirm","ExploreDistrict","OpenJournal","JournalYesterday"]:
		await flow._press(key)
	await flow._page("city","30-yesterday")
	if flow.failed: return
	book = flow.app.current._district.journal._book
	if book._journal.open or book._journal.today.sold or not book._yesterday or book._journal.yesterday.rows.size()!=7:
		flow._fail("daily closing failed to retain yesterday or reset today")
		return
	print("GAME FLOW OK / shop hours / morning %d sales %d DP / day %d sales %d DP" % [
		receipts.sold,receipts.revenue,book._journal.yesterday.sold,book._journal.yesterday.revenue])
	flow.get_tree().quit(0)
