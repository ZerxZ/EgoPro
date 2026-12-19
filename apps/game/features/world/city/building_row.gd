extends Button

## 楼栋列表条目：独立呈现单栋编号、当前标记、空房数与今夜租金概要。
signal picked(building_id: int)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")

const DRAG_LIMIT := 18.0

var building_id := 0
var _is_current := false
var _relocate := false
var _has_vacant := false
var _active := false
var _pressing := false
var _dragged := false
var _press_pos := Vector2.ZERO

var _stamp: PanelContainer
var _stamp_lbl: Label
var _name_lbl: Label
var _meta_lbl: Label
var _badge_panel: PanelContainer
var _badge_lbl: Label

func setup(item: Dictionary, words: Dictionary, is_current: bool, relocate: bool, group: ButtonGroup) -> void:
	building_id = int(item.get("id", 0))
	_is_current = is_current
	_relocate = relocate

	var empty_raw = item.get("empty", [])
	var vacant: int = empty_raw.size() if empty_raw is Array else 0
	var occupied: int = int(item.get("occupied", 0))
	var capacity: int = int(item.get("capacity", 0))
	var tonight: int = int(item.get("tonight", 0))
	_has_vacant = vacant > 0

	var fallback_key := "main_fallback" if building_id == 0 else "annex_fallback"
	var display_name := str(item.get("name", ""))
	if display_name.is_empty():
		display_name = _t(words, fallback_key, {"id": building_id})

	name = "Building_%d" % building_id
	toggle_mode = true
	button_group = group
	action_mode = BaseButton.ACTION_MODE_BUTTON_RELEASE
	disabled = relocate and is_current
	custom_minimum_size = Vector2(0, 78)
	mouse_default_cursor_shape = Control.CURSOR_ARROW if disabled else Control.CURSOR_POINTING_HAND
	Skylight.fill(self)

	var a11y := _t(words, "row_a11y", {
		"name": display_name,
		"occupied": occupied,
		"capacity": capacity,
		"vacant": vacant,
		"tonight": tonight
	})
	accessibility_name = a11y
	tooltip_text = a11y

	_apply_button_styles()

	var pad := Skylight.pad(self, 11, 8)
	pad.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	pad.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED

	var row := Skylight.row(pad, 10)
	row.alignment = BoxContainer.ALIGNMENT_CENTER

	var em := _font("card_emphasis")

	_stamp = PanelContainer.new()
	_stamp.custom_minimum_size = Vector2(60, 52)
	_stamp.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	row.add_child(_stamp)

	var stamp_text := _t(words, "badge_main") if building_id == 0 else _t(words, "badge_annex", {"id": building_id})
	_stamp_lbl = Skylight.label(stamp_text, 15, Palette.accent())
	_stamp_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_stamp_lbl.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	if em:
		_stamp_lbl.add_theme_font_override("font", em)
	Skylight.pad(_stamp, 6, 4).add_child(_stamp_lbl)

	var info := Skylight.column(row, 3)
	info.alignment = BoxContainer.ALIGNMENT_CENTER
	Skylight.fill(info)

	var head := Skylight.row(info, 6)
	_name_lbl = Skylight.label(display_name, 19, Palette.ink())
	_name_lbl.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	if em:
		_name_lbl.add_theme_font_override("font", em)
	Skylight.fill(_name_lbl)
	head.add_child(_name_lbl)

	if is_current:
		_badge_panel = PanelContainer.new()
		_badge_panel.size_flags_vertical = Control.SIZE_SHRINK_CENTER
		var tag_key := "tag_source" if relocate else "tag_current"
		_badge_lbl = Skylight.label(_t(words, tag_key), 13, Palette.on_gold())
		if em:
			_badge_lbl.add_theme_font_override("font", em)
		Skylight.pad(_badge_panel, 7, 2).add_child(_badge_lbl)
		head.add_child(_badge_panel)

	var meta_text: String
	if relocate:
		var meta_key := "row_relocate_vacant" if _has_vacant else "row_relocate_full"
		meta_text = _t(words, meta_key, {
			"vacant": vacant,
			"occupied": occupied,
			"capacity": capacity
		})
	else:
		var expiring := int(item.get("expiring", 0))
		meta_text = _t(words, "row_expiring" if expiring > 0 else "row_stats", {
			"expiring": expiring,
			"occupied": occupied,
			"capacity": capacity,
			"vacant": vacant,
			"tonight": tonight
		})
	_meta_lbl = Skylight.label(meta_text, 15, Palette.muted())
	_meta_lbl.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	info.add_child(_meta_lbl)

	pressed.connect(_on_pressed)
	set_selected(false)

func set_compact(compact: bool) -> void:
	custom_minimum_size.y = 68 if compact else 78
	if _stamp:
		_stamp.custom_minimum_size = Vector2(54, 46) if compact else Vector2(60, 52)
	if _name_lbl:
		_name_lbl.add_theme_font_size_override("font_size", 17 if compact else 19)
	if _meta_lbl:
		_meta_lbl.add_theme_font_size_override("font_size", 14 if compact else 15)

