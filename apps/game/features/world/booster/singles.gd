extends "res://generated/egogui/page.gd"

const Palette := preload("res://generated/egogui/palette.gd")
const Style := preload("counter_style.gd")
const WindowDisplay := preload("shop_window.gd")
const Catalog := preload("single_catalog.gd")
const Bill := preload("single_bill.gd")
const Zoom := preload("res://generated/egogui/cards/card_zoom.gd")

var store: Dictionary
var _mode := ""
var _window := WindowDisplay.new()
var _body := Control.new()
var _header := PanelContainer.new()
var _shop: Label
var _day: Label
var _funds: Label
var _tabs: Dictionary
var _directory: Catalog
var _last: Control
var _bill: Bill
var _zoom: Zoom
var _toast: Label
var _fade: Tween

func setup(model: Dictionary) -> void:
	mount(model)
	canvas.oversampling_with_scale = CanvasItem.OVERSAMPLING_WITH_SCALE_ENABLED
	store = model.store
	canvas.add_child(_body)
	_body.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_body.add_child(_window)
	_window.setup(words)
	_window.browse.connect(_switch)
	_window.request.connect(_rack_action)
	_window.inspect.connect(_inspect)
	_build_header()
	_toast = Skylight.label("",23,Palette.on_gold())
	var bg := Skylight.panel(Palette.gold(),10)
	bg.set_content_margin_all(15)
	_toast.add_theme_stylebox_override("normal",bg)
	_toast.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_toast.hide()
	canvas.add_child(_toast)
	adapt()
	_switch("buy" if store.target else "display")

func _build_header() -> void:
	_body.add_child(_header)
	_header.add_theme_stylebox_override("panel",Style.glass(0.97))
	var strip := Skylight.row(Skylight.pad(_header,14,10),14)
	Style.button(strip,"Back",words["common.back"],_back)
	_shop = Skylight.label(words["counter.title"],30,Color.WHITE)
	strip.add_child(_shop)
	_day = Skylight.label(words["counter.day"].format(store.shelf),20,Palette.glow())
	strip.add_child(_day)
	var nav := Skylight.row(strip,8)
	Skylight.fill(nav)
	nav.alignment = BoxContainer.ALIGNMENT_CENTER
	for key: String in ["display","buy","sell","buyback"]:
		var title: String = words["counter.display" if key=="display" else "singles."+key]
		_tabs[key] = Style.button(nav,"Single"+key.capitalize(),title,_switch.bind(key))
	_funds = Skylight.label("",27,Palette.gold())
	strip.add_child(_funds)

func _switch(mode: String) -> void:
	if _bill or _zoom: return
	var initial := _mode.is_empty()
	_mode = mode
	_toast.hide()
	_funds.text = words["challenge.balance"].format(store)
	for key: String in _tabs:
		Style.paint(_tabs[key],key==mode,false)
	_shop.text = words["counter.select"].format({"slot":_window.slot}) if mode=="list" else words["counter.title"]
	_day.visible = not tall and mode!="list"
	_window.visible = mode=="display"
	if _window.visible:
		if _directory: _directory.hide()
		_window.present(store,initial)
		_window.focus_slot()
	else:
		if not _directory:
			_directory = Catalog.new()
			_body.add_child(_directory)
			_directory.setup(words)
			_directory.order.connect(_order)
			_directory.inspect.connect(_inspect)
			_directory.buy_requested.connect(_switch.bind("buy"))
			adapt()
		_directory.show()
		_directory.present(mode,store,true)
		if _tabs.has(mode): _tabs[mode].grab_focus()
		if initial or mode=="list": _directory.focus_selection.call_deferred()

func _order(key: String, count: int) -> void:
	if _bill or _zoom: return
	var quantity := _window.slot if _mode=="list" else count
	intent.emit("single_"+_mode,{"key":key,"count":str(quantity)})

func _rack_action(verb: String) -> void:
	if not _bill and not _zoom:
		intent.emit("single_"+verb,{"count":str(_window.slot)})

func refresh(model: Dictionary) -> void:
	var delta: Dictionary = model.store
	store.erase("done")
	store.erase("pending")
	store.merge(delta,true)
	_funds.text = words["challenge.balance"].format(store)
	if store.has("pending"):
		_show_bill(store.pending)
		return
	var cancelled := _bill != null and not store.has("done")
	if _bill:
		_bill.hide()
		_bill.queue_free()
		_bill = null
		_body.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_INHERITED
		_body.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_INHERITED
		if is_instance_valid(_last): _last.grab_focus()
	if cancelled: return
	if _mode=="list":
		_switch("display")
	elif _window.visible:
		_window.present(store,false,store.has("done"))
		if not get_viewport().gui_get_focus_owner(): _window.focus_slot()
	else:
		_directory.present(_mode,store,false)
		if not get_viewport().gui_get_focus_owner(): _tabs[_mode].grab_focus()
	if store.has("done"): _show_change(store.done)

func _show_bill(receipt: Dictionary) -> void:
	_toast.hide()
	_last = get_viewport().gui_get_focus_owner()
	_body.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_DISABLED
	_body.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	_bill = Bill.new()
	canvas.add_child(_bill)
	_bill.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_bill.inspect.connect(_inspect)
	_bill.decided.connect(_decide)
	_bill.setup(words,receipt,store.cards[receipt.code])

func _decide(confirmed: bool) -> void:
	if _bill and not _zoom: intent.emit("single_confirm" if confirmed else "single_cancel",{})

func _show_change(result: Dictionary) -> void:
	GameSfx.play(self,&"purchase")
	var caption := result.duplicate()
	caption.action = words["counter.checkout" if result.mode=="checkout" else "singles."+result.mode]
	caption.delta = "%+d" % (result.after-result.before)
	_toast.text = words["singles.done"].format(caption)
	_toast.reset_size()
	_toast.position = Vector2((canvas.size.x-_toast.size.x)*0.5,118)
	_toast.show()
	_toast.modulate.a = 1.0
	if _fade: _fade.kill()
	_fade = create_tween()
	_fade.tween_interval(1.7)
	_fade.tween_property(_toast,"modulate:a",0.0,0.22)
	_fade.tween_callback(_toast.hide)

func _inspect(card: Dictionary) -> void:
	if _zoom: return
	_zoom = Zoom.new()
	add_child(_zoom)
	_zoom.dismiss.connect(close_modal)
	_zoom.show_card(words,card)

func _back() -> void:
	if not close_modal(): intent.emit("back",{})

func close_modal() -> bool:
	if _zoom:
		_zoom.close()
		_zoom = null
	elif _bill: _decide(false)
	elif _mode=="list": _switch("display")
	else: return false
	return true

func adapt() -> void:
	if not _shop: return
	var pad := 24 if tall else 36
	_header.position = Vector2(pad,16)
	_header.size = Vector2(canvas.size.x-pad*2,80)
	_shop.visible = not tall
	_day.visible = not tall and _mode!="list"
	for btn: Button in _tabs.values(): btn.custom_minimum_size.x = 94 if tall else 140
	_window.position = Vector2(pad,112)
	_window.size = canvas.size-Vector2(2*pad,134)
	if _directory:
		_directory.position = _window.position
		_directory.size = _window.size
