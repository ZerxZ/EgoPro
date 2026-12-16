extends "res://generated/egogui/page.gd"

const Palette := preload("res://generated/egogui/palette.gd")

const Packet := preload("packet.gd")
const PackDirectory := preload("pack_directory.gd")
const CartPanel := preload("cart_panel.gd")
const Quantity := preload("pack_quantity.gd")
const Stock := preload("stock_grid.gd")
const Zoom := preload("res://generated/egogui/cards/card_zoom.gd")
const MIST := Color("a6dcff")
const BOX := preload("res://generated/starcity/art/icons/package.svg")
const GEM := preload("res://generated/starcity/art/icons/gem.svg")

@onready var _header: HBoxContainer = %Header
var _store: Dictionary
var _packet: Packet
var _quantity: Quantity
var _prefill := 1
var _panel: PanelContainer
var _catalog: PanelContainer
var _stock: Stock
var _directory: PackDirectory
var _cart: CartPanel
var _basket: Button
var _detail := false
var _direct := false
var _bookmark := {}
var _signboard: Label
var _funds: Button
var _zoom: Zoom
var _last: Button

func setup(model: Dictionary) -> void:
	mount(model)
	preload("res://generated/egogui/shop_sky.gd").new().setup(canvas)
	canvas.oversampling_with_scale = CanvasItem.OVERSAMPLING_WITH_SCALE_ENABLED
	_store = model.store
	var state: Dictionary = model.get("catalog_state",{})
	_bookmark = state.get("directory",{})
	_direct = model.get("from_draft",false)
	_detail = state.get("detail",_direct) or _store.has("quote")
	var back := Skylight.button(words["common.back"])
	back.name = "Back"
	back.pressed.connect(func():
		if not close_modal(): intent.emit("back",{}))
	_header.add_child(back)
	_signboard = Skylight.label(words["booster.shop"],34,Color.WHITE)
	_signboard.add_theme_color_override("font_shadow_color",Color("061a33"))
	Skylight.fill(_signboard)
	_header.add_child(_signboard)
	if _store.has("cart"):
		_basket = Skylight.button(words["booster.cart"].format(_store.cart),true)
		_basket.name = "Cart"
		_with_icon(_basket,preload("res://generated/starcity/art/icons/cart.svg"))
		for mode in ["icon_normal_color","icon_hover_color","icon_pressed_color","icon_focus_color"]:
			_basket.add_theme_color_override(mode,Palette.on_primary())
		_basket.disabled = _store.cart.count == 0
		_basket.pressed.connect(_show_cart)
		_basket.visible = not _detail
		_header.add_child(_basket)
	if _store.retail and not _store.has("quote"):
		_with_icon(action(_header,"Retail","retail.entry","retail",true),BOX)
	if _store.has_receipt and not _store.has("quote"):
		_with_icon(action(_header,"Receipt","booster.history","receipt"),preload("res://generated/starcity/art/icons/book-open.svg"))
	var purse := Skylight.label(words["challenge.balance"].format(_store),28,Palette.gold())
	var bg := Skylight.panel(Color(Palette.deep(),0.95),10)
	bg.content_margin_left = 28
	bg.content_margin_right = 28
	purse.add_theme_stylebox_override("normal",bg)
	if _store.has("grant"):
		_funds = Skylight.button(words["booster.test"])
		_funds.name = "TestFunds"
		_funds.tooltip_text = words["booster.funds"].format(_store)
		_funds.add_theme_font_size_override("font_size",19)
		_funds.pressed.connect(_show_funds)
		_header.add_child(_funds)
	_header.add_child(purse)
	_packet = Packet.new()
	canvas.add_child(_packet)
	_packet.setup(_store.cover,_store.name)
	_packet.rotation_degrees = -6
	_panel = _glass()
	var box := Skylight.column(Skylight.pad(_panel,38,34),18)
	if _store.has("quote"):
		_confirm(box,_store.quote,state.get("prefill",1))
	else:
		_offer(box)
		if not _detail: _show_directory()
		if _store.cart.phase == "paid":
			_show_cart()
			GameSfx.play(self,&"purchase")
	adapt()

