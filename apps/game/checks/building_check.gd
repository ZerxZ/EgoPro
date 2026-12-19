extends RefCounted

## 两栋同号房和商铺在同一份沙盒档中运行。取消、确认、过夜和读档走实际按钮。
static func run(flow: Node) -> void:
	for key in ["New","Menu","Skip","Continue","Menu","Skip","Choice_1","ConfirmDeck","Menu","Skip",
			"ExploreDistrict","Location_apartment"]:
		await flow._press(key)
	if flow.failed: return
	if flow.app.current.find_child("OpenBuildings",true,false) or flow.app.current.find_child("OpenVenues",true,false):
		flow._fail("remote preview opened building controls")
		return
	for key in ["DistrictGo","Suite_204","Invite_shiori","ConfirmLease","OpenBuildings","BuildAnnex"]:
		await flow._press(key)
	if flow.failed: return
	var balance: int = flow.app.current._model.dp
	var revision: int = flow.app.revision
	await flow._page("city","30-annex")
	await flow._press("CancelBuilding")
	if flow.app.revision != revision or flow.get_tree().root.gui_get_focus_owner().name != "BuildAnnex":
		flow._fail("cancelled building changed save or lost focus")
		return
	for key in ["BuildAnnex","ConfirmBuilding","OpenBuildings"]:
		await flow._press(key)
	await flow._page("city","30-buildings")
	if flow.failed: return
	var housing: Dictionary = flow.app.current._model.district.housing
	if housing.building != 1 or housing.occupied != 0 or housing.capacity != 8 or housing.dp != balance-1200:
		flow._fail("annex construction, room count or cost mismatch")
		return
	for key in ["CloseBuildings","Suite_201","Invite_hayate","ConfirmLease","OpenVenues","Venue_venue_cafe","BuildVenue"]:
		await flow._press(key)
	if flow.failed: return
	revision = flow.app.revision
	await flow._press("CancelBuildVenue")
	if flow.app.revision != revision:
		flow._fail("cancelled venue still committed")
		return
	await flow._page("city","30-venues")
	for key in ["BuildVenue","ConfirmBuildVenue","OpenBuildings","Building_0","EnterBuilding",
			"Suite_204","OpenRelocation","TargetSuite_204","MoveAcross"]:
		await flow._press(key)
	if flow.failed: return
	await flow._page("city","30-relocate")
	if flow.failed: return
	var words: Dictionary = flow.app.current.words
	var origin := flow.app.current.find_child("RelocationTerms",true,false) as Label
	var destination := flow.app.current.find_child("RelocationDestination",true,false) as Label
	var annex: String = words["buildings_panel.badge_annex"].format({"id":1})
	if not origin or not destination or words["buildings_panel.badge_main"] not in origin.text \
			or annex not in destination.text or "204" not in origin.text or "204" not in destination.text:
		flow._fail("same-number relocation did not distinguish the source and destination")
		return
	revision = flow.app.revision
	await flow._press("CancelBuilding")
	if flow.app.revision != revision:
		flow._fail("cancelled relocation moved tenant")
		return
	for key in ["MoveAcross","ConfirmBuilding"]:
		await flow._press(key)
	if flow.failed: return
	housing = flow.app.current._model.district.housing
	if housing.building != 1 or housing.occupied != 2 or housing.selected != 204 or housing.venues.today != 24:
		flow._fail("relocation or customer count mismatch")
		return
	for key in ["Rest","Confirm","SandboxMenu","ReturnMain","ConfirmReturn","Profiles","Slot_0",
			"ExploreDistrict","Location_shop","DistrictGo","OpenVenues"]:
		await flow._press(key)
	await flow._page("city","30-venue-income")
	if flow.failed: return
	housing = flow.app.current._model.district.housing
	if housing.venues.yesterday != 24 or housing.all_yesterday != 30 or housing.dp != balance-1480+54:
		flow._fail("venue or rental income after reload")
		return
	print("GAME FLOW OK / buildings, same number relocation, venues and overnight income")
	flow.get_tree().quit(0)

static func neighbors(flow: Node) -> void:
	for key in ["New","Menu","Skip","Continue","Menu","Skip","Choice_1","ConfirmDeck","Menu","Skip",
			"ExploreDistrict","Location_apartment","DistrictGo","LocalApplicants"]:
		await flow._press(key)
	await flow._page("city","30-neighbors")
	if flow.failed: return
	var revision: int = flow.app.revision
	for key in ["Invite_local_01_bakery","CancelLease","LocalApplicants","LocalApplicants"]:
		await flow._press(key)
	if flow.failed: return
	if flow.app.revision != revision:
		flow._fail("preview of applications committed a lease")
		return
	for key in ["Invite_local_01_bakery","RentPresetFree","ConfirmLease"]:
		await flow._press(key)
	if flow.failed: return
	if not flow.app.current.find_child("ResumeRent",true,false).disabled:
		flow._fail("a working resident was available for negotiation")
		return
	await flow._press("DistrictWait")
	await flow._page("city","30-neighbor-return")
	if flow.failed: return
	for key in ["ResumeRent","ProposeResume","ConfirmLease","RentAccountsOpen","CloseAccounts","Rest","Confirm",
			"SandboxMenu","ReturnMain","ConfirmReturn","Profiles","Slot_0","ExploreDistrict","Location_apartment","DistrictGo"]:
		await flow._press(key)
	if flow.failed: return
	var housing: Dictionary = flow.app.current._model.district.housing
	if housing.yesterday != 15 or housing.occupied != 1 or housing.dp != 10015:
		flow._fail("ordinary tenant failed to return, sign or settle")
		return
	print("GAME FLOW OK / local tenancy, shift, renegotiation and reload")
	flow.get_tree().quit(0)

