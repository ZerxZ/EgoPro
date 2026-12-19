extends ColorRect

## 公寓租金对账独立模态窗：仅核对租约与欠租账目，不展示住户个人钱包总额，不自行释放。
signal dismissed
signal confirmed(action: String, data: Dictionary)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Portrait := preload("invite_portrait.gd")
const Agreement := preload("rent_agreement.gd")

var _words: Dictionary = {}
var _housing: Dictionary = {}
var _accounts: Array = []
var _selected_id := ""
var _terms: Agreement
var _portrait: Portrait

var _sheet: PanelContainer
var _header_block: VBoxContainer
var _close_btn: Button
var _scroll: ScrollContainer
var _body: VBoxContainer
var _split: BoxContainer
var _detail_box: VBoxContainer
var _tween: Tween

func setup(words: Dictionary, housing: Dictionary) -> void:
	name = "RentAccounts"
	_words = words
	_housing = housing
	_accounts = housing.accounts

	color = Color(Palette.night(), 0.72)
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_STOP

	var center := CenterContainer.new()
	center.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	center.mouse_filter = Control.MOUSE_FILTER_PASS
	add_child(center)

	_sheet = PanelContainer.new()
	_sheet.name = "RentAccountsSheet"
	_sheet.mouse_filter = Control.MOUSE_FILTER_STOP
	_sheet.add_theme_stylebox_override("panel", Skylight.sheet())
	center.add_child(_sheet)

	var frame := Skylight.column(Skylight.pad(_sheet, 28, 22), 14)
	Skylight.fill(frame)
	Skylight.fill(frame, true)

	_header_block = Skylight.column(frame, 8)
	_build_header(_header_block)
	_header_block.add_child(HSeparator.new())

	_scroll = ScrollContainer.new()
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_scroll.vertical_scroll_mode = ScrollContainer.SCROLL_MODE_AUTO
	_scroll.follow_focus = true
	Skylight.fill(_scroll)
	Skylight.fill(_scroll, true)
	frame.add_child(_scroll)

	_body = Skylight.column(_scroll, 14)
	Skylight.fill(_body)

	if _accounts.is_empty():
		_build_empty(_body)
	else:
		_build_accounts(_body)

	resized.connect(_arrange)
	_body.minimum_size_changed.connect(_arrange)
	_arrange()
	_arrange.call_deferred()
	_play_entrance()
	_focus_control.call_deferred(_close_btn)

func _exit_tree() -> void:
	if _tween:
		_tween.kill()
		_tween = null

func cancel() -> bool:
	return _terms != null and _terms.cancel()

func _build_header(parent: Control) -> void:
	var top := Skylight.row(parent, 14)
	var title := Skylight.label(_t("title"), 30, Palette.ink())
	top.add_child(title)

	var arrears := int(_housing.get("arrears", 0))
	var summary := PanelContainer.new()
	summary.visible = _accounts.size() > 1
	summary.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	var badge_style := Skylight.panel(
		Palette.deep() if arrears > 0 else Palette.paper().lerp(Palette.ink(), 0.08),
		8
	)
	if arrears > 0:
		badge_style.border_width_left = 4
		badge_style.border_color = Palette.gold()
	summary.add_theme_stylebox_override("panel", badge_style)
	var summary_text := _t("arrears_total", {"arrears": arrears}) if arrears > 0 else _t("arrears_none")
	var summary_color := Palette.gold() if arrears > 0 else Palette.muted()
	Skylight.pad(summary, 12, 5).add_child(Skylight.label(summary_text, 19, summary_color))
	top.add_child(summary)

	var spacer := Control.new()
	spacer.mouse_filter = Control.MOUSE_FILTER_IGNORE
	Skylight.fill(spacer)
	top.add_child(spacer)

	_close_btn = Skylight.button(_t("close"), false)
	_close_btn.name = "CloseAccounts"
	_close_btn.custom_minimum_size = Vector2(118, 52)
	_close_btn.add_theme_font_size_override("font_size", 20)
	_close_btn.accessibility_name = _close_btn.text
	_close_btn.pressed.connect(dismissed.emit)
	top.add_child(_close_btn)

