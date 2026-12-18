extends RefCounted

## 只在隔离档中经过正式界面。支付、购货、调拨各保留一笔，读档后核对。
static func run(flow: Node) -> void:
	for key in ["New","Menu","Skip","Cash_100000"]:
		await flow._press(key)
	if flow.failed: return
	var form: Control = flow.app.current
	form.find_child("ShopName",true,false).text = "落潮牌屋"
	form.find_child("ApartmentName",true,false).text = "听海公寓"
	await flow._page("registration","30-sign")
	for key in ["Continue","Menu","Skip","Choice_1","ConfirmDeck","Menu","Skip"]:
		await flow._press(key)
	await flow._page("city")
	if flow.failed: return
	var state: Dictionary = flow.app.current._model
	if state.dp != 100000 or state.estate.debt != 200000000 or state.text["district.shop"] != "落潮牌屋":
		flow._fail("wrong registration")
		return
	for key in ["SandboxMenu","ManageEstate","EstatePay_fees","EstateMax","EstateReview","EstateCancel"]:
		await flow._press(key)
	if flow.failed: return
	if flow.app.current._model.dp != state.dp:
		flow._fail("review paid a bill without confirmation")
		return
	var shop: LineEdit = flow.app.current.find_child("ShopName",true,false)
	shop.text = "潮汐牌社"
	shop.text_changed.emit(shop.text)
	for key in ["EstateSave","EstatePay_fees","EstateMax","EstateReview","EstateReview"]:
		await flow._press(key)
	await flow._page("city","30-estate")
	if flow.failed: return
	state = flow.app.current._model
	if state.dp != 97000 or state.estate.debt != 199997000 or state.estate.fees or state.text["district.shop"] != "潮汐牌社":
		flow._fail("rename or debt posted incorrectly")
		return
	for key in ["EstateClose","Move_entry","OpenBasement"]:
		await flow._press(key)
	await flow._page("city","30-basement")
	for key in ["BasementParking","BasementWarehouse","BasementBuy","WarehouseItem_pack_starter_pack","Warehouse_buy","WarehousePlus","WarehouseConfirm"]:
		await flow._press(key)
	if flow.failed: return
	var row := _pack(flow)
	var paid: int = flow.app.current._model.dp
	if row.stored != 2 or paid != 97000-2*row.cost:
		flow._fail("wrong order quantity or cost")
		return
	for key in ["WarehouseTab_stored","Warehouse_list","WarehouseConfirm"]:
		await flow._press(key)
	await flow._page("city","30-warehouse")
	if flow.failed: return
	for key in ["BasementBack","BasementBack","SandboxMenu","ReturnMain","ConfirmReturn","Profiles","Slot_0",
			"ExploreDistrict","Location_shop","DistrictGo","OpenBasement"]:
		await flow._press(key)
	await flow._page("city")
	if flow.failed: return
	row = _pack(flow)
	state = flow.app.current._model
	if row.stored != 1 or row.shelf != 1 or state.dp != paid or state.estate.fees != 0 or state.text["district.apartment"] != "听海公寓":
		flow._fail("lost assets after resume")
		return
	for key in ["BasementBack","DistrictGo","StoreRetail"]:
		await flow._press(key)
	await flow._page("retail","30-direct")
	await flow._press("OpenBasement")
	await flow._page("retail","30-purchase")
	for key in ["WarehouseItem_pack_starter_pack","Warehouse_buy","WarehouseCancel","BasementBack","BasementBack"]:
		await flow._press(key)
	await flow._page("retail")
	if flow.failed: return
	print("GAME FLOW OK / estate, contract, B1, shelf, reload, shop")
	flow.get_tree().quit(0)

static func _pack(flow: Node) -> Dictionary:
	for item: Dictionary in flow.app.current._model.warehouse.items:
		if item.id == "pack:starter_pack": return item
	return {}
