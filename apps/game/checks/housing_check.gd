extends RefCounted

## 真实点击签约、调租、免租、恢复收费与退租。预览和取消都不应写入角色档。
static func run(flow: Node) -> void:
	for key in ["New","Menu","Skip","Continue","Menu","Skip","Choice_1","ConfirmDeck","Menu","Skip"]:
		await flow._press(key)
	await flow._page("city")
	await flow._press("ExploreDistrict")
	await flow._press("Location_apartment")
	if flow.failed: return
	if _find(flow,"Invite_shiori") or _find(flow,"DefaultRent"):
		flow._fail("lease controls were available in remote preview")
		return
	await flow._press("DistrictGo")
	await flow._page("city","30-housing")
	if flow.failed: return
	if "30-accounts" in flow.shot_names:
		await _accounts(flow)
		return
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
	for key in ["SandboxMenu","ReturnMain","ConfirmReturn","Profiles","Slot_0","Meet_shiori"]:
		await flow._press(key)
	await flow._page("dialogue")
	await _read(flow)
	await flow._page("city")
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
	if "30-free-rent" in flow.shot_names:
		await _free_rent(flow)
		if flow.failed: return
	print("GAME FLOW OK / housing preview, cancel, resume, appointment and checkout")
	flow.get_tree().quit(0)

static func _accounts(flow: Node) -> void:
	await flow._press("Invite_shiori")
	var rent := _find(flow,"RentInput") as LineEdit
	if not rent:
		flow._fail("expected the nightly price editor")
		return
	rent.text = "2000"
	rent.text_changed.emit(rent.text)
	for key in ["ConfirmLease","Suite_202","Invite_hayate","RentPresetFree","ConfirmLease"]:
		await flow._press(key)
	await _rest_nights(flow,1)
	for key in ["ExploreDistrict","Location_apartment","DistrictGo","RentAccountsOpen"]:
		await flow._press(key)
	if flow.failed: return
	var book: Dictionary = flow.app.current._district.district.housing
	if book.collected != 1200 or book.arrears != 800 or book.accounts.size() != 2 or not book.accounts.any(
		func(item): return item.id == "shiori" and item.payable == 60):
		flow._fail("rent incorrectly used the following morning's income")
		return
	await flow.capture_frame("30-accounts")
	var revision: int = flow.app.revision
	for key in ["CollectRent","Account_hayate"]:
		await flow._press(key)
	if _find(flow,"ConfirmRentAccount") or _find(flow,"WaiveRent"):
		flow._fail("switching tenants retained another resident's offer")
		return
	for key in ["Account_shiori","WaiveRent","CancelRentAccount","CollectRent"]:
		await flow._press(key)
	if flow.failed: return
	if flow.app.revision != revision or flow.get_viewport().gui_get_focus_owner() != _find(flow,"CancelRentAccount"):
		flow._fail("unsafe rent confirmation or cancelled write")
		return
	await flow.capture_frame("30-settle")
	await flow._press("ConfirmRentAccount")
	if flow.failed: return
	book = flow.app.current._district.district.housing
	if book.arrears != 740 or book.collected != 1260 or book.yesterday != 1200:
		flow._fail("recovery should not rewrite last night's receipt")
		return
	for key in ["EndLease","ConfirmLease","RentAccountsOpen","CloseAccounts"]:
		await flow._press(key)
	await _rest_nights(flow,1)
	for key in ["ExploreDistrict","DistrictWait","Location_shop"]:
		await flow._press(key)
	if flow.failed: return
	if _find(flow,"RentOffer_shiori"):
		flow._fail("district preview should not expose a settlement")
		return
	await flow._press("DistrictGo")
	if flow.failed: return
	await flow.capture_frame("30-rent-visit")
	for key in ["RentOffer_shiori","CollectRent","ConfirmRentAccount"]:
		await flow._press(key)
	if flow.failed: return
	book = flow.app.current._district.district.housing
	if book.arrears != 680 or book.collected != 1320 or _find(flow,"RentOffer_shiori"):
		flow._fail("departed tenant should only offer available funds")
		return
	for key in ["Location_apartment","DistrictGo","RentAccountsOpen","WaiveRent","ConfirmRentAccount"]:
		await flow._press(key)
	if flow.failed: return
	book = flow.app.current._district.district.housing
	if book.arrears != 0 or book.collected != 1320 or book.accounts.size() != 1 or book.accounts[0].id != "hayate":
		flow._fail("forgiveness after departure changed cash or left a stale debt")
		return
	print("GAME FLOW OK / housing accounts, partial recovery, checkout and waiver")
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
	await _rest_nights(flow,5)
	if flow.failed: return
	await flow._page("city","30-statement")
	await flow._press("ExploreDistrict")
	await flow._press("Location_apartment")
	if flow.failed: return
	if flow.app.current._district.district.place != "home" or _find(flow,"EndLease"):
		flow._fail("apartment preview should not travel to the apartment")
		return
	await flow._press("DistrictGo")
	await flow._press("Suite_208")
	await flow._page("city","30-rent")
	if flow.failed: return
	book = flow.app.current._district.district.housing
	if book.collected != 150 or book.expiring != 2 or book.receipts.size() != 2:
		flow._fail("expected two paid leases on day six")
		return
	for key in ["RenewLease","CancelLease","RenewLease","ConfirmLease","Rest","Confirm","Action_Bed"]:
		await flow._press(key)
	await flow._page("rest","30-last")
	for key in ["Confirm","ExploreDistrict","Location_apartment","DistrictGo"]:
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

