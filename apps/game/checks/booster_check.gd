extends RefCounted

static func run(flow) -> void:
	var app = flow.app
	var heard: Array[StringName] = []
	var record := func(cue: StringName, _db: float, _pitch: float): heard.append(cue)
	GameSfx.sounded.connect(record)
	var wide: bool = flow.get_window().size.x == 1440
	await flow._press("CardShop")
	await flow._press("Pack_starter_pack")
	await flow._page("booster","28-shop" if flow.get_window().size.x <= 1440 else "")
	if flow.failed: return
	var original: Dictionary = app.current._store
	await flow._press("PackList")
	await flow._page("booster","28-odds" if wide else "")
	await flow._press("Stock_0")
	await flow._press("CloseCardZoom")
	await flow._press("Back")
	await flow._press("BuyPack")
	await flow._page("booster")
	await flow._press("Back")
	await flow._page("booster")
	if flow.failed: return
	if app.current._store.dp != original.dp:
		flow._fail("cancelled quote charged DP")
		return
	await flow._press("BuyPack")
	await flow._page("booster")
	await flow._press("StorePack")
	await flow._page("booster")
	if flow.failed: return
	var saved: Dictionary = app.current._store
	if saved.dp != original.dp-original.price or saved.sealed_count != original.sealed_count+1:
		flow._fail("sealed purchase")
		return
	await flow._press("Unseal")
	await flow._page("booster")
	await flow._press("OpenPack")
	await flow._page("reveal")
	if flow.failed: return
	await flow.get_tree().create_timer(1.6).timeout
	if not app.current._reading.visible or app.current._receipt.paid != 0:
		flow._fail("unseal must show one card without a second charge")
		return
	await flow._page("reveal","28-open" if wide else "")
	await flow._press("NextCard")
	if app.current._index != 1: flow._fail("next did not turn a card")
	await flow._press("PreviousCard")
	await flow._press("ShowAll")
	await flow._page("reveal","28-all" if flow.get_window().size.x <= 1440 else "")
	await flow._press("ToggleSummary")
	if flow.failed: return
	if not app.current._grouped: flow._fail("missing consolidated receipt")
	await flow._press("Pull_0")
	await flow._press("Back")
	await flow._press("ReplayPack")
	await flow._press("ShowAll")
	await flow._press("Back")
	await flow._page("booster")
	await flow._press("Receipt")
	await flow._page("reveal")
	GameSfx.sounded.disconnect(record)
	if flow.failed: return
	if heard.count(&"purchase")!=1 or not heard.has(&"pack") or not (heard.has(&"rare") or heard.has(&"reveal")):
		flow._fail("expected one payment, an unseal and a visible reveal")
		return
	if not app.current._gallery.visible: flow._fail("receipt did not reopen at summary")
	await flow._press("Back")
	await flow._page("booster")
	if flow.failed: return
	var after: Dictionary = app.current._store
	if after.dp != saved.dp or after.total != original["size"] or after.sealed_count != original.sealed_count:
		flow._fail("receipt replay mutated inventory")
		return
	await flow._press("Inventory")
	await flow._page("booster","28-inventory" if wide else "")
	await flow._press("Stock_0")
	await flow._press("CloseCardZoom")
	await flow._press("Back")
	await flow._press("Back")
	await flow._press("Back")
	await flow._page("challenge")
	if flow.failed: return
	await flow._press("PersonalRoute")
	await flow._press("StoryEditor")
	await flow._page("workshop","29-editor" if not wide else "")
	if flow.failed: return
	await flow._press("StoryStock")
	await flow._page("workshop","29-owned" if not wide else "")
	if flow.failed: return
	for key in ["StockBack","Back","LoanRoute"]:
		await flow._press(key)
	await flow._page("challenge")
	if not flow.failed: print("PACK OK / ",after.total," cards / ",after.dp," DP")
