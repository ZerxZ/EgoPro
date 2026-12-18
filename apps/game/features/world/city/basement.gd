extends Control

## B1 占用当前页面的安全画布。切换取景、盘点和开单都不推进世界时钟。
signal closed
signal chosen(action: String, payload: Dictionary)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Stage := preload("res://generated/starcity/art/scenes/basement.webp")
const Catalog := preload("basement_catalog.gd")
const Bill := preload("basement_bill.gd")
const Tools := preload("city_tools.gd")
const BOX := preload("res://generated/starcity/art/icons/package.svg")
const CART := preload("res://generated/starcity/art/icons/cart.svg")
const ROAD := preload("res://generated/starcity/art/icons/raceway.svg")
const BACK := preload("res://generated/starcity/art/icons/return_route.svg")

var _words: Dictionary
var _store: Dictionary
var _cash: int
var _room := TextureRect.new()
var _shade := ColorRect.new()
var _frame := Control.new()
var _aisle := VBoxContainer.new()
var _parking := false
var _camera: Tween
var _catalog: Catalog
var _bill: Bill
var _source: Control
var _title: Label
var _foot: HBoxContainer
var _exit: Button
var _hotspots: Array[Control] = []

func setup(model: Dictionary) -> void:
	name = "Basement"
	_words = model.text
	_store = model.warehouse
	_cash = model.dp
	clip_contents = true
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	mouse_filter = MOUSE_FILTER_STOP
	_room.texture = Stage
	_room.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_room.mouse_filter = MOUSE_FILTER_IGNORE
	add_child(_room)
	_shade.color = Color(Palette.night(), 0.62)
	_shade.mouse_filter = MOUSE_FILTER_IGNORE
	_shade.hide()
	add_child(_shade)
	_shade.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	add_child(_frame)
	_frame.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	# 热区位于顶栏和行动栏之后，防止按下按钮时穿透到场景。
	_hotspots.append(_hotspot("Shelves", "manage", _open.bind({"tab":"stored"})))
	_hotspots.append(_hotspot("Bay", "parking", _visit.bind(true)))
	var inset := Skylight.pad(_frame,32,25)
	inset.mouse_filter = MOUSE_FILTER_IGNORE
	inset.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	inset.add_child(_aisle)
	_aisle.mouse_filter = MOUSE_FILTER_IGNORE
	_aisle.add_theme_constant_override("separation",19)
	_build_top()
	resized.connect(_fit)
	var restore: Dictionary = model.get("basement_restore", {})
	if restore.get("tab","") in ["buy","stored","personal","shelf"]:
		_open(restore)
	else:
		_visit(restore.get("tab","") == "parking", false)
	_fit()

func _hotspot(id: String, key: String, target: Callable) -> Button:
	var area := Button.new()
	area.name = id
	area.flat = true
	area.focus_mode = FOCUS_NONE
	area.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	area.accessibility_name = _t(key)
	area.tooltip_text = area.accessibility_name
	for state in ["normal","hover","pressed"]:
		area.add_theme_stylebox_override(state,StyleBoxEmpty.new())
	area.pressed.connect(target)
	_frame.add_child(area)
	return area

func _build_top() -> void:
	var row := Skylight.row(_aisle,16)
	_exit = Tools.secondary("BasementBack",_words["common.back"],BACK,_back)
	row.add_child(_exit)
	var info := _glass(row)
	var title_line := Skylight.row(Skylight.pad(info,18,5),16)
	title_line.add_child(Skylight.label(_t("floor"),26,Palette.glow()))
	_title = Skylight.label("",24,Color.WHITE)
	title_line.add_child(_title)
	var space := Control.new()
	Skylight.fill(space)
	row.add_child(space)
	var wallet := _glass(row)
	var figures := Skylight.row(Skylight.pad(wallet,20,5),25)
	figures.add_child(Skylight.label(_t("capacity").format(_store),21,Palette.glow()))
	figures.add_child(Skylight.label(_t("money").format({"amount":_cash}),25,Palette.gold()))

func _glass(parent: Control) -> PanelContainer:
	var panel := PanelContainer.new()
	var bg := Skylight.panel(Color(Palette.night(),.88),10)
	bg.border_width_top = 2
	bg.border_color = Palette.primary()
	panel.add_theme_stylebox_override("panel",bg)
	parent.add_child(panel)
	return panel

func _clear_body() -> void:
	while _aisle.get_child_count() > 1:
		var old := _aisle.get_child(1)
		_aisle.remove_child(old)
		old.queue_free()
	_catalog = null

