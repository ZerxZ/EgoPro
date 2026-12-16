extends VBoxContainer
## 同一购物车按商品键原位更新。数量、选中状态与金额只读宿主回传的快照。

signal requested(verb: String, key: String)
signal quantity_changed(key: String, count: String)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const CardTexture := preload("res://generated/egogui/cards/card_texture.gd")
const ROSE := Color("ffacaa")

var _words: Dictionary
var _phase := ""
var _tall := false
var _edit_scroll := 0
var _title: Label
var _hint: Label
var _all: Button
var _scroll := ScrollContainer.new()
var _list: VBoxContainer
var _empty: Label
var _rows: Dictionary[String,Dictionary] = {}
var _total: Label
var _balance: Label
var _cancel: Button
var _quote: Button
var _pay: Button
var _done: Button


func setup(words: Dictionary, cart: Dictionary, tall: bool) -> void:
	_words = words
	add_theme_constant_override("separation",16)
	Skylight.fill(self,true)
	Skylight.fill(self)
	var heading := Skylight.row(self,18)
	_title = Skylight.label("",30,Color.WHITE)
	Skylight.fill(_title)
	heading.add_child(_title)
	_hint = Skylight.label("",21,Palette.glow())
	heading.add_child(_hint)
	_all = _button(heading,"CartAll","all","cart_all",120)
	_scroll.follow_focus = true
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_scroll.scroll_deadzone = 14
	Skylight.fill(_scroll,true)
	add_child(_scroll)
	_list = Skylight.column(_scroll,10)
	Skylight.fill(_list)
	_list.sort_children.connect(_refresh_art)
	_scroll.resized.connect(_refresh_art)
	_scroll.get_v_scroll_bar().value_changed.connect(func(_value): _refresh_art())
	_empty = Skylight.label(words["cart.empty"],24,Skylight.FOG)
	_empty.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_empty.focus_mode = FOCUS_ALL
	Skylight.fill(_empty,true)
	add_child(_empty)
	var bar := PanelContainer.new()
	var frame := Skylight.panel(Palette.night(),9)
	frame.border_width_top = 2
	frame.border_color = Palette.glow()
	bar.add_theme_stylebox_override("panel",frame)
	add_child(bar)
	var footer := Skylight.row(Skylight.pad(bar,20,14),14)
	var receipt := Skylight.column(footer,2)
	Skylight.fill(receipt)
	_total = Skylight.label("",28,Palette.gold())
	_balance = Skylight.label("",20,Skylight.FOG)
	receipt.add_child(_total)
	receipt.add_child(_balance)
	_cancel = _button(footer,"CartCancel","cancel","cart_cancel",132)
	_quote = _button(footer,"CartQuote","quote","cart_quote",188,"",true)
	_pay = _button(footer,"CartPay","pay","cart_pay",164,"",true)
	_done = _button(footer,"CartDone","done","cart_done",188,"",true)
	layout(tall)
	update_cart(cart)


func update_cart(cart: Dictionary) -> void:
	var changed: bool = _phase != cart.phase
	var returning: bool = changed and cart.phase == "edit" and _phase == "confirm"
	if changed and _phase == "edit": _edit_scroll = _scroll.scroll_vertical
	_phase = cart.phase
	var edit := _phase == "edit"
	_title.text = _words["cart."+_phase].format(cart)
	_hint.text = _words["cart.picked" if edit else "cart."+_phase+"_hint"].format(cart)
	_scroll.visible = not cart.lines.is_empty()
	_empty.visible = not _scroll.visible
	_all.visible = edit
	_all.disabled = _empty.visible
	_check(_all,cart.all,_words["cart.all"])
	_quote.visible = edit
	_cancel.visible = _phase == "confirm"
	_pay.visible = _cancel.visible
	_done.visible = _phase == "paid"
	_quote.disabled = cart.selected < 1 or cart.after < 0
	_pay.disabled = _quote.disabled
	_total.text = _words["cart.spent" if _done.visible else "cart.total"].format(cart)
	_balance.text = _words["cart.balance"].format(cart)
	if cart.after < 0:
		_balance.text = _words["cart.insufficient"].format({"shortage":-cart.after})
	_balance.add_theme_color_override("font_color",ROSE if cart.after < 0 else Skylight.FOG)
	var lost := _sync_rows(cart,edit)
	if _empty.visible:
		_empty.grab_focus.call_deferred()
	elif changed:
		if returning: _scroll.set_deferred("scroll_vertical",_edit_scroll)
		elif not edit: _scroll.scroll_vertical = 0
		var target := _all if edit else (_cancel if _cancel.visible else _done)
		if returning and not _quote.disabled: target = _quote
		target.grab_focus.call_deferred()
	elif lost >= 0:
		var next: Dictionary = cart.lines[mini(lost,cart.lines.size()-1)]
		_rows[next.key].toggle.grab_focus()
	_refresh_art.call_deferred()


