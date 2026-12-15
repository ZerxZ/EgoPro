extends RefCounted

const Style := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const ICONS := preload("res://generated/starcity/art/icons/horizon.svg")
const ITEMS := ["Loadout", "Draw", "Duel", "Watch", "Swap", "Profiles"]
const CAPTIONS := ["home.deck", "home.draw", "duel.title", "home.spectate", "home.cast", "home.files"]
const REST := Color("f6f5f0")
const ICON_TOP := -42.0

static func mount(canvas: Control, words: Dictionary, actions: Array[Callable]) -> void:
	var dock := TextureRect.new()
	dock.name = "Dock"
	dock.mouse_filter = Control.MOUSE_FILTER_IGNORE
	dock.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	var fade := GradientTexture2D.new()
	fade.gradient = Gradient.new()
	fade.gradient.offsets = PackedFloat32Array([0.0,0.36,0.58,1.0])
	fade.gradient.colors = PackedColorArray([Color(Palette.night(),0),Color(Palette.night(),0.68),
		Color(Palette.night(),0.86),Color(Palette.deep(),0.98)])
	fade.width = 4
	fade.height = 192
	fade.fill_to = Vector2.DOWN
	dock.texture = fade
	canvas.add_child(dock)
	var previous: Button
	for index in ITEMS.size():
		var item := Button.new()
		item.name = ITEMS[index]
		canvas.add_child(item)
		item.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
		item.accessibility_name = words[CAPTIONS[index]]
		for state in ["normal","hover","pressed","disabled","focus"]:
			item.add_theme_stylebox_override(state,StyleBoxEmpty.new())
		_decorate(item,index)
		if not actions[index].is_valid():
			item.disabled = true
			item.focus_mode = Control.FOCUS_NONE
			item.modulate.a = 0.45
			continue
		item.pressed.connect(actions[index])
		# 舞台与底栏重叠，自动寻找最近节点会让左右键跳到人物立绘。
		if previous:
			previous.focus_neighbor_right = previous.get_path_to(item)
			item.focus_neighbor_left = item.get_path_to(previous)
		previous = item

static func _decorate(item: Button, index: int) -> void:
	var title := Style.label(item.accessibility_name,21,Color.WHITE)
	title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	item.add_child(title)
	title.set_anchors_preset(Control.PRESET_BOTTOM_WIDE)
	title.offset_top = -50
	title.offset_bottom = -14
	var icon := TextureRect.new()
	var sprite := AtlasTexture.new()
	sprite.atlas = ICONS
	var cell := ICONS.get_height()
	sprite.region = Rect2(index*cell,0,cell,cell)
	sprite.filter_clip = true
	icon.texture = sprite
	icon.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	icon.mouse_filter = Control.MOUSE_FILTER_IGNORE
	item.add_child(icon)
	icon.size = Vector2(52,52)
	icon.set_anchors_and_offsets_preset(Control.PRESET_CENTER,Control.PRESET_MODE_KEEP_SIZE)
	icon.pivot_offset = icon.size/2
	icon.offset_top = ICON_TOP
	icon.offset_bottom = ICON_TOP + 52

	if index > 0:
		var divider := ColorRect.new()
		divider.mouse_filter = Control.MOUSE_FILTER_IGNORE
		divider.color = Color(REST,0.22)
		item.add_child(divider)
		divider.set_anchors_preset(Control.PRESET_CENTER_LEFT)
		divider.offset_top = -11
		divider.offset_bottom = 29
		divider.offset_right = 1

	var mark := ColorRect.new()
	mark.color = Palette.gold()
	mark.mouse_filter = Control.MOUSE_FILTER_IGNORE
	item.add_child(mark)
	mark.set_anchors_preset(Control.PRESET_CENTER_BOTTOM)
	mark.offset_left = -27
	mark.offset_right = 27
	mark.offset_top = -7
	mark.offset_bottom = -4
	_feedback(item,icon,title,mark)

static func _feedback(item: Button, icon: TextureRect, title: Label, mark: Control) -> void:
	var reduced: bool = item.get_tree().root.get_meta("reduce_motion",false)
	var update := func():
		var active := not item.disabled and (item.is_hovered() or item.has_focus())
		var tint := Palette.gold() if active else REST
		title.modulate = tint
		icon.modulate = tint
		mark.visible = active
		if reduced: return
		var old: Tween = icon.get_meta("motion") if icon.has_meta("motion") else null
		if old: old.kill()
		var tween := icon.create_tween().set_parallel().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
		icon.set_meta("motion",tween)
		var zoom := 0.94 if item.button_pressed else 1.0
		tween.tween_property(icon,"scale",Vector2.ONE*zoom,0.12)
		var rest_y := item.size.y/2 + ICON_TOP
		tween.tween_property(icon,"position:y",rest_y - (4 if active else 0),0.14)
	icon.modulate = REST
	title.modulate = REST
	mark.hide()
	for changed in [item.focus_entered,item.focus_exited,item.mouse_entered,item.mouse_exited,item.button_down,item.button_up]:
		changed.connect(update)