func _glass() -> PanelContainer:
	var card := plate(Color(Palette.deep(),0.96),16)
	var bg := card.get_theme_stylebox("panel") as StyleBoxFlat
	bg.border_color = Palette.glow()
	bg.border_width_top = 3
	bg.corner_radius_bottom_right = 3
	bg.shadow_size = 28
	card.oversampling_with_scale = CanvasItem.OVERSAMPLING_WITH_SCALE_ENABLED
	return card

func _offer(box: VBoxContainer) -> void:
	_products(box)
	var head := Skylight.row(box)
	var title := Skylight.label(_store.name,40,Color.WHITE)
	title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Skylight.fill(title)
	head.add_child(title)
	box.add_child(Skylight.label(words["booster.rules"].format(_store),23,MIST))
	var feature := Skylight.row(box,16)
	for i in mini(3,_store.cards.size()):
		var entry: Dictionary = _store.cards[i]
		var btn := Stock.tile(entry)
		btn.name = "Featured_"+str(i)
		btn.pressed.connect(_inspect.bind(entry.card))
		feature.add_child(btn)
	var links := Skylight.row(box)
	var listing := _browse(links,"PackList",words["booster.list"],false)
	var collection := _browse(links,"Inventory",words["booster.stock"].format(_store),true)
	collection.disabled = _store.total == 0
	collection.add_theme_color_override("icon_disabled_color",Palette.muted())
	var status := Skylight.label("",21,MIST)
	if _store.stored:
		GameSfx.play(self,&"purchase")
		status.text = words["booster.stored"].format(_store)
		status.add_theme_color_override("font_color",Palette.gold())
	elif not _store.can_buy:
		status.text = words["error.dp"]
	else:
		status.text = words["booster.sealed"].format(_store)
	var stock := Skylight.row(box)
	status.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Skylight.fill(status)
	stock.add_child(status)
	var take := action(stock,"Unseal","booster.unseal","unseal")
	_with_icon(take,BOX)
	take.custom_minimum_size.y = 44
	take.add_theme_font_size_override("font_size",19)
	take.disabled = not _store.can_unseal
	var controls := Skylight.row(box,14)
	var buy := _primary(controls,"BuyPack","booster.buy","buy_pack",GEM,_store.can_buy,"white")
	_primary(controls,"BuyBatch","booster.bulk","buy_batch",GEM,_store.can_batch)
	if _store.can_unseal: take.grab_focus.call_deferred()
	elif _store.can_buy: buy.grab_focus.call_deferred()
	else: listing.grab_focus.call_deferred()

func _products(box: VBoxContainer) -> void:
	var row := Skylight.row(box,12)
	var total: int = _store.products.size()
	var index: int = _store.products.find_custom(func(p): return p.id==_store.id)
	var title: String = words["booster.catalog"].format({"index":index+1,"total":total})
	var browse := Skylight.button(title,true)
	browse.name = "PackDirectory"
	browse.icon = preload("res://generated/starcity/art/icons/layers.svg")
	browse.pressed.connect(_show_directory)
	Skylight.fill(browse)
	for direction in [-1,0,1]:
		if direction==0:
			row.add_child(browse)
			continue
		var target: Dictionary = _store.products[posmod(index+direction,total)]
		var button := Skylight.button(words["booster.previous" if direction<0 else "booster.next"])
		button.disabled = total==1
		button.name = "PackPrev" if direction<0 else "PackNext"
		button.tooltip_text = target.name
		button.pressed.connect(_pick.bind(target.id))
		row.add_child(button)

func catalog_state() -> Dictionary:
	return {"detail":_detail,"prefill":_prefill,"directory":_directory.catalog_state() if _directory else _bookmark}

func _show_directory() -> void:
	_detail = false
	if not _directory:
		_directory = PackDirectory.new()
		canvas.add_child(_directory)
		_directory.picked.connect(_pick)
		_directory.added.connect(func(key: String): _cart_request("cart_add",key))
		_directory.box_picked.connect(func(id: String): intent.emit("browse_box",{"product_id":id}))
		_directory.manage.connect(func(): intent.emit("retail",{}))
		_directory.trade.connect(func(): intent.emit("singles",{}))
		_directory.inventory.connect(_show_stock.bind(true))
		_directory.setup(words,_store,_bookmark)
	_surface()
	adapt()
	_directory.focus_tab.call_deferred()