func _build_empty(parent: Control) -> void:
	var box := PanelContainer.new()
	var style := Skylight.panel(Palette.deep(), 12)
	style.border_width_top = 3
	style.border_color = Palette.glow()
	box.add_theme_stylebox_override("panel", style)
	var msg := Skylight.label(_t("empty"), 21, Color.WHITE)
	msg.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	Skylight.pad(box, 22, 24).add_child(msg)
	parent.add_child(box)

func _build_accounts(parent: Control) -> void:
	var tabs := HFlowContainer.new()
	tabs.add_theme_constant_override("h_separation", 14)
	tabs.add_theme_constant_override("v_separation", 8)
	if _accounts.size() > 6:
		var list := ScrollContainer.new()
		list.custom_minimum_size.y = 126
		list.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
		list.follow_focus = true
		list.scroll_deadzone = 14
		parent.add_child(list)
		Skylight.fill(tabs)
		list.add_child(tabs)
	else:
		parent.add_child(tabs)
	tabs.visible = _accounts.size() > 1
	var group := ButtonGroup.new()
	for account: Dictionary in _accounts:
		if account.due > 0 and _selected_id.is_empty(): _selected_id = account.id
		var text: String = account.name
		if account.due > 0:
			text += "   ·   "+_t("balance", account)
		elif account.free:
			text += "   ·   "+_t("free")
		var button := Skylight.button(text)
		button.name = "Account_"+account.id
		button.toggle_mode = true
		button.button_group = group
		for state in ["pressed","hover_pressed"]:
			var active := Skylight.panel(Palette.deep(),7)
			active.border_width_bottom = 4
			active.border_color = Palette.primary()
			button.add_theme_stylebox_override(state,active)
			button.add_theme_color_override("font_"+state+"_color",Color.WHITE)
		button.custom_minimum_size = Vector2(158,52)
		button.add_theme_font_size_override("font_size",20)
		tabs.add_child(button)
		button.pressed.connect(_show_account.bind(account))
	if _selected_id.is_empty(): _selected_id = _accounts.front().id
	tabs.get_node("Account_"+_selected_id).set_pressed_no_signal(true)

	_split = BoxContainer.new()
	_split.add_theme_constant_override("separation",24)
	Skylight.fill(_split)
	parent.add_child(_split)
	_detail_box = Skylight.column(_split,16)
	Skylight.fill(_detail_box)
	_detail_box.alignment = BoxContainer.ALIGNMENT_CENTER
	for account: Dictionary in _accounts:
		if account.id == _selected_id:
			_show_account(account)
			break

func _show_account(account: Dictionary) -> void:
	_selected_id = account.id
	for child in _detail_box.get_children():
		_detail_box.remove_child(child)
		child.queue_free()
	if _portrait:
		_split.remove_child(_portrait)
		_portrait.queue_free()
		_portrait = null
	_terms = null
	var is_free: bool = account.free
	var rent: int = account.rent
	var due: int = account.due
	var here: bool = account.here
	var y_due: int = account.yesterday_due
	var y_paid: int = account.yesterday_paid
	var has_receipt: bool = account.has_receipt
	if account.portrait and ResourceLoader.exists(account.portrait):
		_portrait = Portrait.new()
		_split.add_child(_portrait)
		_split.move_child(_portrait,0)
		_portrait.setup(load(account.portrait),"due" if here and due else "normal")
		_portrait.custom_minimum_size = Vector2(300,338)
		if not here: _portrait.modulate = Color(0.82,0.87,0.94,0.84)

	var who := Skylight.column(_detail_box,3)
	var name_row := Skylight.row(who,14)
	var title := Skylight.label(account.name,30,Palette.ink())
	title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Skylight.fill(title)
	name_row.add_child(title)
	var badge := PanelContainer.new()
	badge.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	badge.add_theme_stylebox_override("panel",Skylight.panel(Palette.deep(),6))
	var presence := "reunion" if account.reunion else "here" if here else "away"
	Skylight.pad(badge,12,4).add_child(Skylight.label(_t(presence),
		18,Palette.glow() if here else Color.WHITE))
	name_row.add_child(badge)
	var lease_text := _lease_summary(account.address, is_free, rent, due)
	var lease_lbl := Skylight.label(lease_text, 19, Palette.muted())
	lease_lbl.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	who.add_child(lease_lbl)

	var ledger := PanelContainer.new()
	var ledger_style := Skylight.panel(Palette.deep(), 12)
	ledger_style.border_width_top = 4
	ledger_style.border_color = Palette.gold() if due > 0 else Palette.glow()
	ledger.add_theme_stylebox_override("panel", ledger_style)
	var ledger_col := Skylight.column(Skylight.pad(ledger, 18, 14), 10)
	_detail_box.add_child(ledger)

	_ledger_row(
		ledger_col,
		_t("field_yesterday"),
		_yesterday_summary(has_receipt, y_paid, y_due),
		Palette.gold() if (has_receipt and y_due > 0 and y_paid < y_due) else Color.WHITE
	)
	var due_text := _t("due_amount", {"due": due}) if due > 0 else _t("due_zero")
	_ledger_row(ledger_col, _t("field_due"), due_text, Palette.gold() if due > 0 else Color.WHITE, true)

	if due > 0:
		_terms = Agreement.new()
		_detail_box.add_child(_terms)
		_terms.setup(_words,account)
		_terms.confirmed.connect(confirmed.emit)
	_arrange.call_deferred()

