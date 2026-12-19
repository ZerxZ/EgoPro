extends VBoxContainer

## 当面询问或免去旧账。任何离开、改选或撤回都只改变当前视图。
signal confirmed(action: String, data: Dictionary)
const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")

var _words: Dictionary
var _account: Dictionary
var _pending := ""
var _sent := false

func setup(words: Dictionary, account: Dictionary) -> void:
	_words = words
	_account = account
	add_theme_constant_override("separation",14)
	_offer()

func cancel() -> bool:
	if _pending.is_empty(): return false
	var restore := _pending
	_pending = ""
	_offer()
	find_child(restore,true,false).grab_focus.call_deferred()
	return true

func _reset() -> void:
	for child in get_children():
		remove_child(child)
		child.queue_free()

func _offer() -> void:
	_reset()
	var can_collect: bool = _account.here and _account.payable > 0
	var full: bool = _account.payable >= _account.due
	var note: String
	if _account.here:
		var mood := "full" if full else "partial" if can_collect else "later"
		var key := "lease_talk.%s_%s" % [_account.id,mood]
		note = _words.get(key,_words["lease_talk.default_"+mood]).format(_account)
	elif _account.local and not _account.suite:
		note = _words["neighbor.due"]
	else:
		note = _text("note_away" if _account.suite else "note_departed")
	_message(note)
	var row := Skylight.row(self,16)
	_button(row,"WaiveRent",_text("waive")).pressed.connect(_ask.bind(true))
	if _account.suite or _account.here:
		var caption := _text("collect_full" if full else "collect_partial") if can_collect else _text("collect_need_here" if not _account.here else "collect_unavailable")
		var collect := _button(row,"CollectRent",caption,can_collect)
		collect.disabled = not can_collect
		collect.pressed.connect(_ask.bind(false))

func _ask(waive: bool) -> void:
	_reset()
	_pending = "WaiveRent" if waive else "CollectRent"
	var amount: int = _account.due if waive else _account.payable
	var params := {"amount": amount,"remain": _account.due - amount,"name": _account.name}
	var kind := "waive" if waive else "collect_full" if amount == _account.due else "collect_partial"
	var detail_key := "detail_"+kind
	if not _account.suite and not waive:
		detail_key = "departed_full" if params.remain == 0 else "departed_partial"
	_message(_text("ask_"+kind,params),_text(detail_key,params))
	var row := Skylight.row(self,16)
	var safe := _button(row,"CancelRentAccount",_text("cancel_action"),true)
	safe.pressed.connect(cancel)
	safe.grab_focus.call_deferred()
	var accept := _button(row,"ConfirmRentAccount",_text("confirm_"+kind,params))
	accept.pressed.connect(func():
		if _sent: return
		_sent = true
		confirmed.emit("housing_waive" if waive else "housing_collect",{"id":_account.id,"amount":amount})
		_sent = false)

func _message(body: String, detail := "") -> void:
	var box := PanelContainer.new()
	var sheet := Skylight.panel(Palette.paper().lerp(Palette.primary(),0.11),8)
	sheet.border_width_left = 4
	sheet.border_color = Palette.primary()
	box.add_theme_stylebox_override("panel",sheet)
	add_child(box)
	var column := Skylight.column(Skylight.pad(box,16,12),6)
	for line: String in [body,detail]:
		if line.is_empty(): continue
		var main := line == body
		var label := Skylight.label(line,22 if main else 19,Palette.ink() if main else Palette.muted())
		label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		column.add_child(label)

func _button(parent: Control, id: String, caption: String, primary := false) -> Button:
	var btn := Skylight.button(caption,primary)
	btn.name = id
	btn.custom_minimum_size = Vector2(0,58)
	btn.add_theme_font_size_override("font_size",21)
	btn.accessibility_name = caption
	Skylight.fill(btn)
	parent.add_child(btn)
	return btn

func _text(key: String, params: Dictionary = {}) -> String:
	return _words["rent_accounts."+key].format(_account if params.is_empty() else params)
