extends Control

## 201 室内同住者立绘舞台。按安全区居中排布，不与左右侧栏重叠，点立绘进入短对话。
const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")

var _slots: Array[Dictionary] = []
var _words: Dictionary = {}
var _rails_shown := true
var _tags_shown := true
var _active_id := ""
var _tween: Tween

func setup(mates: Array, words: Dictionary, on_pick: Callable, rails_shown := true) -> void:
	name = "HousemateStage"
	_words = words
	_rails_shown = rails_shown
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	mouse_filter = MOUSE_FILTER_IGNORE

	for mate: Dictionary in mates:
		var slot := _build_slot(mate, on_pick)
		_slots.append(slot)
		add_child(slot.button)

	resized.connect(_arrange)
	_arrange()
	_arrange.call_deferred()

	var tree := get_tree()
	if tree and tree.root and not tree.root.get_meta("reduce_motion", false):
		modulate.a = 0.0
		_tween = create_tween().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
		_tween.tween_property(self, "modulate:a", 1.0, 0.16)

func _exit_tree() -> void:
	if _tween:
		_tween.kill()
		_tween = null

func set_rails_visible(shown: bool) -> void:
	_rails_shown = shown
	_arrange()

func set_tags_visible(shown: bool) -> void:
	_tags_shown = shown
	_refresh_tags()

func highlight(active_id: String) -> void:
	_active_id = active_id
	_arrange()
	for slot: Dictionary in _slots:
		var button: Button = slot.button
		var chosen: bool = active_id.is_empty() or slot.id == active_id
		button.modulate = Color.WHITE if chosen else Color(0.72, 0.77, 0.85, 0.88)
	_refresh_tags()

func _build_slot(mate: Dictionary, on_pick: Callable) -> Dictionary:
	var id := str(mate.get("id", ""))
	var person_name := str(mate.get("name", ""))
	var chatted := bool(mate.get("chatted", false))
	var family := mate.has("open")
	var hint_text: String = mate.hint if family else _t("actor_reread" if chatted else "actor_hint", {"name": person_name})

	var button := Button.new()
	button.name = "FamilyActor" if family else "HousemateActor_" + id
	button.clip_contents = false
	button.accessibility_name = hint_text
	button.tooltip_text = hint_text
	button.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	for state: String in ["normal", "hover", "pressed", "disabled"]:
		button.add_theme_stylebox_override(state, StyleBoxEmpty.new())
	var ring := Palette.ring()
	ring.skew = Vector2.ZERO
	ring.border_color = Palette.glow()
	button.add_theme_stylebox_override("focus", ring)

	var portrait := TextureRect.new()
	portrait.name = "Portrait"
	portrait.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	portrait.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	portrait.texture_filter = CanvasItem.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	portrait.mouse_filter = MOUSE_FILTER_IGNORE
	var path := str(mate.get("portrait", ""))
	if not path.is_empty() and ResourceLoader.exists(path):
		portrait.texture = load(path)
	button.add_child(portrait)

	var tag := PanelContainer.new()
	tag.name = "Nameplate"
	tag.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	button.add_child(tag)

	var row := Skylight.row(Skylight.pad(tag, 14, 7), 8)
	var name_lbl := Skylight.label(person_name, 22, Color.WHITE)
	var emphasis := _font("card_emphasis")
	if emphasis:
		name_lbl.add_theme_font_override("font", emphasis)
	row.add_child(name_lbl)

	var sub_lbl := Skylight.label("", 17, Palette.glow())
	row.add_child(sub_lbl)

	var slot := {
		"id": id,
		"name": person_name,
		"role": mate.get("role",""),
		"chatted": chatted,
		"button": button,
		"portrait": portrait,
		"tag": tag,
		"name_lbl": name_lbl,
		"sub_lbl": sub_lbl
	}
	button.pressed.connect(mate.open if family else on_pick.bind(id))
	for sig: Signal in [button.mouse_entered, button.mouse_exited, button.focus_entered, button.focus_exited]:
		sig.connect(_paint_slot.bind(slot))
	tag.resized.connect(_place_tag.bind(slot))
	_paint_slot(slot)
	return slot

