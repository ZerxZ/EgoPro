extends RefCounted

## 在独立的新档逐户签约。只点客户端按钮，保留申请人轮换、扣款和存档开销。
static func run(flow: Node) -> void:
	for key in ["New","Menu","Skip","Cash_1000000","Continue","Menu","Skip","Choice_1","ConfirmDeck",
			"Menu","Skip","ExploreDistrict","Location_apartment","DistrictGo","ExpandFloor","ConfirmLease",
			"Floor_2","OpenVenues","Venue_venue_cafe","BuildVenue","ConfirmBuildVenue"]:
		await flow._press(key)
		if flow.failed: return
	await _sample(flow,"empty")
	for building in range(21):
		if building > 0:
			for key in ["OpenBuildings","BuildAnnex","ConfirmBuilding"]:
				await flow._press(key)
				if flow.failed: return
		var housing: Dictionary = flow.app.current._model.district.housing
		if housing.building != building or housing.occupied != 0:
			flow._fail("expected vacant building " + str(building))
			return
		for suite in housing.buildings[building].empty:
			if suite == 301: await flow._press("Floor_3")
			await _lease(flow,suite)
			if flow.failed: return
		if building % 5 == 0:
			print("FULL HOUSE / occupied ",flow.app.current._model.district.housing.accounts.size())

	await flow._page("city","30-full-house")
	if flow.failed: return
	var filled: Dictionary = flow.app.current._model.district.housing
	if filled.accounts.size() != 175 or filled.dp != 879520 or filled.venues.today != 198:
		flow._fail("incorrect occupancy, construction costs or capped shop income")
		return
	await flow._press("OpenBuildings")
	if flow.failed: return
	# 楼栋列表打开时定位到当前附楼，滚回顶部再点击主楼。
	var list := flow.app.current.find_child("BuildingsListScroll",true,false) as ScrollContainer
	if not list:
		flow._fail("missing building list")
		return
	list.scroll_vertical = 0
	await flow._settle()
	await flow._press("Building_0")
	await _measure_click(flow,"EnterBuilding")
	if flow.failed: return
	if flow.app.current._model.district.housing.building != 0:
		flow._fail("could not return to main building")
		return
	await _sample(flow,"full")
	for key in ["RentAccountsOpen","CloseAccounts","DistrictWait","DistrictWait"]:
		await flow._press(key)
		if flow.failed: return
	if flow.app.current._model.district.time != "18:00":
		flow._fail("expected evening after waiting two periods")
		return
	# 末时段的快进键打开睡前确认。
	await flow._press("DistrictWait")
	if flow.failed: return
	await _measure_click(flow,"Confirm")
	if flow.failed: return
	if flow.app.current._model.district.housing.day != 2:
		flow._fail("sleep confirmation did not advance to day 2")
		return
	for key in ["SandboxMenu","ReturnMain","ConfirmReturn",
			"Profiles","Slot_0","ExploreDistrict","Location_apartment","DistrictGo","OpenVenues"]:
		await flow._press(key)
		if flow.failed: return
	await flow._page("city","30-full-reload")
	if flow.failed: return
	var next: Dictionary = flow.app.current._model.district.housing
	if next.building != 0 or next.occupied != 15 or next.accounts.size() != 175 or next.day != 2 \
			or next.all_yesterday != 2665 or next.venues.yesterday != 198 or next.dp != 882383:
		flow._fail("full tenancy settlement or reload mismatch")
		return
	print("GAME FLOW OK / 21 buildings, 175 leases, rent 2665, venue 198, reloaded DP ",next.dp)
	flow.get_tree().quit(0)

## 只量点击到该帧绘制完成的墙钟耗时，排除 _press 后额外等待的稳定帧。
static func _measure_click(flow: Node, key: String) -> void:
	var started := Time.get_ticks_usec()
	RenderingServer.frame_post_draw.connect(func():
		print("FULL HOUSE / ",key," first_draw_us=",Time.get_ticks_usec()-started)
	,CONNECT_ONE_SHOT)
	await flow._press(key)

static func _lease(flow: Node, suite: int) -> void:
	await flow._press("Suite_"+str(suite))
	if flow.failed: return
	if not flow.app.current.find_child("Invite_local_*",true,false):
		await flow._press("LocalApplicants")
	var offer := flow.app.current.find_child("Invite_local_*",true,false) as BaseButton
	if not offer:
		flow._fail("missing local applicant for suite " + str(suite))
		return
	await flow._press(offer.name)
	await flow._press("ConfirmLease")
	if flow.failed: return
	var housing: Dictionary = flow.app.current._model.district.housing
	if housing.selected != suite or suite in housing.buildings[housing.building].empty:
		flow._fail("lease not committed for suite " + str(suite))

## 固定步长下用墙钟记录静止公寓页帧间隔，不以机器相关的绝对值判定成败。
static func _sample(flow: Node, label: String) -> void:
	var intervals := PackedInt64Array()
	var previous := Time.get_ticks_usec()
	for frame in range(120):
		await flow.get_tree().process_frame
		var now := Time.get_ticks_usec()
		intervals.append(now-previous)
		previous = now
	intervals.sort()
	print("FULL HOUSE / ",label," idle 120 frames median_us=",intervals[59]," p95_us=",intervals[113])
