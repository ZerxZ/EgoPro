extends VBoxContainer
## 收起完整行动栏时仍给出当前询问允许的阶段操作。所有入口都发送原选项。

signal pick(item: Dictionary)
signal cycle

const UI := preload("chrome.gd")
const Swords := preload("res://generated/starcity/art/icons/swords.svg")
const End := preload("res://generated/starcity/art/icons/skip-forward.svg")
var _words: Dictionary
var _hint: Label
var _chain: Button
var _options := {}
var _buttons := {}
var _edge := Vector2.ZERO

func setup(words: Dictionary) -> void:
	_words = words
	grow_vertical = GROW_DIRECTION_BEGIN
	resized.connect(_pin)
	alignment = BoxContainer.ALIGNMENT_END
	add_theme_constant_override("separation",8)
	_hint = UI.Style.label(words["duel.wait"],17,Color.WHITE)
	_hint.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_hint.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_hint.add_theme_color_override("font_outline_color",Color("061a33"))
	_hint.add_theme_constant_override("outline_size",6)
	add_child(_hint)
	_chain = UI.button(self,"QuickChain","",cycle.emit,false,44)
	_chain.add_theme_font_size_override("font_size",16)
	_chain.tooltip_text = words["duel.chain_keys"]
	for kind in ["to_battle_phase","to_m2","to_end_phase"]:
		var button := UI.button(self,"Go_"+kind,words["play."+kind],_act.bind(kind),true,52)
		button.icon = Swords if kind=="to_battle_phase" else End
		button.add_theme_constant_override("icon_max_width",20)
		button.hide()
		_buttons[kind] = button

func dock(region: Rect2) -> void:
	_edge = region.end
	size = region.size
	_pin()

func _pin() -> void:
	# 宽度变化后文本会重排，最小高度可二次增长。始终以底边对齐，不盖住下层工具条。
	if _edge != Vector2.ZERO: position = _edge-size

func _act(kind: String) -> void:
	if _options.has(kind): pick.emit(_options[kind])

func show_chain(mode: String) -> void:
	_chain.text = _words["duel.chain_"+mode]

func waiting(key: String) -> void:
	_hint.show()
	_hint.text = _words[key]
	_options.clear()
	for button in _buttons.values(): button.hide()

func offer(prompt: Dictionary) -> void:
	_options.clear()
	for item in prompt.choices:
		if _buttons.has(item.kind): _options[item.kind] = item
	for kind in _buttons: _buttons[kind].visible = _options.has(kind)
	_hint.visible = prompt.type not in ["select_idle_cmd","select_battle_cmd"]
	_hint.text = _words["table.open_commands"] if _hint.visible else ""
