extends ColorRect
## 横屏第一人称 GAL 风格的顾客求购小窗。支持多位顾客切换、跨日到货提醒、放弃与显式确认，由父级释放并处理 Esc。

signal closed
signal chosen(action: String, item: Dictionary)
signal abandoned(buyer: String)
signal selected_changed(buyer: String)
signal inspect(card: Dictionary)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Face := preload("res://generated/egogui/cards/card_face.gd")
const Style := preload("counter_style.gd")
const ICONS := {"ask": preload("res://generated/starcity/art/icons/pencil.svg"), "buy": preload("res://generated/starcity/art/icons/cart.svg"),
	"list": preload("res://generated/starcity/art/icons/layers.svg"), "show": preload("res://generated/starcity/art/icons/chevron-right.svg")}

var _words: Dictionary
var _items: Array = []
var _current: Dictionary = {}
var _stage: Control
var _sheet := PanelContainer.new()
var _left: VBoxContainer
var _face: Face
var _footer: BoxContainer
var _abandon_btn: Button
var _safe_focus: Button
var _action_btn: Button
var _window: Window
var _tween: Tween
var _settled := false
var _pointer := -2
var _press := Vector2.ZERO
var _last_size := Vector2.ZERO
var _reduced := false

func setup(model: Dictionary, transition := true) -> void:
	_words = model.get("text", {})
	var store_data: Dictionary = model.get("store", {})
	_items = store_data.get("inquiries", [])
	if _items.is_empty():
		var single: Dictionary = store_data.get("inquiry", {})
		if not single.is_empty(): _items = [single]
	_reduced = bool(_meta("reduce_motion", false))
	var animate := transition and not _reduced
	name = "InquiryPanel"
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_STOP
	color = Color(Palette.night(), 0.0 if animate else 0.44)
	_sheet.mouse_filter = Control.MOUSE_FILTER_STOP
	add_child(_sheet)
	var selected_id := str(model.get("selected", ""))
	_current = _find_item(selected_id)
	_render_current()
	if animate:
		_sheet.modulate.a = 0.0
		if _stage: _stage.modulate.a = 0.0
	resized.connect(_arrange)
	_window = get_window()
	if _window: _window.focus_exited.connect(_clear_pointer)
	_arrange()
	_arrange.call_deferred()
	if animate: _play_entrance.call_deferred()
	_focus_safe.call_deferred()

func _exit_tree() -> void:
	if _tween: _tween.kill()
	if is_instance_valid(_window) and _window.focus_exited.is_connected(_clear_pointer): _window.focus_exited.disconnect(_clear_pointer)

func _find_item(buyer_id: String) -> Dictionary:
	if not buyer_id.is_empty():
		for entry: Dictionary in _items:
			if str(entry.get("id", "")) == buyer_id: return entry
	return _items[0] if not _items.is_empty() else {}

func _select_tab(buyer_id: String) -> void:
	if _settled or str(_current.get("id", "")) == buyer_id: return
	var target := _find_item(buyer_id)
	if target.is_empty(): return
	if _tween and _tween.is_running():
		_tween.kill()
		_snap()
	_current = target
	selected_changed.emit(buyer_id)
	_render_current(buyer_id)

