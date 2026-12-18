extends RefCounted

static func run(flow: Node) -> void:
	var app: Node = flow.app
	for key in ["New","Menu","Skip","Continue","Menu","Skip","Choice_1","ConfirmDeck","Menu","Skip",
			"ExploreDistrict","Location_shop","DistrictGo","DistrictGo"]:
		await flow._press(key)
	await flow._page("booster","28-catalog")
	if flow.failed: return
	await _large_directory(flow,app.current._directory)
	if flow.failed: return
	await flow._press("StoreDecks")
	await flow._page("booster","28-decks")
	await flow._press("Box_ego_resonance")
	await flow._page("retail")
	if flow.failed: return
	if not app.current._store.personal or app.current._store.id != "ego_resonance":
		flow._fail("starter shop did not open featured product")
		return
	await flow._press("Back")
	await flow._press("StorePacks")
	var search: LineEdit = app.current.find_child("PackSearch",true,false)
	search.text = "90000305 astral_pack"
	search.text_changed.emit(search.text)
	await flow._settle()
	if app.current._directory._filtered.size()!=1:
		flow._fail("card code and pack name search")
		return
	await flow._press("Pack_astral_pack")
	await flow._page("booster","28-theme")
	if flow.failed: return
	if app.current._store.id != "astral_pack" or app.current._store.price != 120 or app.current._store.size != 4:
		flow._fail("theme pack selection")
		return
	for key in ["BuyPack","StorePack","PackPrev"]:
		await flow._press(key)
	if flow.failed: return
	var after_pack := 10_000 - 120
	if app.current._store.dp != after_pack or app.current._store.can_unseal:
		flow._fail("sealed theme pack must not fund another pack")
		return
	for key in ["PackDirectory","PackStock","Pack_astral_pack","Unseal","OpenPack"]:
		await flow._press(key)
	await flow._page("reveal")
	if flow.failed: return
	if app.current._receipt.paid or app.current._receipt.total != 4 or app.current._receipt.pulls[-1].rarity == "N":
		flow._fail("theme pack guarantee or duplicate charge")
		return
	for key in ["ShowAll","Back","Retail","PersonalBoxes","Contents","Card_0","CloseCardZoom","Back","BuyBox","CancelTrade","Back","Back","Back","Location_street","DistrictGo","DistrictGo","PersonalRoute","StoryEditor"]:
		await flow._press(key)
	await flow._page("workshop")
	if flow.failed: return
	var editor: Control = app.current
	var planned := 0
	var product: Dictionary
	var pack := ""
	for card: Dictionary in editor.cards.values():
		if card.owned or card.limit < 1: continue
		var boxes: Array = card.sources.filter(func(s): return s.kind=="box" and s.id=="astral_mecha")
		var packs: Array = card.sources.filter(func(s): return s.kind=="pack")
		if boxes.is_empty() or packs.is_empty(): continue
		planned = card.id
		product = boxes.front()
		pack = packs.back().id
		break
	if not planned:
		flow._fail("no missing card has both a box and a booster")
		return
	editor._submit("add",planned,"side")
	var pool: Control = editor.get_node("%Pool")
	pool.search.text = "9000"
	pool.apply_filters({"type":"monster"})
	await flow._press("ToggleList")
	await flow._press("Sort")
	pool.scroll.scroll_vertical = 177
	if editor.draft.shortage != 1 or not editor._save.disabled:
		flow._fail("missing copy did not block draft")
		return
	var source: String = "Source_box_"+product.id+"_"+str(planned)
	await flow._press("StoryStock")
	await flow._page("workshop","28-source")
	await flow._press("Source_single_%d_%d" % [planned,planned])
	await flow._page("singles")
	if flow.failed: return
	if app.current.store.target != planned or app.current._directory._selected != str(planned):
		flow._fail("the personal deck did not lead to the missing single")
		return
	for key in ["SingleOrder","SingleCancel","Back"]:
		await flow._press(key)
	await flow._page("workshop")
	if flow.failed or not _restored(flow,planned): return
	await flow._press("StoryStock")
	await flow._press("Source_pack_"+pack+"_"+str(planned))
	await flow._page("booster")
	if flow.failed: return
	if app.current._store.id != pack or app.current._store.dp != after_pack:
		flow._fail("wrong booster from shortage list or cancelled box charged")
		return
	await flow._press("Back")
	await flow._page("workshop")
	if flow.failed or not _restored(flow,planned): return
	for key in ["StoryStock",source]:
		await flow._press(key)
	await flow._page("retail","28-boxes")
	if flow.failed: return
	if not app.current._store.personal or app.current._store.id != product.id:
		flow._fail("wrong personal product from shortage list")
		return
	for key in ["BuyBox","ConfirmTrade","OpenBox","CancelTrade","Back"]:
		await flow._press(key)
	await flow._page("workshop")
	if flow.failed: return
	if not _restored(flow,planned): return
	if app.current.draft.shortage != 1 or not app.current.draft.side.has(planned):
		flow._fail("sealed or cancelled box changed draft")
		return
	for key in ["StoryStock",source,"OpenBox","ConfirmTrade"]:
		await flow._press(key)
	await flow._page("retail","28-unbox")
	if flow.failed: return
	var result: Dictionary = app.current._store
	if result.done.cards != 44 or result.quantity or result.dp != after_pack-product.price:
		flow._fail("unboxing did not consume exactly one personal box")
		return
	await flow._press("Back")
	await flow._page("workshop")
	if flow.failed: return
	editor = app.current
	if not _restored(flow,planned): return
	if editor.draft.shortage or not editor.draft.ready or not editor.draft.side.has(planned) or not editor._pulls.has(planned):
		flow._fail("unboxed cards or draft not restored")
		return
	for key in ["Save","Back","CardShop","StoreInventory"]:
		await flow._press(key)
	await flow._page("booster","28-collection")
	if flow.failed: return
	if app.current._store.total != 48 or app.current._store.has_receipt:
		flow._fail("loose cards or cross-product receipt leak")
		return
	for key in ["Back","Pack_astral_pack","Receipt"]:
		await flow._press(key)
	await flow._page("reveal")
	if flow.failed: return
	if not app.current._receipt.replay or app.current._receipt.total != 4:
		flow._fail("another product overwrote the last booster receipt")
		return
	await _catalog(flow)
	if flow.failed: return
	if app.screen == "retail":
		await _checkout(flow)
	if flow.failed: return
	print("COLLECTION OK / 4 random + 44 fixed / draft saved / test funds / second shelf")
	print("GAME FLOW OK / shop collection")
	flow.get_tree().quit(0)

