extends RefCounted

## 真实点击签约与退租。预览和两次取消都不应写入角色档。
static func run(flow: Node) -> void:
	for key in ["New","Skip","Continue","Skip","Choice_1","ConfirmDeck","Advance","Advance","Advance"]:
		await flow._press(key)
	await flow._page("city")
	await flow._press("ExploreDistrict")
	await flow._press("Location_apartment")
	if flow.failed: return
	if _find(flow,"Invite_shiori"):
		flow._fail("an invitation was available in remote preview")
		return
	await flow._press("DistrictGo")
	await flow._page("city","30-housing")
	if flow.failed: return
	var revision: int = flow.app.revision
	await flow._press("Invite_hayate")
	await flow._press("CancelLease")
	if flow.app.revision != revision or not _find(flow,"Invite_shiori"):
		flow._fail("cancelled invitation changed the apartment")
		return
	await flow._press("Invite_shiori")
	await flow._press("ConfirmLease")
	await flow._page("city","30-tenant")
	if flow.failed: return
	revision = flow.app.revision
	await flow._press("EndLease")
	await flow._press("CancelLease")
	if flow.app.revision != revision or not _find(flow,"Meet_shiori"):
		flow._fail("cancelled checkout changed the tenant")
		return
	for key in ["CloseDistrict","Back","Profiles","Slot_0","ExploreDistrict","Meet_shiori"]:
		await flow._press(key)
	await flow._page("dialogue")
	for i in 3: await flow._press("Advance")
	await flow._page("city")
	await flow._press("ExploreDistrict")
	await flow._press("DistrictWait")
	if flow.failed: return
	if _find(flow,"Meet_shiori") or not _find(flow,"EndLease"):
		flow._fail("public appointment should take priority without ending the lease")
		return
	var tenant: Dictionary = flow.app.current._district.district.housing.residents.filter(
		func(p): return p.id == "shiori")[0]
	if tenant.place != "shop" or tenant.time != "09:00":
		flow._fail("expected a shop visit and a morning return")
		return
	await flow.capture_frame("30-away")
	if "30-rent" in flow.shot_names:
		await _collect(flow)
		if flow.failed: return
	await flow._press("EndLease")
	await flow._press("ConfirmLease")
	if flow.failed: return
	if not _find(flow,"Invite_shiori") or _find(flow,"EndLease"):
		flow._fail("room not vacant after checkout")
		return
	print("GAME FLOW OK / housing preview, cancel, resume, appointment and checkout")
	flow.get_tree().quit(0)

static func _collect(flow: Node) -> void:
	for key in ["Move_208","CancelLease","Move_208","ConfirmLease","Suite_202","Invite_hayate","ConfirmLease"]:
		await flow._press(key)
	if flow.failed: return
	var book: Dictionary = flow.app.current._district.district.housing
	if book.occupied != 2 or book.tonight != 30 or book.selected != 202 or not book.rooms.any(
		func(room): return room.suite == 208 and room.tenant == "shiori"):
		flow._fail("moving and signing did not preserve the two room assignments")
		return
	await flow._press("CloseDistrict")
	for i in 5:
		await flow._press("Rest")
		await flow._press("Confirm")
	await flow._page("city","30-statement")
	await flow._press("RentStatement")
	if flow.failed: return
	if flow.app.current._district.district.place != "home" or _find(flow,"EndLease"):
		flow._fail("rent statement should only preview, not travel to the apartment")
		return
	await flow._press("DistrictGo")
	await flow._press("Suite_208")
	await flow._page("city","30-rent")
	if flow.failed: return
	book = flow.app.current._district.district.housing
	if book.collected != 150 or book.expiring != 2 or book.receipts.size() != 2:
		flow._fail("expected two paid leases on day six")
		return
	for key in ["RenewLease","CancelLease","RenewLease","ConfirmLease","CloseDistrict","Rest","Confirm","Rest"]:
		await flow._press(key)
	await flow._page("rest","30-last")
	for key in ["Confirm","RentStatement","DistrictGo"]:
		await flow._press(key)
	await flow._page("city","30-checkout")
	if flow.failed: return
	var panel := _find(flow,"ApartmentPanel") as ScrollContainer
	var scroll := panel.get_v_scroll_bar()
	if scroll.visible and scroll.max_value > scroll.page + 1 and (panel.size.x >= 1130 or panel.size.y >= 1090):
		flow._fail("checkout receipt or move buttons clipped: %s / %s" % [scroll.page,scroll.max_value])
		return
	book = flow.app.current._district.district.housing
	if book.collected != 210 or book.tonight != 15 or book.yesterday != 30 or book.selected != 208 or not book.receipts.any(
		func(row): return row.suite == 202 and row.expired):
		flow._fail("checkout or renewal applied to the wrong lease")

static func _find(flow: Node, id: String) -> Node:
	return flow.app.current.find_child(id,true,false)