func _render_current(focus_tab := "") -> void:
	if _stage:
		remove_child(_stage)
		_stage.queue_free()
		_stage = null
	for child in _sheet.get_children():
		_sheet.remove_child(child)
		child.queue_free()
	_face = null
	_abandon_btn = null
	_safe_focus = null
	_action_btn = null
	var inquiry := _current
	var card: Dictionary = inquiry.get("card", {})
	var action := str(inquiry.get("action", ""))
	var portrait_path := str(inquiry.get("portrait", ""))
	var tex := load(portrait_path) as Texture2D if portrait_path and ResourceLoader.exists(portrait_path) else null
	if tex:
		_stage = Control.new()
		_stage.clip_contents = true
		_stage.mouse_filter = Control.MOUSE_FILTER_IGNORE
		add_child(_stage)
		move_child(_stage, 0)
		var pic := TextureRect.new()
		pic.texture = tex
		pic.mouse_filter = Control.MOUSE_FILTER_IGNORE
		pic.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		pic.texture_filter = CanvasItem.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
		_stage.add_child(pic)
	var surface := Skylight.sheet()
	surface.border_color = Palette.gold() if (inquiry.get("arrived", false) or action == "show") else Palette.primary()
	surface.shadow_size = 24
	_sheet.add_theme_stylebox_override("panel", surface)
	var split := Skylight.row(Skylight.pad(_sheet, 22, 18), 20)
	_left = Skylight.column(split, 12 if _items.size() > 1 else 16)
	Skylight.fill(_left)
	Skylight.fill(_left, true)
	var tint := Palette.paper().lerp(Palette.primary(), 0.14)
	_build_body(inquiry, card, action, tint)
	if not card.is_empty():
		var mat := Skylight.panel(tint, 10)
		mat.set_border_width_all(1)
		mat.border_color = Color(Palette.gold() if inquiry.get("arrived", false) else Palette.primary(), 0.58)
		mat.set_content_margin_all(8)
		var box := _plate(split, mat)
		box.size_flags_vertical = Control.SIZE_SHRINK_CENTER
		_face = Face.new()
		if get_tree() and get_tree().root: _face.style_override = Face.showcase_style(get_tree().root)
		_face.feature(not _reduced)
		box.add_child(_face)
		_face.setup(card)
		Style.enable_inspect.call_deferred(_face, "InquiryInspect", _words["singles.enlarge"], inspect.emit.bind(card))
	_left.minimum_size_changed.connect(_arrange)
	_arrange()
	_arrange.call_deferred()
	if not focus_tab.is_empty():
		var tab := _sheet.find_child("InquiryTab_" + focus_tab, true, false) as Button
		if tab: tab.grab_focus.call_deferred()
		else: _focus_safe.call_deferred()

func _build_body(inquiry: Dictionary, card: Dictionary, action: String, tint: Color) -> void:
	if _items.size() > 1:
		var tabs := HFlowContainer.new()
		tabs.add_theme_constant_override("h_separation", 8)
		tabs.add_theme_constant_override("v_separation", 6)
		_left.add_child(tabs)
		for entry: Dictionary in _items:
			var id := str(entry.get("id", ""))
			var prefix := "✓ " if entry.get("fulfilled", false) else ("★ " if entry.get("arrived", false) else ("● " if entry.get("recorded", false) else ""))
			var tab := Skylight.button(prefix + str(entry.get("buyer", "")))
			tab.name = "InquiryTab_" + id
			tab.custom_minimum_size = Vector2(0, 40)
			tab.add_theme_font_size_override("font_size", 18)
			tab.accessibility_name = prefix + str(entry.get("buyer", ""))
			tab.pressed.connect(_select_tab.bind(id))
			var chosen_tab: bool = id == str(inquiry.get("id", ""))
			Style.paint(tab, chosen_tab, bool(entry.get("arrived", false)) and not chosen_tab)
			tabs.add_child(tab)
	var header := Skylight.row(_left, 12)
	var buyer := str(inquiry.get("buyer", ""))
	if buyer:
		var plate := Skylight.panel(Palette.primary(), 6)
		plate.skew = Vector2(-0.10, 0.0)
		Skylight.pad(_plate(header, plate), 14, 4).add_child(_label(buyer, 24, Palette.on_primary(), "card_heading"))
	var tag := _tag_text(inquiry, action)
	header.add_child(_label(tag, 20, Palette.accent(), "card_emphasis"))
	var quote := _label(str(inquiry.get("message", "")), 25 if _items.size() > 1 else 26, Palette.ink(), "", true)
	quote.add_theme_constant_override("line_spacing", 5)
	_left.add_child(quote)
	var box := Skylight.panel(tint, 8)
	box.border_width_left = 4
	box.border_color = Palette.gold() if inquiry.get("arrived", false) else Palette.primary()
	var info := Skylight.column(Skylight.pad(_plate(_left, box), 12, 9), 5)
	var meta := HFlowContainer.new()
	meta.add_theme_constant_override("h_separation", 14)
	info.add_child(meta)
	var card_name := str(card.get("name", ""))
	if inquiry.get("sold", false) and card_name: meta.add_child(_label(card_name, 22, Palette.ink(), "card_emphasis"))
	var budget := int(inquiry.get("budget", 0))
	if not inquiry.get("sold", false) and budget > 0:
		meta.add_child(_label(_t("inquiry_panel.budget", {"budget": budget}), 22, Palette.accent(), "card_emphasis"))
	var avail := int(inquiry.get("available", 0))
	if not inquiry.get("sold", false) and avail > 0:
		meta.add_child(_label(_t("inquiry_panel.available", {"available": avail}), 21, Palette.ink()))
	var warehouse := int(inquiry.get("warehouse", 0))
	if not inquiry.get("sold", false) and warehouse > 0:
		meta.add_child(_label(_t("inquiry_panel.warehouse", {"warehouse": warehouse}), 21, Palette.ink()))
	var status := str(inquiry.get("status", ""))
	if status: info.add_child(_label(status, 21, Palette.ink(), "", true))
	_footer = BoxContainer.new()
	_footer.alignment = BoxContainer.ALIGNMENT_END
	_footer.size_flags_vertical = Control.SIZE_EXPAND | Control.SIZE_SHRINK_END
	_footer.add_theme_constant_override("separation", 12)
	_left.add_child(_footer)
	if inquiry.get("can_abandon", false):
		_abandon_btn = _button("InquiryAbandon", _t("inquiry_panel.abandon"), false, 118, _finish_abandon.bind(str(inquiry.get("id", ""))))
	var act_label := _t("inquiry_panel.action_" + action) if action else ""
	_safe_focus = _button("CloseInquiry", _t("inquiry_panel.later" if act_label else "inquiry_panel.close"), false, 118, _finish)
	if not act_label: return
	_action_btn = _button("InquiryAction", act_label, true, 156, _finish.bind(action))
	var em := _meta("card_emphasis") as Font
	if em: _action_btn.add_theme_font_override("font", em)
	if ICONS.has(action):
		Skylight.line_icon(_action_btn, ICONS[action], 20)
		if action == "show": _action_btn.icon_alignment = HORIZONTAL_ALIGNMENT_RIGHT

