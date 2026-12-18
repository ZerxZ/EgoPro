extends ColorRect

## 住宅与街区共用的试牌邀约小窗。只展示公开邀约投影与显式决策，不推进时钟或代答。
signal closed
signal switched(id: String)
signal chosen(action: String, payload: Dictionary)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const SWORDS := preload("res://generated/starcity/art/icons/swords.svg")
const GO := preload("res://generated/starcity/art/icons/chevron-right.svg")
const Portrait := preload("invite_portrait.gd")
const Note := preload("invite_note.gd")

const IDLE := -2
const MOUSE := -1
const DRAG_LIMIT := 22.0

var _words: Dictionary
var _card: PanelContainer
var _stage: Portrait
var _scroll: ScrollContainer
var _folio_pad: MarginContainer
var _folio: VBoxContainer
var _footer: BoxContainer
var _footer_spacer: Control
var _safe_focus: Button
var _settled := false
var _pointer := IDLE
var _press_origin := Vector2.ZERO
var _window: Window
var _tween: Tween

var _actor: String
var _can_return: bool

func setup(model: Dictionary, actor: String = "") -> void:
	_words = model.text
	var invite: Dictionary = model.district.invite
	var invites: Array = model.district.get("invites",[])
	for item in invites:
		if item.id == actor: invite = item
	_actor = invite.id
	_can_return = invite.can_return
	var status: String = invite.status
	var portrait_path: String = invite.portrait
	name = "InvitePanel"
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_STOP
	color = Color(Palette.night(), 0.56)

	_card = PanelContainer.new()
	_card.name = "InviteCard"
	_card.mouse_filter = Control.MOUSE_FILTER_STOP
	var card_style := Skylight.panel(Palette.paper(), 14)
	card_style.border_width_top = 4
	card_style.border_color = Palette.gold() if status == "due" else Palette.primary()
	card_style.set_content_margin_all(10)
	card_style.content_margin_top = 14
	card_style.shadow_color = Color(Palette.night(), 0.40)
	card_style.shadow_size = 24
	card_style.shadow_offset = Vector2(0, 10)
	_card.add_theme_stylebox_override("panel", card_style)
	add_child(_card)

	var split := HBoxContainer.new()
	split.add_theme_constant_override("separation", 0)
	_card.add_child(split)
	if portrait_path and ResourceLoader.exists(portrait_path):
		_stage = Portrait.new()
		split.add_child(_stage)
		_stage.setup(load(portrait_path), status)

	_scroll = ScrollContainer.new()
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_scroll.vertical_scroll_mode = ScrollContainer.SCROLL_MODE_AUTO
	_scroll.follow_focus = true
	Skylight.fill(_scroll)
	Skylight.fill(_scroll, true)
	split.add_child(_scroll)

	_folio_pad = Skylight.pad(_scroll, 30, 25)
	Skylight.fill(_folio_pad)
	Skylight.fill(_folio_pad, true)

	_folio = Skylight.column(_folio_pad, 15)
	Skylight.fill(_folio)
	Skylight.fill(_folio, true)

	if invites.size() > 1:
		var tabs := Skylight.row(_folio,10)
		for item in invites:
			var caption: String = item.name
			if item.when:
				caption += "   " + (_t("invite.booked_tomorrow",item) if item.status == "tomorrow" else item.when)
			var tab := Skylight.button(caption,item.id == _actor)
			tab.name = "InviteActor_" + item.id
			tab.custom_minimum_size.y = 52
			tab.add_theme_font_size_override("font_size",20)
			Skylight.fill(tab)
			tabs.add_child(tab)
			if item.id != _actor: tab.pressed.connect(switched.emit.bind(item.id))
			else: tab.focus_mode = Control.FOCUS_NONE

	var note := Note.new()
	_folio.add_child(note)
	note.slot_selected.connect(func(id: String): _choose("invite_book", {"id":id}))
	note.setup(invite, _words)

	var flex := Control.new()
	flex.mouse_filter = Control.MOUSE_FILTER_IGNORE
	flex.custom_minimum_size.y = 4
	Skylight.fill(flex, true)
	_folio.add_child(flex)

	_build_footer(status, invite.place, invite.here)
	resized.connect(_arrange)
	_folio.minimum_size_changed.connect(_arrange)
	_window = get_window()
	_window.focus_exited.connect(_clear_pointer)
	_arrange()
	_arrange.call_deferred()
	_play_entrance()
	_focus_safe.call_deferred()

