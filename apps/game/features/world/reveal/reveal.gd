extends "res://generated/egogui/page.gd"

const Palette := preload("res://generated/egogui/palette.gd")
## 一笔开包收据只有离开意图。翻页、分组和重播均只作用于视图。

const Nav := preload("res://generated/egogui/navigation_button.gd")
const CardHeading := preload("res://generated/egogui/cards/zoom_header.gd")
const Effects := preload("res://generated/egogui/cards/effect_text.gd")
const Stage := preload("stage.gd")
const Gallery := preload("gallery.gd")
const Packet := preload("res://features/world/booster/packet.gd")
const ICONS := "res://generated/starcity/art/icons/"
const MIST := Color("acd3ea")

@onready var _stage: Stage = %Stage
@onready var _gallery: Gallery = %Gallery
@onready var _reading: PanelContainer = %Reading
@onready var _glow: ColorRect = %Aurora

var _receipt: Dictionary
var _index := 0
var _grouped := false
var _from_gallery := false
var _animate := true
var _previous: Button
var _next: Button
var _all: Button
var _replay: Button
var _toggle: Button
var _heading: Label
var _progress: HBoxContainer
var _return_tile := ""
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
	_progress = Skylight.row(canvas, 6)
	_progress.mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED
	for i in _receipt.pulls.size():
		var marker := ColorRect.new()
		Skylight.fill(marker)
		_progress.add_child(marker)
	_previous = _button(%Footer, "PreviousCard", "previous", "layers", _turn.bind(-1))
	_all = _button(%Footer, "ShowAll", "all", "fast-forward", _show_all)
	_next = _button(%Footer, "NextCard", "next", "chevron-right", _turn.bind(1), true)
	_replay = _button(%Footer, "ReplayPack", "again", "refresh-cw", _begin)
	_heading = Skylight.label("", 34, Color.WHITE)
	_heading.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	canvas.add_child(_heading)


func _button(parent: Control, id: String, key: String, icon: String, callback: Callable, gold := false) -> Button:
	var button := Nav.new()
	button.configure(id, words["reveal." + key], load(ICONS + icon + ".svg"), "sun" if gold else "navy")
	button.custom_minimum_size = Vector2(192, 66)
	button.pressed.connect(callback)
	parent.add_child(button)
	return button


func _begin() -> void:
	_index = 0
	_from_gallery = false
	_grouped = false
	_display(0, true)


func _turn(step: int) -> void:
	if _index + step < 0: return
	if _index + step >= _receipt.pulls.size():
		_show_all()
		return
	_index += step
	_display(step)


func _select(index: int) -> void:
	_index = index
	_from_gallery = true
	var owner := get_viewport().gui_get_focus_owner()
	_return_tile = str(owner.name) if owner and _gallery.is_ancestor_of(owner) else ""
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
	_progress.show()
	for i in _progress.get_child_count():
		var marker := _progress.get_child(i) as ColorRect
		marker.color = Packet.COLORS[_receipt.pulls[i].rarity] if i <= _index else Color("21405a")
		marker.modulate.a = 0.63 if i < _index else 1.0
	_replay.hide()
	if _toggle: _toggle.hide()
	_reading.hide()
	_read_card(pull)
	_stage.display(pull.card, Packet.COLORS[pull.rarity], step, sealed)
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
		{"index": _index + 1, "total": _receipt.pulls.size()}), 23, Palette.gold()))
	var scroll := ScrollContainer.new()
	scroll.name = "CardEffects"
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	Skylight.fill(scroll, true)
	body.add_child(scroll)
	var content := Skylight.column(scroll, 20)
	Skylight.fill(content)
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
	_reading.show()
	if not _animate: return
	if _fade: _fade.kill()
	_reading.modulate.a = 0.0
	_fade = create_tween()
	_fade.tween_property(_reading, "modulate:a", 1.0, 0.22)


func _show_all() -> void:
	_stage.stop()
	_reading.hide()
	_progress.hide()
	_all.hide()
	_next.hide()
	_previous.hide()
	_replay.show()
	_heading.show()
	_glow.material.set_shader_parameter("tint", Color("3b97d4"))
	_glow.position = (canvas.size - _glow.size) * 0.5
	_list()
	var tile: Button = _gallery.get_node_or_null(_return_tile) as Button if _return_tile else null
	if _from_gallery and tile: tile.grab_focus()
	else: _toggle.grab_focus()
	_from_gallery = false


func _toggle_summary() -> void:
	_grouped = not _grouped
	_list()
	_toggle.grab_focus()


func _list() -> void:
	_heading.text = words["reveal.groups" if _grouped else "reveal.list"]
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
	_progress.size = Vector2(604, 4)
	_progress.position = Vector2((canvas.size.x - _progress.size.x) * 0.5, %Footer.position.y - 14)
	_heading.position = Vector2(left, top)
	_heading.size = Vector2(width, 60)
	_gallery.arrange(Rect2(left, top + 60, width, height - 60), tall)
	var hero := Rect2(left, top, width * 0.49, height)
	if tall:
		hero.size = Vector2(width, height * 0.55)
		_reading.position = Vector2(left, hero.end.y + 16)
		_reading.size = Vector2(width, height - hero.size.y - 16)
	else:
		_reading.position = Vector2(hero.end.x, top + 10)
		_reading.size = Vector2(width - hero.size.x, height - 20)
	_stage.arrange(hero, canvas.size * 0.5)
	if _gallery.visible: _glow.position = (canvas.size - _glow.size) * 0.5
