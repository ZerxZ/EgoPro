extends Button

## 一楼公共商铺列表卡片：以按钮承载整卡选中、触控松手确认与焦点导航，避免滚动误触。
const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const FALLBACK_ICON := preload("res://generated/starcity/art/icons/store.svg")

var venue_id := ""
var _built := false
var _affordable := true
var _active := false

var _inset: MarginContainer
var _emblem: PanelContainer
var _icon: TextureRect
var _title_lbl: Label
var _meta_lbl: Label
var _badge: PanelContainer
var _badge_lbl: Label

func setup(item: Dictionary, dp: int, words: Dictionary, group: ButtonGroup) -> void:
	venue_id = str(item.get("id", ""))
	name = "Venue_" + venue_id
	_built = bool(item.get("built", false))
	var cost := maxi(0, int(item.get("cost", 0)))
	var income := int(item.get("income", 0))
	var yesterday := int(item.get("yesterday", 0))
	var day := int(item.get("day", 0))
	var title_text := str(item.get("name", venue_id))
	var icon_path := str(item.get("icon", ""))
	var shortfall := maxi(0, cost - dp)
	_affordable = _built or dp >= cost

	toggle_mode = true
	button_group = group
	action_mode = BaseButton.ACTION_MODE_BUTTON_RELEASE
	mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	custom_minimum_size = Vector2(0, 88)
	Skylight.fill(self)

	var a11y_key := "a11y_built" if _built else ("a11y_ready" if _affordable else "a11y_short")
	accessibility_name = _t(words, a11y_key, {
		"name": title_text,
		"cost": cost,
		"income": income,
		"yesterday": yesterday,
		"shortfall": shortfall
	})
	tooltip_text = accessibility_name

	_style_button()

	_inset = Skylight.pad(self, 12, 8)
	_inset.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_inset.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED

	var row := Skylight.row(_inset, 12)
	row.alignment = BoxContainer.ALIGNMENT_CENTER

	_emblem = PanelContainer.new()
	_emblem.custom_minimum_size = Vector2(46, 46)
	_emblem.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	row.add_child(_emblem)

	var icon_wrap := CenterContainer.new()
	_emblem.add_child(icon_wrap)

	_icon = TextureRect.new()
	_icon.texture = _load_icon(icon_path)
	_icon.custom_minimum_size = Vector2(24, 24)
	_icon.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	icon_wrap.add_child(_icon)

	var body := Skylight.column(row, 4)
	body.alignment = BoxContainer.ALIGNMENT_CENTER
	Skylight.fill(body)

	var head := Skylight.row(body, 8)
	head.alignment = BoxContainer.ALIGNMENT_CENTER

	_title_lbl = Skylight.label(title_text, 20, Palette.ink())
	_title_lbl.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Skylight.fill(_title_lbl)
	var em := _font("card_emphasis")
	if em:
		_title_lbl.add_theme_font_override("font", em)
	head.add_child(_title_lbl)

	var badge_caption := _t(words, "status_built") if _built else (
		_t(words, "dp_cost", {"cost": cost}) if _affordable else _t(words, "status_short")
	)
	_badge = PanelContainer.new()
	_badge.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	_badge_lbl = Skylight.label(badge_caption, 14, Palette.on_gold())
	if em:
		_badge_lbl.add_theme_font_override("font", em)
	_badge.add_child(_badge_lbl)
	head.add_child(_badge)

	var rate_text := _dp_signed(words, income)
	var meta_text := ""
	if _built:
		if yesterday > 0:
			meta_text = _t(words, "card_built_meta", {
				"rate": rate_text,
				"yesterday": _dp_signed(words, yesterday)
			})
		elif day > 0:
			meta_text = _t(words, "card_built_day", {"rate": rate_text, "day": day})
		else:
			meta_text = _t(words, "card_built_plain", {"rate": rate_text})
	elif _affordable:
		meta_text = _t(words, "card_ready_meta", {"rate": rate_text})
	else:
		meta_text = _t(words, "card_short_meta", {"cost": cost, "shortfall": shortfall})

	_meta_lbl = Skylight.label(meta_text, 15, Palette.muted())
	_meta_lbl.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	body.add_child(_meta_lbl)

	set_selected(false)

func set_compact(compact: bool) -> void:
	custom_minimum_size.y = 74 if compact else 88
	if _inset:
		var h := 10 if compact else 12
		var v := 6 if compact else 8
		_inset.add_theme_constant_override("margin_left", h)
		_inset.add_theme_constant_override("margin_right", h)
		_inset.add_theme_constant_override("margin_top", v)
		_inset.add_theme_constant_override("margin_bottom", v)
	if _emblem:
		_emblem.custom_minimum_size = Vector2(38, 38) if compact else Vector2(46, 46)
	if _icon:
		_icon.custom_minimum_size = Vector2(20, 20) if compact else Vector2(24, 24)
	if _title_lbl:
		_title_lbl.add_theme_font_size_override("font_size", 18 if compact else 20)
	if _meta_lbl:
		_meta_lbl.add_theme_font_size_override("font_size", 14 if compact else 15)
	if _badge_lbl:
		_badge_lbl.add_theme_font_size_override("font_size", 13 if compact else 14)

