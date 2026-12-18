extends Control
## 仅保留目录筛选、选中款和待上架数量。成交和库存一律以交易后返回的快照为准。

signal request(action: String, id: String, count: int)
signal modal(active: bool)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Filters := preload("res://generated/egogui/catalog_filters.gd")
const Style := preload("res://features/world/booster/counter_style.gd")
const Product := preload("goods_product.gd")
const GoodsPopup := preload("goods_popup.gd")
const Recipe := preload("goods_recipe.gd")

var _words: Dictionary
var _model: Dictionary
var _item: Dictionary
var _built := false
var _body := BoxContainer.new()
var _catalog := PanelContainer.new()
var _desk := PanelContainer.new()
var _filters := Filters.new()
var _scroll := ScrollContainer.new()
var _grid := GridContainer.new()
var _recipe := VBoxContainer.new()
var _reset: Button
var _guide: Label
var _count: LineEdit
var _less: Button
var _more: Button
var _max: Button
var _popup: GoodsPopup
var _previous: Control

func setup(words: Dictionary, model: Dictionary) -> void:
	_words = words
	add_child(_body)
	_body.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_body.add_theme_constant_override("separation",20)
	for panel in [_catalog,_desk]:
		panel.add_theme_stylebox_override("panel",Style.glass(0.97))
		Skylight.fill(panel)
		Skylight.fill(panel,true)
		_body.add_child(panel)
	var box := Skylight.column(Skylight.pad(_catalog,18,16))
	box.add_child(_filters)
	_filters.setup("GoodsFilter",words["goods.search"],words["retail.all"],words["goods.stock"],words["retail.count"],{})
	_filters.changed.connect(_filter)
	_filters.submitted.connect(_focus_first)
	_scroll.name = "GoodsScroll"
	_scroll.follow_focus = true
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	Skylight.fill(_scroll,true)
	box.add_child(_scroll)
	_grid.add_theme_constant_override("h_separation",12)
	_grid.add_theme_constant_override("v_separation",12)
	Skylight.fill(_grid)
	_scroll.add_child(_grid)
	_scroll.resized.connect(_columns)
	box.add_child(_recipe)
	_reset = Style.button(box,"GoodsReset",words["retail.reset"],_filters.reset)
	_guide = Skylight.label(words["goods.guide"],20,Palette.glow())
	_guide.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	box.add_child(_guide)
	resized.connect(_arrange)
	_arrange()
	present(model)

func _arrange() -> void:
	_body.vertical = size.y > size.x*0.94
	_catalog.size_flags_stretch_ratio = (0.79 if _built else 1.06) if _body.vertical else 0.88

func _columns() -> void:
	var columns := clampi(int((_scroll.size.x-12)/215.0),1,6)
	if _model.get("rows",[]).size() == 4 and columns == 3: columns = 2
	_grid.columns = 1 if _built else columns

func present(model: Dictionary) -> void:
	close_modal()
	var focused := get_viewport().gui_get_focus_owner() if is_inside_tree() else null
	var restore := focused != null and _body.is_ancestor_of(focused) and not _filters.is_ancestor_of(focused)
	var before: int = _model.get("dp",model.dp)
	if _model.get("kind","") != model.kind:
		_item = {}
		_scroll.scroll_vertical = 0
		_filters.search.text = ""
		_filters.stock.set_pressed_no_signal(false)
	_model = model
	_built = model.kind == "built"
	_arrange()
	_columns()
	_guide.visible = _built and not model.rows.is_empty() and not model.rows.any(func(row): return row.current)
	_catalog.visible = not model.rows.is_empty()
	var receipt := ""
	if model.dp > before:
		receipt = _words["goods.received"].format({"price":model.dp-before,"before":before,"after":model.dp})
		GameSfx.play(self,&"purchase")
		# 售出最后一件后仍留在本款核对收据，避免把上一款的收款显示在下一款上。
		if not _item.is_empty() and _item.quantity == 1:
			_filters.stock.set_pressed_no_signal(false)
	_refresh(receipt)
	if restore and _catalog.visible:
		var target := _body.find_child(str(focused.name),true,false) as Control
		if not target or (target is Button and target.disabled):
			target = _grid.find_child("GoodsItem_"+_item.get("id",""),false,false) as Control
		if target: target.grab_focus()
		else: _focus_first()

