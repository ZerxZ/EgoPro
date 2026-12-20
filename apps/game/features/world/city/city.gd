extends "res://generated/egogui/page.gd"

const MapView := preload("district.tscn")
const Residence := preload("residence.gd")
const SandboxMenu := preload("res://generated/egogui/sandbox_menu.gd")
var _estate := preload("estate_overlay.gd").new()
var _menu: SandboxMenu
var _model: Dictionary
var _district: Control
var _residence: Control
var _legacy_home: Button
var _shop: Button
var _identity: PanelContainer
var _agenda: PanelContainer
var _return_focus: Control
var _invites := preload("invite_flow.gd").new()

func setup(model: Dictionary) -> void:
	mount(model)
	_model = model
	if not model.has("district"):
		_setup_local()
		return
	_invites.setup(canvas,model)
	_invites.intent.connect(intent.emit)
	if model.district.place == "home" and not model.get("open_district",false):
		_open_home()
	else:
		_open_district()
		if model.get("return_guest",""): _resume_guest(model.return_guest)
	_estate.chosen.connect(intent.emit)
	if model.has("warehouse") or model.has("estate_reply"):
		_estate.show(canvas,model)
	if model.get("invite_reply",false): _invites.show(model.get("invite_actor",""))
	if model.get("family_reply",false): _invites.messages("family",true)
	elif model.get("family_return",false): _invites.messages("deck")
	if model.has("journal"):
		var stage: Control = _residence if _residence else _district
		if stage.journal: stage.journal.present(model.journal)

func _open_home(unit := {}, host := {}) -> void:
	_residence = Residence.new()
	canvas.add_child(_residence)
	_residence.intent.connect(_invites.forward)
	_residence.invite_requested.connect(_invites.show)
	_residence.browse.connect(_open_district)
	_residence.dismiss.connect(_leave_residence)
	_residence.setup(_model,unit,host)

func _leave_residence() -> void:
	if not _district:
		_open_menu()
		return
	_residence.hide()
	_residence.queue_free()
	_residence = null
	_district.show()
	if is_instance_valid(_return_focus): _return_focus.grab_focus()

func _open_district() -> void:
	if _residence:
		_residence.hide()
		_residence.queue_free()
		_residence = null
	_district = MapView.instantiate()
	canvas.add_child(_district)
	_district.intent.connect(_invites.forward)
	_district.invite_requested.connect(_invites.show)
	_district.dismiss.connect(_leave_district)
	_district.menu_requested.connect(_open_menu)
	_district.inspect.connect(_inspect)
	_district.setup(_model,_model.get("preview_place",""))

func _inspect(unit: Dictionary, host: Dictionary, source: BaseButton) -> void:
	_return_focus = source
	_district.hide()
	_open_home(unit,host)

func _leave_district() -> void:
	if _model.district.place != "home":
		_open_menu()
		return
	_district.hide()
	_district.queue_free()
	_district = null
	_open_home()

# 对话可能推进时段，须按新一帧的租约和在场人重新核对。
func _resume_guest(id: String) -> void:
	var district: Dictionary = _model.district
	if district.place != "apartment": return
	for unit: Dictionary in district.housing.rooms:
		if unit.suite != district.housing.selected or unit.tenant != id: continue
		var source := _district.find_child("Inspect_"+str(unit.suite),true,false) as Button
		if not source: return
		for place: Dictionary in district.places:
			if place.id != "apartment": continue
			for person: Dictionary in place.people:
				if person.id == id:
					_inspect(unit,person,source)
					return

func panorama() -> bool:
	return _residence != null and _residence.panorama()

func district_preview() -> String:
	return _district.preview_place() if _district and not _residence else ""

func rest_picture() -> Texture2D:
	if not _model.has("district"): return null
	var district: Dictionary = _model.district
	if district.place == "home":
		return preload("room_view.gd").picture(district.home.room,district.home.designs.get(district.home.room,{}))
	for place: Dictionary in district.places:
		if place.id == district.place: return load(place.background)
	return null

