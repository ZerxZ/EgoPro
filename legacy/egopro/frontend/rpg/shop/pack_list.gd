extends "res://frontend/rpg/stage_panel.gd"
## 所有卡片都可点击检查。卡池较大的 Mod 每页只实例化有限数量的条目。
signal inspect(index: int)
signal closed
signal grouped(enabled: bool)

const PackCard := preload("res://frontend/rpg/shop/pack_card.gd")
const PAGE_SIZE := 60
var _receipt: Dictionary
var _offset := 0
var _rows: GridContainer
var _scroll_view: ScrollContainer
var _page_no: Label
var _grouped := false


func _text(key: String, values: Dictionary = {}) -> String:
	return BackendBridge.format_ui_text("shop.receipt." + key, values)


func setup(context: Dictionary, receipt: Dictionary, area: Vector2, position_index: int, by_card: bool) -> void:
	_setup_font()
	_context = context
	_c = context.colors
	_scale = context.scale
	_receipt = receipt
	_grouped = by_card
	size_flags_vertical = SIZE_EXPAND_FILL
	color = _c.canvas
	var main := _column(self, 12)
	main.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_scroll_view = _scroll(main)
	var col := _column(_scroll_view, 14)
	var total := {"source": _text(receipt.source), "count": receipt.count, "total": receipt.cards.size()}
	var summary := BoxContainer.new()
	summary.vertical = area.x < 880 * _scale
	col.add_child(summary)
	_label(summary, _text("summary", total), 20, _c.ink, true, true)
	var payment := _text("payment" if receipt.paid else "no_charge", {"paid": receipt.paid, "balance": receipt.balance})
	var paid := _label(summary, payment, 19, _c.accent, true, true)
	if not summary.vertical: paid.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	_rows = GridContainer.new()
	_rows.columns = clampi(floori((area.x - 56) / (320 * _scale)), 1, 4)
	_rows.add_theme_constant_override("h_separation", 10)
	_rows.add_theme_constant_override("v_separation", 10)
	col.add_child(_rows)
	_label(col, _text("receipt_number", {"id": receipt.id.left(12).to_upper()}), 16, _c.muted)
	if receipt.cards.size() > PAGE_SIZE:
		var pager := _bar(main)
		_button(pager, BackendBridge.ui_text("rpg.common.previous"), _page.bind(-1), false, "", "previous")
		_page_no = _label(pager, "", 18, _c.ink, true)
		_page_no.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		_button(pager, BackendBridge.ui_text("rpg.common.next"), _page.bind(1), false, "", "next")
	var actions := _bar(main)
	_button(actions, _text("again"), inspect.emit.bind(0), false, "card", "again")
	_button(actions, _text("order" if by_card else "group"), _switch, false, "deck", "group")
	_button(actions, _text("closed"), closed.emit, true, "back", "close")
	if _grouped:
		var current: Dictionary = receipt.cards[position_index]
		position_index = receipt.groups.find_custom(func(group):
			var first: Dictionary = receipt.cards[group.first]
			return first.code == current.code and first.rarity == current.rarity)
	_offset = position_index - position_index % PAGE_SIZE
	_build_rows(position_index)


func _switch() -> void:
	_grouped = not _grouped
	grouped.emit(_grouped)
	_keys.group.text = _text("order" if _grouped else "group")
	_keys.group.tooltip_text = _keys.group.text
	_offset = 0
	_build_rows(0)


func _page(direction: int) -> void:
	_offset += direction * PAGE_SIZE
	_build_rows(_offset)


func _build_rows(selected: int) -> void:
	for child in _rows.get_children():
		child.hide()
		child.queue_free()
	for key in _keys.keys():
		if str(key).begins_with("card_"): _keys.erase(key)
	var total: int = _receipt.groups.size() if _grouped else _receipt.cards.size()
	if _page_no:
		_page_no.get_parent().visible = total > PAGE_SIZE
		_page_no.text = _text("page", {"page": 1 + floori(float(_offset) / PAGE_SIZE), "total": ceili(float(total) / PAGE_SIZE)})
		_keys.previous.disabled = _offset == 0
		_keys.next.disabled = _offset + PAGE_SIZE >= total
	for i in range(_offset, mini(_offset + PAGE_SIZE, total)):
		var index: int = _receipt.groups[i].first if _grouped else i
		var pull: Dictionary = _receipt.cards[index]
		var item := _button(_rows, "", inspect.emit.bind(index), false, "", "card_" + str(i))
		item.tooltip_text = pull.name
		item.custom_minimum_size.y = maxf(76, 62 * _scale + 14)
		var row := _bar(item)
		row.set_anchors_and_offsets_preset(PRESET_FULL_RECT, PRESET_MODE_MINSIZE, 8)
		row.mouse_filter = MOUSE_FILTER_IGNORE
		var rank := _label(row, pull.rarity, 17, PackCard.FOIL.get(pull.rarity, _c.sky), true)
		rank.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		rank.custom_minimum_size.x = 54 * _scale
		rank.size_flags_horizontal = SIZE_SHRINK_BEGIN
		rank.add_theme_stylebox_override("normal", StageSkin.box(_c.navy))
		var details := _column(row, 2)
		details.mouse_filter = MOUSE_FILTER_IGNORE
		_label(details, pull.name, 18, _c.ink, true)
		var info := _text("progress", pull)
		if _grouped: info = _text("counts", _receipt.groups[i])
		elif pull.guaranteed: info += "  ·  " + _text("guaranteed")
		_label(details, info, 15, _c.muted)
		if i == selected: item.call_deferred("grab_focus")
	if selected == _offset: _scroll_view.set_deferred("scroll_vertical", 0)