func _surface() -> void:
	if _directory: _directory.visible = not _detail
	_panel.visible = _detail
	_packet.visible = _detail
	for node in _header.get_children():
		node.visible = _detail or node.name not in ["Retail","Receipt"]
	if _basket: _basket.visible = not _detail

func _cart_request(verb: String, key: String) -> void:
	intent.emit(verb,{"key":key})

func _show_cart() -> void:
	_sheet(_basket)
	_cart = CartPanel.new()
	Skylight.pad(_catalog,28,26).add_child(_cart)
	_cart.requested.connect(_cart_request)
	_cart.quantity_changed.connect(func(key: String, count: String): intent.emit("cart_set",{"key":key,"count":count}))
	_cart.setup(words,_store.cart,tall)
	adapt()

func refresh(model: Dictionary) -> void:
	var paid: bool = _store.cart.phase == "paid"
	_store.cart = model.cart
	_basket.text = words["booster.cart"].format(model.cart)
	_basket.disabled = model.cart.count == 0
	if _directory: _directory.update_cart(model.cart)
	if paid:
		close_modal()
	elif _cart:
		_cart.update_cart(model.cart)
	elif not get_tree().root.get_meta("reduce_motion",false):
		_basket.pivot_offset = _basket.size/2
		_basket.scale = Vector2.ONE*1.08
		_basket.create_tween().tween_property(_basket,"scale",Vector2.ONE,0.2).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)

func _pick(id: String) -> void:
	_detail = true
	if id==_store.id:
		_surface()
		if not _store.can_unseal and not _store.can_buy:
			_panel.find_child("PackList",true,false).grab_focus()
		else:
			_panel.find_child("Unseal" if _store.can_unseal else "BuyPack",true,false).grab_focus()
		return
	intent.emit("select_pack",{"product_id":id})

func _show_funds() -> void:
	_sheet(_funds)
	var box := Skylight.column(Skylight.pad(_catalog,36,32),22)
	box.add_child(Skylight.label(words["booster.funds_hint"],32,Color.WHITE))
	box.add_child(Skylight.label(words["booster.funds_change"].format(_store),32,Palette.gold()))
	box.add_child(Skylight.label(words["booster.funds_detail"],22,MIST))
	var row := Skylight.row(box,16)
	var cancel := Skylight.button(words["retail.cancel"])
	cancel.name = "CancelFunds"
	cancel.pressed.connect(close_modal)
	row.add_child(cancel)
	Skylight.fill(cancel)
	cancel.grab_focus.call_deferred()
	var accept := Skylight.button(words["booster.funds"].format(_store),true)
	accept.name = "ConfirmFunds"
	accept.pressed.connect(_request.bind("test_funds"))
	Skylight.fill(accept)
	row.add_child(accept)
	adapt()

func _with_icon(button: Button, texture: Texture2D) -> void:
	button.icon = texture
	for state in ["icon_normal_color","icon_hover_color","icon_focus_color","icon_pressed_color","icon_disabled_color"]:
		button.add_theme_color_override(state,Palette.muted())

func _primary(row: Control, id: String, key: String, verb: String, icon: Texture2D, enabled := true, tone := "sun") -> Button:
	var btn := preload("res://generated/egogui/navigation_button.gd").new()
	btn.configure(id,words[key].format(_store),icon,tone)
	btn.custom_minimum_size = Vector2(260,74)
	btn.pressed.connect(_request.bind(verb))
	btn.disabled = not enabled
	if not enabled: btn.modulate = Color("a4b7c1aa")
	Skylight.fill(btn)
	row.add_child(btn)
	return btn

func _request(verb: String) -> void:
	if verb == "buy_batch":
		_prefill = _store.batch_size
		verb = "buy_pack"
	intent.emit(verb,{"count": str(_quantity.count)} if _quantity else {})