func _exit_tree() -> void:
	if _tween:
		_tween.kill()
		_tween = null
	if is_instance_valid(_window) and _window.focus_exited.is_connected(_clear_pointer):
		_window.focus_exited.disconnect(_clear_pointer)
	_window = null

func _build_footer(status: String, place: String, here: bool) -> void:
	_footer = BoxContainer.new()
	_footer.name = "InviteActions"
	_footer.add_theme_constant_override("separation", 12)
	_folio.add_child(_footer)

	var can_decline := status in ["offer", "accepted", "due", "tomorrow"]
	if can_decline:
		var decline_key := "invite_panel.decline" if status == "offer" else "invite_panel.cancel_booking"
		var decline := _quiet_button(_t(decline_key))
		decline.name = "InviteDecline"
		decline.accessibility_name = decline.text
		decline.pressed.connect(func():
			if status == "offer" or decline.has_meta("confirm"):
				_choose("invite_decline", {})
			else:
				decline.set_meta("confirm", true)
				decline.text = _t("invite_panel.confirm_cancel")
				decline.accessibility_name = decline.text)
		_footer.add_child(decline)

	_footer_spacer = Control.new()
	_footer_spacer.mouse_filter = Control.MOUSE_FILTER_IGNORE
	Skylight.fill(_footer_spacer)
	_footer.add_child(_footer_spacer)

	var close_key := "invite_panel.dismiss"
	if status == "offer":
		close_key = "invite_panel.later"
	elif status in ["accepted", "due", "tomorrow"]:
		close_key = "invite_panel.close"
	var dismiss_btn := Skylight.button(_t(close_key), false)
	dismiss_btn.name = "CloseInvite"
	dismiss_btn.custom_minimum_size = Vector2(126, 56)
	dismiss_btn.add_theme_font_size_override("font_size", 20)
	dismiss_btn.accessibility_name = dismiss_btn.text
	dismiss_btn.pressed.connect(_close)
	_footer.add_child(dismiss_btn)
	_safe_focus = dismiss_btn

	var cta: Button = null
	if status == "due" and here:
		cta = Skylight.button(_t("invite_panel.join"), true)
		cta.name = "InviteJoin"
		cta.custom_minimum_size = Vector2(184, 58)
		cta.add_theme_font_size_override("font_size", 21)
		_paint_gold(cta)
		Skylight.line_icon(cta, SWORDS, 22)
		cta.pressed.connect(_choose.bind("invite_join", {}))
	elif status in ["accepted", "due"] and not here:
		var go_text := _t("invite_panel.go", {"place": place})
		cta = Skylight.button(go_text, true)
		cta.name = "InviteGo"
		cta.custom_minimum_size = Vector2(176, 56)
		cta.add_theme_font_size_override("font_size", 20)
		if status == "due":
			_paint_gold(cta)
		Skylight.line_icon(cta, GO, 22)
		cta.icon_alignment = HORIZONTAL_ALIGNMENT_RIGHT
		cta.pressed.connect(_choose.bind("invite_go", {}))
	elif status == "attended" and _can_return:
		cta = Skylight.button(_t("invite_panel.challenge"), true)
		cta.name = "InviteTable"
		cta.custom_minimum_size = Vector2(172, 56)
		cta.add_theme_font_size_override("font_size", 20)
		Skylight.line_icon(cta, SWORDS, 22)
		cta.pressed.connect(_choose.bind("invite_table", {}))

	if cta:
		var em := _font("card_emphasis")
		if em:
			cta.add_theme_font_override("font", em)
		cta.accessibility_name = cta.text
		_footer.add_child(cta)

func _quiet_button(caption: String) -> Button:
	var btn := Skylight.button(caption, false)
	btn.custom_minimum_size = Vector2(112, 54)
	btn.add_theme_font_size_override("font_size", 19)
	for state: String in ["normal", "hover", "pressed", "hover_pressed"]:
		var face := btn.get_theme_stylebox(state) as StyleBoxFlat
		if not face:
			continue
		var bg := Palette.paper()
		if state == "hover":
			bg = Palette.paper().lerp(Palette.ink(), 0.07)
		elif state.contains("pressed"):
			bg = Palette.paper().lerp(Palette.ink(), 0.14)
		face.bg_color = bg
		face.set_border_width_all(1)
		face.border_width_bottom = 2
		face.border_color = Color(Palette.muted(), 0.42 if state == "normal" else 0.85)
		face.shadow_size = 0
		var color_key := "font_color" if state == "normal" else "font_" + state + "_color"
		btn.add_theme_color_override(color_key, Palette.muted() if state == "normal" else Palette.ink())
	btn.add_theme_color_override("font_focus_color", Palette.ink())
	return btn

