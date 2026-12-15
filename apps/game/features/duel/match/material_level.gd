extends HBoxContainer
## 同调等式两端共用卡面的等级徽章。只接收当前询问提供的数值，不推测素材身份。
const UI := preload("chrome.gd")
const Badges := preload("res://generated/egogui/cards/badge_atlas.gd")
var _number := UI.Style.label("",36,UI.INK)
var _operator := UI.Style.label("",38,UI.LIGHT)
var _caption := UI.Style.label("",18,UI.LIGHT)

func setup(target: bool, words: Dictionary) -> void:
	mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED
	size_flags_vertical = SIZE_SHRINK_CENTER
	alignment = ALIGNMENT_CENTER
	add_theme_constant_override("separation",19)
	var stack := VBoxContainer.new()
	add_child(stack)
	var star := Control.new()
	star.custom_minimum_size = Vector2(102,102)
	stack.add_child(star)
	star.draw.connect(func(): Badges.stamp(star,star.size/2,49,"level"))
	star.add_child(_number)
	_number.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_number.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_number.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	_number.add_theme_font_override("font",get_tree().root.get_meta("card_emphasis"))
	_caption.text = words["duel.sum_result" if target else "duel.sum_tuner"]
	_caption.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	stack.add_child(_caption)
	_operator.text = "=" if target else "+"
	_operator.add_theme_font_override("font",get_tree().root.get_meta("card_emphasis"))
	add_child(_operator)
	if target: move_child(_operator,0)
	hide()

func present(value: int, hit: bool) -> void:
	_number.text = str(value)
	_number.add_theme_font_size_override("font_size",35 if value<10 else 28)
	for label in [_operator,_caption]:
		label.add_theme_color_override("font_color",UI.GOLD if hit else UI.LIGHT)
	modulate.a = 1.0 if hit else 0.8
	show()