func _filter() -> void:
	_scroll.scroll_vertical = 0
	_refresh("")

func _refresh(receipt: String) -> void:
	var rows := _filters.matching(_model.rows,"quantity",["name"])
	var id: String = _item.get("id","")
	_item = {} if rows.is_empty() else rows[0]
	_clear(_grid)
	for row in rows:
		if row.id == id: _item = row
		_tile(row)
	_reset.visible = rows.is_empty()
	_details(receipt)

func _focus_first() -> void:
	if _grid.get_child_count() > 0: _grid.get_child(0).grab_focus()
	elif _reset.visible: _reset.grab_focus()

func _tile(row: Dictionary) -> void:
	var tile := Style.button(_grid,"GoodsItem_"+row.id,"",_choose.bind(row))
	tile.set_meta("product",row.id)
	tile.custom_minimum_size = Vector2(0,165 if _built else 266)
	var ring := Palette.ring()
	ring.skew = Vector2.ZERO
	tile.add_theme_stylebox_override("focus",ring)
	Skylight.fill(tile)
	var state: String = _text("stock_count",row)
	var status: String = _words["retail.standard"].format(row)
	if row.quantity > 0: status = _words["retail.price"].format(row)
	elif not row.current: status = _text("history",row)
	elif _built: status = _text("saved",row)
	tile.accessibility_name = "  ".join([row.name,state,status])
	tile.tooltip_text = tile.accessibility_name
	var frame := Skylight.pad(tile,8,7)
	frame.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	frame.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	var holder: BoxContainer = Skylight.row(frame,20) if _built else Skylight.column(frame,0)
	var product := Product.new()
	holder.add_child(product)
	Skylight.fill(product,true)
	product.setup(row,_built)
	var stack := holder
	if _built:
		stack = Skylight.column(holder,5)
		Skylight.fill(stack)
		stack.alignment = BoxContainer.ALIGNMENT_CENTER
	for value in [row.name,state,status]:
		var title := Skylight.label(value,23 if value == row.name else 19,Color.WHITE if value == row.name else Palette.glow())
		title.horizontal_alignment = HORIZONTAL_ALIGNMENT_LEFT if _built else HORIZONTAL_ALIGNMENT_CENTER
		title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		stack.add_child(title)

func _choose(row: Dictionary) -> void:
	if _popup or _item.id == row.id: return
	_item = row
	_details("")

func _details(receipt: String) -> void:
	_clear(_desk)
	_clear(_recipe)
	_recipe.visible = _built and not _item.is_empty()
	if _recipe.visible:
		var preview := Recipe.new()
		_recipe.add_child(preview)
		preview.setup(_words,_item)
	var box := Skylight.column(Skylight.pad(_desk,26,18),13)
	if _item.is_empty():
		box.alignment = BoxContainer.ALIGNMENT_CENTER
		var empty := "no_match" if not _model.rows.is_empty() else ("no_saved" if _built else "no_packs")
		var caption := Skylight.label(_text(empty),30,Color.WHITE)
		caption.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		box.add_child(caption)
		if empty == "no_saved":
			var guide := Skylight.label(_text("guide") if _model.can_build else _words["retail.draft"],23,Palette.glow())
			guide.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
			box.add_child(guide)
		return
	for tile in _grid.get_children():
		var marked: bool = tile.get_meta("product") == _item.id
		for state in ["normal","hover","pressed"]:
			var frame := Skylight.panel(Palette.night().lerp(Palette.deep(),0.55 if marked or state != "normal" else 0.1),10)
			frame.set_border_width_all(3 if marked else 1)
			frame.border_color = Palette.gold() if marked else Color(Palette.glow(),0.9 if state != "normal" else 0.28)
			tile.add_theme_stylebox_override(state,frame)
	_preview(box)
	_quantity(box)
	_prices(box)
	_register(box,receipt)

