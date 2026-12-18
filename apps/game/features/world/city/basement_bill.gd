extends ColorRect

## 只提交数量，收支、容量和可调度库存由后端在提交时再次核对。
signal dismiss
signal accept(count: int)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")

var _words: Dictionary
var _cash: int
var _price := 0
var _limit := 1
var _count := LineEdit.new()
var _minus: Button
var _plus: Button
var _confirm: Button
var _total: Label
var _balance: Label
var _settled := false

func setup(words: Dictionary, cash: int, store: Dictionary, action: String, item: Dictionary) -> void:
	name = "WarehouseBill"
	color = Color(Palette.night(),.72)
	mouse_filter = MOUSE_FILTER_STOP
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_words = words
	_cash = cash
	var center := CenterContainer.new()
	add_child(center)
	center.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	var sheet := PanelContainer.new()
	sheet.custom_minimum_size.x = 630
	sheet.add_theme_stylebox_override("panel",Skylight.sheet())
	center.add_child(sheet)
	var body := Skylight.column(Skylight.pad(sheet,32,28),16)
	var verb := action.trim_prefix("warehouse_")
	body.add_child(Skylight.label(_t("route_"+verb),27,Palette.ink()))
	if verb == "expand":
		_price = store.expand_cost
		body.add_child(Skylight.label(_t("next").format(store),22,Palette.muted()))
	else:
		_limit = item.limits[action]
		if verb in ["buy","deliver"]: _price = item.cost
		var title := Skylight.label(item.name,23,Palette.accent())
		title.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		title.max_lines_visible = 3
		title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		body.add_child(title)
		var lead := _t("maximum").format({"limit":_limit})
		if _price > 0: lead = _t("price").format(item)+"    ·    "+lead
		body.add_child(Skylight.label(lead,20,Palette.muted()))
		if _price > 0 and item.kind == "box":
			body.add_child(Skylight.label(_t("wholesale"),20,Palette.accent()))
		_quantity(body)
	var result := PanelContainer.new()
	result.add_theme_stylebox_override("panel",Skylight.panel(Palette.deep(),8))
	body.add_child(result)
	var line := Skylight.row(Skylight.pad(result,20,14),12)
	_total = Skylight.label("",24,Palette.gold())
	Skylight.fill(_total)
	line.add_child(_total)
	_balance = Skylight.label("",20,Color.WHITE)
	line.add_child(_balance)
	var actions := Skylight.row(body,16)
	var decline := _button(actions,"WarehouseCancel",_words["common.cancel"],dismiss.emit)
	_confirm = _button(actions,"WarehouseConfirm",_t("pay" if _price > 0 else "move"),_submit,true)
	_refresh("1")
	decline.call_deferred("grab_focus")

func _quantity(body: Control) -> void:
	var line := Skylight.row(body,14)
	_minus = _button(line,"WarehouseMinus","−",_step.bind(-1))
	_count.name = "WarehouseCount"
	_count.accessibility_name = _t("quantity")
	_count.custom_minimum_size.x = 154
	_count.alignment = HORIZONTAL_ALIGNMENT_CENTER
	_count.virtual_keyboard_type = LineEdit.KEYBOARD_TYPE_NUMBER
	_count.select_all_on_focus = true
	_count.add_theme_font_size_override("font_size",25)
	_count.add_theme_color_override("font_color",Color.WHITE)
	_count.add_theme_color_override("caret_color",Palette.glow())
	_count.add_theme_stylebox_override("normal",Skylight.panel(Palette.night(),8))
	_count.add_theme_stylebox_override("focus",Palette.ring())
	_count.text = "1"
	_count.text_changed.connect(_refresh)
	line.add_child(_count)
	_plus = _button(line,"WarehousePlus","+",_step.bind(1))
	_button(line,"WarehouseMax",_t("max"),_set_max)

func _button(row: Control, id: String, caption: String, callback: Callable, primary := false) -> Button:
	var btn := Skylight.button(caption,primary)
	btn.name = id
	Skylight.fill(btn)
	btn.pressed.connect(callback)
	row.add_child(btn)
	return btn

func _value(text: String) -> int:
	if text.length() > str(_limit).length() or not text.is_valid_int(): return 0
	var n := text.to_int()
	return n if n > 0 and n <= _limit else 0

func _step(delta: int) -> void:
	var value := _value(_count.text)
	_count.text = str(clampi(value+delta,1,_limit))
	_refresh(_count.text)

func _set_max() -> void:
	_count.text = str(_limit)
	_refresh(_count.text)

func _refresh(text: String) -> void:
	var value := _value(text)
	if _minus:
		_minus.disabled = value <= 1
		_plus.disabled = value == _limit
	_confirm.disabled = value == 0
	if value == 0:
		_total.text = _t("invalid").format({"limit":_limit})
		_balance.text = ""
	elif _price:
		var fee := value*_price
		_total.text = _t("total").format({"amount":fee})
		_balance.text = _t("after").format({"amount":_cash-fee})
	else:
		_total.text = _t("units").format({"count":value})
		_balance.text = _t("free")

func _submit() -> void:
	if _settled: return
	var value := _value(_count.text) if _minus else 1
	if value < 1: return
	_settled = true
	accept.emit(value)

func _t(key: String) -> String:
	return _words["basement."+key]
