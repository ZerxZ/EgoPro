extends Control
## 短暂保留选择结果。只带图文，不复制 Button、焦点、动作编号和信号连接。

const UI := preload("chrome.gd")
const Form := preload("position_button.gd")
const Face := preload("res://generated/egogui/cards/card_face.gd")
const DURATION := 0.34
const Tempo := preload("duel_tempo.gd")
var _fade: Tween

func play(source: Control, selected: Button, subject: Dictionary, tempo: Tempo) -> void:
	mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	focus_behavior_recursive = Control.FOCUS_BEHAVIOR_DISABLED
	z_index = source.z_index
	position = source.position
	size = source.size
	var shade := preload("../screen_fill.gd").new()
	shade.color = source.get_node("Shade").color
	add_child(shade)
	var sheet := source.get_node("%Sheet") as PanelContainer
	var panel := Panel.new()
	panel.add_theme_stylebox_override("panel",sheet.get_theme_stylebox("panel"))
	_place(panel,sheet)
	for id in ["%Question","%CardName","%Details"]:
		var line := source.get_node(id) as Label
		if line.visible: _place(line.duplicate(0) as Label,line)
	if not subject.is_empty():
		var face := Face.new()
		face.thumbnail_caption = false
		face.compact_border = 4
		face.setup(subject,true)
		_place(face,source.get_node("%Face") as Control)

	_fade = tempo.tween(self).set_parallel().set_trans(Tween.TRANS_CUBIC)
	for button: Button in source.get_node("%Options").get_children():
		var chosen := button == selected
		var copy := Panel.new()
		var plate := button.get_theme_stylebox("hover" if chosen else "normal").duplicate() as StyleBoxFlat
		if chosen:
			plate.shadow_size = 16
			plate.shadow_offset = Vector2.ZERO
			plate.shadow_color = Color(plate.border_color,0.65)
			plate.border_color = Color.WHITE
			plate.set_border_width_all(2)
		copy.add_theme_stylebox_override("panel",plate)
		_place(copy,button)
		if button is Form:
			button.transfer_visual(copy)
		else:
			var label := UI.Style.label(button.text,button.get_theme_font_size("font_size"),button.get_theme_color("font_color"))
			label.add_theme_font_override("font",button.get_theme_font("font"))
			label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
			label.clip_text = true
			copy.add_child(label)
			label.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
		copy.pivot_offset = copy.size*0.5
		if chosen:
			_fade.tween_property(copy,"scale",Vector2.ONE*1.04,0.15).set_ease(Tween.EASE_OUT)
			_fade.tween_property(copy,"modulate",Color(1.3,1.3,1.3),0.11).set_ease(Tween.EASE_OUT)
		else:
			_fade.tween_property(copy,"modulate",Color(0.52,0.58,0.66,0.23),0.17).set_ease(Tween.EASE_OUT)
			_fade.tween_property(copy,"scale",Vector2.ONE*0.955,0.17).set_ease(Tween.EASE_OUT)
	_fade.tween_property(self,"modulate:a",0.0,DURATION-0.09).set_delay(0.09).set_ease(Tween.EASE_IN_OUT)
	_fade.chain().tween_callback(queue_free)

func _place(copy: Control, original: Control) -> void:
	add_child(copy)
	copy.position = get_global_transform().affine_inverse()*original.global_position
	copy.size = original.size

func cancel() -> void:
	if _fade: _fade.kill()
	hide()
	queue_free()