static func rent_desk(flow: Node) -> void:
	for key in ["New","Menu","Skip","Continue","Menu","Skip","Choice_1","ConfirmDeck","Menu","Skip",
			"ExploreDistrict","Location_apartment","DistrictGo","LocalApplicants","Invite_local_01_bakery"]:
		await flow._press(key)
		if flow.failed: return
	var price := flow.app.current.find_child("RentInput",true,false) as LineEdit
	if not price:
		flow._fail("missing rent editor")
		return
	var partial: bool = "30-rent-partial" in flow.shot_names
	price.text = "459" if partial else "385"
	price.text_changed.emit(price.text)
	for key in ["ConfirmLease","Rest","Confirm","ExploreDistrict","Location_apartment","DistrictGo",
			"EndLease","ConfirmLease","OpenBuildings","BuildAnnex","ConfirmBuilding","RentAccountsOpen"]:
		await flow._press(key)
		if flow.failed: return
	var collect := flow.app.current.find_child("CollectRent",true,false) as Button
	var accounts: Array = flow.app.current._model.district.housing.accounts
	if accounts.size() != 1 or accounts[0].here or (collect and not collect.disabled):
		flow._fail("former tenant should not be available at the annex")
		return
	for key in ["CloseAccounts","OpenBuildings","Building_0","EnterBuilding","RentAccountsOpen","CollectRent"]:
		await flow._press(key)
		if flow.failed: return
	await flow._page("city","30-rent-partial" if partial else "30-rent-desk")
	if flow.failed: return
	var book: Dictionary = flow.app.current._model.district.housing
	if book.occupied or book.arrears != (99 if partial else 25) or book.all_yesterday != 360:
		flow._fail("checkout changed prior receipts or erased unpaid rent")
		return
	await flow._press("ConfirmRentAccount")
	if flow.failed: return
	book = flow.app.current._model.district.housing
	if partial:
		if book.arrears != 25 or book.all_yesterday != 360 or book.dp != 9234:
			flow._fail("partial recovery must only take today's available 74 DP")
			return
		await flow._press("RentAccountsOpen")
		if flow.failed: return
		collect = flow.app.current.find_child("CollectRent",true,false) as Button
		if book.accounts.size() != 1 or book.accounts[0].payable or (collect and not collect.disabled):
			flow._fail("a former tenant with no remaining funds could be charged twice")
			return
		await flow.capture_frame("30-rent-empty")
		for key in ["CloseAccounts","Rest","Confirm","ExploreDistrict","Location_apartment",
				"DistrictGo","RentAccountsOpen","CollectRent","ConfirmRentAccount"]:
			await flow._press(key)
			if flow.failed: return
		book = flow.app.current._model.district.housing
		if book.arrears or book.all_yesterday or book.dp != 9259:
			flow._fail("the remaining 25 DP should clear after the next morning's payment")
			return
		print("GAME FLOW OK / main desk paid 74 of 99 DP, blocked repeat and cleared 25 DP next day")
		flow.get_tree().quit(0)
		return
	if book.arrears or book.all_yesterday != 360 or book.dp != 9185:
		flow._fail("incorrect collection at main building after checkout")
		return
	print("GAME FLOW OK / former tenant paid outstanding 25 DP only at the main desk")
	flow.get_tree().quit(0)

static func expiry(flow: Node) -> void:
	for key in ["New","Menu","Skip","Continue","Menu","Skip","Choice_1","ConfirmDeck","Menu","Skip",
			"ExploreDistrict","Location_apartment","DistrictGo","Invite_shiori","ConfirmLease",
			"Suite_205","Invite_hayate","ConfirmLease","OpenBuildings","BuildAnnex","ConfirmBuilding",
			"Suite_201","Invite_tushan_qingzhi","ConfirmLease","Suite_205","Invite_tushan_feiying","ConfirmLease"]:
		await flow._press(key)
		if flow.failed: return
	await preload("housing_check.gd")._rest_nights(flow,6)
	if flow.failed: return
	var housing: Dictionary = flow.app.current._model.district.housing
	if housing.all_expiring != 4 or housing.expiring != 2 or housing.buildings[1].expiring != 2:
		flow._fail("lease reminders mixed all buildings with the active building")
		return
	await flow._press("Action_Bed")
	await flow._page("rest","30-expiry")
	if flow.failed: return
	if flow.get_tree().root.gui_get_focus_owner() != flow.app.current.find_child("Back",true,false):
		flow._fail("sleep confirmation restored a previous night's confirm button")
		return
	var notice := flow.app.current.find_child("LeaseExpiry",true,false) as Label
	var words: Dictionary = flow.app.current.words
	var annex: String = words["buildings_panel.badge_annex"].format({"id":1})
	if not notice or not "4" in notice.text or "205" in notice.text or "{" in notice.text \
			or words["buildings_panel.badge_main"] not in notice.text or annex not in notice.text:
		flow._fail("multiple lease expiries missing or shown as a long room list")
		return
	print("GAME FLOW OK / four leases expiring across two buildings")
	flow.get_tree().quit(0)
