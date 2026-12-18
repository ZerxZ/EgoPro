extends Button

## 家具的整个轮廓都能点。图签小于触控区，指针和手柄聚焦共用反馈。
const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const ICONS := "res://generated/starcity/art/icons/"
var _tag := PanelContainer.new()
var _icon := TextureRect.new()
var _caption: Label
var _point: Vector2
var _motion: Tween
var _door_number := 0
var _own := false
var _locked := false

func setup(title: String, icon_id: String, zone: Rect2, point: Vector2, activate: Callable) -> void:
	accessibility_name = title
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	for state in ["normal","hover","pressed","focus"]:
		add_theme_stylebox_override(state,StyleBoxEmpty.new())
	_point = (point-zone.position)/zone.size
	anchor_left = zone.position.x
	anchor_right = zone.end.x
	anchor_top = zone.position.y
	anchor_bottom = zone.end.y
	add_child(_tag)
	_tag.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	var line := Skylight.row(Skylight.pad(_tag,11,6),7)
	_icon.texture = load(ICONS+icon_id+".svg")
	_icon.custom_minimum_size = Vector2(23,23)
	_icon.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	line.add_child(_icon)
	_caption = Skylight.label(title,21,Color.WHITE)
	_caption.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	line.add_child(_caption)
	_tag.resized.connect(_place)
	resized.connect(_place)
	pressed.connect(activate)
	for event: Signal in [focus_entered,focus_exited,mouse_entered,mouse_exited]:
		event.connect(_paint)
	_paint()

func number_door(number: int, own: bool, locked := false) -> void:
	_door_number = number
	_own = own
	_locked = locked
	_caption.custom_minimum_size.x = 23
	_caption.add_theme_font_override("font", get_tree().root.get_meta("card_emphasis"))
	_paint()

func _has_point(point: Vector2) -> bool:
	return Rect2(Vector2.ZERO,size).has_point(point) or (_tag.visible and _tag.get_rect().has_point(point))

func _place() -> void:
	_tag.pivot_offset = _tag.size/2
	_tag.position = (size*_point - _tag.size/2).round()

func _paint() -> void:
	var active := has_focus() or is_hovered()
	var plate := _door_number > 0
	_tag.visible = active or plate
	if not _tag.visible: return
	if plate: _caption.text = accessibility_name if active else "%02d" % _door_number
	_icon.visible = (not plate) or (_locked and active)
	var own_plate := _own and not active
	var fill := Palette.gold() if own_plate else (Color(Palette.deep(),.95) if _locked else Color(Palette.paper(),.94))
	var face := Skylight.panel(fill,22 if plate else 6)
	face.border_width_bottom = 2
	face.border_color = Palette.glow() if _locked else Palette.primary()
	face.shadow_size = 5
	face.shadow_color = Color(Palette.night(),.19)
	_tag.add_theme_stylebox_override("panel",face)
	var ink := Palette.on_gold() if own_plate else ((Color.WHITE if active else Palette.glow()) if _locked else Palette.ink())
	_caption.add_theme_color_override("font_color",ink)
	_icon.modulate = Palette.glow() if _locked else Palette.ink()
	_tag.reset_size()
	_place()
	if get_tree().root.get_meta("reduce_motion",false): return
	if _motion: _motion.kill()
	_motion = create_tween().set_trans(Tween.TRANS_SINE).set_ease(Tween.EASE_OUT)
	_motion.tween_property(_tag,"scale",Vector2.ONE*(1.045 if active else 1.0),.13)
