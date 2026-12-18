extends ColorRect

signal closed
signal chosen(action: String, data: Dictionary)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Fields := preload("res://generated/egogui/estate_fields.gd")
var _words: Dictionary
var _estate: Dictionary
var _cash: int
var _body: VBoxContainer
var _names := Fields.new()
var _save: Button
var _payments: Dictionary[String, Button] = {}
var _hint: Label
var _details: VBoxContainer
var _pay_form: VBoxContainer
var _source: Button
var _amount: LineEdit
var _account := ""
var _review: Button
var _notice: Label
var _confirmed := false
var _sent := false

func setup(model: Dictionary) -> void:
	name = "EstatePanel"
	_words = model.text
	_estate = model.estate
	_cash = model.dp
	color = Color(Palette.night(),.59)
	var center := CenterContainer.new()
	add_child(center)
	center.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	var sheet := PanelContainer.new()
	sheet.custom_minimum_size.x = 888
	center.add_child(sheet)
	sheet.add_theme_stylebox_override("panel",Skylight.sheet())
	_body = Skylight.column(Skylight.pad(sheet,34,26),18)
	var top := Skylight.row(_body)
	var title := Skylight.label(_t("menu"),34,Palette.ink())
	Skylight.fill(title)
	top.add_child(title)
	top.add_child(Skylight.label(_t("owner").format(model),23,Palette.muted()))
	var done := _button(top,"EstateClose",_words["common.back"],closed.emit)
	var panel := PanelContainer.new()
	_body.add_child(panel)
	var ink := Skylight.panel(Palette.deep(),12)
	ink.border_width_left = 6
	ink.border_color = Palette.primary()
	panel.add_theme_stylebox_override("panel",ink)
	var banner := Skylight.row(Skylight.pad(panel,24,16))
	var total := Skylight.column(banner,3)
	Skylight.fill(total)
	total.add_child(Skylight.label(_t("contract")+"    /    "+_t("outstanding"),21,Palette.glow()))
	total.add_child(Skylight.label(Fields.money(_estate.debt)+" DP",37,Color.WHITE))
	banner.add_child(Skylight.label(_t("balance").format({"cash":Fields.money(_cash)}),25,Palette.gold()))
	_details = Skylight.column(_body,11)
	_account_row("fees")
	_account_row("principal")
	_hint = Skylight.label(_t("explain"),20,Palette.muted())
	_details.add_child(_hint)
	_details.add_child(HSeparator.new())
	_details.add_child(_names)
	_names.setup(_words,_estate)
	_names.changed.connect(_refresh)
	var row := Skylight.row(_details)
	var summary := Skylight.column(row,3)
	Skylight.fill(summary)
	var reply: String = model.get("estate_reply","")
	if reply: summary.add_child(Skylight.label(_t("saved" if reply == "estate_rename" else "received"),21,Palette.accent()))
	summary.add_child(Skylight.label(_t("entry"),20,Palette.muted()))
	_save = _button(row,"EstateSave",_t("save"),_rename,true)
	_refresh()
	done.grab_focus.call_deferred()

func _account_row(key: String) -> void:
	var row := Skylight.row(_details,24)
	var label := Skylight.label(_t(key),24,Palette.ink())
	Skylight.fill(label)
	row.add_child(label)
	row.add_child(Skylight.label(Fields.money(_estate[key])+" DP",26,Palette.ink()))
	var pay := _button(row,"EstatePay_"+key,_t("pay" if _estate[key] else "paid"),_open.bind(key))
	_payments[key] = pay

func _refresh() -> void:
	var changed: bool = _names.shop.text != _estate.shop or _names.apartment.text != _estate.apartment
	_save.disabled = not _names.valid() or not changed
	_hint.text = _t("save_first" if changed else "explain")
	for key in _payments:
		_payments[key].disabled = changed or not _estate[key] or _cash == 0

func _rename() -> void:
	chosen.emit("estate_rename",{"id":_names.apartment.text,"shop":_names.shop.text})

func _open(key: String) -> void:
	_source = find_child("EstatePay_"+key,true,false)
	_account = key
	_confirmed = false
	_details.hide()
	_pay_form = Skylight.column(_body,18)
	_pay_form.add_child(Skylight.label(_t(key)+"    /    "+_t("limits").format({"max":Fields.money(_limit())}),26,Palette.ink()))
	var values := Skylight.row(_pay_form)
	_amount = LineEdit.new()
	_amount.name = "Repayment"
	_amount.placeholder_text = _t("pay_hint")
	_amount.max_length = 10
	_amount.virtual_keyboard_type = LineEdit.KEYBOARD_TYPE_NUMBER
	_amount.add_theme_font_size_override("font_size",27)
	_amount.select_all_on_focus = true
	Skylight.fill(_amount)
	values.add_child(_amount)
	_button(values,"EstateMax",_t("repay_all"),_maximum)
	_notice = Skylight.label("",23,Palette.accent())
	_pay_form.add_child(_notice)
	var row := Skylight.row(_pay_form,18)
	var back := _button(row,"EstateCancel",_words["common.cancel"],cancel)
	_review = _button(row,"EstateReview",_t("review"),_submit,true)
	for item in [back,_review]: Skylight.fill(item)
	_amount.text_changed.connect(_input_value)
	_input_value("")
	_amount.grab_focus()

func _maximum() -> void:
	_amount.text = str(_limit())
	_input_value(_amount.text)

func _limit() -> int:
	return mini(_cash,_estate[_account])

func _input_value(value: String) -> void:
	_confirmed = false
	_review.text = _t("review")
	_review.disabled = not value.is_valid_int() or value.to_int() < 1 or value.to_int() > _limit()
	_notice.text = "" if value.is_empty() else _words["error.estate_payment"] if _review.disabled else _t("after").format(
		{"amount":Fields.money(value.to_int()),"cash":Fields.money(_cash-value.to_int())})

func _submit() -> void:
	if _sent or _review.disabled: return
	if not _confirmed:
		_confirmed = true
		_review.text = _t("confirm")+"   "+Fields.money(_amount.text.to_int())+" DP"
		_pay_form.find_child("EstateCancel",true,false).grab_focus()
		return
	_sent = true
	chosen.emit("estate_pay",{"id":_account,"count":_amount.text.to_int()})
	_sent = false

func cancel() -> bool:
	if not _pay_form: return false
	_pay_form.hide()
	_pay_form.queue_free()
	_pay_form = null
	_details.show()
	_source.grab_focus()
	return true

func _button(parent: Control, key: String, caption: String, action: Callable, primary := false) -> Button:
	var item := Skylight.button(caption,primary)
	item.name = key
	item.custom_minimum_size = Vector2(135,56)
	parent.add_child(item)
	item.pressed.connect(action)
	return item

func _t(key: String) -> String:
	return _words["estate."+key]
