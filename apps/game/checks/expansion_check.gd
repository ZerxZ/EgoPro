extends RefCounted

## 独立实机检查：扩建 3F 房源、空房付费装修（含取消、布景与收益变化）、清芷/绯樱入住换房与重载。
static func run(flow: Node) -> void:
	for key in ["New","Menu","Skip","Continue","Menu","Skip","Choice_1","ConfirmDeck","Menu","Skip"]:
		await flow._press(key)
	await flow._page("city")
	await flow._press("ExploreDistrict")
	await flow._press("Location_apartment")
	if flow.failed: return
	if _find(flow,"ExpandFloor") or _find(flow,"RenovateSuite"):
		flow._fail("expansion or renovation controls were available in remote preview")
		return
	await flow._press("DistrictGo")
	await flow._page("city")
	if flow.failed: return

	# 先在 2F 签约白栞，确认后续扩建与装修不动已有租约。
	await flow._press("Invite_shiori")
	await flow._press("ConfirmLease")
	if flow.failed: return
	var start_dp: int = flow.app.current._model.dp
	var revision: int = flow.app.revision

	# 预览扩建费用与房源范围后取消，不得扣款或开放 3F。
	await flow._press("ExpandFloor")
	var scope := _find(flow,"ExpandScope") as Label
	var cost_lbl := _find(flow,"ExpandCost") as Label
	if not scope or not cost_lbl or not scope.text.contains("301") or not cost_lbl.text.contains("1200"):
		flow._fail("expansion dialog did not clearly state price and new floor scope")
		return
	await flow._press("CancelLease")
	if flow.failed: return
	if flow.app.revision != revision or flow.app.current._model.dp != start_dp or _find(flow,"Floor_3"):
		flow._fail("cancelled expansion altered dp or unlocked 3F")
		return

	# 正式扩建 3F，自动定位 301 并保持 204 既有租约不变。
	await flow._press("ExpandFloor")
	await flow._press("ConfirmLease")
	if flow.failed: return
	var book: Dictionary = flow.app.current._district.district.housing
	if flow.app.current._model.dp != start_dp - 1200 or book.unlocked_floor != 3 or book.capacity != 15 or book.selected != 301:
		flow._fail("third floor expansion did not apply expected cost or capacity")
		return
	if _room(book,204).rent != 15 or _room(book,204).tenant != "shiori":
		flow._fail("expanding 3F modified an existing 2F lease")
		return
	if not _find(flow,"Floor_2") or not _find(flow,"Floor_3"):
		flow._fail("floor switcher tabs missing after expansion")
		return

	# 在空房 301 预览装修布景与价格，取消不得扣费。
	var scenery := _find(flow,"SuiteScenery") as TextureRect
	if not scenery or str(scenery.get_meta("style","")) != "":
		flow._fail("unrenovated 301 should start with default scenery")
		return
	revision = flow.app.revision
	await flow._press("RenovateSuite")
	await flow._press("Style_stars")
	var effect := _find(flow,"RenovateEffect") as Label
	var rcost := _find(flow,"RenovateCost") as Label
	if not effect or not rcost or not effect.text.contains("36") or not rcost.text.contains("600"):
		flow._fail("renovation preview did not show exact cost and rent increase")
		return
	await flow._press("CancelLease")
	if flow.failed: return
	if flow.app.revision != revision or flow.app.current._model.dp != start_dp - 1200:
		flow._fail("cancelled renovation deducted dp or incremented revision")
		return

	# 正式将 301 装修为暖木书房（180 DP，默认租金 20 -> 25 DP / 晚）。
	await flow._press("RenovateSuite")
	await flow._press("Style_wood")
	await flow._press("ConfirmLease")
	await flow._page("city","30-expansion")
	if flow.failed: return
	book = flow.app.current._district.district.housing
	var r301: Dictionary = _room(book,301)
	scenery = _find(flow,"SuiteScenery") as TextureRect
	if flow.app.current._model.dp != start_dp - 1380 or r301.style != "wood" or r301.bonus != 5 or r301.rent != 25:
		flow._fail("wood renovation did not apply expected cost or rent bonus")
		return
	if not scenery or str(scenery.get_meta("style","")) != "wood":
		flow._fail("suite scenery preview did not update after renovation")
		return
	if _room(book,204).rent != 15:
		flow._fail("renovating 301 changed existing lease on 204")
		return

	# 邀请成年住民涂山绯樱入住已装修的 301（自动按 25 DP/晚签约，且已入住后不可再装修）。
	await flow._press("Invite_tushan_feiying")
	await flow._press("ConfirmLease")
	if flow.failed: return
	book = flow.app.current._district.district.housing
	r301 = _room(book,301)
	if r301.tenant != "tushan_feiying" or r301.rent != 25 or _find(flow,"RenovateSuite") or not _find(flow,"Meet_tushan_feiying"):
		flow._fail("feiying did not move into renovated 301 with bonus rent and immediate presence")
		return

	# 入户查看 301 拜访绯樱后返回公寓。
	await flow._press("Inspect_301")
	if flow.failed: return
	if not _find(flow,"Talk_tushan_feiying"):
		flow._fail("visiting 301 did not show feiying inside the suite")
		return
	await flow._press("Back")
	if flow.failed: return

	# 邀请涂山清芷入住 302（20 DP/晚），再跨楼层换房到 205（保持 20 DP/晚）。
	for key in ["Suite_302","Invite_tushan_qingzhi","ConfirmLease","Move_205","ConfirmLease"]:
		await flow._press(key)
	if flow.failed: return
	book = flow.app.current._district.district.housing
	if _room(book,205).tenant != "tushan_qingzhi" or _room(book,205).rent != 20 or book.tonight != 60:
		flow._fail("qingzhi lease or cross-floor move did not keep expected rent terms")
		return

	# 过夜结算实收 15 + 25 + 20 = 60 DP，回主界面重载后核对楼层、装修、租约与余额。
	for key in ["Rest","Confirm","SandboxMenu","ReturnMain","ConfirmReturn","Profiles","Slot_0",
			"ExploreDistrict","Location_apartment","DistrictGo"]:
		await flow._press(key)
	if flow.failed: return
	book = flow.app.current._district.district.housing
	if book.unlocked_floor != 3 or book.capacity != 15 or book.collected != 60 or book.yesterday != 60:
		flow._fail("expansion or overnight renovated rent did not survive reload")
		return
	if _room(book,301).style != "wood" or _room(book,301).tenant != "tushan_feiying" or _room(book,205).tenant != "tushan_qingzhi":
		flow._fail("renovated finish or resident leases lost after reload")
		return
	if flow.app.current._model.dp != start_dp - 1380 + 60:
		flow._fail("final dp mismatch after expansion, renovation and overnight rent")
		return
	print("GAME FLOW OK / apartment expansion, renovation, new applicants and reload")
	flow.get_tree().quit(0)

static func _room(book: Dictionary, suite: int) -> Dictionary:
	for room: Dictionary in book.rooms:
		if room.suite == suite: return room
	return {}

static func _find(flow: Node, id: String) -> Node:
	return flow.app.current.find_child(id,true,false)