static func _catalog(flow: Node) -> void:
	var app: Node = flow.app
	await flow._press("Back")
	if app.current._store.has("grant"):
		for key in ["TestFunds","CancelFunds","TestFunds"]:
			await flow._press(key)
		await flow._page("booster","28-funds")
		await flow._press("ConfirmFunds")
		if flow.failed: return
		var after_grant := 10_000 - 120 - 380 + 999_999
		if app.current._store.dp != after_grant:
			flow._fail("debug grant or cancellation incorrect")
			return
		await flow._press("BuyBatch")
		await flow._page("booster")
		if flow.failed: return
		if app.current._quantity.count != 10:
			flow._fail("ten-pack shortcut did not select ten")
			return
		await flow._press("Back")
		if app.current._store.dp != after_grant:
			flow._fail("cancelled ten-pack quote charged DP")
			return
	else: return
	for key in ["Back","StoreRetail","RetailNext","SKU_ego_resonance"]:
		await flow._press(key)
	await flow._page("retail","28-more")
	if flow.failed: return
	if app.current._store.id != "ego_resonance" or app.current.catalog_state().page != 1:
		flow._fail("selecting a later product reset the page")
		return
	var query: LineEdit = app.current.find_child("RetailSearch",true,false)
	query.text = "先锋"
	query.text_changed.emit(query.text)
	await flow._settle()
	for key in ["SKU_vanguard_leon","Restock","ConfirmTrade","RetailStock"]:
		await flow._press(key)
	if flow.failed: return
	if app.current.catalog_state().query != "先锋" or app.current._store.quantity != 1 or app.current._store.revenue:
		flow._fail("retail query, stock or income invalid")
		return
	await flow._press("PersonalBoxes")
	if flow.failed: return
	if not app.current.find_child("RetailReset",true,false).is_visible_in_tree():
		flow._fail("retail stock leaked to personal inventory")
		return
	await flow._press("RetailReset")
	await flow._page("retail")

