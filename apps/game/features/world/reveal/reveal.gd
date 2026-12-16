extends "res://generated/egogui/page.gd"

const Palette := preload("res://generated/egogui/palette.gd")
## 一笔开包收据只有离开意图。翻页、分组和重播均只作用于视图。

const Nav := preload("res://generated/egogui/navigation_button.gd")
const CardHeading := preload("res://generated/egogui/cards/zoom_header.gd")
const Effects := preload("res://generated/egogui/cards/effect_text.gd")
const Stage := preload("stage.gd")
const Gallery := preload("gallery.gd")
const PackRow := preload("pack_row.gd")
const Packet := preload("res://features/world/booster/packet.gd")
const ICONS := "res://generated/starcity/art/icons/"
const MIST := Color("acd3ea")

@onready var _stage: Stage = %Stage
@onready var _gallery: Gallery = %Gallery
@onready var _reading: PanelContainer = %Reading
@onready var _glow: ColorRect = %Aurora

var _receipt: Dictionary
var _index := 0
var _seen: Dictionary = {}
var _opened: Dictionary = {}
var _grouped := false
var _from_gallery := false
var _animate := true
var _previous: Button
var _next: Button
var _next_pack: Button
var _all: Button
var _replay: Button
var _toggle: Button
var _heading: Label
var _row: PackRow
var _fade: Tween


func setup(model: Dictionary) -> void:
	_receipt = model.receipt
	_animate = not get_tree().root.get_meta("reduce_motion", false)
	mount(model)
	canvas.oversampling_with_scale = CanvasItem.OVERSAMPLING_WITH_SCALE_ENABLED
	_stage.setup(_receipt, _glow, _animate)
	_stage.turn.connect(_turn)
	_stage.unsealed.connect(_show_reading)
	_gallery.selected.connect(_select)
	_controls()
	adapt()
	if _receipt.replay:
		_show_all()
	else:
		if _receipt.paid and _animate: GameSfx.play(self, &"purchase")
		_begin()


func _controls() -> void:
	_button(%Header, "Back", "back", "store", _back)
	var title := Skylight.label(_receipt.name, 32, Skylight.FOG)
	title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Skylight.fill(title)
	%Header.add_child(title)
	var payment := Skylight.column(%Header, 0)
	payment.alignment = BoxContainer.ALIGNMENT_CENTER
	var caption: String = words["reveal.cost"].format(_receipt) if _receipt.paid else words["reveal.stock"]
	if _receipt.replay: caption = words["reveal.replay"] + "  ·  " + caption
	payment.add_child(Skylight.label(caption, 20, MIST))
	payment.add_child(Skylight.label(words["reveal.balance"].format(_receipt), 22, Palette.gold()))
	_previous = _button(%Footer, "PreviousCard", "previous", "layers", _turn.bind(-1))
	_all = _button(%Footer, "ShowAll", "all", "fast-forward", _show_all)
	if _receipt.pack_count > 1:
		_next_pack = _button(%Footer, "NextPack", "next_pack", "square-stack", _skip_pack)
	_next = _button(%Footer, "NextCard", "next", "chevron-right", _turn.bind(1), true)
	_replay = _button(%Footer, "ReplayPack", "again", "refresh-cw", _begin)
	# 重播与翻牌互斥。首帧不能让第五个按钮撑宽竖屏的操作栏。
	_replay.hide()
	_heading = Skylight.label("", 34, Color.WHITE)
	_heading.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	canvas.add_child(_heading)


func _button(parent: Control, id: String, key: String, icon: String, callback: Callable, gold := false) -> Button:
	var button := Nav.new()
	button.configure(id, words["reveal." + key], load(ICONS + icon + ".svg"), "sun" if gold else "navy")
	button.custom_minimum_size = Vector2(178 if _receipt.pack_count > 1 else 192, 66)
	button.pressed.connect(callback)
	parent.add_child(button)
	return button