func _visit(bay: bool, animate := true) -> void:
	var leaving := _catalog != null
	_clear_body()
	_parking = bay
	_title.text = _t("parking" if bay else "hall")
	_shade.hide()
	for area in _hotspots: area.visible = not bay
	var center := Control.new()
	center.mouse_filter = MOUSE_FILTER_IGNORE
	Skylight.fill(center,true)
	_aisle.add_child(center)
	_foot = Skylight.row(_aisle,18)
	var info := _glass(_foot)
	var note := Skylight.column(Skylight.pad(info,23,15),4)
	var headline := _t("empty_bay") if bay else _t("storage").format(_store)
	note.add_child(Skylight.label(headline,27,Color.WHITE))
	note.add_child(Skylight.label(_t("parking_note" if bay else "storage_note"),20,Palette.glow()))
	var gap := Control.new()
	Skylight.fill(gap)
	_foot.add_child(gap)
	var focus: Button
	if bay:
		focus = _door("BasementWarehouse","warehouse",BOX,_visit.bind(false),true)
	else:
		focus = _door("BasementStock","manage",BOX,_open.bind({"tab":"stored"}),true)
		_door("BasementBuy","purchase",CART,_open.bind({"tab":"buy"}))
		_door("BasementParking","parking",ROAD,_visit.bind(true))
	if leaving: focus = _exit
	focus.call_deferred("grab_focus")
	_frame_room(animate)

func _door(id: String, key: String, icon: Texture2D, callback: Callable, primary := false) -> Button:
	var item := Skylight.button(_t(key),primary)
	item.name = id
	item.custom_minimum_size = Vector2(188,70)
	item.size_flags_vertical = SIZE_SHRINK_CENTER
	Skylight.line_icon(item,icon,30)
	_foot.add_child(item)
	item.pressed.connect(callback)
	return item

func _fit() -> void:
	if _hotspots.is_empty() or size.x < 1: return
	_frame_room(false)

func _frame_room(animate: bool) -> void:
	if _camera: _camera.kill()
	var pixels := Stage.get_size()
	var zoom := maxf(size.x/pixels.x, size.y/pixels.y)
	var bounds := pixels*zoom*(1.57 if _parking else 1.0)
	var aim := Vector2(.705,.615) if _parking else Vector2(.5,.5)
	var origin := (size*.5-bounds*aim).clamp(size-bounds,Vector2.ZERO)
	if animate and not get_tree().root.get_meta("reduce_motion",false):
		_camera = create_tween().set_parallel().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		_camera.tween_property(_room,"size",bounds,.36)
		_camera.tween_property(_room,"position",origin,.36)
	else:
		_room.size = bounds
		_room.position = origin
	if not _parking:
		_hotspots[0].position = origin + bounds*Vector2(.0,.13)
		_hotspots[0].size = bounds*Vector2(.255,.76)
		_hotspots[1].position = origin + bounds*Vector2(.49,.39)
		_hotspots[1].size = bounds*Vector2(.46,.48)

func _open(state: Dictionary) -> void:
	_clear_body()
	_shade.show()
	for area in _hotspots: area.hide()
	_title.text = _t("desk")
	_catalog = Catalog.new()
	Skylight.fill(_catalog,true)
	_aisle.add_child(_catalog)
	_catalog.order.connect(_quote)
	_catalog.setup(_words,_store,state)

func _quote(action: String, item: Dictionary) -> void:
	if _bill: return
	_source = get_viewport().gui_get_focus_owner()
	_frame.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_DISABLED
	_frame.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	_bill = Bill.new()
	add_child(_bill)
	_bill.dismiss.connect(_close_bill)
	_bill.accept.connect(_submit.bind(action))
	_bill.setup(_words,_cash,_store,action,item)

func _submit(count: int, action: String) -> void:
	var data := _catalog.bookmark()
	data.count = count
	if action == "warehouse_expand":
		data.selected = data.id
		data.id = ""
	_close_bill()
	chosen.emit(action,data)

func _close_bill() -> void:
	_bill.hide()
	_bill.queue_free()
	_bill = null
	_frame.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_INHERITED
	_frame.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_INHERITED
	if is_instance_valid(_source): _source.grab_focus()

func _back() -> void:
	if not cancel(): closed.emit()

func cancel() -> bool:
	if _bill: _close_bill()
	elif _catalog: _visit(false)
	elif _parking: _visit(false)
	else: return false
	return true

func _t(key: String) -> String:
	return _words["basement."+key]