func previous_home() -> Dictionary:
	return _model.district.home if _model.has("district") and _model.district.place=="home" else {}

func meeting_origin() -> Dictionary:
	if not _district: return {}
	var panel := _district.find_child("ApartmentPanel",true,false)
	return {"suite":panel.selected_suite if panel else 0,"guest":_residence.guest() if _residence else ""}

func _open_menu() -> void:
	if _menu: return
	_menu = SandboxMenu.new()
	canvas.add_child(_menu)
	_menu.dismissed.connect(func(): _menu = null)
	_menu.confirmed.connect(func(): intent.emit("back",{}))
	_menu.assets_requested.connect(_estate.show.bind(canvas,_model))
	_menu.setup(_model)

func _unhandled_key_input(event: InputEvent) -> void:
	if not is_visible_in_tree() or not (event is InputEventKey and event.pressed and not event.echo and event.keycode == KEY_Y):
		return
	var source := find_child("StarLink",true,false) as Button
	var focused := get_viewport().gui_get_focus_owner()
	if not source or not source.is_visible_in_tree() or source.get_focus_mode_with_override() == Control.FOCUS_NONE:
		return
	if _menu or focused is LineEdit or focused is TextEdit: return
	if event.ctrl_pressed or event.meta_pressed or event.alt_pressed: return
	get_viewport().set_input_as_handled()
	_invites.messages()

func close_modal() -> bool:
	if _estate.cancel() or _invites.close(): return true
	if _menu:
		_menu.dismiss()
		return true
	if _residence:
		if _residence.close_activity(): return true
		if _residence.journal and _residence.journal.close(): return true
		_leave_residence()
	elif _district:
		if _district.close_lease() or _district.journal.close() or _district.close_preview(): return true
		_leave_district()
	else:
		_open_menu()
	return true

func refresh(model: Dictionary) -> void:
	var stage: Control = _residence if _residence else _district
	if stage and stage.journal and model.has("journal"):
		stage.journal.present(model.journal)

func refresh_story_cards(model: Dictionary) -> void:
	if not _model.has("district"): _identity.refresh_story_cards(model)

# 没有居民日程的独立内容包仍可使用它们自己的活动及卡组。
func _setup_local() -> void:
	_identity = preload("passport.tscn").instantiate()
	_agenda = preload("agenda.tscn").instantiate()
	canvas.add_child(_identity)
	canvas.add_child(_agenda)
	_legacy_home = SandboxMenu.trigger(words["city.menu"],_open_menu)
	canvas.add_child(_legacy_home)
	if _model.has("pack_name"):
		_shop = action(canvas,"CardShop","booster.shop","shop",true)
		Skylight.line_icon(_shop,preload("res://generated/starcity/art/icons/store.svg"),27)
		if _model.sealed_count > 0: _shop.text = words["booster.entry"].format(_model)
	for child in [_identity,_agenda]:
		child.intent.connect(intent.emit)
		child.setup(_model)
	adapt()

func adapt() -> void:
	if not _legacy_home: return
	var sheet := canvas.size
	var center := sheet/2
	_legacy_home.position = Vector2(sheet.x-36-_legacy_home.get_combined_minimum_size().x,22)
	if _shop: _shop.position = Vector2(36,22)
	if tall:
		var top := maxf(120,center.y-609)
		_identity.size = Vector2(770,610)
		_identity.position = Vector2(center.x-385,top)
		_agenda.size = Vector2(770,610)
		_agenda.position = Vector2(center.x-385,_identity.position.y+_identity.size.y+22)
	else:
		var y := center.y-276
		_identity.size = Vector2(508,650)
		_agenda.size = Vector2(645,650)
		_identity.position = Vector2(center.x-620,y)
		_agenda.position = Vector2(center.x-26,y)