func _sync_rows(cart: Dictionary, edit: bool) -> int:
	var keep := {}
	for item in cart.lines: keep[item.key] = true
	var lost := -1
	var focused := get_viewport().gui_get_focus_owner()
	for key in _rows.keys():
		if keep.has(key): continue
		var panel: Control = _rows[key].panel
		if focused and panel.is_ancestor_of(focused): lost = panel.get_index()
		_list.remove_child(panel)
		panel.queue_free()
		_rows.erase(key)
	for i in cart.lines.size():
		var line: Dictionary = cart.lines[i]
		if not _rows.has(line.key): _rows[line.key] = _make_row(line)
		var row := _rows[line.key]
		if row.panel.get_index() != i: _list.move_child(row.panel,i)
		_update_line(row,line,cart.max,edit)
		if edit and focused is Button and focused.disabled and row.panel.is_ancestor_of(focused):
			lost = i
	return lost


func _make_row(line: Dictionary) -> Dictionary:
	var panel := PanelContainer.new()
	_list.add_child(panel)
	var frame := Skylight.panel(Palette.night().lerp(Palette.deep(),0.28),8)
	frame.border_width_left = 4
	panel.add_theme_stylebox_override("panel",frame)
	var body := Skylight.row(Skylight.pad(panel,16,12),14)
	var toggle := _button(body,"CartToggle_"+line.id,"check","cart_toggle",48,line.key)
	toggle.accessibility_name = _words["cart.toggle"].format(line)
	var art := TextureRect.new()
	art.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	art.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	art.texture_filter = TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	art.custom_minimum_size = Vector2(76,88)
	art.mouse_filter = MOUSE_FILTER_IGNORE
	body.add_child(art)
	var split := BoxContainer.new()
	split.vertical = _tall
	split.add_theme_constant_override("separation",10)
	Skylight.fill(split)
	body.add_child(split)
	var info := Skylight.column(split,5)
	info.alignment = BoxContainer.ALIGNMENT_CENTER
	Skylight.fill(info)
	var title := Skylight.label(line.name,24,Color.WHITE)
	title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	info.add_child(title)
	info.add_child(Skylight.label(_words["cart.box" if line.box else "cart.pack"].format(line),19,Palette.glow()))
	var actions := Skylight.row(split,9)
	var minus := _button(actions,"CartMinus_"+line.id,"minus","cart_minus",48,line.key)
	var count := LineEdit.new()
	count.name = "CartCount_"+line.id
	count.alignment = HORIZONTAL_ALIGNMENT_CENTER
	count.virtual_keyboard_type = LineEdit.KEYBOARD_TYPE_NUMBER
	count.custom_minimum_size = Vector2(70,50)
	count.size_flags_vertical = SIZE_SHRINK_CENTER
	count.add_theme_font_size_override("font_size",22)
	count.add_theme_color_override("font_color",Color.WHITE)
	count.add_theme_color_override("caret_color",Palette.glow())
	var field := Skylight.panel(Palette.deep(),6)
	field.border_width_bottom = 2
	field.border_color = Palette.glow()
	count.add_theme_stylebox_override("normal",field)
	count.add_theme_stylebox_override("focus",Palette.ring())
	count.select_all_on_focus = true
	count.text_changed.connect(_input_count.bind(line.key))
	count.focus_exited.connect(_restore_count.bind(line.key))
	count.text_submitted.connect(func(_value: String): toggle.grab_focus.call_deferred())
	actions.add_child(count)
	var pieces := Skylight.label("",23,Color.WHITE)
	actions.add_child(pieces)
	var plus := _button(actions,"CartPlus_"+line.id,"plus","cart_add",48,line.key)
	var ten := _button(actions,"CartTen_"+line.id,"ten","cart_ten",64,line.key)
	var amount := Skylight.label("",23,Palette.gold())
	amount.custom_minimum_size.x = 134
	amount.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	Skylight.fill(amount)
	actions.add_child(amount)
	var remove := _button(actions,"CartRemove_"+line.id,"remove","cart_remove",74,line.key)
	return {"panel":panel,"frame":frame,"toggle":toggle,"split":split,"art":art,"path":line.art,
		"minus":minus,"plus":plus,"ten":ten,"count":count,"pieces":pieces,"amount":amount,"remove":remove}