func _confirm(box: VBoxContainer, quote: Dictionary, preferred: int) -> void:
	var title := "booster.use" if quote.stock else "booster.confirm"
	box.add_child(Skylight.label(words[title],26,MIST))
	var heading := Skylight.label(_store.name,40,Color.WHITE)
	heading.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	box.add_child(heading)
	box.add_child(Skylight.label(words["booster.rules"].format(_store),22,MIST))
	_quantity = Quantity.new()
	box.add_child(_quantity)
	_quantity.selected.connect(_packet.stack)
	_quantity.setup(words,quote,preferred)
	var controls := Skylight.row(box)
	if not quote.stock:
		var store := Skylight.button(words["booster.keep"])
		controls.add_child(store)
		store.name = "StorePack"
		store.pressed.connect(_request.bind("store_pack"))
		_with_icon(store,BOX)
		Skylight.fill(store)
	_primary(controls,"OpenPack","booster.open","open_pack",GEM)
	_header.get_node("Back").grab_focus.call_deferred()

func _browse(holder: Control, id: String, caption: String, owned: bool) -> Button:
	var btn := Skylight.button(caption,true)
	btn.name = id
	btn.icon = preload("res://generated/starcity/art/icons/layers.svg") if owned else preload("res://generated/starcity/art/icons/book-open.svg")
	btn.pressed.connect(_show_stock.bind(btn,owned))
	Skylight.fill(btn)
	holder.add_child(btn)
	return btn

func _sheet(source: Button) -> void:
	_last = source
	if _directory: _directory.hide()
	for node in _header.get_children():
		if node is Button and node.name != "Back": node.hide()
	_packet.hide()
	_panel.hide()
	_catalog = _glass()

func _show_stock(source: Button, owned: bool) -> void:
	_sheet(source)
	_stock = Stock.new()
	Skylight.pad(_catalog,28,26).add_child(_stock)
	_stock.inspect.connect(_inspect)
	_stock.setup(words,_store,owned)
	adapt()
	_stock.focus_first.call_deferred()

func _inspect(card: Dictionary) -> void:
	if is_instance_valid(_zoom): return
	_zoom = Zoom.new()
	add_child(_zoom)
	_zoom.dismiss.connect(close_modal)
	_zoom.show_card(words,card)

func close_modal() -> bool:
	if is_instance_valid(_zoom):
		_zoom.close()
		_zoom = null
		return true
	if _catalog:
		if _cart and _store.cart.phase != "edit":
			_cart_request("cart_done" if _store.cart.phase=="paid" else "cart_cancel","")
			return true
		_cart = null
		_stock = null
		_catalog.hide()
		_catalog.queue_free()
		_catalog = null
		_surface()
		if not _last.disabled: _last.grab_focus()
		elif _directory: _directory.focus_tab()
		adapt()
		return true
	if _detail and not _direct and not _store.has("quote"):
		_show_directory()
		return true
	return false

func adapt() -> void:
	if not _panel: return
	var sheet := canvas.size
	var center := sheet/2
	_header.add_theme_constant_override("separation",8 if tall else 16)
	_signboard.text = "" if tall and _detail and _store.has_receipt else words["booster.shop"]
	_signboard.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	_header.position = Vector2(48,15)
	_header.size = Vector2(sheet.x-96,62)
	if _directory:
		_directory.layout(tall)
		_directory.position = Vector2(48,114)
		_directory.size = sheet-Vector2(96,132)
	var height := minf(590,(sheet.y-820)*0.84) if tall else 578.0
	_packet.size = Vector2(height*0.62,height)
	_packet.pivot_offset = _packet.size/2
	_panel.size = Vector2(740 if tall else 656,_panel.get_combined_minimum_size().y)
	var mid := Vector2(center.x+268,center.y+48)
	var pack := Vector2(center.x-368,mid.y)
	if tall:
		var split := center.y+54+(height-_panel.size.y)*0.5
		pack = Vector2(center.x,split-height/2-34)
		mid = Vector2(center.x,split+_panel.size.y/2+34)
	_panel.position = mid-_panel.size/2
	_packet.position = pack-_packet.size/2
	if _catalog:
		if not _stock and not _cart:
			_catalog.size = Vector2(646,_catalog.get_combined_minimum_size().y)
			_catalog.position = center-_catalog.size/2
			return
		if _stock: _stock.layout(tall)
		if _cart: _cart.layout(tall)
		_catalog.size = Vector2(760 if tall else 1260,sheet.y-174)
		_catalog.position = Vector2(center.x-_catalog.size.x/2,126)
