extends "res://frontend/rpg/stage_panel.gd"
## 收据浏览器。确认报价是唯一付款入口。翻页只切换本地位置并查询对应卡片。
signal closed(message: String)
signal settled
signal locate(product_id: String)

const PackCard := preload("res://frontend/rpg/shop/pack_card.gd")
const Page := preload("res://frontend/rpg/shop/pack_list.gd")

var _receipt: Dictionary
var _offer: Dictionary
var _index := 0
var _listing := false
var _from_list := false
var _grouped := false
var _replay := false
var _message := ""
var _main: VBoxContainer
var _area := Vector2.ZERO


func _ready() -> void:
	_setup_font()


func confirm(host: Control, offer: Dictionary) -> void:
	_offer = offer
	show()
	refresh(host.call("market_context"), "")


func display(host: Control, receipt_id: String, replay: bool) -> void:
	_replay = replay
	_index = 0
	_listing = replay
	_receipt = BackendBridge.shop_pack_receipt(receipt_id)
	if _receipt.is_empty():
		_reset()
		closed.emit(_text("empty"))
		return
	show()
	_apply_context(host.call("market_context"))
	_render(true)


func _pay() -> void:
	if _offer.is_empty() or not visible: return
	var token: String = _offer.token
	_offer = {}
	var result: Dictionary = BackendBridge.shop_pack_confirm(token)
	_message = result.get("message", "")
	if not result.get("success", false):
		dismiss()
		return
	_receipt = BackendBridge.shop_pack_receipt(result.receipt_id)
	if _receipt.is_empty():
		dismiss()
		return
	_render(true)
	settled.emit()


func _reset() -> void:
	_offer = {}
	_receipt = {}
	_index = 0
	_message = ""
	_listing = false
	_from_list = false
	_grouped = false
	_replay = false
	_keys.clear()
	hide()
	if is_instance_valid(_main):
		_main.hide()
		_main.queue_free()


func dismiss(silent := false) -> void:
	if not visible: return
	if not _offer.is_empty(): BackendBridge.shop_pack_cancel(_offer.token)
	var message := _message
	_reset()
	if not silent: closed.emit(message)


func back() -> void:
	if _from_list and not _listing:
		_all()
	else:
		dismiss()


func _apply_context(context: Dictionary) -> void:
	_context = context.duplicate()
	_c = context.colors
	_scale = context.scale
	color = _c.canvas
	var inset: Vector4 = context.safe
	_area = size - Vector2(inset.x + inset.z + 48, inset.y + inset.w + 36)
	if _area.x < _area.y:
		_scale = maxf(_scale, minf(1.7, _area.x / 800.0))
	_context.scale = _scale


func refresh(context: Dictionary, current_id: String) -> void:
	if not visible: return
	if not _receipt.is_empty():
		if current_id != _receipt.id:
			_message = _text("empty")
			dismiss()
			return
		_receipt = BackendBridge.shop_pack_receipt(current_id)
		if _receipt.is_empty():
			dismiss()
			return
	var before := _area
	var last_scale := _scale
	var same: bool = _c == context.colors and _context.safe == context.safe
	_apply_context(context)
	if not _offer.is_empty() or before != _area or last_scale != _scale or not same:
		_render(false)


func _text(key: String, values: Dictionary = {}) -> String:
	return BackendBridge.format_ui_text("shop.receipt." + key, values)


func _input(event: InputEvent) -> void:
	if not visible: return
	if event.is_action_pressed("ui_cancel"):
		get_viewport().set_input_as_handled()
		back()
	elif not _receipt.is_empty() and not _listing:
		var step := 0
		if event is InputEventKey and event.pressed and not event.echo:
			if event.keycode == KEY_LEFT: step = -1
			if event.keycode == KEY_RIGHT: step = 1
		elif event is InputEventJoypadButton and event.pressed:
			if event.button_index == JOY_BUTTON_LEFT_SHOULDER: step = -1
			if event.button_index == JOY_BUTTON_RIGHT_SHOULDER: step = 1
		if step:
			get_viewport().set_input_as_handled()
			_turn(step)


func _turn(step: int) -> void:
	if _receipt.is_empty(): return
	if _index + step >= _receipt.cards.size():
		_all()
	elif _index + step >= 0:
		_index += step
		_render(true)


func _select(position: int) -> void:
	_index = position
	_listing = false
	_from_list = true
	_render(true)


func _all() -> void:
	_listing = true
	_from_list = false
	_render(false)