func _preview(box: VBoxContainer) -> void:
	var header := Skylight.row(box,22)
	Skylight.fill(header,true)
	var product := Product.new()
	product.custom_minimum_size.x = 168
	header.add_child(product)
	product.setup(_item,_built)
	var info := Skylight.column(header,7)
	Skylight.fill(info)
	info.alignment = BoxContainer.ALIGNMENT_CENTER
	var caption := Skylight.label(_item.name,29,Color.WHITE)
	caption.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	caption.tooltip_text = _item.name
	info.add_child(caption)
	info.add_child(Skylight.label(_text("built" if _built else "pack",_item),21,Palette.glow()))
	info.add_child(Skylight.label(_text("units",_item),24,Color.WHITE))
	if _built:
		var key := "details_short" if _item.missing > 0 else "details"
		var button := Style.button(info,"GoodsContents",_text(key,_item),_contents)
		if _item.missing > 0: button.add_theme_color_override("font_color",Palette.gold())
	var note := "physical" if _built else "sealed"
	if not _item.current: note = "retired"
	elif _item.external: note = "external"
	elif not _built and _item.available == 0 and _item.quantity == 0: note = "supply"
	var blocked: bool = _built and _item.current and not _model.can_build
	var guide := Skylight.label(_words["retail.draft"] if blocked else _text(note),20,Skylight.FOG)
	guide.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	box.add_child(guide)

func _quantity(box: VBoxContainer) -> void:
	var row := Skylight.row(box,9)
	var label := Skylight.label(_text("count"),22,Color.WHITE)
	Skylight.fill(label)
	row.add_child(label)
	_less = Style.button(row,"GoodsLess","−",_step.bind(-1))
	_count = LineEdit.new()
	_count.name = "GoodsCount"
	_count.accessibility_name = label.text
	_count.alignment = HORIZONTAL_ALIGNMENT_CENTER
	_count.custom_minimum_size = Vector2(84,58)
	_count.virtual_keyboard_type = LineEdit.KEYBOARD_TYPE_NUMBER
	_count.max_length = 3
	_count.editable = _limit() > 0
	_count.select_all_on_focus = true
	_count.add_theme_font_size_override("font_size",24)
	_count.add_theme_color_override("font_color",Color.WHITE)
	_count.add_theme_color_override("caret_color",Palette.glow())
	var field := Skylight.panel(Palette.night(),7)
	field.border_width_bottom = 2
	field.border_color = Palette.glow() if _count.editable else Palette.deep()
	for state in ["normal","read_only"]: _count.add_theme_stylebox_override(state,field)
	_count.add_theme_stylebox_override("focus",Palette.ring())
	row.add_child(_count)
	_more = Style.button(row,"GoodsMore","+",_step.bind(1))
	_max = Style.button(row,"GoodsMax",_text("max"),_step.bind(999))
	_less.custom_minimum_size.x = 56
	_more.custom_minimum_size.x = 56
	_count.text_changed.connect(func(value: String):
		if not value.is_empty(): _step(0))
	_count.focus_exited.connect(_step.bind(0))
	_step(1)
	var button := Style.button(row,"GoodsList",_text("restock" if _item.quantity else "list"),_confirm.bind(false))
	_count.text_submitted.connect(func(_value: String): button.grab_focus.call_deferred())
	button.custom_minimum_size.x = 126
	button.disabled = _limit() <= 0
	Style.paint(button,true)

func _limit() -> int:
	if _built and not _model.can_build: return 0
	return mini(_item.available,999) if _item.current and not _item.external else 0

func _step(delta: int) -> void:
	if _item.is_empty(): return
	var maximum := _limit()
	var number := clampi(_count.text.to_int()+delta,1,maximum) if maximum > 0 else 0
	if str(number) != _count.text:
		_count.text = str(number)
		_count.caret_column = _count.text.length()
	_less.disabled = number <= 1
	_more.disabled = number >= maximum
	_max.disabled = _more.disabled