func _ledger_row(parent: Control, label_text: String, value_text: String, value_color: Color, emphasize := false) -> void:
	var block := Skylight.column(parent, 2)
	block.add_child(Skylight.label(label_text, 17, Palette.glow()))
	var value := Skylight.label(value_text, 28 if emphasize else 20, value_color)
	if emphasize:
		var emphasis_font := _font("card_emphasis")
		if emphasis_font:
			value.add_theme_font_override("font", emphasis_font)
	value.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	block.add_child(value)

func _lease_summary(suite: String, is_free: bool, rent: int, due: int) -> String:
	if suite.is_empty():
		return _t("moved_out_due") if due > 0 else _t("moved_out_settled")
	if is_free:
		return _t("suite_free", {"suite": suite})
	return _t("suite_paid", {"suite": suite, "rent": rent})

func _yesterday_summary(has_receipt: bool, paid: int, due: int) -> String:
	if not has_receipt:
		return _t("yesterday_none")
	if due <= 0 and paid <= 0:
		return _t("yesterday_free")
	if paid >= due:
		return _t("yesterday_paid_full", {"paid": paid, "due": due})
	return _t("yesterday_paid_short", {"paid": paid, "due": due})

func _arrange() -> void:
	if not _sheet or size.x <= 0.0 or size.y <= 0.0:
		return
	var max_w := clampf(size.x - 48.0, 320.0, 960.0)
	_sheet.custom_minimum_size.x = max_w
	var stacked := max_w < 720.0 or size.y > size.x * 1.05
	if _split:
		_split.vertical = stacked
	if _portrait: _portrait.visible = not stacked
	var max_sheet_h := maxf(280.0, size.y - 48.0)
	var header_h := _header_block.get_combined_minimum_size().y if _header_block else 96.0
	var available_h := maxf(180.0, max_sheet_h - header_h - 68.0)
	var content_h := _body.get_combined_minimum_size().y + 8.0 if _body else available_h
	_scroll.custom_minimum_size.y = minf(content_h, available_h)

func _play_entrance() -> void:
	var tree := get_tree()
	if not tree or not tree.root or tree.root.get_meta("reduce_motion", false):
		return
	var target_alpha := color.a
	color.a = 0.0
	_sheet.modulate.a = 0.0
	_tween = create_tween().set_parallel(true).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
	_tween.tween_property(self, "color:a", target_alpha, 0.14)
	_tween.tween_property(_sheet, "modulate:a", 1.0, 0.16)

func _focus_control(target: Control) -> void:
	if is_instance_valid(target) and target.is_inside_tree() and target.is_visible_in_tree():
		if target.get_focus_mode_with_override() != Control.FOCUS_NONE:
			target.grab_focus()

func _font(meta_key: String) -> Font:
	var tree := get_tree()
	if tree and tree.root and tree.root.has_meta(meta_key):
		return tree.root.get_meta(meta_key) as Font
	return null

func _t(key: String, params: Dictionary = {}) -> String:
	var raw := str(_words.get("rent_accounts." + key, ""))
	if raw.is_empty() or params.is_empty():
		return raw
	return raw.format(params)
