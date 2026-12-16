extends ScrollContainer
## 同卡汇总沿用宿主的分组。查看卡片时回到这一品级首次出现的位置。

signal selected(index: int)

const Face := preload("res://generated/egogui/cards/card_face.gd")
const Skylight := preload("res://generated/egogui/skin.gd")
const Packet := preload("res://features/world/booster/packet.gd")

var _tiles: Array[Button] = []
var _faces: Array[Face] = []
var _grid := Control.new()
var _entries: Array = []
var _inspected: Button
var _compact := false
var _animation: Tween
var _tall := false


func _ready() -> void:
	_grid.mouse_filter = MOUSE_FILTER_PASS
	_grid.size_flags_horizontal = SIZE_EXPAND_FILL
	_grid.size_flags_vertical = SIZE_EXPAND_FILL
	add_child(_grid)
	get_v_scroll_bar().value_changed.connect(func(_value): _refresh())


func display(receipt: Dictionary, text: Dictionary, grouped: bool, animate: bool) -> void:
	if _animation: _animation.kill()
	for item in _tiles:
		_grid.remove_child(item)
		item.queue_free()
	_tiles.clear()
	_faces.clear()
	_inspected = null
	scroll_vertical = 0
	_entries = receipt.summary if grouped else receipt.pulls
	_compact = receipt.pack_count > 1 or _entries.size() > 5
	show()
	if animate: _animation = create_tween().set_parallel()
	for i in _entries.size():
		var pull: Dictionary = _entries[i]
		var tile := Button.new()
		tile.name = "Pull_" + str(i)
		tile.mouse_default_cursor_shape = CURSOR_POINTING_HAND
		tile.accessibility_name = pull.name + " " + pull.rarity + " " + text["reveal.owned"].format(pull)
		tile.pressed.connect(_inspect.bind(tile, pull.first_index if grouped else i))
		_grid.add_child(tile)
		_tiles.append(tile)
		_populate(tile, pull, text, grouped, not grouped and pull.slot == receipt.pack_size)
		if animate and i < 10:
			tile.modulate.a = 0.0
			_animation.tween_property(tile, "modulate:a", 1.0, 0.18).set_delay(i * (0.024 if _compact else 0.06))
	_layout()


func _inspect(tile: Button, index: int) -> void:
	_inspected = tile
	selected.emit(index)


func resume() -> void:
	show()
	_inspected.grab_focus()
	ensure_control_visible.call_deferred(_inspected)


func _populate(tile: Button, pull: Dictionary, text: Dictionary, grouped: bool, guaranteed: bool) -> void:
	var color: Color = Packet.COLORS[pull.rarity]
	for state in ["normal", "hover", "pressed", "focus"]:
		var active: bool = state != "normal"
		var frame := Skylight.panel(Color("12395b") if active else Color("07192ada"), 8)
		frame.border_color = color if active else Color(color, 0.4)
		frame.set_border_width_all(3 if active else 1)
		frame.border_width_top = 4
		frame.shadow_color = Color(color, 0.36 if active else 0.16)
		frame.shadow_size = 16 if active else 8
		tile.add_theme_stylebox_override(state, frame)
	var pad := Skylight.pad(tile, 12, 14)
	pad.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	pad.mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED
	var body := Skylight.column(pad, 4 if _compact else 9)
	var row := Skylight.row(body, 4)
	var rarity := Skylight.label(pull.rarity, 26, color)
	Skylight.fill(rarity)
	row.add_child(rarity)
	if grouped or _compact:
		var caption: String = text["reveal.amount" if grouped else "reveal.pack_slot"].format(pull)
		tile.accessibility_name += " " + caption
		row.add_child(Skylight.label(caption, 22 if grouped else 18, Skylight.SUN if grouped else Skylight.FOG))
	var face := Face.new()
	face.hide()
	face.style_override = Face.showcase_style(get_tree().root)
	face.thumbnail_caption = false
	face.compact_border = 4
	Skylight.fill(face, true)
	body.add_child(face)
	_faces.append(face)
	var title := Skylight.label(pull.name, 22, Color.WHITE)
	title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	body.add_child(title)
	var detail: String = text["reveal.owned"].format(pull)
	if guaranteed and _compact:
		detail += "  ·  " + text["reveal.guaranteed"]
		tile.accessibility_name += " " + text["reveal.guaranteed"]
	var owned := Skylight.label(detail, 19 if _compact else 20, Skylight.SUN if guaranteed and _compact else Color("a4c7df"))
	owned.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	body.add_child(owned)


func arrange(area: Rect2, tall: bool) -> void:
	position = area.position
	size = area.size
	_tall = tall
	_layout()


func _layout() -> void:
	if _tiles.is_empty(): return
	var gap := 14.0 if _compact else 18.0
	var cols := mini(3 if _tall else 5, _tiles.size())
	var rows := ceili(float(_tiles.size()) / cols)
	var width := size.x - 20 if _compact else size.x
	var w := minf(310, (width + gap) / cols - gap)
	var h := minf((size.y + gap) / rows - gap, w * 1.4 + 128)
	if _compact: h = clampf((size.y - gap) * 0.5, 270, 344)
	var total := rows * (h + gap) - gap
	_grid.custom_minimum_size.y = total
	var y := maxf(0, (size.y - total) * 0.5)
	for row in rows:
		var count := mini(cols, _tiles.size() - row * cols)
		var x := (width - count * (w + gap) + gap) * 0.5
		for col in count:
			var tile := _tiles[row * cols + col]
			tile.position = Vector2(x + col * (w + gap), y + row * (h + gap))
			tile.size = Vector2(w, h)
	_refresh()


func _refresh() -> void:
	# 保留原位按钮用于手柄导航，缩图仅在可见行和相邻行驻留。
	for i in _tiles.size():
		var tile := _tiles[i]
		var offset := tile.position.y - scroll_vertical
		var nearby := offset >= -2 * tile.size.y and offset <= size.y + tile.size.y
		var face := _faces[i]
		if nearby == face.visible: continue
		face.visible = nearby
		face.setup(_entries[i].card if nearby else {}, _compact)
