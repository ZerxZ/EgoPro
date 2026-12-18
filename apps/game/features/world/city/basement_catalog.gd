extends HBoxContainer

## 按实物所在位置浏览，最后一栏是可采购目录。物品上限和金额均来自当前仓库快照。
signal order(action: String, item: Dictionary)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Desk := preload("../booster/counter_style.gd")
const Product := preload("../retail/goods_product.gd")
const Selection := preload("basement_selection.gd")

var _store: Dictionary
var _words: Dictionary
var _tab: String
var _kind: String
var _search := LineEdit.new()
var _scroll := ScrollContainer.new()
var _cards := GridContainer.new()
var _tabs := {}
var _kinds := {}
var _selected := ""
var _active: Button
var _empty: Label
var _detail := Selection.new()

func setup(words: Dictionary, store: Dictionary, state: Dictionary) -> void:
	_words = words
	_store = store
	_tab = state.tab
	_kind = state.get("kind","all")
	_selected = state.get("selected",state.get("id",""))
	add_theme_constant_override("separation",18)
	var glass := PanelContainer.new()
	glass.add_theme_stylebox_override("panel",Desk.glass(.96))
	Skylight.fill(glass)
	add_child(glass)
	var body := Skylight.column(Skylight.pad(glass,20,19),15)
	var tabs := Skylight.row(body,10)
	for id: String in ["stored","personal","shelf","buy"]:
		var button := Desk.button(tabs,"WarehouseTab_"+id,_t("tab_"+id),_change_tab.bind(id))
		Skylight.fill(button)
		_tabs[id] = button
	var filter_row := Skylight.row(body,8)
	for id: String in ["all","pack","box","single"]:
		var chip := Desk.button(filter_row,"WarehouseFilter_"+id,_t(id),_change_kind.bind(id))
		chip.custom_minimum_size = Vector2(102,50)
		_kinds[id] = chip
	_search.name = "WarehouseSearch"
	_search.placeholder_text = _t("search")
	_search.text = state.get("keyword","")
	_search.accessibility_name = _t("search")
	_search.clear_button_enabled = true
	_search.add_theme_font_size_override("font_size",21)
	_search.add_theme_color_override("font_color",Color.WHITE)
	_search.add_theme_color_override("font_placeholder_color",Color(Palette.glow(),.78))
	_search.add_theme_color_override("caret_color",Palette.glow())
	var field := Skylight.panel(Palette.night(),8)
	field.set_content_margin_all(9)
	_search.add_theme_stylebox_override("normal",field)
	_search.add_theme_stylebox_override("focus",Palette.ring())
	_search.text_changed.connect(func(_value: String): _populate())
	Skylight.fill(_search)
	filter_row.add_child(_search)
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_scroll.follow_focus = true
	_scroll.resized.connect(_fit)
	Skylight.fill(_scroll,true)
	body.add_child(_scroll)
	_cards.add_theme_constant_override("h_separation",10)
	_cards.add_theme_constant_override("v_separation",10)
	Skylight.fill(_cards)
	_scroll.add_child(_cards)
	_empty = Skylight.label("",23,Color.WHITE)
	_empty.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_empty.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	Skylight.fill(_empty,true)
	body.add_child(_empty)
	_capacity(body)
	add_child(_detail)
	_detail.order.connect(func(action: String, item: Dictionary): order.emit(action,item))
	_populate()
	_tabs[_tab].call_deferred("grab_focus")
	if state.has("scroll"): _scroll.set_deferred("scroll_vertical",int(state.scroll))
	elif _active: _scroll.call_deferred("ensure_control_visible",_active)

func bookmark() -> Dictionary:
	return {"tab":_tab,"kind":_kind,"keyword":_search.text,"id":_selected,"scroll":_scroll.scroll_vertical}