func set_selected(active: bool) -> void:
	_active = active
	set_pressed_no_signal(active)
	_apply_visual_state()

func _style_button() -> void:
	var stripe := Palette.gold() if _built else (Palette.primary() if _affordable else Palette.muted())
	for state: String in ["normal", "hover", "pressed", "hover_pressed", "disabled"]:
		var active := state.contains("pressed")
		var bg := Palette.deep() if active else Palette.paper()
		if state == "hover":
			bg = Palette.paper().lerp(Palette.primary(), 0.13)
		elif state == "hover_pressed":
			bg = Palette.deep().lerp(Palette.primary(), 0.14)
		elif not active and not _affordable:
			bg = Palette.paper().lerp(Palette.ink(), 0.03)
		var face := Skylight.panel(bg, 10)
		face.set_border_width_all(1)
		face.border_width_left = 6 if active else (5 if _built else 4)
		if active:
			face.border_color = Palette.gold() if _built else Palette.primary()
			face.shadow_color = Color(Palette.night(), 0.24)
			face.shadow_size = 8
			face.shadow_offset = Vector2(0, 3)
		elif state == "hover":
			face.border_color = Palette.gold() if _built else Palette.primary()
		else:
			face.border_color = Color(stripe, 0.88 if _built else (0.55 if _affordable else 0.36))
		add_theme_stylebox_override(state, face)

	var ring := Palette.ring()
	ring.skew = Vector2.ZERO
	ring.set_corner_radius_all(10)
	add_theme_stylebox_override("focus", ring)

func _apply_visual_state() -> void:
	if not _emblem or not _icon or not _title_lbl or not _meta_lbl or not _badge or not _badge_lbl:
		return

	var emblem_bg: Color
	var emblem_border: Color
	var icon_tint: Color
	if _active:
		emblem_bg = Palette.night().lerp(Palette.gold() if _built else Palette.primary(), 0.22)
		emblem_border = Palette.gold() if _built else Palette.glow()
		icon_tint = Palette.gold() if _built else Palette.glow()
	elif _built:
		emblem_bg = Palette.deep()
		emblem_border = Palette.gold()
		icon_tint = Palette.gold()
	elif _affordable:
		emblem_bg = Palette.paper().lerp(Palette.primary(), 0.18)
		emblem_border = Palette.primary()
		icon_tint = Palette.accent()
	else:
		emblem_bg = Palette.paper().lerp(Palette.ink(), 0.07)
		emblem_border = Color(Palette.muted(), 0.55)
		icon_tint = Palette.muted()

	var emblem_style := Skylight.panel(emblem_bg, 8)
	emblem_style.set_border_width_all(1)
	emblem_style.border_color = emblem_border
	_emblem.add_theme_stylebox_override("panel", emblem_style)
	_icon.modulate = icon_tint

	_title_lbl.add_theme_color_override("font_color", Color.WHITE if _active else Palette.ink())
	if _active:
		_meta_lbl.add_theme_color_override("font_color", Palette.gold() if not _affordable else Palette.glow())
	else:
		_meta_lbl.add_theme_color_override("font_color", Palette.muted())

	var badge_bg: Color
	var badge_fg: Color
	var badge_border := Color.TRANSPARENT
	if _built:
		badge_bg = Palette.gold()
		badge_fg = Palette.on_gold()
	elif _affordable:
		if _active:
			badge_bg = Palette.primary()
			badge_fg = Palette.on_primary()
		else:
			badge_bg = Palette.paper().lerp(Palette.primary(), 0.20)
			badge_fg = Palette.ink()
	else:
		badge_bg = Palette.night() if _active else Palette.deep()
		badge_fg = Palette.gold()
		badge_border = Palette.gold()

	var badge_style := Skylight.panel(badge_bg, 5)
	badge_style.skew = Vector2(-0.08, 0.0)
	badge_style.content_margin_left = 8
	badge_style.content_margin_right = 8
	badge_style.content_margin_top = 2
	badge_style.content_margin_bottom = 2
	if badge_border.a > 0.0:
		badge_style.border_width_left = 3
		badge_style.border_color = badge_border
	_badge.add_theme_stylebox_override("panel", badge_style)
	_badge_lbl.add_theme_color_override("font_color", badge_fg)

func _load_icon(path: String) -> Texture2D:
	if not path.is_empty() and ResourceLoader.exists(path):
		var loaded := load(path)
		if loaded is Texture2D:
			return loaded
	return FALLBACK_ICON

func _dp_signed(words: Dictionary, amount: int) -> String:
	if amount > 0:
		return _t(words, "dp_plus", {"amount": amount})
	return _t(words, "dp_zero")

func _t(words: Dictionary, key: String, params: Dictionary = {}) -> String:
	var raw := str(words.get("venue_panel." + key, ""))
	if raw.is_empty() or params.is_empty():
		return raw
	return raw.format(params)

func _font(meta_key: String) -> Font:
	var tree := get_tree()
	if tree and tree.root and tree.root.has_meta(meta_key):
		return tree.root.get_meta(meta_key) as Font
	return null