func _begin() -> void:
	_index = 0
	_seen.clear()
	_opened.clear()
	_from_gallery = false
	_grouped = false
	_display(0, true)


func _turn(step: int) -> void:
	if step == 0 or _index + step < 0: return
	if _index + step >= _receipt.pulls.size():
		_show_all()
		return
	_index += step
	var new_pack: bool = not _from_gallery and not _opened.has(_receipt.pulls[_index].pack_index)
	_display(1 if step > 0 else -1, new_pack)


func _skip_pack() -> void:
	_turn(_receipt.pack_size - _receipt.pulls[_index].slot + 1)


func _select(index: int) -> void:
	_index = index
	_from_gallery = true
	_display(1)


func _display(step: int, sealed := false) -> void:
	var pull: Dictionary = _receipt.pulls[_index]
	_gallery.hide()
	_heading.hide()
	_all.show()
	_previous.show()
	_previous.disabled = _index == 0
	_previous.modulate.a = 0.4 if _previous.disabled else 1.0
	_next.visible = _index + 1 < _receipt.pulls.size()
	if _next_pack:
		_next_pack.show()
		_next_pack.disabled = pull.pack_index == _receipt.pack_count
		_next_pack.modulate.a = 0.4 if _next_pack.disabled else 1.0
	_opened[pull.pack_index] = true
	_replay.hide()
	if _toggle: _toggle.hide()
	_reading.hide()
	_read_card(pull)
	_stage.display(pull, step, sealed)
	if _next.visible: _next.grab_focus()
	else: _all.grab_focus()


func _read_card(pull: Dictionary) -> void:
	for child in _reading.get_children():
		_reading.remove_child(child)
		child.queue_free()
	var tint: Color = Packet.COLORS[pull.rarity]
	var paper := Skylight.panel(Color(Palette.deep(),0.94), 10)
	paper.border_width_top = 3
	paper.border_color = tint
	_reading.add_theme_stylebox_override("panel", paper)
	var body := Skylight.column(Skylight.pad(_reading, 30, 22), 18)
	var status := Skylight.row(body, 18)
	status.add_child(Skylight.label(pull.rarity, 34, tint))
	var gained := Skylight.label(words["reveal.received"].format(pull), 22, Skylight.FOG)
	Skylight.fill(gained)
	status.add_child(gained)
	if pull.owned != pull.after:
		status.add_child(Skylight.label(words["reveal.owned"].format(pull), 21, MIST))
	status.add_child(Skylight.label(words["reveal.position"].format(
		{"index": pull.slot, "total": _receipt.pack_size}), 23, Palette.gold()))
	if _receipt.pack_count > 1:
		var location := Skylight.row(body, 12)
		var pack := Skylight.label(words["reveal.pack_number"].format(
			{"index":pull.pack_index,"total":_receipt.pack_count}), 22, MIST)
		Skylight.fill(pack)
		location.add_child(pack)
		if pull.slot == _receipt.pack_size:
			location.add_child(Skylight.label(words["reveal.guaranteed"], 21, Palette.gold()))
	var scroll := ScrollContainer.new()
	scroll.name = "CardEffects"
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	Skylight.fill(scroll, true)
	body.add_child(scroll)
	var content := Skylight.column(scroll, 20)
	Skylight.fill(content)
	_row = PackRow.new()
	body.add_child(_row)
	_row.picked.connect(_turn)
	if pull.card.is_empty():
		content.add_child(line(pull.name, 32, Color.WHITE))
		content.add_child(line(words["reveal.unavailable"], 22, MIST))
		return
	var heading := CardHeading.new()
	content.add_child(heading)
	var card: Dictionary = pull.card.duplicate()
	card.name = pull.name
	heading.display(card)
	var divider := ColorRect.new()
	divider.color = Color(tint, 0.38)
	divider.custom_minimum_size.y = 1
	content.add_child(divider)
	var effects := Effects.new()
	content.add_child(effects)
	effects.display(card, words, 24, true)