func _prices(box: VBoxContainer) -> void:
	var row := Skylight.row(box)
	if _item.external:
		row.add_child(Skylight.label(_text("unpriced"),22,Palette.gold()))
		return
	for key in ["standard","premium"]:
		var active: bool = _item.quantity > 0 and _item.price == _item[key]
		var title: String = _words["retail."+key].format(_item)
		var btn := Style.button(row,"Goods"+key.capitalize(),("✓  " if active else "")+title,_send.bind(key,1))
		Skylight.fill(btn)
		btn.disabled = active or _item.quantity == 0
		if active:
			Style.paint(btn,true)
			btn.add_theme_stylebox_override("disabled",btn.get_theme_stylebox("normal"))
			btn.add_theme_color_override("font_disabled_color",Palette.on_primary())
	var withdraw := Style.button(row,"GoodsUnlist",_text("unlist"),_send.bind("unlist",1))
	withdraw.disabled = _item.quantity == 0

func _register(box: VBoxContainer, receipt: String) -> void:
	var inset := PanelContainer.new()
	inset.add_theme_stylebox_override("panel",Skylight.panel(Palette.night(),10))
	Skylight.fill(inset,true)
	box.add_child(inset)
	var offer := Skylight.column(Skylight.pad(inset,18,13),6)
	offer.alignment = BoxContainer.ALIGNMENT_CENTER
	var terms := Skylight.row(offer)
	var status: String = _words["retail.price" if _item.quantity > 0 else "retail.off"].format(_item)
	var price := Skylight.label(status,24,Palette.glow())
	Skylight.fill(price)
	terms.add_child(price)
	if not _item.external: terms.add_child(Skylight.label(_words["retail.budget"].format(_item),23,Color.WHITE))
	var reason := "retail.ready" if _item.can_sell else "retail.limit"
	if _item.external: reason = "goods.original"
	elif _item.served: reason = "retail.fulfilled"
	elif _item.quantity == 0: reason = "goods.waiting" if _item.current else "goods.history"
	elif _item.price > _item.budget: reason = "retail.over"
	var hint := Skylight.label(receipt if receipt else _words[reason],21,Palette.gold() if receipt else Skylight.FOG)
	hint.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	offer.add_child(hint)
	var checkout := Skylight.row(box)
	var sales := Skylight.label(_text("sales",_item),22,Color.WHITE)
	Skylight.fill(sales)
	sales.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	sales.tooltip_text = sales.text
	checkout.add_child(sales)
	var sell := Style.button(checkout,"GoodsSell",_text("sell"),_confirm.bind(true))
	sell.custom_minimum_size.x = 190
	Style.paint(sell,false,true)
	sell.disabled = not _item.can_sell or _item.served or _item.price > _item.budget or _item.quantity == 0

func _contents() -> void:
	if _popup: return
	_open()
	_popup.contents()

func _confirm(selling: bool) -> void:
	if _popup: return
	_step(0)
	var count := 1 if selling else _count.text.to_int()
	if count < 1: return
	_open()
	_popup.confirmed.connect(_send.bind("sell" if selling else "list",count),CONNECT_ONE_SHOT)
	_popup.confirmation(_built,selling,count,_model.dp)

func _send(action: String, count: int) -> void:
	close_modal()
	request.emit(action,_item.id,count)

func _open() -> void:
	_previous = get_viewport().gui_get_focus_owner()
	_body.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_DISABLED
	_body.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	_popup = GoodsPopup.new()
	add_child(_popup)
	_popup.setup(_words,_item)
	_popup.dismiss.connect(close_modal)
	modal.emit(true)

func close_modal() -> bool:
	if not _popup: return false
	_popup.hide()
	_popup.queue_free()
	_popup = null
	_body.focus_behavior_recursive = Control.FOCUS_BEHAVIOR_INHERITED
	_body.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_INHERITED
	modal.emit(false)
	if is_instance_valid(_previous) and _previous.is_visible_in_tree(): _previous.grab_focus()
	return true

func _text(key: String, values := {}) -> String:
	return _words["goods."+key].format(values)

func _clear(parent: Node) -> void:
	for child in parent.get_children():
		parent.remove_child(child)
		child.queue_free()
