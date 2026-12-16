extends HBoxContainer
## 收据的一包。只有玩家翻到的牌才转到正面，已看过的卡可以直接点回。

signal picked(offset: int)

const Face := preload("res://generated/egogui/cards/card_face.gd")
const Style := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Sleeve := preload("res://generated/egogui/cards/sleeve.gd")
const Fallback := preload("res://generated/starcity/art/scenes/astral_frame.png")

func setup(receipt: Dictionary, index: int, seen: Dictionary, words: Dictionary, inspect: bool, flip: bool) -> void:
	alignment = BoxContainer.ALIGNMENT_CENTER
	var count: int = receipt.pack_size
	var start: int = index + 1 - receipt.pulls[index].slot
	var root := get_tree().root
	var path: String = root.get_meta("sleeves",{}).get(root.get_meta("sleeve_id",""),"")
	var back := Sleeve.get_texture(path) if path and ResourceLoader.exists(path) else Fallback
	var gap := 5 if count > 7 else 14
	add_theme_constant_override("separation",gap)
	var width := minf(94.0,(570.0-gap*(count-1))/count)
	for i in count:
		var pull: Dictionary = receipt.pulls[start+i]
		var current := start+i == index
		var known := current or inspect or seen.has(start+i)
		var btn := Button.new()
		btn.name = "Slot_"+str(i+1)
		btn.accessibility_name = pull.name if known else words["reveal.pack_slot"].format(pull)
		btn.tooltip_text = btn.accessibility_name
		btn.custom_minimum_size = Vector2(width,width*1.4)
		btn.mouse_default_cursor_shape = CURSOR_POINTING_HAND
		btn.pressed.connect(picked.emit.bind(start+i-index))
		for state in ["normal","hover","focus","pressed"]:
			var frame := Style.panel(Palette.night(),6)
			frame.set_border_width_all(3 if current or state!="normal" else 1)
			frame.border_color = Color.WHITE if state!="normal" else (Palette.gold() if current else Palette.glow())
			if current:
				frame.shadow_size = 12
				frame.shadow_color = Color(Palette.gold(),0.55)
			btn.add_theme_stylebox_override(state,frame)
		add_child(btn)
		var sleeve := TextureRect.new()
		sleeve.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		sleeve.mouse_filter = MOUSE_FILTER_IGNORE
		sleeve.texture = back
		btn.add_child(sleeve)
		sleeve.set_anchors_and_offsets_preset(PRESET_FULL_RECT,PRESET_MODE_MINSIZE,4)
		if known:
			var face := Face.new()
			face.mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED
			face.thumbnail_caption = false
			face.compact_border = 3
			btn.add_child(face)
			face.set_anchors_and_offsets_preset(PRESET_FULL_RECT,PRESET_MODE_MINSIZE,4)
			face.setup(pull.card,true)
			sleeve.visible = current and flip
			if sleeve.visible: _flip(sleeve,face,width-8)

func _flip(sleeve: TextureRect, face: Control, width: float) -> void:
	sleeve.pivot_offset.x = width*0.5
	face.pivot_offset.x = width*0.5
	face.scale.x = 0.001
	var turn := create_tween().set_trans(Tween.TRANS_CUBIC)
	turn.tween_property(sleeve,"scale:x",0.001,0.12).set_ease(Tween.EASE_IN)
	turn.tween_callback(sleeve.hide)
	turn.tween_property(face,"scale:x",1.0,0.21).set_ease(Tween.EASE_OUT)