static func _checkout(flow: Node) -> void:
	var app: Node = flow.app
	await flow._press("Back")
	await flow._page("booster")
	if flow.failed: return
	var before: int = app.current._store.dp
	for key in ["Add_Pack_starter_pack","Add_Pack_astral_pack","StoreDecks","Add_Box_astral_mecha","Cart",
			"CartTen_astral_pack","CartPlus_astral_mecha","CartToggle_starter_pack"]:
		await flow._press(key)
	if flow.failed: return
	var input: LineEdit = app.current.find_child("CartCount_astral_pack",true,false)
	if input.text != "11":
		flow._fail("ten more packs not reflected")
		return
	input.grab_focus()
	input.text = "999"
	input.text_changed.emit(input.text)
	input.text_submitted.emit(input.text)
	await flow._page("booster","28-cart")
	if flow.failed: return
	var cart: Dictionary = app.current._store.cart
	if cart.total != 120640 or cart.selected != 1001 or cart.count != 1002:
		flow._fail("cart did not merge selected pack and box lines")
		return
	for key in ["CartQuote","CartCancel","CartQuote"]:
		await flow._press(key)
	await flow._page("booster","28-order")
	if flow.failed: return
	if app.current._store.dp != before or app.current._store.cart.phase != "confirm":
		flow._fail("cart preview wrote to the profile")
		return
	await flow._press("CartPay")
	await flow._page("booster","28-paid")
	if flow.failed: return
	var store: Dictionary = app.current._store
	if store.dp != before-120640 or store.cart.phase != "paid" or store.total != 48 or store.products[1].quantity != 999 or store.boxes[0].quantity != 2:
		flow._fail("cart payment did not leave the order sealed")
		return
	for key in ["CartDone","Cart","CartRemove_starter_pack","Back"]:
		await flow._press(key)
	await flow._page("booster")
	if not flow.failed and (app.current._store.cart.count != 0 or app.current._store.dp != before-120640):
		flow._fail("unchecked item was not left in the cart")
	if not flow.failed: print("CART OK / 999 packs + 2 boxes / 120640 DP / 1 unchecked")

# 只在视图内扩展条目，验证滚动窗口。交易与截图都使用正式商品。
static func _large_directory(flow: Node, directory: Control) -> void:
	var original: Array = directory._store.products
	var sample := []
	for i in 300:
		var row: Dictionary = original[i%original.size()].duplicate()
		row.id = "fixture_"+str(i)
		sample.append(row)
	directory._store.products = sample
	directory._filter(0)
	await flow._settle()
	directory._scroll.scroll_vertical = 999999
	await flow._settle()
	if not directory._cells.has(299) or directory._cells.size() > 25 or directory._cells.has(0):
		flow._fail("catalog did not recycle thumbnails on scroll")
		return
	directory._store.products = original
	directory._filter(0)
	await flow._settle()

static func _restored(flow: Node, planned: int) -> bool:
	var editor: Control = flow.app.current
	var pool: Control = editor.get_node("%Pool")
	if editor._code != planned or editor._zone != "side" or editor._index != 0:
		flow._fail("selected draft slot lost")
		return false
	if pool.search.text != "9000" or pool.filters.get("type") != "monster" or pool._sort != 1 or not pool._list_mode or pool.scroll.scroll_vertical != 177:
		flow._fail("pool filter or scroll lost on return: "+str(pool.bookmark()))
		return false
	return true