func _paint_slot(slot: Dictionary) -> void:
	var button: Button = slot.button
	var tag: PanelContainer = slot.tag
	var name_lbl: Label = slot.name_lbl
	var sub_lbl: Label = slot.sub_lbl
	var active := button.is_hovered() or button.has_focus()
	var chatted: bool = slot.chatted

	var bg := Color(Palette.paper(), 0.96) if active else Color(Palette.deep(), 0.90)
	var panel := Skylight.panel(bg, 8)
	panel.border_width_left = 4
	panel.border_color = Palette.primary() if active else (Palette.glow() if chatted else Palette.gold())
	panel.shadow_size = 6
	panel.shadow_color = Color(Palette.night(), 0.28)
	tag.add_theme_stylebox_override("panel", panel)

	name_lbl.add_theme_color_override("font_color", Palette.ink() if active else Color.WHITE)
	if active:
		sub_lbl.text = slot.role if slot.role else button.accessibility_name
		sub_lbl.add_theme_color_override("font_color", Palette.accent())
		sub_lbl.visible = true
	elif chatted or slot.role:
		sub_lbl.text = slot.role if slot.role else _t("talk_reread")
		sub_lbl.add_theme_color_override("font_color", Palette.glow())
		sub_lbl.visible = true
	else:
		sub_lbl.text = ""
		sub_lbl.visible = false
	tag.reset_size()
	_place_tag(slot)

func _refresh_tags() -> void:
	var show_tags := _tags_shown and _active_id.is_empty()
	for slot: Dictionary in _slots:
		var tag: PanelContainer = slot.tag
		tag.visible = show_tags

func _arrange() -> void:
	if _slots.is_empty() or size.x <= 0.0 or size.y <= 0.0:
		return
	var left := 304.0 if _rails_shown else 48.0
	var right := 282.0 if _rails_shown else 48.0
	var avail_w := maxf(240.0, size.x - left - right)
	var top := 92.0
	var avail_h := maxf(260.0, size.y - top)
	var count := _slots.size()
	var step := avail_w / float(count)
	var ratio := 832.0 / 1216.0

	var reading := not _active_id.is_empty()
	var max_portrait_h := avail_h * (1.35 if reading else 1.09) if count == 1 else avail_h
	var width_bound_h := step * (1.04 if count == 1 else 1.12) / ratio
	var portrait_h := clampf(minf(max_portrait_h, width_bound_h), 320.0, max_portrait_h)
	var portrait_w := portrait_h * ratio
	var slot_w := minf(step - 16.0, clampf(portrait_w * 0.74, 190.0, 340.0))
	var slot_h := minf(avail_h - 8.0, portrait_h * 0.88)

	for i in count:
		var slot: Dictionary = _slots[i]
		var button: Button = slot.button
		var portrait: TextureRect = slot.portrait
		var center_x := left + step * (float(i) + 0.5)
		var factor := .84 if slot.role else 1.0
		button.size = Vector2(roundf(slot_w * factor), roundf(slot_h * factor))
		button.position = Vector2(roundf(center_x - button.size.x * 0.5), size.y - button.size.y)

		portrait.size = Vector2(roundf(portrait_w * factor), roundf(portrait_h * factor))
		portrait.position = Vector2(
			roundf((button.size.x - portrait.size.x) * 0.5),
			roundf(button.size.y - portrait.size.y + portrait.size.y * (0.26 if reading and count == 1 else 0.13))
		)
		_place_tag(slot)
	_refresh_tags()

func _place_tag(slot: Dictionary) -> void:
	var button: Button = slot.button
	var tag: PanelContainer = slot.tag
	if button.size.x <= 0.0 or button.size.y <= 0.0:
		return
	tag.position = Vector2(
		roundf((button.size.x - tag.size.x) * 0.5),
		roundf(button.size.y - tag.size.y - 24.0)
	)

func _font(meta_key: String) -> Font:
	var tree := get_tree()
	if tree and tree.root and tree.root.has_meta(meta_key):
		return tree.root.get_meta(meta_key) as Font
	return null

func _t(key: String, params: Dictionary = {}) -> String:
	var raw := str(_words.get("housemates." + key, ""))
	if raw.is_empty() or params.is_empty():
		return raw
	return raw.format(params)