func _paint_gold(btn: Button) -> void:
	for state: String in ["normal", "hover", "pressed", "hover_pressed"]:
		var face := btn.get_theme_stylebox(state) as StyleBoxFlat
		if not face:
			continue
		var delta := 0.0 if state == "normal" else (0.14 if state.contains("pressed") else 0.07)
		face.bg_color = Palette.gold().lerp(Palette.on_gold(), delta)
		face.border_color = face.bg_color.lerp(Palette.on_gold(), 0.24)
		var color_key := "font_color" if state == "normal" else "font_" + state + "_color"
		btn.add_theme_color_override(color_key, Palette.on_gold())
		btn.add_theme_color_override("icon_" + state + "_color", Palette.on_gold())
	btn.add_theme_color_override("font_focus_color", Palette.on_gold())
	btn.add_theme_color_override("icon_focus_color", Palette.on_gold())

func _arrange() -> void:
	if not _footer or size.x <= 0.0 or size.y <= 0.0: return
	# 上层画布已经应用手机安全区。横屏时按可用宽度切换到单列。
	var available := size - Vector2(48, 40)
	var single := not _stage or available.x < 860
	var width := minf(available.x, 700.0 if single else 1020.0)
	var portrait_width := 0.0 if single else roundf(width * .32)
	if _stage:
		_stage.visible = not single
		_stage.custom_minimum_size.x = portrait_width
	var inner := width - portrait_width - 20
	_scroll.custom_minimum_size.x = inner
	var stacked := inner - 60 < _footer_min_width()
	_footer.vertical = stacked
	_footer_spacer.visible = not stacked
	var height := clampf(_folio_pad.get_combined_minimum_size().y + 28, 370 if single else 488, minf(available.y, 740))
	_card.size = Vector2(width, height).round()
	_card.position = ((size - _card.size) * 0.5).round()

func _footer_min_width() -> float:
	if not _footer:
		return 0.0
	var total := 0.0
	var count := 0
	for child in _footer.get_children():
		if child == _footer_spacer or not child.visible:
			continue
		if child is Control:
			total += (child as Control).get_combined_minimum_size().x
			count += 1
	return total + maxf(0.0, float(count - 1)) * 12.0

func _play_entrance() -> void:
	var tree := get_tree()
	if not tree or not tree.root or tree.root.get_meta("reduce_motion", false):
		return
	var target_bg := color.a
	color.a = 0.0
	_card.modulate.a = 0.0
	_tween = create_tween().set_parallel(true).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
	_tween.tween_property(self, "color:a", target_bg, 0.14)
	_tween.tween_property(_card, "modulate:a", 1.0, 0.16)

func _focus_safe() -> void:
	if is_instance_valid(_safe_focus) and _safe_focus.is_inside_tree() and _safe_focus.is_visible_in_tree():
		if _safe_focus.get_focus_mode_with_override() != Control.FOCUS_NONE:
			_safe_focus.grab_focus()

func _choose(action: String, payload: Dictionary) -> void:
	if _settled:
		return
	_settled = true
	payload.rival = _actor
	chosen.emit(action, payload)

func _close() -> void:
	if _settled:
		return
	_settled = true
	closed.emit()

func _clear_pointer() -> void:
	_pointer = IDLE

func _gui_input(event: InputEvent) -> void:
	if _settled:
		return
	if event is InputEventMouseMotion or event is InputEventScreenDrag:
		if event is InputEventScreenDrag and event.index != _pointer:
			return
		if _pointer != IDLE and _press_origin.distance_to(event.position) > DRAG_LIMIT:
			_clear_pointer()
		return
	if event is InputEventScreenTouch or (event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT):
		var pointer: int = event.index if event is InputEventScreenTouch else MOUSE
		if event.pressed and _pointer == IDLE:
			_pointer = pointer
			_press_origin = event.position
		elif not event.pressed and pointer == _pointer:
			_clear_pointer()
			if not event.canceled and _press_origin.distance_to(event.position) <= DRAG_LIMIT:
				_close()
		accept_event()

func _t(key: String, params: Dictionary = {}) -> String:
	var raw := str(_words.get(key, ""))
	if raw.is_empty() or params.is_empty():
		return raw
	return raw.format(params)

func _font(meta_key: String) -> Font:
	var tree := get_tree()
	if tree and tree.root and tree.root.has_meta(meta_key):
		return tree.root.get_meta(meta_key) as Font
	return null
