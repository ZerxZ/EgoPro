extends RefCounted

## 验证多人同时求购、切换与放弃、跨日保留未成交需求、真实到货提醒及确认交货。
static func run(flow: Node) -> void:
	for key in ["New","Menu","Skip","Continue","Menu","Skip","Choice_1","ConfirmDeck","Menu","Skip",
			"ExploreDistrict","Location_shop","DistrictGo"]:
		await flow._press(key)
	await flow._page("city")
	if flow.failed: return
	if "30-reserved" in flow.shot_names:
		await _draft_reservation(flow)
		return
	if not flow.app.current.find_child("Ask_harbor_collector",true,false) or not flow.app.current.find_child("Ask_tushan_qingzhi",true,false):
		flow._fail("expected both morning shop customers to offer inquiries")
		return

	# 同时记录两位在店顾客的需求，验证切换与放弃均不扣款。
	await flow._press("Ask_harbor_collector")
	await flow._page("singles")
	if flow.failed: return
	var page: Control = flow.app.current
	var start_dp: int = page.store.dp
	for key in ["InquiryAction","InquiryTab_tushan_qingzhi","InquiryAction"]:
		await flow._press(key)
	if flow.failed: return
	if page.store.arrivals.recorded != 2 or page.store.arrivals.arrived != 0 or page.store.dp != start_dp:
		flow._fail("recording two inquiries should keep DP unchanged and report zero arrivals")
		return

	# 放弃其中一条后再重新记下，关闭返回店面，确认未预扣款。
	for key in ["InquiryTab_harbor_collector","InquiryAbandon"]:
		await flow._press(key)
	if flow.failed: return
	if page.store.arrivals.recorded != 1 or page.store.dp != start_dp:
		flow._fail("abandoning one inquiry did not remove it cleanly")
		return
	for key in ["InquiryTab_harbor_collector","InquiryAction","CloseInquiry"]:
		await flow._press(key)
	await flow._page("city")
	if flow.failed: return
	if not flow.app.current.find_child("ShopArrivals",true,false):
		flow._fail("shop floor should show recorded inquiry entry")
		return

	# 跨日休息后回到卡店，验证两条未成交需求均已跨日保留。
	for key in ["Rest","Confirm","ExploreDistrict","Location_shop","DistrictGo","ShopArrivals"]:
		await flow._press(key)
	await flow._page("singles")
	if flow.failed: return
	page = flow.app.current
	var qingzhi := _find_inquiry(page.store,"tushan_qingzhi")
	if qingzhi.is_empty() or not qingzhi.get("carried_over",false) or qingzhi.get("arrived",false):
		flow._fail("carried-over inquiry state incorrect on day 2")
		return

	# 真实进货并上架清芷求购的卡，触发真实到货提醒并截取 30-arrival。
	for key in ["InquiryTab_tushan_qingzhi","InquiryAction","SingleOrder","SingleConfirm"]:
		await flow._press(key)
	if flow.failed: return
	if page.store.arrivals.arrived != 1:
		flow._fail("buying the requested card should trigger a real arrival notification")
		return
	for key in ["OpenInquiry","InquiryAction","DisplaySubmit","OpenInquiry"]:
		await flow._press(key)
	if flow.failed: return
	qingzhi = _find_inquiry(page.store,"tushan_qingzhi")
	if not qingzhi.get("arrived",false) or not qingzhi.get("ready",false):
		flow._fail("listed cross-day card did not enter ready-to-deliver state")
		return
	await flow.capture_frame("30-arrival")

	# 定位到展柜，先取消再确认交付，验证仅完成清芷的需求而保留另一位顾客。
	for key in ["InquiryAction","DisplayBuyer_Counter","DisplayCheckout"]:
		await flow._press(key)
	if flow.failed: return
	if not page.store.has("pending") or not page.store.pending.buyer.is_empty():
		flow._fail("ordinary counter unexpectedly charged the named customer")
		return
	await flow.capture_frame("30-counter")
	for key in ["SingleCancel","DisplayBuyer_tushan_qingzhi","DisplayCheckout"]:
		await flow._press(key)
	if flow.failed: return
	if not page.store.has("pending") or page.store.pending.buyer_id != "tushan_qingzhi":
		flow._fail("switching back did not quote the selected buyer")
		return
	await flow._press("SingleCancel")
	qingzhi = _find_inquiry(page.store,"tushan_qingzhi")
	if qingzhi.get("fulfilled",false):
		flow._fail("cancelling checkout should not fulfill inquiry")
		return
	for key in ["DisplayCheckout","SingleConfirm"]:
		await flow._press(key)
	if flow.failed: return
	qingzhi = _find_inquiry(page.store,"tushan_qingzhi")
	var collector := _find_inquiry(page.store,"harbor_collector")
	if not qingzhi.get("fulfilled",false) or not collector.get("recorded",false) or collector.get("fulfilled",false):
		flow._fail("delivering to one customer corrupted the other customer's inquiry")
		return

	print("ARRIVAL OK / multi-inquiry / cross-day / real arrival / deliver")
	print("GAME FLOW OK / inquiry arrival")
	flow.get_tree().quit(0)

static func _draft_reservation(flow: Node) -> void:
	for key in ["Ask_tushan_qingzhi","InquiryAction","InquiryAction","SingleOrder","SingleConfirm"]:
		await flow._press(key)
	if flow.failed: return
	var store: Dictionary = flow.app.current.store
	var code: int = _find_inquiry(store,"tushan_qingzhi").code
	if store.arrivals.arrived != 1:
		flow._fail("the new single should be available before editing")
		return
	await flow._press("Back")
	for reserved in [true,false]:
		for key in ["Location_street","DistrictGo","DistrictGo","PersonalRoute","StoryEditor"]:
			await flow._press(key)
		await flow._page("workshop")
		if flow.failed: return
		var editor: Control = flow.app.current
		if reserved: editor._submit("add",code,"side")
		else: editor._submit("remove",code,"side",str(editor.draft.side.rfind(code)))
		await flow._settle()
		for key in ["Back","Back","Location_shop","DistrictGo"]:
			await flow._press(key)
		await flow._page("city","30-reserved" if reserved else "30-restored")
		if flow.failed: return
		var expected := 0 if reserved else 1
		var summary: Dictionary = flow.app.current._model.district.arrivals
		await flow._press("ShopArrivals")
		await flow._page("singles")
		if flow.failed: return
		var inside: Dictionary = flow.app.current.store
		if summary.arrived != expected or inside.arrivals.arrived != expected or inside.dp != store.dp:
			flow._fail("arrival badge ignored the draft or changed cash")
			return
		await flow._press("CloseInquiry")
	print("GAME FLOW OK / inquiry / unsaved side reservation and release")
	flow.get_tree().quit(0)

static func _find_inquiry(store: Dictionary, id: String) -> Dictionary:
	for entry: Dictionary in store.get("inquiries",[]):
		if str(entry.get("id","")) == id: return entry
	return {}
