extends ColorRect

signal dismiss
signal confirmed

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Style := preload("res://features/world/booster/counter_style.gd")
const Product := preload("goods_product.gd")
const ZONES := ["main","extra","side","missing"]

var _words: Dictionary
var _item: Dictionary
var _tabs: Dictionary
var _grid: GridContainer
var _scroll: ScrollContainer
var _empty: Label

func setup(words: Dictionary, item: Dictionary) -> void:
	_words = words
	_item = item
	color = Color(Palette.night(),0.76)
	mouse_filter = MOUSE_FILTER_STOP
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)

func _panel(contents: bool) -> VBoxContainer:
	var sheet := PanelContainer.new()
	sheet.add_theme_stylebox_override("panel",Style.glass(1.0))
	add_child(sheet)
	var box := Skylight.column(Skylight.pad(sheet,28,22),16)
	var fit := func():
		var width := minf(1160 if contents else 710,size.x-28)
		var height := size.y-28 if contents else sheet.get_combined_minimum_size().y
		sheet.size = Vector2(width,height)
		sheet.position = (size-sheet.size).round()/2
	resized.connect(fit)
	sheet.minimum_size_changed.connect(fit)
	fit.call_deferred()
	return box

func confirmation(built: bool, selling: bool, count: int, dp: int) -> void:
	var box := _panel(false)
	var title: String = _words["retail.sale_title" if selling else "goods.order"]
	box.add_child(Skylight.label(title,30,Palette.glow()))
	var row := Skylight.row(box,28)
	var product := Product.new()
	product.custom_minimum_size.x = 166
	row.add_child(product)
	product.setup(_item,built)
	var data := Skylight.column(row,9)
	Skylight.fill(data)
	data.alignment = BoxContainer.ALIGNMENT_CENTER
	var caption := Skylight.label(_item.name,26,Color.WHITE)
	caption.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	caption.tooltip_text = _item.name
	data.add_child(caption)
	var price: int = _item.price if _item.price > 0 else _item.standard
	var values := {"before":_item.quantity,"after":_item.quantity+(-1 if selling else count),
		"price":price,"count":count,"cards":_item["size"]*count}
	data.add_child(Skylight.label(_words["goods.deliver" if selling else "goods.put"].format(values),23,Palette.gold()))
	data.add_child(Skylight.label(_words["goods.change"].format(values),21,Color.WHITE))
	var hint: String = _words["retail.balance"].format({"before":dp,"after":dp+price})
	if not selling:
		hint = _words["goods.commit" if built else "goods.sealed"].format(values)
	var note := Skylight.label(hint,21,Skylight.FOG)
	note.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	box.add_child(note)
	var actions := Skylight.row(box,20)
	var cancel := Style.button(actions,"GoodsCancel",_words["retail.cancel"],dismiss.emit)
	var agree := Style.button(actions,"GoodsConfirm",_words["retail.confirm_sale" if selling else "goods.agree"],confirmed.emit)
	Style.paint(agree,false,true)
	Skylight.fill(cancel)
	Skylight.fill(agree)
	cancel.grab_focus()

func contents() -> void:
	var box := _panel(true)
	var heading := Skylight.row(box)
	var title := Skylight.label(_item.name,29,Color.WHITE)
	title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Skylight.fill(title)
	heading.add_child(title)
	Style.button(heading,"GoodsClose",_words["common.back"],dismiss.emit)
	var bar := Skylight.row(box)
	var counts := {"main":0,"extra":0,"side":0,"missing":_item.missing}
	for card in _item.cards:
		counts[card.zone] += card.count
	for zone in ZONES:
		var caption: String = _words["goods."+zone]+"  "+str(counts[zone])
		var tab := Style.button(bar,"Goods"+zone.capitalize(),caption,_show_zone.bind(zone))
		Skylight.fill(tab)
		_tabs[zone] = tab
	_scroll = ScrollContainer.new()
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	Skylight.fill(_scroll,true)
	box.add_child(_scroll)
	_empty = Skylight.label(_words["goods.clear"],24,Palette.glow())
	_empty.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	Skylight.fill(_empty)
	Skylight.fill(_empty,true)
	_scroll.add_child(_empty)
	_grid = GridContainer.new()
	_grid.add_theme_constant_override("h_separation",14)
	_grid.add_theme_constant_override("v_separation",10)
	Skylight.fill(_grid)
	_scroll.add_child(_grid)
	_scroll.resized.connect(func(): _grid.columns = clampi(int(_scroll.size.x/345.0),1,3))
	var first := "missing" if _item.missing > 0 else "main"
	_show_zone(first)
	_tabs[first].grab_focus()

func _show_zone(zone: String) -> void:
	for key in _tabs:
		Style.paint(_tabs[key],zone == key)
	for old in _grid.get_children():
		_grid.remove_child(old)
		old.queue_free()
	_scroll.scroll_vertical = 0
	for card in _item.cards:
		if zone == "missing":
			if card.missing <= 0: continue
		elif card.zone != zone: continue
		_card_row(card)
	_empty.visible = _grid.get_child_count() == 0
	_empty.text = _words["goods.clear" if zone == "missing" else "goods.none"]

func _card_row(card: Dictionary) -> void:
	var tile := PanelContainer.new()
	tile.add_theme_stylebox_override("panel",Skylight.panel(Palette.night(),8))
	Skylight.fill(tile)
	_grid.add_child(tile)
	var row := Skylight.row(Skylight.pad(tile,12,8),14)
	var pic := Product.thumbnail(card.art)
	pic.custom_minimum_size = Vector2(54,76)
	row.add_child(pic)
	var info := Skylight.column(row,5)
	info.alignment = BoxContainer.ALIGNMENT_CENTER
	Skylight.fill(info)
	var label := Skylight.label(card.name if not card.name.is_empty() else str(card.code),21,Color.WHITE)
	label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	tile.tooltip_text = label.text+"  "+str(card.code)
	info.add_child(label)
	var amounts: String = _words["goods."+card.zone]+"  × "+str(card.count)
	if card.missing > 0: amounts += "     "+_words["goods.short"].format(card)
	info.add_child(Skylight.label(amounts,19,Palette.gold() if card.missing > 0 else Palette.glow()))
