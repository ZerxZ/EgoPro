extends RefCounted

## 隔离故事档。从密封包、个人盒装到保存的三区自组，收款以营业簿为准。
static func run(flow: Node) -> void:
	var app: Node = flow.app
	for key in ["New","Menu","Skip","Continue","Menu","Skip","Choice_0","ConfirmDeck","Menu","Skip","Move_cards","Action_Table",
			"CardShop","TestFunds","ConfirmFunds","Pack_starter_pack","BuyPack","Pack5","StorePack",
			"Retail","ShelfPacks","GoodsItem_starter_pack","GoodsMax","GoodsList","GoodsCancel",
			"GoodsList","GoodsConfirm","GoodsPremium","GoodsStandard"]:
		await flow._press(key)
	await flow._page("retail","30-goods")
	if flow.failed: return
	var pack: Dictionary = app.current._goods._item
	if pack.quantity != 5 or pack.available != 0 or pack.price != 100:
		flow._fail("sealed pack transfer or repricing")
		return
	for key in ["GoodsSell","GoodsConfirm","GoodsUnlist"]:
		await flow._press(key)
	if flow.failed: return
	pack = app.current._goods._item
	if pack.available != 4 or pack.quantity or pack.sold != 1 or pack.revenue != 100:
		flow._fail("pack sale or withdrawal")
		return
	for key in ["PersonalBoxes","SKU_astral_mecha","BuyBox","ConfirmTrade","ConsignBox","Unlist",
			"PersonalBoxes","OpenBox","ConfirmTrade","BuyBox","ConfirmTrade","OpenBox","ConfirmTrade",
			"Back","Back","Back","PersonalRoute","StoryEditor"]:
		await flow._press(key)
	await flow._page("workshop")
	if flow.failed: return
	app.current._submit("add",90000307,"side")
	for key in ["Save","Back","CardShop","StoreRetail","ShelfBuilt","GoodsContents","GoodsSide","GoodsClose",
			"GoodsList","GoodsConfirm"]:
		await flow._press(key)
	await flow._page("retail","30-made")
	if flow.failed: return
	var made: Dictionary = app.current._goods._item
	if made.size != 45 or made.quantity != 1 or not made.can_sell:
		flow._fail("self-built deck did not include all three zones")
		return
	var before: int = app.current._store.dp
	for key in ["GoodsSell","GoodsCancel","GoodsSell","GoodsConfirm","OpenJournal"]:
		await flow._press(key)
	await flow._page("retail","30-goods-book")
	if flow.failed: return
	var sales: Dictionary = app.current._journal._book._journal.today
	if sales.sold != 2 or sales.revenue != 100+made.price or app.current._store.dp != before+made.price:
		flow._fail("store journal does not balance")
		return
	for key in ["JournalClose","ShopBoxes","SKU_astral_mecha","Restock","ConfirmTrade","ListStandard",
			"SellBox","ConfirmTrade","OpenJournal"]:
		await flow._press(key)
	await flow._page("retail","30-all-goods")
	if flow.failed: return
	sales = app.current._journal._book._journal.today
	if sales.sold != 3 or sales.revenue != 480+made.price or app.current._store.dp != before+made.price+80:
		flow._fail("prebuilt sale is missing or double-counted")
		return
	await flow._press("JournalClose")
	if flow.failed: return
	print("GAME FLOW OK / shop goods / 5 packs listed, 4 returned / 45 cards / %d DP" % sales.revenue)
	flow.get_tree().quit(0)