func _tag_text(inquiry: Dictionary, action: String) -> String:
	if inquiry.get("sold", false): return str(inquiry.get("label", ""))
	if inquiry.get("arrived", false):
		return _t("inquiry_panel.arrived_ready" if inquiry.get("ready", false) else "inquiry_panel.arrived_wait")
	if inquiry.get("carried_over", false):
		return _t("inquiry_panel.carried_tag", {"day": int(inquiry.get("day", 1))})
	return _t("inquiry_panel.tag" if action == "ask" else "inquiry.recorded")

func _arrange() -> void:
	if not _safe_focus or not _footer or size.x <= 0.0 or size.y <= 0.0: return
	if _tween and _tween.is_running():
		if size == _last_size: return
		_tween.kill()
		_snap()
	_last_size = size
	var margin := Vector2(clampf(size.x * 0.04, 20.0, 64.0), clampf(size.y * 0.04, 16.0, 40.0))
	var avail := size - margin * 2.0
	var box_w := minf(avail.x, 960.0)
	var card_h := 224.0 if size.x < 960.0 or size.y < 680.0 else 274.0
	if _face: _face.custom_minimum_size = Vector2(roundf(card_h * 5.0 / 7.0), card_h)
	var left_w := maxf(220.0, box_w - 44.0 - (_face.custom_minimum_size.x + 36.0 if _face else 0.0))
	_left.custom_minimum_size.x = left_w
	var footer_w := _safe_focus.get_combined_minimum_size().x
	if _action_btn: footer_w += _action_btn.get_combined_minimum_size().x + 12.0
	if _abandon_btn: footer_w += _abandon_btn.get_combined_minimum_size().x + 12.0
	_footer.vertical = left_w < footer_w
	var max_h := minf(avail.y * (0.68 if _stage else 0.86), 500.0 if _items.size() > 1 else 450.0)
	var box_h := clampf(_sheet.get_combined_minimum_size().y, minf(224.0, max_h), max_h)
	_sheet.size = Vector2(box_w, box_h).round()
	_sheet.position = Vector2((size.x - box_w) * 0.5, maxf(margin.y, (size.y - margin.y - box_h) if _stage else (size.y - box_h) * 0.5)).round()
	if not _stage: return
	var pic := _stage.get_child(0) as TextureRect
	var tex := pic.texture.get_size()
	if tex.x <= 0.0 or tex.y <= 0.0: return
	var top := maxf(8.0, margin.y * 0.45)
	_stage.position = Vector2(_sheet.position.x, top).round()
	_stage.size = Vector2(box_w, maxf(1.0, minf(_sheet.position.y + 36.0, size.y - margin.y) - top)).round()
	var wide := tex.x / tex.y > 0.85
	var w := tex.x * minf((box_w * 0.52) / tex.x, maxf(1.0, _stage.size.y - 8.0) / tex.y) if wide else minf(clampf(_stage.size.y * 1.72, 420.0, size.y * 0.96) * (tex.x / tex.y), box_w * 0.58)
	pic.size = Vector2(w, w * (tex.y / tex.x)).round()
	pic.position = Vector2(maxf(4.0, box_w * 0.28 - pic.size.x * 0.5), (_stage.size.y - pic.size.y) if wide else maxf(4.0, _stage.size.y * 0.02)).round()