func _render(animate: bool) -> void:
	if is_instance_valid(_main):
		_main.hide()
		_main.queue_free()
	_keys = {}
	_main = _column(self, 14)
	var safe: Vector4 = _context.safe
	_main.position = Vector2(safe.x + 24, safe.y + 18)
	_main.size = _area
	var header := _bar(_main)
	header.custom_minimum_size.y = maxf(62, 36 * _scale)
	var cut := minf(_area.x * 0.52, 420 * _scale)
	header.draw.connect(StageSkin.header.bind(header, _c, cut))
	var name_label: String = _offer.name if not _offer.is_empty() else _receipt.name
	var title := _label(header, "   " + name_label, 22, Color.WHITE, true)
	title.size_flags_horizontal = SIZE_SHRINK_BEGIN
	title.custom_minimum_size.x = cut
	var caption := _text("quote") if not _offer.is_empty() else _text("receipt" if _replay else "open")
	var right := _label(header, caption + "   ", 19, _c.ink, true)
	right.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	if _listing:
		var page := Page.new()
		page.theme = theme
		_main.add_child(page)
		page.setup(_context, _receipt, _area, _index, _grouped)
		page.grouped.connect(func(is_grouped: bool): _grouped = is_grouped)
		page.inspect.connect(_select)
		page.closed.connect(dismiss)
	else:
		_present(animate)


func _present(animate: bool) -> void:
	var portrait := _area.x < _area.y
	var split := BoxContainer.new()
	split.vertical = portrait
	split.size_flags_vertical = SIZE_EXPAND_FILL
	split.add_theme_constant_override("separation", 16)
	_main.add_child(split)
	var card := PackCard.new()
	split.add_child(card)
	card.size_flags_stretch_ratio = 0.88 if portrait else 1.18
	var info := _column(_scroll(split), 14)
	var actions := _bar(_main)
	if not _offer.is_empty():
		card.setup(_c, _font, {}, {}, false)
		_label(info, _offer.name, 28, _c.ink, true, true)
		_label(info, _text("details", _offer), 19, _c.muted, false, true)
		_label(info, _text("charge", _offer), 30, _c.accent, true, true)
		_label(info, _text("after", _offer), 19, _c.ink, true, true)
		_label(info, _text("confirmation"), 17, _c.muted, false, true)
		_button(actions, _text("cancel"), dismiss, false, "back", "cancel").call_deferred("grab_focus")
		_button(actions, _text("pay"), _pay, true, "pack", "confirm")
		return
	var selected: Dictionary = _receipt.cards[_index]
	var detail: Dictionary = BackendBridge.shop_pack_card(_receipt.id, _index)
	if detail.is_empty():
		dismiss()
		return
	card.name = "Card"
	card.setup(_c, _font, selected, detail, animate and not BackendBridge.get_reduced_motion())
	card.turn.connect(_turn)
	var counts := {"index": _index + 1, "total": _receipt.cards.size()}
	var rank: String = selected.rarity_label
	if selected.guaranteed: rank += "   /   " + _text("guaranteed")
	_label(info, rank, 20, _c.accent, true, true)
	_label(info, selected.name, 29, _c.ink, true, true)
	_label(info, _text("progress", selected) + "     " + _text("position", counts), 18, _c.ink, true, true)
	var change := _text("stock_change", selected)
	if selected.before == 0: change += "   ·   " + _text("first")
	_label(info, change, 19, _c.accent, true, true)
	_label(info, _text("now", {"count": detail.stock}) + "    /    " + _text("market", {"price": selected.market_price}), 17, _c.ink, false, true)
	if not detail.decks.is_empty():
		_label(info, _text("sources", {"decks": "、".join(detail.decks)}), 17, _c.ink, false, true)
		_button(info, _text("locate", {"name": detail.product_name}), locate.emit.bind(detail.product_id), false, "deck", "locate")
	if not detail.description.is_empty():
		_label(info, detail.description, 17, _c.ink, false, true)
	_label(info, "#%s    ·    %s" % [selected.code, _text("tap")], 16, _c.muted, false, true)
	_button(actions, _text("closed"), dismiss, false, "", "close")
	_button(actions, _text("previous"), _turn.bind(-1), false, "", "previous").disabled = _index == 0
	if _index + 1 < _receipt.cards.size():
		_button(actions, _text("all"), _all, false, "", "all")
		_button(actions, _text("next"), _turn.bind(1), true, "", "next").call_deferred("grab_focus")
	else:
		_button(actions, _text("all"), _all, true, "", "all").call_deferred("grab_focus")