func set_selected(active: bool) -> void:
	_active = active and not disabled
	set_pressed_no_signal(_active)
	_tint()

func _gui_input(event: InputEvent) -> void:
	if event is InputEventScreenTouch or (event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT):
		if event.pressed:
			_pressing = true
			_dragged = false
			_press_pos = event.position
		else:
			if _pressing and _press_pos.distance_to(event.position) > DRAG_LIMIT:
				_dragged = true
			_pressing = false
	elif (event is InputEventMouseMotion or event is InputEventScreenDrag) and _pressing:
		if _press_pos.distance_to(event.position) > DRAG_LIMIT:
			_dragged = true

func _on_pressed() -> void:
	var blocked := _dragged
	_dragged = false
	_pressing = false
	if disabled or blocked:
		set_pressed_no_signal(_active)
		return
	picked.emit(building_id)

func _apply_button_styles() -> void:
	var accent := Palette.gold() if _is_current else (Palette.primary() if _has_vacant or not _relocate else Palette.muted())
	for state: String in ["normal", "hover", "pressed", "hover_pressed", "disabled"]:
		var selected := state.contains("pressed")
		var bg := Palette.deep() if selected else Palette.paper()
		if state == "hover":
			bg = Palette.paper().lerp(Palette.primary(), 0.13)
		elif state == "hover_pressed":
			bg = Palette.deep().lerp(Palette.primary(), 0.14)
		elif state == "disabled":
			bg = Palette.paper().lerp(Palette.ink(), 0.06)
		var face := Skylight.panel(bg, 9)
		face.set_border_width_all(1)
		face.border_width_left = 6 if selected else (5 if _is_current else 4)
		if selected:
			face.border_color = Palette.gold() if _is_current else Palette.primary()
			face.shadow_color = Color(Palette.night(), 0.24)
			face.shadow_size = 8
			face.shadow_offset = Vector2(0, 3)
		elif state == "hover":
			face.border_color = Palette.gold() if _is_current else Palette.primary()
		elif state == "disabled":
			face.border_color = Color(Palette.muted(), 0.35)
		else:
			face.border_color = Color(accent, 0.88 if _is_current else 0.45)
		add_theme_stylebox_override(state, face)

	var ring := Palette.ring()
	ring.skew = Vector2.ZERO
	ring.set_corner_radius_all(9)
	add_theme_stylebox_override("focus", ring)

func _tint() -> void:
	if not _stamp:
		return
	var stamp_bg := Palette.night().lerp(Palette.gold() if _is_current else Palette.primary(), 0.24) if _active \
		else Palette.paper().lerp(Palette.gold() if _is_current else Palette.primary(), 0.18 if _is_current else 0.12)
	if disabled:
		stamp_bg = Palette.paper().lerp(Palette.ink(), 0.09)
	var stamp_style := Skylight.panel(stamp_bg, 7)
	stamp_style.skew = Vector2(-0.06, 0.0)
	stamp_style.border_width_top = 2
	stamp_style.border_color = Palette.muted() if disabled else (Palette.gold() if _is_current else (Palette.glow() if _active else Palette.primary()))
	_stamp.add_theme_stylebox_override("panel", stamp_style)

	if disabled:
		_stamp_lbl.add_theme_color_override("font_color", Palette.muted())
		_name_lbl.add_theme_color_override("font_color", Palette.muted())
		_meta_lbl.add_theme_color_override("font_color", Palette.muted())
	elif _active:
		_stamp_lbl.add_theme_color_override("font_color", Palette.gold() if _is_current else Palette.glow())
		_name_lbl.add_theme_color_override("font_color", Color.WHITE)
		_meta_lbl.add_theme_color_override("font_color", Palette.glow())
	else:
		_stamp_lbl.add_theme_color_override("font_color", Palette.accent())
		_name_lbl.add_theme_color_override("font_color", Palette.ink())
		_meta_lbl.add_theme_color_override("font_color", Palette.accent() if (_relocate and _has_vacant) else Palette.muted())

	if _badge_panel and _badge_lbl:
		var badge_bg := Palette.paper().lerp(Palette.ink(), 0.12) if disabled else Palette.gold()
		var badge_fg := Palette.muted() if disabled else Palette.on_gold()
		var badge_style := Skylight.panel(badge_bg, 5)
		badge_style.skew = Vector2(-0.07, 0.0)
		_badge_panel.add_theme_stylebox_override("panel", badge_style)
		_badge_lbl.add_theme_color_override("font_color", badge_fg)

func _font(meta_key: String) -> Font:
	var tree := get_tree()
	if tree and tree.root and tree.root.has_meta(meta_key):
		return tree.root.get_meta(meta_key) as Font
	return null

func _t(words: Dictionary, key: String, params: Dictionary = {}) -> String:
	var raw := str(words.get("buildings_panel." + key, ""))
	if raw.is_empty() or params.is_empty():
		return raw
	return raw.format(params)