func _show_reading() -> void:
	# 查看收据或往回翻只响翻牌声。主动重播会重新开始这段揭示。
	var first := not _from_gallery and not _seen.has(_index)
	_row.setup(_receipt,_index,_seen,words,_from_gallery,_animate and first)
	var rare: bool = first and _receipt.pulls[_index].rarity in ["SR", "UR"]
	if first: _seen[_index] = true
	if rare: _stage.celebrate()
	GameSfx.play(_stage, &"rare" if rare else &"reveal")
	_reading.show()
	if not _animate: return
	if _fade: _fade.kill()
	_reading.modulate.a = 0.0
	_fade = create_tween()
	_fade.tween_property(_reading, "modulate:a", 1.0, 0.22)


func _show_all() -> void:
	_stage.stop()
	_reading.hide()
	_all.hide()
	_next.hide()
	if _next_pack: _next_pack.hide()
	_previous.hide()
	_replay.show()
	_heading.show()
	_glow.material.set_shader_parameter("tint", Color("3b97d4"))
	_glow.position = (canvas.size - _glow.size) * 0.5
	if _from_gallery:
		_from_gallery = false
		_toggle.show()
		_gallery.resume()
	else:
		_list()
		_toggle.grab_focus()


func _toggle_summary() -> void:
	_grouped = not _grouped
	_list()
	_toggle.grab_focus()


func _list() -> void:
	_heading.text = words["reveal.groups" if _grouped else "reveal.list"]
	if _receipt.pack_count > 1:
		_heading.text = words["reveal.groups" if _grouped else "reveal.sequence"] + "    " + words["reveal.batch"].format(_receipt)
	if _toggle:
		%Footer.remove_child(_toggle)
		_toggle.queue_free()
	_toggle = _button(%Footer, "ToggleSummary", "sequence" if _grouped else "groups",
		"square-stack", _toggle_summary, true)
	_gallery.display(_receipt, words, _grouped, _animate)


func close_modal() -> bool:
	if not _from_gallery: return false
	_show_all()
	return true


func _back() -> void:
	if not close_modal(): intent.emit("back", {})


func _input(event: InputEvent) -> void:
	if not is_visible_in_tree() or not _stage.visible or not event.is_pressed() or event.is_echo(): return
	var step := 0
	if event is InputEventKey:
		if event.keycode == KEY_LEFT: step = -1
		if event.keycode == KEY_RIGHT: step = 1
	elif event is InputEventJoypadButton:
		if event.button_index == JOY_BUTTON_LEFT_SHOULDER: step = -1
		if event.button_index == JOY_BUTTON_RIGHT_SHOULDER: step = 1
	if step:
		get_viewport().set_input_as_handled()
		_turn(step)


func adapt() -> void:
	if not _heading: return
	var width := minf(canvas.size.x - 64, 1540)
	var left := (canvas.size.x - width) * 0.5
	var height := minf(canvas.size.y - 204, 1390 if tall else 830)
	var top := (canvas.size.y - height) * 0.5
	%Header.position = Vector2(left, 18)
	%Header.size = Vector2(width, 66)
	%Footer.position = Vector2(left, canvas.size.y - 86)
	%Footer.size = Vector2(width, 66)
	_heading.position = Vector2(left, top)
	_heading.size = Vector2(width, 60)
	_gallery.arrange(Rect2(left, top + 60, width, height - 60), tall)
	var hero := Rect2(left, top, width * 0.49, height)
	if tall:
		hero.size = Vector2(width, height * 0.47)
		_reading.position = Vector2(left, hero.end.y + 16)
		_reading.size = Vector2(width, height - hero.size.y - 16)
	else:
		_reading.position = Vector2(hero.end.x, top + 10)
		_reading.size = Vector2(width - hero.size.x, height - 20)
	_stage.arrange(hero, canvas.size * 0.5)
	if _gallery.visible: _glow.position = (canvas.size - _glow.size) * 0.5