func _snap() -> void:
	color.a = 0.44
	_sheet.modulate.a = 1.0
	if _stage: _stage.modulate.a = 1.0
	if _face: _face.scale = Vector2.ONE

func _play_entrance() -> void:
	if not is_inside_tree() or size.x <= 0.0 or size.y <= 0.0:
		_snap()
		return
	var sheet_y := _sheet.position.y
	_sheet.position.y = sheet_y + 18.0
	_tween = create_tween().set_parallel(true).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	_tween.tween_property(self, "color:a", 0.44, 0.16).set_trans(Tween.TRANS_QUAD)
	_tween.tween_property(_sheet, "modulate:a", 1.0, 0.18)
	_tween.tween_property(_sheet, "position:y", sheet_y, 0.22)
	if _stage:
		var sx := _stage.position.x
		_stage.position.x = sx - 16.0
		_tween.tween_property(_stage, "modulate:a", 1.0, 0.22)
		_tween.tween_property(_stage, "position:x", sx, 0.24)
	if _face:
		_face.pivot_offset = _face.custom_minimum_size * 0.5
		_face.scale = Vector2(0.93, 0.93)
		_tween.tween_property(_face, "scale", Vector2.ONE, 0.24)

func _focus_safe() -> void:
	if is_instance_valid(_safe_focus) and _safe_focus.is_inside_tree() and _safe_focus.is_visible_in_tree() and _safe_focus.get_focus_mode_with_override() != Control.FOCUS_NONE:
		_safe_focus.grab_focus()

func _finish(action := "") -> void:
	if _settled: return
	_settled = true
	if action.is_empty(): closed.emit()
	else: chosen.emit(action, _current)

func _finish_abandon(buyer: String) -> void:
	if _settled or buyer.is_empty(): return
	_settled = true
	abandoned.emit(buyer)

func _clear_pointer() -> void: _pointer = -2

func _gui_input(event: InputEvent) -> void:
	if _settled: return
	if event is InputEventMouseMotion or event is InputEventScreenDrag:
		if event is InputEventScreenDrag and event.index != _pointer: return
		if _pointer != -2 and _press.distance_to(event.position) > 22.0: _clear_pointer()
	elif event is InputEventScreenTouch or (event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT):
		var pointer: int = event.index if event is InputEventScreenTouch else -1
		if event.pressed and _pointer == -2:
			_pointer = pointer
			_press = event.position
		elif not event.pressed and pointer == _pointer:
			_clear_pointer()
			if not event.canceled and _press.distance_to(event.position) <= 22.0: _finish()
		accept_event()

func _plate(parent: Control, style: StyleBoxFlat) -> PanelContainer:
	var p := PanelContainer.new()
	p.mouse_filter = Control.MOUSE_FILTER_IGNORE
	p.add_theme_stylebox_override("panel", style)
	parent.add_child(p)
	return p

func _button(id: String, caption: String, primary: bool, min_w: float, handler: Callable) -> Button:
	var btn := Skylight.button(caption, primary)
	btn.name = id
	btn.custom_minimum_size = Vector2(min_w, 58)
	btn.accessibility_name = caption
	btn.add_theme_font_size_override("font_size", 22)
	btn.pressed.connect(handler)
	_footer.add_child(btn)
	return btn

func _label(caption: String, px: int, tone: Color, font_key := "", wrap := false) -> Label:
	var item := Skylight.label(caption, px, tone)
	if wrap: item.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	var f := _meta(font_key) as Font if font_key else null
	if f: item.add_theme_font_override("font", f)
	return item

func _t(key: String, params: Dictionary = {}) -> String:
	var raw := str(_words.get(key, ""))
	return raw.format(params) if raw and params else raw

func _meta(key: String, fallback: Variant = null) -> Variant:
	return get_tree().root.get_meta(key, fallback) if get_tree() and get_tree().root else fallback
