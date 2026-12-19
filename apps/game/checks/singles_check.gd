extends RefCounted

const CODE := 90000305
const ITEM := "SingleItem_90000305"
const START := 10_000
const AFTER_PURCHASE := START - 2 * 180

static func run(flow: Node) -> void:
	for key in ["New","Menu","Skip","Continue","Menu","Skip","Choice_1","ConfirmDeck","Menu","Skip",
			"ExploreDistrict","Location_shop","DistrictGo","Ask_harbor_collector","CloseInquiry",
			"Meet_harbor_collector"]:
		await flow._press(key)
	await flow._page("singles","28-singles")
	if flow.failed: return
	var page: Control = flow.app.current
	if page.store.inquiry.get("action","") != "ask":
		flow._fail("closing a visitor's inquiry should not record it")
		return
	var shelf: Dictionary = page.store.shelf
	if shelf.day != 1 or not shelf.slots.is_empty() or shelf.sold or shelf.revenue:
		flow._fail("expected an empty first-day display")
		return
	if shelf.capacity < 44 or page._window._source != "buy":
		flow._fail("empty showcase should offer stock from the supplier")
		return
	if "28-full" in flow.shot_names:
		await _full(flow)
		return
	if "28-rack" in flow.shot_names or "28-list" in flow.shot_names:
		await _many(flow)
		return
	await _counter(flow)
	if flow.failed: return
	await _display(flow)
	if flow.failed: return
	if flow.app.current != page:
		flow._fail("a counter transaction replaced the singles page")
		return
	await flow.capture_frame("28-thanks")
	print("SINGLES OK / two purchased, one bought back / display +180 / ",page.store.dp," DP")
	print("GAME FLOW OK / single-card shop")
	await flow.finish_with_sfx()

static func _counter(flow: Node) -> void:
	await flow._press("SingleBuy")
	if flow.failed: return
	await flow.capture_frame("28-buy")
	var page: Control = flow.app.current
	var search := page.find_child("SingleSearch",true,false) as LineEdit
	if not search or not search.is_visible_in_tree():
		flow._fail("single-card search is not accessible")
		return
	search.text = str(CODE)
	search.text_changed.emit(search.text)
	await flow._settle()
	if not _holdings(flow,START,0): return
	for key in [ITEM,"SingleMore","SingleOrder","SingleCancel"]:
		await flow._press(key)
	if not _holdings(flow,START,0): return
	for key in ["SingleOrder","SingleConfirm"]:
		await flow._press(key)
	if not _holdings(flow,AFTER_PURCHASE,2): return
	for key in ["SingleSell",ITEM,"SingleOrder","SingleConfirm"]:
		await flow._press(key)
	if not _holdings(flow,AFTER_PURCHASE+4,1): return
	for key in ["SingleBuyback",ITEM,"SingleOrder","SingleConfirm"]:
		await flow._press(key)
	if not _holdings(flow,AFTER_PURCHASE,2): return
	for row: Dictionary in page.store.rows:
		if row.mode == "buyback" and row.code == CODE:
			flow._fail("a spent buyback ticket remained available")
			return

static func _display(flow: Node) -> void:
	for key in ["SingleDisplay","DisplayAdd",ITEM,"DisplaySubmit","DisplayPremium"]:
		await flow._press(key)
	if flow.failed: return
	var page: Control = flow.app.current
	if not _listing(flow,207,false): return
	if not page._window._desk.guest.texture.resource_path.ends_with("/serious.webp"):
		flow._fail("over-budget quote did not reach the customer")
		return
	await flow.capture_frame("28-haggle")
	await flow._press("DisplayMarket")
	await flow._page("singles","28-display")
	if not _listing(flow,180,true): return
	if page._window._desk.guest.material or not page._window._desk.guest.texture.resource_path.ends_with("/happy.webp"):
		flow._fail("customer expression did not follow the accepted quote")
		return
	for key in ["DisplayCheckout","SingleCancel"]:
		await flow._press(key)
	if not _listing(flow,180,true): return
	await flow._press("DisplayCheckout")
	await flow._page("singles","28-sale")
	if flow.failed: return
	if page.store.dp != AFTER_PURCHASE or page.store.shelf.revenue or page.store.shelf.sold:
		flow._fail("checkout collected before confirmation")
		return
	await flow._press("SingleConfirm")
	if not _holdings(flow,AFTER_PURCHASE+180,1): return
	if not page._window._desk.guest.texture.resource_path.ends_with("/smile.webp") or page._window._desk.guest.material:
		flow._fail("customer did not react to confirmed payment")
		return
	var shelf: Dictionary = page.store.shelf
	if not shelf.slots.is_empty() or shelf.sold != 1 or shelf.revenue != 180:
		flow._fail("checkout did not clear the sold card and record one sale")

