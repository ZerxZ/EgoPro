extends RefCounted

static func run(flow: Node) -> void:
	for key in ["New","Menu","Skip","Continue","Menu","Skip","Choice_1","ConfirmDeck","Menu","Skip",
			"ExploreDistrict","Location_shop","DistrictGo"]:
		await flow._press(key)
	await flow._page("city")
	if flow.failed: return
	await flow._press("DistrictGo")
	await flow._press("Pack_starter_pack")
	await flow._press("BuyPack")
	await flow._press("Pack5")
	await flow._page("booster")
	if flow.failed: return
	var app: Node = flow.app
	if app.current._quantity.count != 5 or app.current._store.quote.options.size() != 10:
		flow._fail("expected 5 packs selected, full 10-pack batch affordable")
		return
	await flow._press("Back")
	await flow._page("booster")
	if flow.failed: return
	if app.current._store.dp != 10_000 or app.current._store.sealed_count != 0:
		flow._fail("cancelled batch modified stock")
		return
	if "28-retail" in flow.shot_names or "28-shop" in flow.shot_names:
		await _trade(flow)
		if flow.failed: return
	await flow._press("Back")
	await flow._press("Back")
	await flow._page("city")
	if "28-shop" in flow.shot_names:
		for key in ["Location_street","DistrictGo","DistrictGo"]:
			await flow._press(key)
		await preload("booster_check.gd").run(flow)
		for key in ["Back","Location_shop","DistrictGo"]:
			await flow._press(key)
	if "28-batch" in flow.shot_names and not flow.failed:
		await _batch(flow)
	if not flow.failed:
		print("GAME FLOW OK / shop")
		flow.get_tree().quit(0)

static func _trade(flow: Node) -> void:
	var app: Node = flow.app
	await flow._press("Retail")
	await flow._page("retail")
	for key in ["SKU_chrono_dragon","Contents","Card_0","CloseCardZoom","Back","SKU_astral_mecha","Restock","CancelTrade"]:
		await flow._press(key)
	if flow.failed: return
	if app.current._store.dp != 10_000 or app.current._store.quantity:
		flow._fail("cancelled box order charged DP")
		return
	for key in ["Restock","ConfirmTrade","ListPremium"]:
		await flow._press(key)
	if flow.failed: return
	if app.current._store.status != "over" or not app.current.find_child("SellBox",true,false).disabled:
		flow._fail("price above budget must not sell")
		return
	await flow._press("ListStandard")
	await flow._page("retail","28-retail")
	await flow._press("SellBox")
	await flow._page("retail","28-deal" if flow.get_window().size.x == 1440 else "")
	await flow._press("ConfirmTrade")
	await flow._page("retail","28-sold" if flow.get_window().size.x == 1440 else "")
	if flow.failed: return
	var ledger: Dictionary = app.current._store
	if ledger.revenue != 380 or ledger.profit != 80 or ledger.dp != 10_080 or ledger.quantity or ledger.status != "fulfilled":
		flow._fail("retail totals or quota")
		return
	await flow._press("Back")
	await flow._page("booster")
	if not flow.failed: print("RETAIL OK / 300 cost / 380 sale / 80 margin")

static func _batch(flow: Node) -> void:
	var app: Node = flow.app
	await flow._press("Visit_shop")
	await preload("district_check.gd")._read(flow)
	for key in ["DistrictGo","Pack_starter_pack"]:
		await flow._press(key)
	await flow._page("booster")
	if flow.failed: return
	var start: Dictionary = app.current._store
	await flow._press("BuyPack")
	await flow._press("PackMore")
	await flow._press("PackLess")
	await flow._press("PackMax")
	await flow._page("booster","28-batch" if flow.get_window().size.x <= 1440 else "")
	await flow._press("StorePack")
	await flow._page("booster")
	if flow.failed: return
	var stored: Dictionary = app.current._store
	if stored.dp != start.dp-800 or stored.sealed_count != 10 or stored.total != start.total:
		flow._fail("ten sealed packs charged incorrectly")
		return
	await flow._press("Unseal")
	await flow._press("PackMax")
	await flow._press("OpenPack")
	if flow.failed: return
	await flow.capture_frame("28-line" if flow.get_window().size.x <= 1440 else "")
	await flow._page("reveal")
	if flow.failed: return
	if "28-seal" in flow.shot_names:
		for i in 16:
			if app.current._stage._approach >= 0.9: break
			await flow.get_tree().process_frame
		await flow.capture_frame("28-seal")
	var receipt: Dictionary = app.current._receipt
	if receipt.paid or receipt.pack_count != 10 or receipt.total != 50:
		flow._fail("ten-pack receipt or duplicate charge")
		return
	for i in 10:
		var pull: Dictionary = receipt.pulls[i*5+4]
		if pull.rarity == "N" or pull.slot != 5 or pull.pack_index != i+1:
			flow._fail("missing independent pack guarantee")
			return
	await flow.get_tree().create_timer(1.5).timeout
	if not app.current._reading.visible:
		flow._fail("opening did not finish")
		return
	await flow._press("Slot_5")
	await flow._page("reveal","28-hand")
	if flow.failed: return
	var next: Button = app.current.find_child("NextCard",true,false)
	if (next.get_global_transform_with_canvas()*next.size).x > app.size.x:
		flow._fail("next card extends outside viewport")
		return
	if app.current._index != 4 or app.current._seen.size() != 2:
		flow._fail("choosing one card must not reveal skipped slots")
		return
	await flow._press("Slot_2")
	await flow._press("NextPack")
	if app.current._index != 5:
		flow._fail("next pack did not advance to sixth card")
		return
	await flow._press("ShowAll")
	await flow._page("reveal","28-bulk" if flow.get_window().size.x <= 1440 else "")
	if flow.failed: return
	var gallery: ScrollContainer = app.current._gallery
	gallery.ensure_control_visible(gallery._tiles[49])
	await flow._settle()
	await flow._press("Pull_49")
	if app.current._index != 49:
		flow._fail("last card could not be inspected")
		return
	await flow._press("Back")
	if gallery.scroll_vertical == 0:
		flow._fail("lost scroll position")
		return
	for key in ["ToggleSummary","Pull_0","Back","ReplayPack","ShowAll","Back","Receipt"]:
		await flow._press(key)
	await flow._page("reveal")
	if flow.failed: return
	if not app.current._gallery.visible or app.current._receipt.pulls != receipt.pulls:
		flow._fail("replay changed receipt")
		return
	await flow._press("Back")
	await flow._page("booster")
	if flow.failed: return
	var end: Dictionary = app.current._store
	if end.dp != stored.dp or end.total != start.total+50 or end.sealed_count != 0:
		flow._fail("batch replay mutated inventory")
		return
	print("PACK BATCH OK / 10 x 5 / ",end.dp," DP")