func _input_count(value: String, key: String) -> void:
	if value.is_empty(): return
	var row := _rows[key]
	if not value.is_valid_int() or value.length() > 9:
		_restore_count(key)
		return
	var n := clampi(value.to_int(),1,row.limit)
	if n != row.current: quantity_changed.emit(key,str(n))
	if str(n) != value: _restore_count(key)

func _restore_count(key: String) -> void:
	if _rows.has(key):
		var row := _rows[key]
		row.count.text = str(row.current)


func _update_line(row: Dictionary, line: Dictionary, limit: int, edit: bool) -> void:
	for control in [row.toggle,row.minus,row.count,row.plus,row.ten,row.remove]: control.visible = edit
	row.pieces.visible = not edit
	if not row.has("selected") or row.selected != line.selected:
		_check(row.toggle,line.selected,"")
		row.frame.border_color = Palette.glow() if line.selected else Palette.deep()
		row.amount.add_theme_color_override("font_color",Palette.gold() if line.selected else Skylight.FOG)
		row.selected = line.selected
	row.minus.disabled = line.count <= 1
	row.plus.disabled = line.count >= limit
	row.ten.disabled = row.plus.disabled
	row.current = line.count
	row.limit = limit
	row.count.tooltip_text = _words["cart.quantity"].format({"max":limit})
	row.count.accessibility_name = row.count.tooltip_text
	if row.count.text != str(line.count): row.count.text = str(line.count)
	row.pieces.text = _words["cart.pieces"].format(line)
	row.amount.text = _words["cart.subtotal"].format(line)
	row.amount.add_theme_font_size_override("font_size",18 if row.amount.text.length() > 12 else 23)


func _button(parent: Control, id: String, label: String, verb: String, width: int, key := "", primary := false) -> Button:
	var button := Skylight.button(_words["cart."+label])
	button.name = id
	button.custom_minimum_size = Vector2(width,64 if primary else 50)
	button.size_flags_vertical = SIZE_SHRINK_CENTER
	button.add_theme_font_size_override("font_size",23 if primary else 20)
	for state in ["normal","hover","pressed","disabled"]:
		var surface := button.get_theme_stylebox(state) as StyleBoxFlat
		var tint := Palette.gold() if primary else Palette.deep()
		surface.bg_color = tint.lightened(0.13) if state == "hover" else tint
		if state == "pressed": surface.bg_color = tint.darkened(0.1)
		if state == "disabled": surface.bg_color = Palette.deep()
		surface.border_color = Palette.glow().darkened(0.46)
		surface.content_margin_left = 7
		surface.content_margin_right = 7
	var color := Palette.on_gold() if primary else (ROSE if verb=="cart_remove" else Skylight.FOG)
	for state in ["normal","hover","pressed","focus"]:
		button.add_theme_color_override("font_color" if state=="normal" else "font_"+state+"_color",color)
	button.add_theme_color_override("font_disabled_color",Color(Skylight.FOG,0.5))
	button.pressed.connect(requested.emit.bind(verb,key))
	parent.add_child(button)
	return button


func _check(button: Button, selected: bool, caption: String) -> void:
	button.toggle_mode = true
	button.set_pressed_no_signal(selected)
	button.text = (_words["cart.check"]+"  "+caption).strip_edges() if selected else caption
	for state in ["normal","hover","pressed","hover_pressed"]:
		var surface := button.get_theme_stylebox(state) as StyleBoxFlat
		var base := Palette.primary() if selected else Palette.deep()
		surface.bg_color = base.lightened(0.1) if state.begins_with("hover") else base
		surface.set_border_width_all(2)
		surface.border_color = Palette.glow()
		surface.content_margin_left = 7
		surface.content_margin_right = 7
	for state in ["font_color","font_focus_color","font_pressed_color","font_hover_color","font_hover_pressed_color"]:
		button.add_theme_color_override(state,Palette.on_primary() if selected else Skylight.FOG)


func _refresh_art() -> void:
	for row in _rows.values():
		var tile: Control = row.panel
		if tile.size.y < 1 or (tile.position.y == 0 and tile.get_index() > 0): continue
		var top := tile.position.y - _scroll.scroll_vertical
		var near := top >= -2*tile.size.y and top <= _scroll.size.y + tile.size.y
		if near and not row.art.texture: row.art.texture = CardTexture.read(row.path,true)
		elif not near and row.art.texture: row.art.texture = null


func layout(tall: bool) -> void:
	_tall = tall
	for row in _rows.values(): row.split.vertical = tall
	_title.add_theme_font_size_override("font_size",27 if tall else 30)
	_hint.add_theme_font_size_override("font_size",19 if tall else 21)
	_total.add_theme_font_size_override("font_size",24 if tall else 28)
	_balance.add_theme_font_size_override("font_size",17 if tall else 20)