func _capacity(body: Control) -> void:
	var row := Skylight.row(body,22)
	var space := Skylight.column(row,8)
	Skylight.fill(space)
	space.add_child(Skylight.label(_t("racks").format(_store),20,Color.WHITE))
	var meter := ProgressBar.new()
	meter.custom_minimum_size.y = 11
	meter.show_percentage = false
	meter.max_value = _store.capacity
	meter.value = _store.used
	meter.add_theme_stylebox_override("background",Skylight.panel(Palette.night(),6))
	var full: bool = _store.used >= _store.capacity
	meter.add_theme_stylebox_override("fill",Skylight.panel(Palette.gold() if full else Palette.glow(),6))
	space.add_child(meter)
	var at_limit: bool = _store.rows >= _store.max_rows
	var label := _t("max_rows") if at_limit else _t("expand").format(_store)
	var expand := Desk.button(row,"WarehouseExpand",label,func(): order.emit("warehouse_expand",{}))
	expand.disabled = not _store.can_expand

func _fit() -> void:
	_cards.columns = clampi(floori((_scroll.size.x-20)/274.0),1,5)

func _change_tab(tab: String) -> void:
	if _tab == tab: return
	_tab = tab
	_populate()

func _change_kind(kind: String) -> void:
	_kind = kind
	_populate()

func _populate() -> void:
	for key in _tabs: Desk.paint(_tabs[key],key == _tab)
	for key in _kinds: Desk.paint(_kinds[key],key == _kind)
	_active = null
	for node in _cards.get_children():
		_cards.remove_child(node)
		node.queue_free()
	_scroll.scroll_vertical = 0
	var first: Dictionary = {}
	var picked: Dictionary = {}
	var query := _search.text.strip_edges()
	for item: Dictionary in _store.items:
		if _tab == "buy":
			if not item.can_buy: continue
		elif int(item[_tab]) <= 0: continue
		if _kind != "all" and item.kind != _kind: continue
		if not query.is_empty() and str(item.name).findn(query) < 0 and str(item.id).findn(query) < 0: continue
		var cell := _cell(item)
		if first.is_empty(): first = item
		if item.id == _selected:
			picked = item
			_active = cell
	_empty.visible = first.is_empty()
	_scroll.visible = not first.is_empty()
	if first.is_empty():
		_empty.text = _t("no_match" if _kind != "all" or not query.is_empty() else "empty_"+_tab)
		_selected = ""
		_detail.show_item(_words,_tab,{})
		return
	if picked.is_empty(): _select(first,_cards.get_child(0))
	else: _select(picked,_active)

func _cell(item: Dictionary) -> Button:
	var btn := Button.new()
	btn.name = "WarehouseItem_"+str(item.id).replace(":","_")
	btn.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	btn.add_theme_stylebox_override("focus",Palette.ring())
	btn.pressed.connect(_select.bind(item,btn))
	Desk.paint(btn)
	_cards.add_child(btn)
	Skylight.fill(btn)
	btn.custom_minimum_size.y = 116
	var inset := Skylight.pad(btn,10,10)
	inset.mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED
	inset.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	var line := Skylight.row(inset,11)
	var art := Product.thumbnail(item.art)
	art.custom_minimum_size.x = 68
	line.add_child(art)
	var info := Skylight.column(line,3)
	info.alignment = BoxContainer.ALIGNMENT_CENTER
	Skylight.fill(info)
	var title := Skylight.label(item.name,20,Color.WHITE)
	title.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	title.max_lines_visible = 2
	title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	info.add_child(title)
	var qty := _t("unit_price").format(item) if _tab == "buy" else _t("units").format({"count":item[_tab]})
	var caption := _t(item.kind)+"  ·  "+qty
	info.add_child(Skylight.label(caption,18,Palette.glow()))
	btn.tooltip_text = item.name
	btn.accessibility_name = item.name+"  "+caption
	return btn

func _select(item: Dictionary, btn: Button) -> void:
	if _active: Desk.paint(_active)
	_selected = item.id
	_active = btn
	for key in ["normal","hover","pressed"]:
		var bg := btn.get_theme_stylebox(key) as StyleBoxFlat
		bg.bg_color = Palette.deep().lerp(Palette.glow(),.23 if key == "hover" else .15)
		bg.set_border_width_all(3)
		bg.border_color = Palette.glow()
	_detail.show_item(_words,_tab,item)

func _t(key: String) -> String:
	return _words["basement."+key]