static func _free_rent(flow: Node) -> void:
	var base_collected: int = flow.app.current._district.district.housing.collected
	# 调整整栋默认租金 15 -> 20，不改写已有历史。
	for key in ["DefaultRent","RentUp5","ConfirmLease"]:
		await flow._press(key)
	if flow.failed: return
	var book: Dictionary = flow.app.current._district.district.housing
	if book.default_rent != 20:
		flow._fail("default rent did not update to 20")
		return
	# 202 按默认 20 DP 邀请林飒；先预约涨租 25（不立即生效），再立即减租至 15。
	for key in ["Suite_202","Invite_hayate","ConfirmLease","AdjustRent","RentUp5","ConfirmLease"]:
		await flow._press(key)
	if flow.failed: return
	book = flow.app.current._district.district.housing
	var r202: Dictionary = _room(book,202)
	if r202.rent != 20 or r202.next_rent != 25 or book.tonight != 20:
		flow._fail("rent hike should defer until renewal")
		return
	for key in ["AdjustRent","RentDown5","RentDown5","ConfirmLease"]:
		await flow._press(key)
	if flow.failed: return
	book = flow.app.current._district.district.housing
	r202 = _room(book,202)
	if r202.rent != 15 or r202.next_rent != 0 or book.tonight != 15:
		flow._fail("rent reduction should apply immediately")
		return
	# 204 以长期免租邀请白栞并换至 208，免租状态随换房保留。
	for key in ["Suite_204","Invite_shiori","RentPresetFree","ConfirmLease","Move_208","ConfirmLease"]:
		await flow._press(key)
	if flow.failed: return
	book = flow.app.current._district.district.housing
	var r208: Dictionary = _room(book,208)
	if not r208.free or r208.rent != 0 or r208.end != 0 or book.free_count != 1:
		flow._fail("free lease or move did not preserve free-rent terms")
		return
	# 确保在 14:00（白栞在店外出）时无法恢复收费。
	if flow.app.current._district.district.time == "09:00":
		await flow._press("DistrictWait")
	await flow._press("Suite_208")
	if flow.failed: return
	var resume_away := _find(flow,"ResumeRent") as Button
	if not resume_away or not resume_away.disabled:
		flow._fail("resume rent should be disabled when tenant is away")
		return
	# 连续七晚：林飒 202 到期腾房（实收 105），白栞 208 免租留住且无到期催办。
	await _rest_nights(flow,7)
	for key in ["ExploreDistrict","Location_apartment","DistrictGo"]:
		await flow._press(key)
	await flow._page("city","30-free-rent")
	if flow.failed: return
	book = flow.app.current._district.district.housing
	r208 = _room(book,208)
	if book.occupied != 1 or book.tonight != 0 or book.expiring != 0 or book.free_count != 1 or book.collected != base_collected + 105 or not r208.free:
		flow._fail("free tenant should remain without expiring after seven nights")
		return
	# 当面两步协商恢复收费：先试放弃协商（继续免租），再确认新租约 18 DP。
	var revision: int = flow.app.revision
	for key in ["ResumeRent","ProposeResume","CancelLease"]:
		await flow._press(key)
		if key == "ProposeResume": await flow.capture_frame("30-negotiate")
	if flow.failed: return
	if flow.app.revision != revision or not _room(flow.app.current._district.district.housing,208).free:
		flow._fail("declined resume negotiation should keep tenant free")
		return
	for key in ["ResumeRent","RentDown1","RentDown1","ProposeResume","ReviseResume","ProposeResume"]:
		await flow._press(key)
	if flow.failed: return
	var summary := _find(flow,"LeaseSummary") as Label
	var reply := _find(flow,"LeaseReply") as Label
	if not summary or not reply or not summary.text.contains("18") or not summary.text.contains(str(book.day + r208.nights)) or not reply.text.contains("18"):
		flow._fail("displayed terms must match the new price and expiry")
		return
	await flow._press("ConfirmLease")
	if flow.failed: return
	book = flow.app.current._district.district.housing
	r208 = _room(book,208)
	if r208.free or r208.rent != 18 or book.tonight != 18 or book.collected != base_collected + 105:
		flow._fail("resumed rent did not apply without backbilling")
		return
	for key in ["SandboxMenu","ReturnMain","ConfirmReturn","Profiles","Slot_0"]:
		await flow._press(key)
	if flow.failed: return
	book = flow.app.current._district.district.housing
	if book.tonight != 18 or _room(book,208).rent != 18:
		flow._fail("resumed lease did not survive profile reload")

static func _rest_nights(flow: Node, nights: int) -> void:
	for i in nights:
		if flow.failed: return
		await flow._press("Rest" if i == 0 else "Action_Bed")
		await flow._press("Confirm")

static func _read(flow: Node) -> void:
	for step in 12:
		if flow.failed or flow.app.screen != "dialogue": return
		await flow._press("Advance")
	flow._fail("housing conversation did not finish")

static func _room(book: Dictionary, suite: int) -> Dictionary:
	for room: Dictionary in book.rooms:
		if room.suite == suite: return room
	return {}

static func _find(flow: Node, id: String) -> Node:
	return flow.app.current.find_child(id,true,false)
