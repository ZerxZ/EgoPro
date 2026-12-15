extends Control
## 同卡汇总沿用宿主的分组。查看卡片时回到这一品级首次出现的位置。

signal selected(index: int)

const Face := preload("res://generated/egogui/cards/card_face.gd")
const Skylight := preload("res://generated/egogui/skin.gd")
const Packet := preload("res://features/world/booster/packet.gd")

var _tiles: Array[Button] = []
var _animation: Tween
var _tall := false


func display(receipt: Dictionary, text: Dictionary, grouped: bool, animate: bool) -> void:
	if _animation: _animation.kill()
	for item in _tiles:
		remove_child(item)
		item.queue_free()
	_tiles.clear()
	show()
	if animate: _animation = create_tween().set_parallel()
	var cards: Array = receipt.summary if grouped else receipt.pulls
	for i in cards.size():
		var pull: Dictionary = cards[i]
		var tile := Button.new()
		tile.name = "Pull_" + str(i)
		tile.mouse_default_cursor_shape = CURSOR_POINTING_HAND
		tile.accessibility_name = pull.name + " " + pull.rarity + " " + text["reveal.owned"].format(pull)
		tile.pressed.connect(selected.emit.bind(_first(receipt.pulls, pull) if grouped else i))
		add_child(tile)
		_tiles.append(tile)
		_populate(tile, pull, text, grouped)
		if animate:
			tile.modulate.a = 0.0
			_animation.tween_property(tile, "modulate:a", 1.0, 0.18).set_delay(i * 0.06)
	_layout()


func _first(pulls: Array, entry: Dictionary) -> int:
	for i in pulls.size():
		if pulls[i].card.id == entry.card.id and pulls[i].rarity == entry.rarity: return i
	return 0


func _populate(tile: Button, pull: Dictionary, text: Dictionary, grouped: bool) -> void:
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
	var body := Skylight.column(pad, 9)
	var row := Skylight.row(body, 4)
	var rarity := Skylight.label(pull.rarity, 26, color)
	Skylight.fill(rarity)
	row.add_child(rarity)
	if grouped: row.add_child(Skylight.label(text["reveal.amount"].format(pull), 22, Skylight.SUN))
	var face := Face.new()
	face.style_override = Face.showcase_style(get_tree().root)
	Skylight.fill(face, true)
	body.add_child(face)
	face.setup(pull.card)
	var title := Skylight.label(pull.name, 22, Color.WHITE)
	title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	body.add_child(title)
	var owned := Skylight.label(text["reveal.owned"].format(pull), 20, Color("a4c7df"))
	owned.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	body.add_child(owned)


func arrange(area: Rect2, tall: bool) -> void:
	position = area.position
	size = area.size
	_tall = tall
	_layout()


func _layout() -> void:
	if _tiles.is_empty(): return
	var gap := 18.0
	var cols := mini(3 if _tall else 5, _tiles.size())
	var rows := ceili(float(_tiles.size()) / cols)
	var w := minf(310, (size.x + gap) / cols - gap)
	var h := minf((size.y + gap) / rows - gap, w * 1.4 + 128)
	var y := (size.y - rows * (h + gap) + gap) * 0.5
	for row in rows:
		var count := mini(cols, _tiles.size() - row * cols)
		var x := (size.x - count * (w + gap) + gap) * 0.5
		for col in count:
			var tile := _tiles[row * cols + col]
			tile.position = Vector2(x + col * (w + gap), y + row * (h + gap))
			tile.size = Vector2(w, h)