static func _many(flow: Node) -> void:
	# 买入并拆开一副真实预组。只读筛选和勾选不应提前占用个人卡。
	for key in ["Back","DistrictGo","StoreDecks","Box_astral_mecha","BuyBox","ConfirmTrade","OpenBox","ConfirmTrade",
			"Back","StoreSingles","DisplayAdd","DisplayEach"]:
		await flow._press(key)
	if flow.failed: return
	var page: Control = flow.app.current
	var count: int = page._directory._tray.counts.size()
	var before: int = page.store.dp
	if count < 4 or not page.store.shelf.slots.is_empty():
		flow._fail("batch selection failed or mutated inventory")
		return
	var search: LineEdit = page.find_child("SingleSearch",true,false)
	var chosen: Dictionary = page._directory._results.filter(func(row): return row.available > 1)[0]
	search.text = str(chosen.code)
	search.text_changed.emit(search.text)
	await flow._press("DisplayClear")
	search.clear()
	search.text_changed.emit("")
	if page._directory._results.any(func(row): return row.picked != 0):
		flow._fail("clearing a filtered list left stale selection badges")
		return
	await flow._press("DisplayEach")
	search.text = str(chosen.code)
	search.text_changed.emit(search.text)
	await flow._settle()
	await flow._press("SingleMore")
	search.clear()
	search.text_changed.emit("")
	await flow._settle()
	if page._directory._tray.counts.get(chosen.key) != 2 or page._directory._tray.counts.size() != count:
		flow._fail("listing selection lost after filtering")
		return
	await flow.capture_frame("28-list")
	await flow._press("DisplaySubmit")
	await flow._page("singles","28-rack")
	if flow.failed: return
	var items: Array = page.store.shelf.slots
	if items.size() != count+1 or page.store.dp != before or page._window.slot != 1:
		flow._fail("multi-card listing changed money or missed a slot")
		return
	var grid: ScrollContainer = page._window._grid
	grid.scroll_vertical = int(grid.get_v_scroll_bar().max_value)
	await flow._settle()
	await flow._press("DisplaySlot_"+str(items.size()))
	if page._window.slot != items.size():
		flow._fail("last real slot not reachable by scrolling")
		return
	await flow._press("DisplayRemove")
	if flow.failed: return
	if page.store.shelf.slots.size() != count or page.store.dp != before or page._window.slot != count:
		flow._fail("removal corrupted display")
		return
	print("SINGLES OK / %d kinds / multi-list / scroll / remove" % count)
	print("GAME FLOW OK / batch showcase")
	flow.get_tree().quit(0)

static func _full(flow: Node) -> void:
	for key in ["Back","DistrictGo","TestFunds","ConfirmFunds","StoreSingles","SingleBuy"]:
		await flow._press(key)
	if flow.failed: return
	var page: Control = flow.app.current
	var search: LineEdit = page.find_child("SingleSearch",true,false)
	search.text = str(CODE)
	search.text_changed.emit(search.text)
	await flow._settle()
	for key in [ITEM,"SingleMax","SingleOrder","SingleConfirm","SingleDisplay","DisplaySlot_"+str(CODE),
			"SingleMax","DisplaySubmit"]:
		await flow._press(key)
	if flow.failed: return
	var rack: Control = page._window
	if page.store.shelf.slots.size() != 999 or not rack._add.disabled or rack._grid._cells.size() >= 100:
		flow._fail("full showcase capacity or visibility window incorrect")
		return
	rack._grid.scroll_vertical = int(rack._grid.get_v_scroll_bar().max_value)
	await flow._settle()
	await flow._press("DisplaySlot_999")
	if flow.failed: return
	if rack.slot != 999:
		flow._fail("last slot lost its identity")
		return
	await flow.capture_frame("28-full")
	var dp: int = page.store.dp
	for key in ["DisplayCheckout","SingleConfirm","DisplayStock"]:
		await flow._press(key)
	if flow.failed: return
	if page.store.dp != dp+180 or page.store.shelf.slots.size()!=998 or not rack._matches.is_empty():
		flow._fail("same-day sale did not exclude other copies from available offers")
		return
	print("SINGLES OK / full 999 / sold last / same-day filter")
	print("GAME FLOW OK / full showcase")
	flow.get_tree().quit(0)

static func _listing(flow: Node, price: int, affordable: bool) -> bool:
	if flow.failed: return false
	var page: Control = flow.app.current
	var shelf: Dictionary = page.store.shelf
	if page.store.dp != AFTER_PURCHASE or shelf.slots.size() != 1 or shelf.revenue or shelf.sold:
		flow._fail("listing, repricing or cancelling changed money or stock")
		return false
	var item: Dictionary = shelf.slots[0]
	var checkout := page.find_child("DisplayCheckout",true,false) as BaseButton
	if item.slot != 1 or item.code != CODE or item.price != price or item.budget != 180:
		flow._fail("wrong slot, card, price or buyer budget")
		return false
	if item.can_sell != affordable or not checkout or not checkout.is_visible_in_tree() or checkout.disabled == affordable:
		flow._fail("display price and customer budget disagree at "+str(price))
		return false
	return true

static func _holdings(flow: Node, dp: int, copies: int) -> bool:
	if flow.failed: return false
	var state: Dictionary = flow.app.current.store
	for row: Dictionary in state.rows:
		if row.mode == "buy" and row.code == CODE:
			if row.price == 180 and row.owned == copies and state.dp == dp: return true
			flow._fail("expected %d DP and %d copies, saw %d DP and %d copies" % [dp,copies,state.dp,row.owned])
			return false
	flow._fail("missing UR single "+str(CODE))
	return false
