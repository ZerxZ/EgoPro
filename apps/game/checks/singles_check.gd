extends RefCounted

const CODE := 90000305
const ITEM := "SingleItem_90000305"

static func run(flow: Node) -> void:
	for key in ["New","Skip","Continue","Skip","Choice_1","ConfirmDeck","Advance","Advance","Advance","CardShop","StoreSingles"]:
		await flow._press(key)
	await flow._page("singles","28-singles")
	if flow.failed: return
	var page: Control = flow.app.current
	var shelf: Dictionary = page.store.shelf
	if shelf.day != 1 or not shelf.slots.is_empty() or shelf.sold or shelf.revenue:
		flow._fail("expected an empty first-day display")
		return
	for index in range(1,4):
		var slot := page.find_child("DisplaySlot_"+str(index),true,false) as BaseButton
		if not slot or not slot.is_visible_in_tree() or slot.disabled:
			flow._fail("missing empty display slot "+str(index))
			return
	await _counter(flow)
	if flow.failed: return
	await _display(flow)
	if flow.failed: return
	if flow.app.current != page:
		flow._fail("a counter transaction replaced the singles page")
		return
	print("SINGLES OK / two purchased, one bought back / display +180 / 420 DP")
	print("GAME FLOW OK / single-card shop")
	flow.get_tree().quit(0)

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
	if not _holdings(flow,600,0): return
	for key in [ITEM,"SingleMore","SingleOrder","SingleCancel"]:
		await flow._press(key)
	if not _holdings(flow,600,0): return
	for key in ["SingleOrder","SingleConfirm"]:
		await flow._press(key)
	if not _holdings(flow,240,2): return
	for key in ["SingleSell",ITEM,"SingleOrder","SingleConfirm"]:
		await flow._press(key)
	if not _holdings(flow,244,1): return
	for key in ["SingleBuyback",ITEM,"SingleOrder","SingleConfirm"]:
		await flow._press(key)
	if not _holdings(flow,240,2): return
	for row: Dictionary in page.store.rows:
		if row.mode == "buyback" and row.code == CODE:
			flow._fail("a spent buyback ticket remained available")
			return

static func _display(flow: Node) -> void:
	for key in ["SingleDisplay","DisplaySlot_1",ITEM,"SingleOrder","DisplayPremium"]:
		await flow._press(key)
	if flow.failed: return
	var page: Control = flow.app.current
	if not _listing(flow,207,false): return
	if page._window._guest.texture != page._window.Serious:
		flow._fail("over-budget quote did not reach the customer")
		return
	await flow.capture_frame("28-haggle")
	await flow._press("DisplayMarket")
	await flow._page("singles","28-display")
	if not _listing(flow,180,true): return
	if not page._window._guest.material or not page._window._guest.texture.resource_path.ends_with("/happy.face.png"):
		flow._fail("customer expression did not follow the accepted quote")
		return
	for key in ["DisplayCheckout","SingleCancel"]:
		await flow._press(key)
	if not _listing(flow,180,true): return
	await flow._press("DisplayCheckout")
	await flow._page("singles","28-sale")
	if flow.failed: return
	if page.store.dp != 240 or page.store.shelf.revenue or page.store.shelf.sold:
		flow._fail("checkout collected before confirmation")
		return
	await flow._press("SingleConfirm")
	if not _holdings(flow,420,1): return
	if page._window._guest.texture != page._window.Smile or page._window._guest.material != null:
		flow._fail("customer did not react to confirmed payment")
		return
	var shelf: Dictionary = page.store.shelf
	if not shelf.slots.is_empty() or shelf.sold != 1 or shelf.revenue != 180:
		flow._fail("checkout did not clear the sold card and record one sale")

static func _listing(flow: Node, price: int, affordable: bool) -> bool:
	if flow.failed: return false
	var page: Control = flow.app.current
	var shelf: Dictionary = page.store.shelf
	if page.store.dp != 240 or shelf.slots.size() != 1 or shelf.revenue or shelf.sold:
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
