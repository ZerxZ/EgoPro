extends "res://generated/egogui/page.gd"

const Catalog := preload("catalog.gd")
const Recipe := preload("recipe.gd")
const BoxPreview := preload("box_preview.gd")
const Zoom := preload("res://generated/egogui/cards/card_zoom.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Nav := preload("res://generated/egogui/navigation_button.gd")
const BOX := preload("res://generated/starcity/art/icons/package.svg")
const GEM := preload("res://generated/starcity/art/icons/gem.svg")
const MIST := Color("a6dcff")

var _store: Dictionary
var _header: HBoxContainer
var _title: Label
var _wallet: Label
var _tabs: HBoxContainer
var _shelf: Catalog
var _panel: PanelContainer
var _chosen: Dictionary
var _contents: Button
var _sheet: PanelContainer
var _recipe: Recipe
var _zoom: Zoom

func setup(model: Dictionary) -> void:
	mount(model)
	preload("res://generated/egogui/shop_sky.gd").new().setup(canvas)
	_store = model.store
	canvas.oversampling_with_scale = CanvasItem.OVERSAMPLING_WITH_SCALE_ENABLED
	_header = Skylight.row(canvas,16)
	var back := Skylight.button(words["common.back"])
	back.name = "Back"
	back.pressed.connect(func():
		if not close_modal(): intent.emit("back",{}))
	_header.add_child(back)
	_title = Skylight.label(words["retail.title"],34,Color.WHITE)
	_title.add_theme_color_override("font_shadow_color",Palette.night())
	_header.add_child(_title)
	var date := Skylight.label(_text("day"),23,Color.WHITE)
	date.add_theme_color_override("font_shadow_color",Palette.night())
	date.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Skylight.fill(date)
	_header.add_child(date)
	_tabs = Skylight.row(_header,12)
	_tab("ShopBoxes","shop_boxes",not _store.personal)
	_tab("PersonalBoxes","personal_boxes",_store.personal)
	_wallet = Skylight.label(words["challenge.balance"].format(_store),29,Palette.gold())
	var bg := Skylight.panel(Palette.deep(),8)
	bg.content_margin_left = 16
	bg.content_margin_right = 16
	_wallet.add_theme_stylebox_override("normal",bg)
	_header.add_child(_wallet)
	_shelf = Catalog.new()
	canvas.add_child(_shelf)
	_shelf.setup(_store,words,model.get("catalog_state",{}))
	_shelf.picked.connect(_pick)
	_chosen = _shelf.chosen
	_panel = _board()
	var box := Skylight.column(Skylight.pad(_panel,32,28),16)
	if _store.has("quote"):
		_checkout(box,_store.quote)
	else:
		if _store.personal: _personal(box)
		else: _trading(box)
	_panel.minimum_size_changed.connect(adapt)
	adapt()

func catalog_state() -> Dictionary:
	return _shelf.catalog_state()

func _tab(id: String, verb: String, selected: bool) -> void:
	var button := action(_tabs,id,"retail."+verb,verb)
	button.disabled = selected or _store.has("quote") or (verb == "shop_boxes" and not _store.shop_available)
	if selected:
		var active := button.get_theme_stylebox("normal").duplicate() as StyleBoxFlat
		active.bg_color = Palette.gold()
		button.add_theme_stylebox_override("disabled",active)
		button.add_theme_color_override("font_disabled_color",Palette.on_gold())

func _pick(id: String) -> void:
	if _store.id != id: intent.emit("select_product",{"deck_id": id})

func _text(key: String) -> String:
	return words["retail."+key].format(_store)

func _board() -> PanelContainer:
	var sheet := plate(Color(Palette.deep(),0.975),12)
	var bg := sheet.get_theme_stylebox("panel") as StyleBoxFlat
	bg.border_width_top = 3
	bg.border_color = Palette.glow()
	return sheet

func _personal(box: VBoxContainer) -> void:
	var display := BoxPreview.new()
	box.add_child(display)
	_contents = display.setup(words,_chosen,_store)
	_contents.pressed.connect(_show_contents)
	var purchase := Skylight.row(box)
	var direct := Skylight.label(_text("supplier" if _store.available else "not_listed"),25,MIST)
	Skylight.fill(direct)
	purchase.add_child(direct)
	var buy := action(purchase,"BuyBox","retail.buy_box","buy_box",true)
	buy.custom_minimum_size.x = 236
	buy.disabled = not _store.can_order
	if buy.disabled: buy.text = _text("unaffordable" if _store.available else "discontinued")
	var stock := Skylight.row(box)
	var count := Skylight.label(_text("personal_stock"),25,Color.WHITE)
	Skylight.fill(count)
	stock.add_child(count)
	_sun(stock,"OpenBox","open_box","open_box",_store.can_open)
	var notice := PanelContainer.new()
	notice.add_theme_stylebox_override("panel",Skylight.panel(Palette.night(),9))
	box.add_child(notice)
	var feedback := Skylight.column(Skylight.pad(notice,22,18),8)
	var summary := _text("independent" if _store.available else "retired")
	var hint := _text("open_rule")
	if _store.has("done"):
		var done: Dictionary = _store.done
		summary = words["retail.unboxed" if done.opening else "retail.bought"].format(done)
		if done.opening: hint = _text("workshop")
		GameSfx.play(self,&"pack" if done.opening else &"purchase")
	feedback.add_child(line(summary,23,Palette.gold() if _store.has("done") else Color.WHITE))
	feedback.add_child(line(hint,21,MIST))

func _trading(box: VBoxContainer) -> void:
	var head := Skylight.row(box)
	var title := Skylight.label(_store.name,30,Color.WHITE)
	title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Skylight.fill(title)
	head.add_child(title)
	_contents = Skylight.button(_text("contents"))
	_contents.name = "Contents"
	_contents.pressed.connect(_show_contents)
	head.add_child(_contents)
	var order := Skylight.row(box)
	var cost := Skylight.label(_text("cost"),24,MIST)
	Skylight.fill(cost)
	order.add_child(cost)
	var buy := action(order,"Restock","retail.restock","restock",true)
	buy.disabled = not _store.can_order
	if buy.disabled: buy.text = _text("insufficient")
	var pricing := Skylight.row(box)
	var label := Skylight.label(_text("shelf"),25,Color.WHITE)
	Skylight.fill(label)
	pricing.add_child(label)
	var unlist := action(pricing,"Unlist","retail.unlist","unlist")
	unlist.disabled = _store.price == 0
	var prices := Skylight.row(box,18)
	_price(prices,"standard","ListStandard")
	_price(prices,"premium","ListPremium")
	var buyer := PanelContainer.new()
	buyer.add_theme_stylebox_override("panel",Skylight.panel(Palette.night(),9))
	box.add_child(buyer)
	var inquiry := Skylight.column(Skylight.pad(buyer,22,18),10)
	var line_item := Skylight.row(inquiry,16)
	var buyer_name := Skylight.label(_text("served" if _store.status=="fulfilled" else "buyer"),24,Color.WHITE)
	Skylight.fill(buyer_name)
	line_item.add_child(buyer_name)
	line_item.add_child(Skylight.label(_text("budget"),24,Palette.gold()))
	var status := _text(_store.status)
	if _store.has("done"):
		status = words["retail.sold" if _store.done.sale else "retail.restocked"].format(_store.done)
		GameSfx.play(self,&"purchase")
	inquiry.add_child(Skylight.label(status,22,MIST))
	var bottom := Skylight.row(box,22)
	for key in ["revenue","profit"]:
		var total := Skylight.column(bottom,0)
		Skylight.fill(total)
		total.add_child(Skylight.label(_text(key),19,MIST))
		var amount := Skylight.label(str(_store[key])+" DP",25,Color.WHITE)
		amount.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		amount.tooltip_text = amount.text
		total.add_child(amount)
	_sun(bottom,"SellBox","sell","sell_box",_store.status=="ready")
	box.add_child(Skylight.label(_text("rule"),19,MIST))

func _price(row: Control, key: String, id: String) -> void:
	var column := Skylight.column(row,6)
	Skylight.fill(column)
	var chosen: bool = _store.price == _store[key]
	var btn := action(column,id,"retail."+key,"list_"+key,chosen)
	btn.text = ("✓  " if chosen else "")+_text(key)
	btn.disabled = chosen or _store.quantity == 0
	if chosen:
		btn.add_theme_stylebox_override("disabled",btn.get_theme_stylebox("normal"))
		btn.add_theme_color_override("font_disabled_color",Palette.on_primary())
	var margin := Skylight.label(words["retail.margin"].format({"amount":_store[key+"_margin"]}),20,MIST)
	margin.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	column.add_child(margin)

func _sun(row: Control, id: String, title: String, verb: String, enabled := true) -> void:
	if not enabled:
		var inactive := Skylight.button(_text(title))
		inactive.name = id
		inactive.disabled = true
		inactive.custom_minimum_size = Vector2(236,72)
		inactive.modulate.a = 0.54
		row.add_child(inactive)
		return
	var btn := Nav.new()
	btn.configure(id,_text(title),GEM if verb == "sell_box" else BOX,"sun")
	btn.custom_minimum_size = Vector2(236,72)
	btn.pressed.connect(func(): intent.emit(verb,{}))
	row.add_child(btn)

func _checkout(box: VBoxContainer, quote: Dictionary) -> void:
	var kind: String
	var amount: String
	if _store.personal:
		kind = "open" if quote.opening else "buy"
		amount = "box_cards" if quote.opening else "outgoing"
	else:
		kind = "sale" if quote.sale else "order"
		amount = "incoming" if quote.sale else "outgoing"
	box.add_child(Skylight.label(_text(kind+"_title"),26,MIST))
	var title := Skylight.label(_store.name,36,Color.WHITE)
	title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	box.add_child(title)
	box.add_child(Skylight.label(words["retail."+amount].format(quote),44,Palette.gold()))
	box.add_child(line(words["retail."+kind+"_hint"].format(quote),22,MIST))
	for key in ["sealed" if _store.personal else "quantity","balance"]:
		box.add_child(Skylight.label(words["retail."+key].format(quote),25,Color.WHITE))
	var buttons := Skylight.row(box,18)
	var cancel := action(buttons,"CancelTrade","retail.cancel","back")
	Skylight.fill(cancel)
	cancel.grab_focus.call_deferred()
	_sun(buttons,"ConfirmTrade","confirm_"+kind,"confirm_trade")

func _show_contents() -> void:
	_tabs.hide()
	_panel.hide()
	_shelf.hide()
	_sheet = _board()
	_recipe = Recipe.new()
	Skylight.pad(_sheet,26,22).add_child(_recipe)
	_recipe.inspect.connect(_inspect)
	_recipe.setup(words,_chosen,_store)
	adapt()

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
	if _sheet:
		_sheet.hide()
		_sheet.queue_free()
		_sheet = null
		_tabs.show()
		_panel.show()
		_shelf.show()
		_contents.grab_focus()
		return true
	return false

func adapt() -> void:
	if not _panel: return
	var sheet := canvas.size
	var center := sheet/2 + Vector2(0,48)
	_header.position = Vector2(48,15)
	_title.visible = not tall
	_header.add_theme_constant_override("separation",12 if tall else 16)
	_wallet.add_theme_font_size_override("font_size",24 if tall else 29)
	_header.size = Vector2(sheet.x-96,62)
	_panel.size = Vector2(760 if tall else 720,_panel.get_combined_minimum_size().y)
	var height := 568 if tall else 634
	_shelf.layout(height)
	_shelf.size = Vector2(760 if tall else 588,height)
	if tall:
		_shelf.position = center-Vector2(380,(height+_panel.size.y+24)*0.5)
		_panel.position = _shelf.position+Vector2(0,height+24)
	else:
		_shelf.position = center-Vector2(666,height/2.0)
		_panel.position = center+Vector2(-54,-_panel.size.y/2)
	if _sheet:
		_recipe.layout(tall)
		_sheet.size = Vector2(760 if tall else 1280,sheet.y-168)
		_sheet.position = Vector2((sheet.x-_sheet.size.x)/2,122)
