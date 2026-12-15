extends "res://generated/egogui/page.gd"

const Palette := preload("res://generated/egogui/palette.gd")

const Packet := preload("packet.gd")
const Stock := preload("stock_grid.gd")
const Zoom := preload("res://generated/egogui/cards/card_zoom.gd")
const MIST := Color("a6dcff")
const BOX := preload("res://generated/starcity/art/icons/package.svg")
const GEM := preload("res://generated/starcity/art/icons/gem.svg")

@onready var _header: HBoxContainer = %Header
var _store: Dictionary
var _packet: Packet
var _panel: PanelContainer
var _catalog: PanelContainer
var _stock: Stock
var _zoom: Zoom
var _last: Button

func setup(model: Dictionary) -> void:
	mount(model)
	canvas.oversampling_with_scale = CanvasItem.OVERSAMPLING_WITH_SCALE_ENABLED
	_store = model.store
	var back := Skylight.button(words["common.back"])
	back.name = "Back"
	back.pressed.connect(func():
		if not close_modal(): intent.emit("back",{}))
	_header.add_child(back)
	var signboard := Skylight.label(words["booster.shop"],34,Color.WHITE)
	signboard.add_theme_color_override("font_shadow_color",Color("061a33"))
	Skylight.fill(signboard)
	_header.add_child(signboard)
	if _store.has_receipt and not _store.has("quote"):
		_with_icon(action(_header,"Receipt","booster.history","receipt"),preload("res://generated/starcity/art/icons/book-open.svg"))
	var purse := Skylight.label(words["challenge.balance"].format(_store),28,Palette.gold())
	var bg := Skylight.panel(Color(Palette.deep(),0.95),10)
	bg.content_margin_left = 28
	bg.content_margin_right = 28
	purse.add_theme_stylebox_override("normal",bg)
	_header.add_child(purse)
	_packet = Packet.new()
	canvas.add_child(_packet)
	_packet.setup(_store.cover,_store.name)
	_packet.rotation_degrees = -6
	_panel = _glass()
	var box := Skylight.column(Skylight.pad(_panel,38,34),18)
	if _store.has("quote"):
		_confirm(box,_store.quote)
	else:
		_offer(box)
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
	var head := Skylight.row(box)
	var title := Skylight.label(_store.name,40,Color.WHITE)
	title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Skylight.fill(title)
	head.add_child(title)
	head.add_child(Skylight.label(words["booster.price"].format(_store),34,Palette.gold()))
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
		status.text = words["booster.stored"].format(_store)
		status.add_theme_color_override("font_color",Palette.gold())
	elif not _store.can_buy:
		status.text = words["error.dp"]
	else:
		status.text = words["booster.sealed"].format(_store)
	box.add_child(status)
	var controls := Skylight.row(box)
	var take := action(controls,"Unseal","booster.unseal","unseal")
	_with_icon(take,BOX)
	take.disabled = not _store.can_unseal
	Skylight.fill(take)
	var buy := _primary(controls,"BuyPack","booster.buy","buy_pack",GEM,_store.can_buy)
	if _store.can_unseal: take.grab_focus.call_deferred()
	elif _store.can_buy: buy.grab_focus.call_deferred()
	else: listing.grab_focus.call_deferred()

func _with_icon(button: Button, texture: Texture2D) -> void:
	button.icon = texture
	for state in ["icon_normal_color","icon_hover_color","icon_focus_color","icon_pressed_color","icon_disabled_color"]:
		button.add_theme_color_override(state,Palette.muted())

func _primary(row: Control, id: String, key: String, verb: String, icon: Texture2D, enabled := true) -> Button:
	var btn := preload("res://generated/egogui/navigation_button.gd").new()
	btn.configure(id,words[key],icon,"sun")
	btn.custom_minimum_size = Vector2(260,74)
	btn.pressed.connect(func(): intent.emit(verb,{}))
	btn.disabled = not enabled
	if not enabled: btn.modulate = Color("a4b7c1aa")
	Skylight.fill(btn)
	row.add_child(btn)
	return btn

func _confirm(box: VBoxContainer, quote: Dictionary) -> void:
	var title := "booster.use" if quote.stock else "booster.confirm"
	box.add_child(Skylight.label(words[title],26,MIST))
	box.add_child(line(_store.name,40,Color.WHITE))
	var strip := PanelContainer.new()
	strip.add_theme_stylebox_override("panel",Skylight.panel(Palette.night(),9))
	box.add_child(strip)
	var change := Skylight.column(Skylight.pad(strip,24,16),4)
	var count := "booster.consume" if quote.stock else "booster.fee"
	change.add_child(Skylight.label(words[count].format(quote),22,MIST))
	change.add_child(Skylight.label(words["booster.after"].format(quote),32,Palette.gold()))
	var controls := Skylight.row(box)
	if not quote.stock:
		var store := action(controls,"StorePack","booster.keep","store_pack")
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

func _show_stock(source: Button, owned: bool) -> void:
	_last = source
	_packet.hide()
	_panel.hide()
	_catalog = _glass()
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
		_catalog.hide()
		_catalog.queue_free()
		_catalog = null
		_packet.show()
		_panel.show()
		_last.grab_focus()
		return true
	return false

func adapt() -> void:
	if not _panel: return
	var sheet := canvas.size
	var center := sheet/2
	_header.position = Vector2(48,34)
	_header.size = Vector2(sheet.x-96,62)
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
		_stock.layout(tall)
		_catalog.size = Vector2(760 if tall else 1260,sheet.y-174)
		_catalog.position = Vector2(center.x-_catalog.size.x/2,126)
